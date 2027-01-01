using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;
using Ascenso.S3.PostulacionEvaluacion.Domain.Servicios;
using Ascenso.S3.PostulacionEvaluacion.Domain.ValueObjects;
using Ascenso.SharedKernel.TiposBase;
using Xunit;

namespace Ascenso.S3.PostulacionEvaluacion.UnitTests;

public sealed partial class PostulacionDominioTests
{
    private sealed class TotalConocido : IPoliticaTotal
    {
        public decimal? Calcular(RubricaAplicada r, Evaluacion e) => e.Puntuaciones.Single().Puntos;
    }

    private static (Postulacion p, RubricaAplicada r, Evaluacion[] notas) CasoRanking(bool uno, params int[] puntos)
    {
        var p = CrearPostulacionRecibida();
        p.MarcarEnVerificacion();
        p.MarcarEnEvaluacion();
        var ids = puntos.Select(_ => Guid.NewGuid()).ToArray();
        var coord = Guid.NewGuid();
        var miembros = ids.Select((id,i) => new MiembroComite(id, "Persona " + i, i == 0)).ToList();
        miembros.Add(new(Guid.NewGuid(), "Suplente", false));
        p.ConfigurarEvaluadores(Comite.Conformar(p.ProgramaId, coord, "Carlos", AhoraUtc, miembros),
            ids, uno, coord, AhoraUtc, p.Version, id => miembros.Single(m => m.UsuarioId == id).Nombre);
        var criterio = Guid.NewGuid();
        var r = new RubricaAplicada(Guid.NewGuid(), p.CicloId, 1, [new(criterio, "Total conocido", 100, 0, 100)], "PROMEDIO", 20);
        var notas = ids.Select((id,i) =>
        {
            var e = new Evaluacion(p.Id, id, r);
            e.Guardar(r, 0, [new(criterio, puntos[i], null)], null, true, AhoraUtc);
            return e;
        }).ToArray();
        return (p, r, notas);
    }

    [Fact]
    public void HU09_1_E9_SoloCuentaLaSustitutaYLaAsignacionVigente()
    {
        var (p, r, notas) = CasoRanking(false,80,30);
        var saliente = notas[1].EvaluadorId;
        Assert.True(p.RetirarPorConflicto(ConflictoInteres.Declarar(saliente,p.PostulanteId,AhoraUtc)));
        var sustituta = Guid.NewGuid();
        var coord = Guid.NewGuid();
        var miembros = new MiembroComite[] { new(notas[0].EvaluadorId,"Persona 0",true),
            new(saliente,"Persona 1",false), new(sustituta,"Suplente",false) };
        p.ConfigurarEvaluadores(Comite.Conformar(p.ProgramaId,coord,"Carlos",AhoraUtc,miembros),
            [notas[0].EvaluadorId,sustituta],false,coord,AhoraUtc,p.Version,id => miembros.Single(m=>m.UsuarioId==id).Nombre);
        var servicio = new ConsolidadorPuntuaciones(new TotalConocido());
        Assert.Null(servicio.Calcular(p,r,notas,AhoraUtc).Resultado);
        var nueva = new Evaluacion(p.Id,sustituta,r);
        nueva.Guardar(r,0,[new(r.Criterios[0].Id,90,null)],null,true,AhoraUtc);
        var resultado = servicio.Calcular(p,r,[..notas,nueva],AhoraUtc).Resultado!;
        Assert.Equal(85m,resultado.Total);
        Assert.DoesNotContain(notas[1].Id,resultado.Evaluaciones);
        Assert.NotNull(notas[1].EnviadaUtc);
    }

    [Fact]
    public void HU10_1_ImpideDecidirConConflictoSinModificarLaPostulacion()
    {
        var p = Consolidada(90);
        var actor = Guid.NewGuid();
        p.CargarConflictos([actor]);
        Assert.Throws<ExcepcionDeDominio>(() =>
            p.Seleccionar(new("CASO_LIMITE",actor,AhoraUtc,"Motivo",1,Guid.NewGuid())));
        Assert.Null(p.Seleccion);
        Assert.Equal(EstadoPostulacion.EnEvaluacion,p.Estado);
    }

    private static Postulacion Consolidada(int puntos)
    {
        var (p,r,notas) = CasoRanking(false, puntos, puntos);
        p.Consolidar(new ConsolidadorPuntuaciones(new TotalConocido()).Calcular(p,r,notas,AhoraUtc).Resultado!);
        return p;
    }

