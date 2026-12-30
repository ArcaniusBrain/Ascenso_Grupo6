using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.Notificaciones;
using Ascenso.S6.ComunicacionesReporteria.Domain.Agregados;
using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Mensajeria;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Persistencia;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.TareasProgramadas;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Ascenso.S6.ComunicacionesReporteria.IntegrationTests.Notificaciones;

public sealed partial class ConsumidorNotificacionesTests
{
    private readonly Guid programa = Guid.NewGuid(), ciclo = Guid.NewGuid(), usuario = Guid.NewGuid();
    private AsignacionEvaluadorActualizadaV1 Alta() =>
        new(Guid.NewGuid(), Guid.NewGuid(), ciclo, programa, "2026-2", usuario, true, 1, null);

    private async Task Evento<T>(T evento, Guid? id = null)
    {
        using var scope = _sp.CreateScope();
        var consumidor = scope.ServiceProvider.GetRequiredService<ManejadorEventosNotificaciones>();
        var routing = typeof(T).Name[..^2] + ".v1";
        Assert.Contains(routing, ManejadorEventosNotificaciones.RoutingKeysSoportadas);
        await consumidor.ProcesarEventoAsync(id ?? Guid.NewGuid(), routing, JsonSerializer.Serialize(evento, Web));
    }

