using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Comites;
using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;
using Ascenso.S3.PostulacionEvaluacion.Domain.Servicios;
using Ascenso.S3.PostulacionEvaluacion.Infrastructure.Mensajeria;
using Ascenso.S3.PostulacionEvaluacion.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Trazabilidad;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Ascenso.S3.PostulacionEvaluacion.IntegrationTests;

public sealed partial class CiclosPostulacionApiTests
{
    private sealed class RespuestaFondos(Guid programa) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken ct)
        {
            Assert.Equal(HttpMethod.Get, req.Method);
            Assert.Equal($"/internal/v1/fondos/{programa}/disponibilidad", req.RequestUri!.AbsolutePath);
            Assert.Equal("Bearer servicio-prueba", req.Headers.Authorization!.ToString());
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { disponible = 2500m, cupoDisponible = 8 })
            });
        }
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 1)]
    [InlineData(3, 0)]
    [InlineData(null, null)]
    [InlineData(0, null)]
    public async Task HU09_2_ConsultaSaldoNetoSinReservarConCredencialDeServicio(int? duracion, int? cupo)
    {
        var programa = Guid.NewGuid();
        await using var factory = new PostulacionEvaluacionApiFactory(catalogo: new CatalogoS2Stub { DuracionPeriodos = duracion }.ConPrograma(programa));
        using var host = factory.WithWebHostBuilder(b => b.UseSetting("Integracion:S2:BaseUrl","https://s2.invalid")
            .UseSetting("Integracion:S2:TokenFondos","servicio-prueba")
            .ConfigureServices(s => s.AddHttpClient(nameof(IFondosSeleccion))
                .ConfigurePrimaryHttpMessageHandler(() => new RespuestaFondos(programa))));
        using var scope = host.Services.CreateScope();
        var servicio = scope.ServiceProvider.GetRequiredService<IFondosSeleccion>();
        if (cupo == null)
        {
            await Assert.ThrowsAsync<Ascenso.SharedKernel.TiposBase.ExcepcionDeDominio>(
                () => servicio.ConsultarAsync(programa, default));
            return;
        }
        var fondos = await servicio.ConsultarAsync(programa, default);
        Assert.Equal(new Fondos(2500m, 8, 1000m * duracion!.Value), fondos);
        Assert.Equal(cupo.Value, Ranking.Generar([], 5, fondos).Cupo);
    }

    private sealed class FondosPrueba : IFondosSeleccion, IPoliticaTotal
    {
        public int Cupo = 1;
        public Task<Fondos> ConsultarAsync(Guid programa, CancellationToken ct) => Task.FromResult(new Fondos(2000, Cupo, 2000));
        public decimal? Calcular(RubricaAplicada r, Evaluacion e) => e.Puntuaciones.Single().Puntos;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task HU09_HU10_SeleccionYEspera(bool seleccionar)
    {
        var saldo = new FondosPrueba();
        var catalogo = new CatalogoS2Stub();
        var reloj = new RelojPruebaMutable(DateTimeOffset.Parse("2026-11-01T12:00:00Z"));
        await using var factory = new PostulacionEvaluacionApiFactory(reloj, catalogo, s =>
        {
            s.AddSingleton<IFondosSeleccion>(saldo);
            s.AddSingleton<IPoliticaTotal>(saldo);
        });
        using var host = factory.WithWebHostBuilder(b => b.UseSetting("SesionToken:SigningKey", JwtKey));
        using var client = host.CreateClient();
        var p = await SembrarCaso(host.Services);
        catalogo.ConInicioInscripciones(p.CopiaPerfil.UniversidadId, "2026-2", new DateOnly(2026,11,10));
        (await client.SendAsync(Asignar(p,[Ana,Luis]))).EnsureSuccessStatusCode();
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PostulacionEvaluacionDbContext>();
        var c = await db.CiclosPostulacion.SingleAsync();
        var criterio = Guid.NewGuid();
        var r = new RubricaAplicada(Guid.NewGuid(), c.Id, 1, [new(criterio,"Total",100,0,100)],"PROMEDIO",20);
        c.AbrirEvaluacion(r,new(2026,11,2),Carlos,reloj.AhoraUtc,c.Version);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var raiz = $"/api/v1/ciclos/{c.Id}/";
        Task<HttpResponseMessage> Consultar(string ruta, Guid usuario, string rol, object? body = null) =>
            client.SendAsync(Peticion(body == null ? HttpMethod.Get : HttpMethod.Post, raiz + ruta, usuario, p.ProgramaId, rol,body));
        Task<HttpResponseMessage> Enviar(Guid usuario,int puntos) => client.SendAsync(Peticion(HttpMethod.Post,
            $"/api/v1/postulaciones/{p.Id}/evaluaciones",usuario,p.ProgramaId,"COMITE",
            new Edicion(r.Id,0,[new(criterio,puntos,null)],null,true)));
        (await Enviar(Ana,80)).EnsureSuccessStatusCode();
        Assert.Null((await db.Postulaciones.AsNoTracking().SingleAsync()).Consolidado);
        (await Enviar(Luis,90)).EnsureSuccessStatusCode();
        (await Consultar("consolidar",Carlos,"COORDINADOR",new {})).EnsureSuccessStatusCode();
        Assert.Equal(1, await db.Set<RegistroDecision>().CountAsync(d => d.Tipo == TipoDecision.CONSOLIDACION));
        Assert.Equal(HttpStatusCode.Forbidden,(await Consultar("ranking",Luis,"COMITE")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,(await Consultar("lista-espera",Luis,"POSTULANTE")).StatusCode);
        var antes = (await db.Postulaciones.AsNoTracking().SingleAsync()).Version;
        var vista = (await (await Consultar("ranking",Carlos,"COORDINADOR")).Content.ReadFromJsonAsync<VistaSeleccion>())!;
        Assert.Equal(85m, Assert.Single(vista.Ranking!.Filas).Total);
        Assert.Equal(antes,(await db.Postulaciones.AsNoTracking().SingleAsync()).Version);
        saldo.Cupo = 0;
        var datos = new DecisionSeleccion([p.Id],"Decisión motivada",Guid.NewGuid(),vista.Revision);
        Assert.Equal(HttpStatusCode.BadRequest,(await Consultar("seleccion",Carlos,"COORDINADOR",datos)).StatusCode);
        if (seleccionar)
        {
            saldo.Cupo = 1;
            Assert.Equal(HttpStatusCode.Forbidden,(await Consultar("seleccion",Luis,"COMITE",datos)).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest,(await Consultar("seleccion",Ana,"COMITE",datos with { Justificacion = "" })).StatusCode);
            for (int i=0; i<2; i++)
                (await Consultar("seleccion",Ana,"COMITE",datos)).EnsureSuccessStatusCode();
            Assert.Equal(1,await db.OutboxMessages.CountAsync(m=>m.EventType=="PostulacionSeleccionada.v1"));
            Assert.Equal(Ana,(await db.Postulaciones.AsNoTracking().SingleAsync()).Seleccion!.DecididaPor);
        }
        else
        {
            for (int i=0; i<2; i++)
                (await Consultar("lista-espera",Carlos,"COORDINADOR",new ConfirmacionEspera(vista.Revision,[p.Id]))).EnsureSuccessStatusCode();
            Assert.Equal(1,await db.Set<RegistroDecision>().CountAsync(d=>d.Tipo==TipoDecision.LISTA_ESPERA));
            var procesador = scope.ServiceProvider.GetRequiredService<ProcesadorEventosIntegracionS3>();
            var reserva = Guid.NewGuid();
            var evento = Guid.NewGuid();
            var json = JsonSerializer.Serialize(new CupoLiberadoV1(p.ProgramaId,c.Id,reserva,"Liberación",2000,"USD",reloj.AhoraUtc));
            await procesador.ProcesarEventoAsync(evento,"CupoLiberado.v1",json);
            await procesador.ProcesarEventoAsync(evento,"CupoLiberado.v1",json);
            await procesador.ProcesarEventoAsync(Guid.NewGuid(),"OfertaExpirada.v1",JsonSerializer.Serialize(
                new OfertaExpiradaV1(Guid.NewGuid(),reserva,Guid.NewGuid(),p.ProgramaId,c.Id,2000,"USD")));
            Assert.Equal(1,await db.OutboxMessages.CountAsync(m=>m.EventType=="SugerenciaListaEspera.v1"));
            reloj.EstablecerUtc(DateTimeOffset.Parse("2026-11-10T04:00:00Z"));
            var lista = await (await Consultar("lista-espera",Carlos,"COORDINADOR")).Content.ReadFromJsonAsync<VistaSeleccion>();
            Assert.Empty(lista!.Espera);
        }
        Assert.Equal(EstadoPostulacion.EnEvaluacion,(await db.Postulaciones.AsNoTracking().SingleAsync()).Estado);
    }
}