    [Theory]
    [InlineData(80,90,85,false)]
    [InlineData(60,90,75,true)]
    [InlineData(60,80,70,null)]
    public void HU09_PromedioYSinReglaParaIgualdad(int a, int b, int esperado, bool? marca)
    {
        var (p,r,notas) = CasoRanking(false,a,b);
        var servicio = new ConsolidadorPuntuaciones(new TotalConocido());
        Assert.Null(servicio.Calcular(p,r,[notas[0]],AhoraUtc).Resultado);
        Assert.Null(servicio.Calcular(p,r,[notas[0], notas[0]],AhoraUtc).Resultado);
        var resultado = servicio.Calcular(p,r,notas,AhoraUtc).Resultado!;
        Assert.Equal(esperado, resultado.Total);
        Assert.Equal(marca, resultado.Discrepancia);
        p.Consolidar(resultado);
        Assert.Throws<ExcepcionDeDominio>(() => p.Consolidar(resultado));
        p.CargarConflictos([notas[0].EvaluadorId]);
        Assert.False(p.ConsolidacionVigente());
    }

    [Fact]
    public void HU09_Excepcion_Conflicto_MetodoPendiente()
    {
        var (p,r,notas) = CasoRanking(true,75);
        var servicio = new ConsolidadorPuntuaciones(new TotalConocido());
        Assert.Equal(75m, servicio.Calcular(p,r,notas,AhoraUtc).Resultado!.Total);
        var sinMetodo = new RubricaAplicada(r.Id, p.CicloId, 1, r.Criterios);
        Assert.Contains("método", servicio.Calcular(p,sinMetodo,notas,AhoraUtc).Pendiente);
        p.CargarConflictos([notas[0].EvaluadorId]);
        Assert.Null(servicio.Calcular(p,r,notas,AhoraUtc).Resultado);
    }

    [Fact]
    public void HU09_10_CorteSinDesempateAutomatico_NiCambios()
    {
        var casos = new[] { Consolidada(80), Consolidada(90), Consolidada(80), Consolidada(70) };
        var versiones = casos.Select(p => p.Version).ToArray();
        var fondos = new Fondos(4000, 20, 2000);
        var ranking = Ranking.Generar(casos, 3, fondos);
        Assert.Equal(2, ranking.Cupo);
        Assert.True(ranking.Insuficiente);
        Assert.Equal(2, ranking.Filas.Count(f => f.Empate && !f.Dentro));
        Assert.Equal(casos[1].Id, Assert.Single(ranking.Filas, f => f.Dentro).Id);
        Assert.Equal(ranking.Filas, Ranking.Generar(casos.Reverse(),3,fondos).Filas);
        Assert.Equal(versiones, casos.Select(p => p.Version));
        Assert.All(casos, p => Assert.Equal(EstadoPostulacion.EnEvaluacion,p.Estado));
        Assert.Throws<ExcepcionDeDominio>(() => ranking.Validar([casos[1].Id]," ",3,fondos));
        Assert.Throws<ExcepcionDeDominio>(() => ranking.Validar(casos.Take(3).Select(p=>p.Id).ToArray(),"Motivo",3,fondos));
        Assert.Throws<ExcepcionDeDominio>(() => ranking.Validar(casos.Select(p=>p.Id).ToArray(),"Motivo",3,fondos));
        Assert.False(Ranking.Generar(casos,3,new(6000,20,2000)).Insuficiente);
        Assert.Equal(1, Ranking.Generar(casos,3,new(6000,1,2000)).Cupo);
    }

    [Fact]
    public void HU10_VencimientoIndividual_Retiro_PuestoFijo()
    {
        var p = Consolidada(70);
        var hoy = new DateOnly(2026,10,19);
        p.IncluirEnEspera(new(1,hoy.AddDays(1),Guid.NewGuid(),AhoraUtc),hoy);
        Assert.True(p.EnEspera(hoy));
        Assert.False(p.EnEspera(hoy.AddDays(1)));
        Assert.Throws<ExcepcionDeDominio>(() => p.IncluirEnEspera(new(2,hoy.AddDays(2),Guid.NewGuid(),AhoraUtc),hoy));
        p.RegistrarOfertaCerrada(Guid.NewGuid(),MotivoRetiro.OfertaExpirada,AhoraUtc);
        Assert.False(p.EnEspera(hoy));
        Assert.Empty(Ranking.Generar([p],2,new(6000,20,2000)).Filas);
    }
}