    private async Task<EstadoEnvio?> Procesar(Guid id)
    {
        using var scope = _sp.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new EjecutarEnvioPendienteCommand(id));
    }

    private async Task<VigenciaAvisoComiteV1> Solicitar(Guid id, bool vigente = true, bool pendiente = true)
    {
        Assert.Equal(EstadoEnvio.VALIDANDO, await Procesar(id));
        using var scope = _sp.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
        var envio = await db.RegistrosEnvio.SingleAsync(e => e.Id == id);
        var mensaje = await db.OutboxMessages.SingleAsync(m => m.Id == envio.VerificacionComiteId);
        Assert.Equal("VerificarAvisoComite.v1", mensaje.EventType);
        var solicitud = JsonSerializer.Deserialize<VerificarAvisoComiteV1>(mensaje.PayloadJson, Web)!;
        Assert.Equal(envio.DestinatarioId, solicitud.EvaluadorId);
        return new(id, solicitud.VerificacionId, envio.DestinatarioId, vigente, pendiente,
            _sp.GetRequiredService<RelojPrueba>().HoyCaracas);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task HU31_ReemplazoAntesDeBajaNoAutorizaAlAnterior(bool primeroReemplazo)
    {
        using var scope = _sp.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
        var a = Alta();
        var b = a with { AsignacionId = Guid.NewGuid(), EvaluadorId = Guid.NewGuid(), ReemplazaId = a.AsignacionId, Version = 3 };
        if (primeroReemplazo) await Evento(b);
        await Evento(a);
        if (!primeroReemplazo) await Evento(b);
        await Evento(a);
        var activo = await db.Set<AsignacionComiteLocal>().SingleAsync(x => x.Vigente);
        Assert.Equal(b.AsignacionId, activo.Id);
        Assert.Empty(await db.RegistrosEnvio.Where(x => x.DestinatarioId == usuario && x.Estado != EstadoEnvio.OMITIDO).ToListAsync());
    }

    [Fact]
    public async Task HU31_RespuestaDemoradaExigeNuevaVerificacion()
    {
        using var scope = _sp.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
        db.Add(Contacto(usuario));
        await db.SaveChangesAsync();
        await Evento(Alta());
        var id = (await db.RegistrosEnvio.SingleAsync()).Id;
        var tardia = await Solicitar(id);
        _sp.GetRequiredService<RelojPrueba>().AhoraUtc = Ahora.AddMinutes(5);
        await Evento(tardia);
        var nueva = await Solicitar(id, vigente: false);
        Assert.NotEqual(tardia.VerificacionId, nueva.VerificacionId);
        await Evento(nueva);
        Assert.Equal(EstadoEnvio.OMITIDO, await Procesar(id));
        Assert.Empty(_sp.GetRequiredService<CanalMemoriaPrueba>().Enviados);
    }

    private static ContactoUsuarioNotificacionEntidad Contacto(Guid id) => new()
    {
        UsuarioId = id, Correo = "evaluador@example.org", TipoUsuario = "COMITE", ActualizadoEnUtc = Ahora
    };

    [Fact]
    public async Task HU31_E1_E2_E3_E9_FalloReintentoMismoRegistro_DestinoActual()
    {
        using var scope = _sp.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
        db.Add(Contacto(usuario));
        await db.SaveChangesAsync();
        var a = Alta();
        var id = Guid.NewGuid();
        await Evento(a,id);
        await Evento(a,id);
        await Evento(a);
        await Evento(a with { AsignacionId = Guid.NewGuid(), EvaluadorId = Guid.NewGuid() });
        var registros = await db.RegistrosEnvio.AsNoTracking().ToListAsync();
        Assert.Equal(2, registros.Count);
        var envio = registros.Single(e => e.DestinatarioId == usuario);
        Assert.Contains(a.PostulacionId.ToString(), envio.Cuerpo);
        Assert.Contains(a.CodigoPeriodo, envio.Cuerpo);
        Assert.DoesNotContain("puntuación", envio.Cuerpo);
        var canal = _sp.GetRequiredService<CanalMemoriaPrueba>();
        var permiso = await Solicitar(envio.Id);
        Assert.Empty(canal.Enviados);
        await Evento(permiso);
        canal.Fallar = true;
        Assert.Equal(EstadoEnvio.FALLIDO, await Procesar(envio.Id));
        var fallido = await db.RegistrosEnvio.SingleAsync(e => e.Id == envio.Id);
        Assert.Equal(1, fallido.Intentos);
        fallido.PrepararReintento(Ahora);
        (await db.NotifContactosUsuario.SingleAsync()).Correo = "actual@example.org";
        await db.SaveChangesAsync();
        var segundo = await Solicitar(envio.Id);
        Assert.NotEqual(permiso.VerificacionId, segundo.VerificacionId);
        await Evento(permiso);
        Assert.Equal(EstadoEnvio.VALIDANDO, await Procesar(envio.Id));
        await Evento(segundo);
        canal.Fallar = false;
        Assert.Equal(EstadoEnvio.ENTREGADO, await Procesar(envio.Id));
        await Procesar(envio.Id);
        Assert.Equal(2, canal.Enviados.Count);
        Assert.Equal("actual@example.org", canal.Enviados.Last().DestinatarioDireccion);
        await db.Entry(fallido).ReloadAsync();
        Assert.Equal(2, fallido.Intentos);
        Assert.Equal(EstadoEnvio.ENTREGADO, fallido.Estado);
    }

    [Fact]
    public async Task HU31_E7_E12_E13_BajasFueraDeOrdenYReemplazo()
    {
        using var scope = _sp.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
        var a = Alta();
        await Evento(a with { Version = 2, Vigente = false });
        await Evento(a);
        Assert.Empty(await db.RegistrosEnvio.ToListAsync());
        var b = Alta();
        await Evento(b);
        var previo = await db.RegistrosEnvio.AsNoTracking().SingleAsync();
        var permiso = await Solicitar(previo.Id);
        await Evento(b with { Version = 2, Vigente = false });
        await Evento(permiso);
        Assert.Equal(EstadoEnvio.OMITIDO, await Procesar(previo.Id));
        var sustituta = Guid.NewGuid();
        db.Add(Contacto(sustituta));
        await db.SaveChangesAsync();
        await Evento(b with { AsignacionId = Guid.NewGuid(), ReemplazaId = b.AsignacionId, EvaluadorId = sustituta, Version = 3 });
        var nuevo = await db.RegistrosEnvio.SingleAsync(e => e.DestinatarioId == sustituta);
        await Evento(await Solicitar(nuevo.Id));
        Assert.Equal(EstadoEnvio.ENTREGADO, await Procesar(nuevo.Id));
        Assert.Single(_sp.GetRequiredService<CanalMemoriaPrueba>().Enviados);
    }

    [Fact]
    public async Task HU31_NoSePuedeSuplantarElHitoNiDespacharATipoNoAutorizado()
    {
        using var scope = _sp.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
        var persona = Contacto(usuario);
        persona.TipoUsuario = "POSTULANTE";
        db.Add(persona);
        await db.SaveChangesAsync();
        var mediador = scope.ServiceProvider.GetRequiredService<IMediator>();
        await Assert.ThrowsAsync<Ascenso.SharedKernel.TiposBase.ExcepcionDeDominio>(() =>
            mediador.Send(new DespacharNotificacionHitoCommand(programa, usuario, AvisosComite.Asignacion,
                Guid.NewGuid(), new PlantillaNotificacion("Falso", "Falso"))));
        await Evento(Alta());
        var registro = await db.RegistrosEnvio.AsNoTracking().SingleAsync();
        await Evento(await Solicitar(registro.Id));
        Assert.Equal(EstadoEnvio.OMITIDO, await Procesar(registro.Id));
        Assert.Empty(_sp.GetRequiredService<CanalMemoriaPrueba>().Enviados);
    }

    [Theory]
    [InlineData(true,true)]
    [InlineData(false,true)]
    [InlineData(true,false)]
    public async Task HU31_E4_E5_E6_E8_E10_E11_CierrePorCicloUtc4(bool vigente, bool pendiente)
    {
        using var scope = _sp.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
        var config = ConfiguracionNotificacionPrograma.CrearPorDefecto(programa, Ahora);
        config.ActualizarDiasAnticipacion([2], Ahora);
        db.Add(config);
        db.Add(Contacto(usuario));
        await db.SaveChangesAsync();
        var a = Alta();
        await Evento(a);
        await Evento(Alta());
        var fecha = new DateOnly(2026,11,10);
        await Evento(new CierreEvaluacionFijadoV1(ciclo,programa,"2026-2",fecha,2));
        await Evento(new CierreEvaluacionFijadoV1(ciclo,programa,"2026-2",fecha.AddDays(-1),1));
        await Evento(new CierreEvaluacionFijadoV1(Guid.NewGuid(),programa,"2026-1",fecha,1));
        var otro = Guid.NewGuid();
        await Evento(new CierreEvaluacionFijadoV1(otro,programa,"2026-3",fecha,1));
        await Evento(Alta() with { CicloId = otro });
        var job = scope.ServiceProvider.GetRequiredService<RecordatoriosDiariosHangfireJob>();
        var reloj = _sp.GetRequiredService<RelojPrueba>();
        reloj.AhoraUtc = DateTimeOffset.Parse("2026-11-08T03:59:59Z");
        await job.EjecutarAsync();
        Assert.Empty(await db.RegistrosEnvio.Where(e => e.Hito == AvisosComite.Cierre).ToListAsync());
        reloj.AhoraUtc = reloj.AhoraUtc.AddSeconds(1);
        await job.EjecutarAsync();
        await job.EjecutarAsync();
        var recordatorios = await db.RegistrosEnvio.AsNoTracking().Where(e => e.Hito == AvisosComite.Cierre).ToListAsync();
        Assert.Equal(2, recordatorios.Count);
        var aviso = recordatorios.Single(e => e.SujetoId == ciclo);
        Assert.Contains("23:59 (UTC-4)", aviso.Cuerpo);
        Assert.Contains("10/11/2026", aviso.Cuerpo);
        await Evento(await Solicitar(aviso.Id,vigente,pendiente));
        var canal = _sp.GetRequiredService<CanalMemoriaPrueba>();
        canal.Fallar = true;
        Assert.Equal(vigente && pendiente ? EstadoEnvio.FALLIDO : EstadoEnvio.OMITIDO, await Procesar(aviso.Id));
        Assert.Equal(vigente && pendiente ? 1 : 0, canal.Enviados.Count);
        Assert.Equal(fecha,(await db.Set<CierreComiteLocal>().SingleAsync(x => x.Id == ciclo)).CierreRevision);
    }
}