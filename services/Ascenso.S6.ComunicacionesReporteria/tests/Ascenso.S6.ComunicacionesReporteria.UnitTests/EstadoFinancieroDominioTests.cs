using System.Text;
using System.Text.Json;
using Ascenso.S6.ComunicacionesReporteria.Domain.EstadoFinanciero;
using Ascenso.SharedKernel.TiposBase;
using Xunit;

namespace Ascenso.S6.ComunicacionesReporteria.UnitTests;

public sealed class EstadoFinancieroDominioTests
{
    private static readonly DateTimeOffset T0 = new(2026, 9, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void HU23_1_Escenario1_ConsultaEstadoFinanciero()
    {
        var programaId = Guid.NewGuid();
        var becaId = Guid.NewGuid();
        var datos = new DatosEstadoFinanciero(
            programaId,
            [new HechoAporteFinanciero(Guid.NewGuid(), programaId, "2026-2", 100_000m, "USD")],
            [new HechoOfertaFinanciera(Guid.NewGuid(), programaId, 60_000m, 60_000m, "USD", EstadoOfertaFinanciera.ACEPTADA)],
            [new HechoBecaFinanciera(becaId, programaId, "USD", [new TransicionBecaFinanciera(Guid.NewGuid(), EstadoBecaFinanciera.Activa, T0)], null)],
            [],
            [new HechoPagoFinanciero(Guid.NewGuid(), becaId, programaId, 40_000m, "USD", true, null)]);

        var r = CalculadoraEstadoFinanciero.Calcular(datos);

        Assert.Equal("USD", r.Moneda);
        Assert.Equal(100_000m, r.PresupuestoTotal);
        Assert.Equal(40_000m, r.Desembolsado);
        Assert.Equal(20_000m, r.ComprometidoBecas);
        Assert.Equal(20_000m, r.Comprometido);
        Assert.Equal(40_000m, r.Disponible);
        Assert.Equal(1, r.DesgloseBecas.Activas);
        Assert.False(r.SinMovimientos);
    }

    [Fact]
    public void HU23_1_FA1_ProgramaSinBecasNiMovimientos()
    {
        var programaId = Guid.NewGuid();
        var datos = new DatosEstadoFinanciero(
            programaId,
            [new HechoAporteFinanciero(Guid.NewGuid(), programaId, "2026-2", 50_000m, "USD")],
            [],
            [],
            [],
            []);

        var r = CalculadoraEstadoFinanciero.Calcular(datos);

        Assert.Equal(50_000m, r.PresupuestoTotal);
        Assert.Equal(0m, r.Comprometido);
        Assert.Equal(0m, r.Desembolsado);
        Assert.Equal(50_000m, r.Disponible);
        Assert.True(r.SinMovimientos);
    }

    [Fact]
    public void ProgramaSinEventosEnS6_RetornaCerosEnUsd()
    {
        var programaId = Guid.NewGuid();
        var datos = new DatosEstadoFinanciero(programaId, [], [], [], [], []);

        var r = CalculadoraEstadoFinanciero.Calcular(datos);

        Assert.Equal("USD", r.Moneda);
        Assert.Equal(0m, r.PresupuestoTotal);
        Assert.Equal(0m, r.Comprometido);
        Assert.Equal(0m, r.Desembolsado);
        Assert.Equal(0m, r.Disponible);
        Assert.True(r.SinMovimientos);
    }

    [Fact]
    public void HU23_1_Escenario2_BecaRevocada()
    {
        var programaId = Guid.NewGuid();
        var becaId = Guid.NewGuid();
        var datos = new DatosEstadoFinanciero(
            programaId,
            [new HechoAporteFinanciero(Guid.NewGuid(), programaId, "2026-2", 10_000m, "USD")],
            [new HechoOfertaFinanciera(Guid.NewGuid(), programaId, 3_000m, 3_000m, "USD", EstadoOfertaFinanciera.ACEPTADA)],
            [new HechoBecaFinanciera(
                becaId,
                programaId,
                "USD",
                [
                    new TransicionBecaFinanciera(Guid.NewGuid(), EstadoBecaFinanciera.Activa, T0),
                    new TransicionBecaFinanciera(Guid.NewGuid(), EstadoBecaFinanciera.Revocada, T0.AddDays(5))
                ],
                MontoNoDesembolsadoRevocado: 2_000m)],
            [],
            [new HechoPagoFinanciero(Guid.NewGuid(), becaId, programaId, 1_000m, "USD", true, null)]);

        var r = CalculadoraEstadoFinanciero.Calcular(datos);

        Assert.Equal(1_000m, r.Desembolsado);
        Assert.Equal(0m, r.Comprometido);
        Assert.Equal(9_000m, r.Disponible);
        Assert.Equal(1, r.DesgloseBecas.Revocadas);
        Assert.Equal(0, r.DesgloseBecas.Activas);
    }

    [Fact]
    public void HU23_1_Escenario3_BecaSuspendida()
    {
        var programaId = Guid.NewGuid();
        var becaId = Guid.NewGuid();
        var datos = new DatosEstadoFinanciero(
            programaId,
            [new HechoAporteFinanciero(Guid.NewGuid(), programaId, "2026-2", 10_000m, "USD")],
            [new HechoOfertaFinanciera(Guid.NewGuid(), programaId, 3_000m, 3_000m, "USD", EstadoOfertaFinanciera.ACEPTADA)],
            [new HechoBecaFinanciera(
                becaId,
                programaId,
                "USD",
                [
                    new TransicionBecaFinanciera(Guid.NewGuid(), EstadoBecaFinanciera.Activa, T0),
                    new TransicionBecaFinanciera(Guid.NewGuid(), EstadoBecaFinanciera.Suspendida, T0.AddDays(2))
                ],
                null)],
            [],
            [new HechoPagoFinanciero(Guid.NewGuid(), becaId, programaId, 1_000m, "USD", true, null)]);

        var r = CalculadoraEstadoFinanciero.Calcular(datos);

        Assert.Equal(1_000m, r.Desembolsado);
        Assert.Equal(2_000m, r.Comprometido);
        Assert.Equal(7_000m, r.Disponible);
        Assert.Equal(1, r.DesgloseBecas.Suspendidas);
    }

    [Fact]
    public void HU23_1_Escenario12_BecaInactivaMantieneComprometido()
    {
        var programaId = Guid.NewGuid();
        var becaId = Guid.NewGuid();
        var datos = new DatosEstadoFinanciero(
            programaId,
            [new HechoAporteFinanciero(Guid.NewGuid(), programaId, "2026-2", 10_000m, "USD")],
            [new HechoOfertaFinanciera(Guid.NewGuid(), programaId, 3_000m, 3_000m, "USD", EstadoOfertaFinanciera.ACEPTADA)],
            [new HechoBecaFinanciera(
                becaId,
                programaId,
                "USD",
                [
                    new TransicionBecaFinanciera(Guid.NewGuid(), EstadoBecaFinanciera.Activa, T0),
                    new TransicionBecaFinanciera(Guid.NewGuid(), EstadoBecaFinanciera.Inactiva, T0.AddDays(10))
                ],
                null)],
            [],
            [new HechoPagoFinanciero(Guid.NewGuid(), becaId, programaId, 1_000m, "USD", true, null)]);

        var r = CalculadoraEstadoFinanciero.Calcular(datos);

        Assert.Equal(1_000m, r.Desembolsado);
        Assert.Equal(2_000m, r.Comprometido);
        Assert.Equal(7_000m, r.Disponible);
        Assert.Equal(1, r.DesgloseBecas.Inactivas);
    }

    [Fact]
    public void HU23_1_Escenario4_DesembolsoFallidoODevueltoNoCuenta()
    {
        var programaId = Guid.NewGuid();
        var becaId = Guid.NewGuid();
        var datos = new DatosEstadoFinanciero(
            programaId,
            [new HechoAporteFinanciero(Guid.NewGuid(), programaId, "2026-2", 10_000m, "USD")],
            [new HechoOfertaFinanciera(Guid.NewGuid(), programaId, 3_000m, 3_000m, "USD", EstadoOfertaFinanciera.ACEPTADA)],
            [new HechoBecaFinanciera(becaId, programaId, "USD", [new TransicionBecaFinanciera(Guid.NewGuid(), EstadoBecaFinanciera.Activa, T0)], null)],
            [],
            [
                new HechoPagoFinanciero(Guid.NewGuid(), becaId, programaId, 1_000m, "USD", true, null),
                new HechoPagoFinanciero(Guid.NewGuid(), becaId, programaId, 500m, "USD", true, "FALLIDO"),
                new HechoPagoFinanciero(Guid.NewGuid(), becaId, programaId, 300m, "USD", true, "DEVUELTO")
            ]);

        var r = CalculadoraEstadoFinanciero.Calcular(datos);

        Assert.Equal(1_000m, r.Desembolsado);
        Assert.Equal(2_000m, r.Comprometido);
        Assert.Equal(7_000m, r.Disponible);
    }

    [Fact]
    public void HU23_1_Escenario7_RenovacionPendienteComprometida_SinDobleConteoR32()
    {
        var programaId = Guid.NewGuid();
        var becaId = Guid.NewGuid();
        var datos = new DatosEstadoFinanciero(
            programaId,
            [new HechoAporteFinanciero(Guid.NewGuid(), programaId, "2026-2", 20_000m, "USD")],
            [new HechoOfertaFinanciera(Guid.NewGuid(), programaId, 4_000m, 4_000m, "USD", EstadoOfertaFinanciera.ACEPTADA)],
            [new HechoBecaFinanciera(becaId, programaId, "USD", [new TransicionBecaFinanciera(Guid.NewGuid(), EstadoBecaFinanciera.Activa, T0)], null)],
            [
                // Excede duración original -> SÍ compromete 3.000 adicionales (R31/A1).
                new HechoRenovacionFinanciera(Guid.NewGuid(), becaId, programaId, "2027-2", true, 3_000m, "USD", EstadoRenovacionFinanciera.PENDIENTE),
                // Dentro de la duración original -> NO se suma dos veces (R32/A2).
                new HechoRenovacionFinanciera(Guid.NewGuid(), becaId, programaId, "2027-1", false, 2_000m, "USD", EstadoRenovacionFinanciera.PENDIENTE)
            ],
            []);

        var r = CalculadoraEstadoFinanciero.Calcular(datos);

        Assert.Equal(3_000m, r.ComprometidoRenovacionesPendientes);
        Assert.Equal(4_000m, r.ComprometidoBecas);
        Assert.Equal(7_000m, r.Comprometido);
        Assert.Equal(13_000m, r.Disponible);
        Assert.Equal(2, r.DesgloseBecas.RenovacionesPendientesCantidad);
    }

    [Fact]
    public void HU23_1_Escenario10_OfertaPendienteComprometida()
    {
        var programaId = Guid.NewGuid();
        var datos = new DatosEstadoFinanciero(
            programaId,
            [new HechoAporteFinanciero(Guid.NewGuid(), programaId, "2026-2", 10_000m, "USD")],
            [new HechoOfertaFinanciera(Guid.NewGuid(), programaId, 2_000m, null, "USD", EstadoOfertaFinanciera.PENDIENTE)],
            [],
            [],
            []);

        var r = CalculadoraEstadoFinanciero.Calcular(datos);

        Assert.Equal(2_000m, r.ComprometidoOfertasPendientes);
        Assert.Equal(2_000m, r.Comprometido);
        Assert.Equal(8_000m, r.Disponible);
        Assert.Equal(1, r.DesgloseBecas.OfertasPendientesCantidad);
    }

    [Fact]
    public void HU23_1_Escenario11_FA5_OfertaRechazadaYExpirada()
    {
        var programaId = Guid.NewGuid();
        var datos = new DatosEstadoFinanciero(
            programaId,
            [new HechoAporteFinanciero(Guid.NewGuid(), programaId, "2026-2", 10_000m, "USD")],
            [
                new HechoOfertaFinanciera(Guid.NewGuid(), programaId, 2_000m, null, "USD", EstadoOfertaFinanciera.RECHAZADA),
                new HechoOfertaFinanciera(Guid.NewGuid(), programaId, 1_500m, null, "USD", EstadoOfertaFinanciera.EXPIRADA)
            ],
            [],
            [],
            []);

        var r = CalculadoraEstadoFinanciero.Calcular(datos);

        Assert.Equal(0m, r.ComprometidoOfertasPendientes);
        Assert.Equal(0m, r.Comprometido);
        Assert.Equal(10_000m, r.Disponible);
        Assert.Equal(0, r.DesgloseBecas.OfertasPendientesCantidad);
    }

    [Fact]
    public void HU23_1_Escenario5_ExportacionCifrasIdenticas()
    {
        var programaId = Guid.NewGuid();
        var snapshotId = Guid.NewGuid();
        var resultado = new ResultadoEstadoFinanciero(
            programaId, "USD", 100_000m, 20_000m, 15_000m, 2_000m, 3_000m, 40_000m, 40_000m,
            new DesgloseBecasEstado(10, 2, 1, 1, 1, 1), false);

        var csv = FormateadorExportacionFinanciera.Formatear(resultado, snapshotId, T0, FormatoExportacionFinanciera.CSV);
        var json = FormateadorExportacionFinanciera.Formatear(resultado, snapshotId, T0, FormatoExportacionFinanciera.JSON);

        // CSV tiene BOM UTF-8.
        Assert.Equal(0xEF, csv.Contenido[0]);
        Assert.Equal(0xBB, csv.Contenido[1]);
        Assert.Equal(0xBF, csv.Contenido[2]);
        Assert.Equal("text/csv; charset=utf-8", csv.ContentType);

        var textoCsv = Encoding.UTF8.GetString(csv.Contenido);
        Assert.StartsWith("programaId;snapshotId;", textoCsv.TrimStart('\uFEFF'));
        Assert.DoesNotContain("sep=", textoCsv, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("40000,00", textoCsv);
        Assert.Contains(snapshotId.ToString("D"), textoCsv);

        Assert.Equal("application/json; charset=utf-8", json.ContentType);
        using var doc = JsonDocument.Parse(json.Contenido);
        Assert.Equal(40_000m, doc.RootElement.GetProperty("desembolsado").GetDecimal());
        Assert.Equal(100_000m, doc.RootElement.GetProperty("presupuestoTotal").GetDecimal());
        Assert.Equal(20_000m, doc.RootElement.GetProperty("comprometido").GetDecimal());
        Assert.Equal(40_000m, doc.RootElement.GetProperty("disponible").GetDecimal());
    }

    [Fact]
    public void HU23_1_Escenario6_FA2_ProgramaSinMovimientosEnExportacion()
    {
        var programaId = Guid.NewGuid();
        var resultado = CalculadoraEstadoFinanciero.Calcular(
            new DatosEstadoFinanciero(
                programaId,
                [new HechoAporteFinanciero(Guid.NewGuid(), programaId, "2026-2", 25_000m, "USD")],
                [], [], [], []));

        var csv = FormateadorExportacionFinanciera.Formatear(resultado, Guid.NewGuid(), T0, FormatoExportacionFinanciera.CSV);
        var texto = Encoding.UTF8.GetString(csv.Contenido);

        Assert.Contains("25000,00;0,00;0,00;0,00;0,00;0,00;25000,00", texto);
        Assert.Contains(";true", texto);
    }

    [Fact]
    public void HU23_1_Escenario9_SinDatosSocioeconomicosIndividuales()
    {
        var propiedades = typeof(ResultadoEstadoFinanciero).GetProperties()
            .Concat(typeof(DesgloseBecasEstado).GetProperties())
            .Select(p => p.Name.ToLowerInvariant())
            .ToArray();

        foreach (var prohibida in new[] { "ingreso", "cedula", "socioeconom", "postulante", "becarioid", "cuenta" })
        {
            Assert.DoesNotContain(propiedades, p => p.Contains(prohibida));
        }

        var programaId = Guid.NewGuid();
        var resultado = CalculadoraEstadoFinanciero.Calcular(
            new DatosEstadoFinanciero(programaId, [], [], [], [], []));
        var json = Encoding.UTF8.GetString(
            FormateadorExportacionFinanciera.Formatear(resultado, Guid.NewGuid(), T0, FormatoExportacionFinanciera.JSON).Contenido).ToLowerInvariant();

        foreach (var prohibida in new[] { "ingreso", "cedula", "socioeconom", "postulante", "becarioid", "cuenta" })
        {
            Assert.DoesNotContain(prohibida, json);
        }
    }

    [Fact]
    public void Formateador_FormatoInvalido_LanzaExcepcionDeDominio()
    {
        Assert.Equal(FormatoExportacionFinanciera.CSV, FormateadorExportacionFinanciera.ParsearFormato(null));
        Assert.Equal(FormatoExportacionFinanciera.CSV, FormateadorExportacionFinanciera.ParsearFormato("  csv "));
        Assert.Equal(FormatoExportacionFinanciera.JSON, FormateadorExportacionFinanciera.ParsearFormato("json"));

        var ex = Assert.Throws<ExcepcionDeDominio>(() => FormateadorExportacionFinanciera.ParsearFormato("XLSX"));
        Assert.Equal("FORMATO_EXPORTACION_INVALIDO", ex.Codigo);
    }
}
