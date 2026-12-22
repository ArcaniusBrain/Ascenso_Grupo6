using System.Text;
using System.Text.Json;
using Ascenso.S6.ComunicacionesReporteria.Domain.Auditoria;
using Ascenso.S6.ComunicacionesReporteria.Domain.EstadoFinanciero;
using Ascenso.SharedKernel.TiposBase;
using Xunit;

namespace Ascenso.S6.ComunicacionesReporteria.UnitTests;

public sealed class AuditoriaExportacionDominioTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 19, 14, 0, 0, TimeSpan.Zero);

    private static ResultadoEstadoFinanciero CrearEstado(
        Guid programaId,
        decimal presupuesto,
        decimal comprometido,
        decimal desembolsado,
        decimal disponible) =>
        new(
            programaId,
            "USD",
            presupuesto,
            comprometido,
            comprometido,
            0m,
            0m,
            desembolsado,
            disponible,
            new DesgloseBecasEstado(2, 0, 0, 0, 0, 0),
            false);

    [Fact]
    public void HU36_1_Escenario1_ExportarUsoFondosPrograma()
    {
        var programaId = Guid.NewGuid();
        var becaId = Guid.NewGuid();
        var desembolsoId = Guid.NewGuid();
        var pagoId = Guid.NewGuid();

        var estado = CrearEstado(programaId, 40_000m, 20_000m, 8_000m, 12_000m);
        var desembolsos = new[]
        {
            new DesembolsoAuditoriaEntrada(
                programaId, becaId, desembolsoId, pagoId, new DateOnly(2026, 10, 5),
                8_000m, "USD", "Transferencia", "BECARIO", "CONFIRMADO", "2026-2")
        };

        var contenido = SanitizadorAuditoria.ConstruirUsoFondos(programaId, [(estado, desembolsos)], Ahora);
        var p = Assert.Single(contenido.Programas);
        Assert.Equal(20_000m, p.Comprometido);
        Assert.Equal(8_000m, p.Desembolsado);
        Assert.Equal(12_000m, p.Disponible);
        Assert.False(p.SinDesembolsosRegistrados);
        Assert.Null(p.MensajeDesembolsos);

        var d = Assert.Single(p.Desembolsos);
        Assert.Equal(new DateOnly(2026, 10, 5), d.FechaPago);
        Assert.Equal(8_000m, d.Monto);
        Assert.Equal("Transferencia", d.Metodo);
        Assert.Equal("BECARIO", d.Destinatario);
        Assert.Equal("CONFIRMADO", d.Estado);

        var csv = FormateadorExportacionAuditoria.Formatear(contenido, FormatoExportacionAuditoria.CSV);
        Assert.Equal("text/csv; charset=utf-8", csv.ContentType);
        Assert.Equal(0xEF, csv.Contenido[0]);
        Assert.Equal(0xBB, csv.Contenido[1]);
        Assert.Equal(0xBF, csv.Contenido[2]);
        var texto = Encoding.UTF8.GetString(csv.Contenido, 3, csv.Contenido.Length - 3);
        Assert.StartsWith("tipo_fila;programa_id;", texto);
        Assert.DoesNotContain("sep=", texto, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("RESUMEN_PROGRAMA", texto);
        Assert.Contains("20000,00", texto);
        Assert.Contains("8000,00", texto);
        Assert.Contains("12000,00", texto);
        Assert.Contains("DESEMBOLSO", texto);
        Assert.Contains("2026-10-05", texto);
        Assert.Contains("Transferencia", texto);
        Assert.Contains("BECARIO", texto);
    }

    [Fact]
    public void HU36_1_ExportarUsoFondosTodosLosProgramas()
    {
        var p1 = Guid.NewGuid();
        var p2 = Guid.NewGuid();

        var contenido = SanitizadorAuditoria.ConstruirUsoFondos(
            null,
            [
                (CrearEstado(p1, 10_000m, 4_000m, 3_000m, 3_000m),
                    [new DesembolsoAuditoriaEntrada(p1, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 9, 1), 3_000m, "USD", "Pago Móvil", "BECARIO", "CONFIRMADO", "2026-2")]),
                (CrearEstado(p2, 5_000m, 1_000m, 0m, 4_000m), [])
            ],
            Ahora);

        Assert.Null(contenido.ProgramaId);
        Assert.Equal(2, contenido.Programas.Count);

        var json = FormateadorExportacionAuditoria.Formatear(contenido, FormatoExportacionAuditoria.JSON);
        Assert.Equal("application/json; charset=utf-8", json.ContentType);
        using var doc = JsonDocument.Parse(json.Contenido);
        Assert.Equal(1, doc.RootElement.GetProperty("versionEsquema").GetInt32());
        Assert.Equal("USO_FONDOS", doc.RootElement.GetProperty("tipo").GetString());
        Assert.Equal(2, doc.RootElement.GetProperty("programas").GetArrayLength());
    }

    [Fact]
    public void HU36_1_Escenario2_FA3_ProgramaSinDesembolsos()
    {
        var programaId = Guid.NewGuid();
        var estado = CrearEstado(programaId, 15_000m, 5_000m, 0m, 10_000m);

        var contenido = SanitizadorAuditoria.ConstruirUsoFondos(programaId, [(estado, [])], Ahora);
        var p = Assert.Single(contenido.Programas);
        Assert.True(p.SinDesembolsosRegistrados);
        Assert.Equal(SanitizadorAuditoria.MensajeSinDesembolsos, p.MensajeDesembolsos);

        var csv = FormateadorExportacionAuditoria.Formatear(contenido, FormatoExportacionAuditoria.CSV);
        var texto = Encoding.UTF8.GetString(csv.Contenido, 3, csv.Contenido.Length - 3);
        Assert.Contains("Sin desembolsos registrados", texto);
        Assert.DoesNotContain("DESEMBOLSO;", texto);
    }

    [Fact]
    public void HU36_1_Escenario4_ExportarDecisionesOrdenCronologico()
    {
        var programaId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var d1 = new DecisionAuditoriaEntrada(
            Guid.NewGuid(), "SUSPENSION", "BECA", Guid.NewGuid().ToString("D"), programaId,
            actorId, "COORDINADOR", false, Ahora.AddDays(-10), "No entregó constancia; se \"suspende\"", "Activa", "Suspendida", "S4");
        var d2 = new DecisionAuditoriaEntrada(
            Guid.NewGuid(), "INACTIVACION", "BECA", Guid.NewGuid().ToString("D"), programaId,
            null, "SISTEMA", true, Ahora.AddDays(-5), "Cierre de ventana", "Activa", "Inactiva", "S4");
        var d3 = new DecisionAuditoriaEntrada(
            Guid.NewGuid(), "PAGO_CONFIRMADO", "BECA", Guid.NewGuid().ToString("D"), programaId,
            actorId, "FINANZAS", false, Ahora.AddDays(-1), "Pago confirmado", "Registrado", "Confirmado", "S4");

        var contenido = SanitizadorAuditoria.ConstruirRegistroDecisiones(programaId, [d3, d1, d2], Ahora);
        Assert.Equal(3, contenido.Decisiones.Count);
        Assert.Equal(d1.RegistroDecisionId, contenido.Decisiones[0].RegistroDecisionId);
        Assert.Equal(d2.RegistroDecisionId, contenido.Decisiones[1].RegistroDecisionId);
        Assert.Equal(d3.RegistroDecisionId, contenido.Decisiones[2].RegistroDecisionId);
        Assert.Equal("SISTEMA", contenido.Decisiones[1].Actor);

        var csv = FormateadorExportacionAuditoria.Formatear(contenido, FormatoExportacionAuditoria.CSV);
        var texto = Encoding.UTF8.GetString(csv.Contenido, 3, csv.Contenido.Length - 3);
        Assert.Contains("\"No entregó constancia; se \"\"suspende\"\"\"", texto);
    }

    [Fact]
    public void MetodoVacio_RespaldaConNoEspecificado()
    {
        var programaId = Guid.NewGuid();
        var contenido = SanitizadorAuditoria.ConstruirUsoFondos(
            programaId,
            [(CrearEstado(programaId, 1_000m, 0m, 500m, 500m),
                [new DesembolsoAuditoriaEntrada(programaId, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 9, 5), 500m, "USD", "   ", null, "confirmado", null)])],
            Ahora);

        var d = Assert.Single(Assert.Single(contenido.Programas).Desembolsos);
        Assert.Equal("No especificado", d.Metodo);
        Assert.Equal("No especificado", d.Destinatario);
        Assert.Equal("CONFIRMADO", d.Estado);
    }

    [Fact]
    public void HU36_1_ProteccionDatosSensibles_ListaBlancaSinPiiNiDatosResumenJson()
    {
        var prohibidas = new[]
        {
            "cedula", "ingreso", "socioeconom", "familia", "numerocuenta",
            "cuenta", "datosresumen", "propietariousuarioid"
        };

        var props = typeof(DesembolsoAuditoriaSanitizado).GetProperties()
            .Concat(typeof(UsoFondosProgramaAuditoria).GetProperties())
            .Concat(typeof(DecisionAuditoriaSanitizada).GetProperties())
            .Select(p => p.Name.ToLowerInvariant())
            .ToArray();

        foreach (var prohibida in prohibidas)
        {
            Assert.DoesNotContain(props, p => p.Contains(prohibida, StringComparison.Ordinal));
        }

        Assert.Throws<ExcepcionDeDominio>(() => FormateadorExportacionAuditoria.ParsearTipo("OTRO"));
        Assert.Throws<ExcepcionDeDominio>(() => FormateadorExportacionAuditoria.ParsearFormato("PDF"));
        Assert.Equal(FormatoExportacionAuditoria.CSV, FormateadorExportacionAuditoria.ParsearFormato(null));
    }
}
