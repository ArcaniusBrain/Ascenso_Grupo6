using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.EstadoFinanciero;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Mensajeria;
using Ascenso.SharedKernel.Tiempo;
using Xunit;

namespace Ascenso.S6.ComunicacionesReporteria.IntegrationTests.EstadoFinanciero;

public sealed class EstadoFinancieroApiTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private static readonly DateTimeOffset T0 = new(2026, 9, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task HU23_1_FA4_AutenticacionYAutorizacionPorRolYPrograma()
    {
        await using var factory = new EstadoFinancieroApiFactory();
        var client = factory.CreateClient();
        var programaId = Guid.NewGuid();

        var sinAuth = await client.SendAsync(EstadoFinancieroApiFactory.Solicitud(
            HttpMethod.Get, $"/api/v1/reportes/financiero/programas/{programaId}", rol: null));
        Assert.Equal(HttpStatusCode.Unauthorized, sinAuth.StatusCode);

        foreach (var rol in new[] { "COORDINADOR", "BECARIO", "EVALUADOR", "POSTULANTE", "ENLACE_UNIVERSIDAD" })
        {
            var resp = await client.SendAsync(EstadoFinancieroApiFactory.Solicitud(
                HttpMethod.Get, $"/api/v1/reportes/financiero/programas/{programaId}", rol));
            Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
        }

        // FINANZAS con programas restringidos que no incluyen programaId -> 403.
        var finanzasAjeno = await client.SendAsync(EstadoFinancieroApiFactory.Solicitud(
            HttpMethod.Get, $"/api/v1/reportes/financiero/programas/{programaId}", "FINANZAS", [Guid.NewGuid()]));
        Assert.Equal(HttpStatusCode.Forbidden, finanzasAjeno.StatusCode);

        // DIRECCION global y FINANZAS permitido -> 200.
        var dir = await client.SendAsync(EstadoFinancieroApiFactory.Solicitud(
            HttpMethod.Get, $"/api/v1/reportes/financiero/programas/{programaId}", "DIRECCION"));
        Assert.Equal(HttpStatusCode.OK, dir.StatusCode);

        var finOk = await client.SendAsync(EstadoFinancieroApiFactory.Solicitud(
            HttpMethod.Get, $"/api/v1/reportes/financiero/programas/{programaId}", "FINANZAS", [programaId]));
        Assert.Equal(HttpStatusCode.OK, finOk.StatusCode);

        // Crear exportación válida en programaId para verificar 403 en los 3 endpoints de exportación/descarga.
        var expResp = await client.SendAsync(EstadoFinancieroApiFactory.Solicitud(
            HttpMethod.Post,
            $"/api/v1/reportes/financiero/programas/{programaId}/exportaciones",
            "FINANZAS",
            [programaId],
            cuerpo: new SolicitarExportacionFinancieraRequest(null, "CSV")));
        Assert.Equal(HttpStatusCode.Accepted, expResp.StatusCode);
        var exp = await expResp.Content.ReadFromJsonAsync<ExportacionEstadoFinancieroDto>(Web);
        Assert.NotNull(exp);

        foreach (var (rol, programas) in new (string, Guid[]?)[] { ("COORDINADOR", null), ("FINANZAS", [Guid.NewGuid()]) })
        {
            var postExp = await client.SendAsync(EstadoFinancieroApiFactory.Solicitud(
                HttpMethod.Post,
                $"/api/v1/reportes/financiero/programas/{programaId}/exportaciones",
                rol,
                programas,
                cuerpo: new SolicitarExportacionFinancieraRequest(null, "CSV")));
            Assert.Equal(HttpStatusCode.Forbidden, postExp.StatusCode);

            var getExp = await client.SendAsync(EstadoFinancieroApiFactory.Solicitud(
                HttpMethod.Get,
                $"/api/v1/reportes/financiero/exportaciones/{exp!.ExportacionId}",
                rol,
                programas));
            Assert.Equal(HttpStatusCode.Forbidden, getExp.StatusCode);

            var getArchivo = await client.SendAsync(EstadoFinancieroApiFactory.Solicitud(
                HttpMethod.Get,
                $"/api/v1/reportes/financiero/exportaciones/{exp.ExportacionId}/archivo",
                rol,
                programas));
            Assert.Equal(HttpStatusCode.Forbidden, getArchivo.StatusCode);
        }
    }

    [Fact]
    public async Task SinMongoConfigurado_Responde503LecturaNoDisponible()
    {
        await using var factory = new EstadoFinancieroApiFactory(lecturaEnMemoria: false);
        var client = factory.CreateClient();
        var programaId = Guid.NewGuid();

        var resp = await client.SendAsync(EstadoFinancieroApiFactory.Solicitud(
            HttpMethod.Get, $"/api/v1/reportes/financiero/programas/{programaId}", "FINANZAS"));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, resp.StatusCode);
        var body = await resp.Content.ReadAsStringAsync();
        Assert.Contains("LECTURA_NO_DISPONIBLE", body);
    }

    [Fact]
    public async Task HU23_1_Escenario5_8_9_FlujoCompletoConsultaExportacionAsincronaCsvYJson()
    {
        await using var factory = new EstadoFinancieroApiFactory();
        var client = factory.CreateClient();
        var programaId = Guid.NewGuid();
        var becaId = Guid.NewGuid();
        var ofertaId = Guid.NewGuid();
        var proyector = new ProyectorEstadoFinanciero(factory.Almacen!, new RelojSistemaCaracas());

        await proyector.ProcesarEventoAsync(Guid.NewGuid(), "AporteRegistrado.v1",
            JsonSerializer.Serialize(new AporteRegistradoV1(Guid.NewGuid(), Guid.NewGuid(), "Donante", programaId, "2026-2", 100_000m, "USD", T0), Web), T0);
        await proyector.ProcesarEventoAsync(Guid.NewGuid(), "OfertaAceptada.v1",
            JsonSerializer.Serialize(new OfertaAceptadaV1(ofertaId, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), programaId, Guid.NewGuid(), "2026-2", 60_000m, "USD"), Web), T0);
        await proyector.ProcesarEventoAsync(Guid.NewGuid(), "BecaActivada.v1",
            JsonSerializer.Serialize(new BecaActivadaV1(becaId, Guid.NewGuid(), programaId, "2026-2"), Web), T0);
        await proyector.ProcesarEventoAsync(Guid.NewGuid(), "PagoConfirmado.v1",
            JsonSerializer.Serialize(new PagoConfirmadoV1(becaId, programaId, Guid.NewGuid(), Guid.NewGuid(), 40_000m, "USD", "BECARIO", new DateOnly(2026, 9, 5)), Web), T0);

        // 1. Consulta -> devuelve 40.000 desembolsados y guarda snapshot.
        var consultaResp = await client.SendAsync(EstadoFinancieroApiFactory.Solicitud(
            HttpMethod.Get, $"/api/v1/reportes/financiero/programas/{programaId}", "FINANZAS"));
        Assert.Equal(HttpStatusCode.OK, consultaResp.StatusCode);
        var estado = await consultaResp.Content.ReadFromJsonAsync<EstadoFinancieroDto>(Web);
        Assert.NotNull(estado);
        Assert.Equal(40_000m, estado!.Desembolsado);
        Assert.Equal(20_000m, estado.Comprometido);
        Assert.Equal(40_000m, estado.Disponible);

        // 2. Nuevo pago posterior de 5.000 NO debe alterar la exportación del snapshot previo.
        await proyector.ProcesarEventoAsync(Guid.NewGuid(), "PagoConfirmado.v1",
            JsonSerializer.Serialize(new PagoConfirmadoV1(becaId, programaId, Guid.NewGuid(), Guid.NewGuid(), 5_000m, "USD", "BECARIO", new DateOnly(2026, 9, 6)), Web), T0.AddDays(1));

        // 3. Solicitar exportación CSV desde snapshotId -> 202 Accepted.
        var exportResp = await client.SendAsync(EstadoFinancieroApiFactory.Solicitud(
            HttpMethod.Post,
            $"/api/v1/reportes/financiero/programas/{programaId}/exportaciones",
            "FINANZAS",
            cuerpo: new SolicitarExportacionFinancieraRequest(estado.SnapshotId, "CSV")));
        Assert.Equal(HttpStatusCode.Accepted, exportResp.StatusCode);
        Assert.NotNull(exportResp.Headers.Location);
        var exportacion = await exportResp.Content.ReadFromJsonAsync<ExportacionEstadoFinancieroDto>(Web);
        Assert.Equal("PREPARANDO", exportacion!.Estado);

        // 4. Polling hasta LISTO.
        ExportacionEstadoFinancieroDto? lista = null;
        for (var i = 0; i < 40; i++)
        {
            var poll = await client.SendAsync(EstadoFinancieroApiFactory.Solicitud(
                HttpMethod.Get, $"/api/v1/reportes/financiero/exportaciones/{exportacion.ExportacionId}", "FINANZAS"));
            Assert.Equal(HttpStatusCode.OK, poll.StatusCode);
            lista = await poll.Content.ReadFromJsonAsync<ExportacionEstadoFinancieroDto>(Web);
            if (lista?.Estado == "LISTO")
            {
                break;
            }

            await Task.Delay(50);
        }

        Assert.Equal("LISTO", lista?.Estado);
        Assert.NotNull(lista?.RutaDescarga);

        // 5. Descargar archivo CSV (UTF-8 BOM) con exactamente 40000.00 y sin PII socioeconómica.
        var archivoResp = await client.SendAsync(EstadoFinancieroApiFactory.Solicitud(
            HttpMethod.Get, lista!.RutaDescarga!, "FINANZAS"));
        Assert.Equal(HttpStatusCode.OK, archivoResp.StatusCode);
        Assert.StartsWith("text/csv", archivoResp.Content.Headers.ContentType?.MediaType);
        var bytes = await archivoResp.Content.ReadAsByteArrayAsync();
        Assert.Equal(0xEF, bytes[0]);
        Assert.Equal(0xBB, bytes[1]);
        Assert.Equal(0xBF, bytes[2]);

        var csv = Encoding.UTF8.GetString(bytes);
        Assert.Contains("40000.00", csv);
        Assert.DoesNotContain("45000.00", csv);
        Assert.DoesNotContain("ingreso", csv, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("cedula", csv, StringComparison.OrdinalIgnoreCase);

        // 6. Exportación JSON opcional.
        var expJsonResp = await client.SendAsync(EstadoFinancieroApiFactory.Solicitud(
            HttpMethod.Post,
            $"/api/v1/reportes/financiero/programas/{programaId}/exportaciones",
            "DIRECCION",
            cuerpo: new SolicitarExportacionFinancieraRequest(estado.SnapshotId, "JSON")));
        Assert.Equal(HttpStatusCode.Accepted, expJsonResp.StatusCode);
        var expJson = await expJsonResp.Content.ReadFromJsonAsync<ExportacionEstadoFinancieroDto>(Web);
        for (var i = 0; i < 40; i++)
        {
            var poll = await client.SendAsync(EstadoFinancieroApiFactory.Solicitud(
                HttpMethod.Get, $"/api/v1/reportes/financiero/exportaciones/{expJson!.ExportacionId}", "DIRECCION"));
            var dto = await poll.Content.ReadFromJsonAsync<ExportacionEstadoFinancieroDto>(Web);
            if (dto?.Estado == "LISTO")
            {
                var descarga = await client.SendAsync(EstadoFinancieroApiFactory.Solicitud(
                    HttpMethod.Get, dto.RutaDescarga!, "DIRECCION"));
                Assert.Equal(HttpStatusCode.OK, descarga.StatusCode);
                var jsonTexto = await descarga.Content.ReadAsStringAsync();
                Assert.Contains("40000", jsonTexto);
                Assert.DoesNotContain("ingreso", jsonTexto, StringComparison.OrdinalIgnoreCase);
                return;
            }

            await Task.Delay(50);
        }

        Assert.Fail("La exportación JSON no terminó en el tiempo esperado.");
    }

    [Fact]
    public async Task ErroresDeDominio_SnapshotInexistente_FormatoInvalido_Y_ExportacionNoLista()
    {
        await using var factory = new EstadoFinancieroApiFactory(desactivarWorkerExportacion: true);
        var client = factory.CreateClient();
        var programaId = Guid.NewGuid();

        var snapInexistente = await client.SendAsync(EstadoFinancieroApiFactory.Solicitud(
            HttpMethod.Post,
            $"/api/v1/reportes/financiero/programas/{programaId}/exportaciones",
            "FINANZAS",
            cuerpo: new SolicitarExportacionFinancieraRequest(Guid.NewGuid(), "CSV")));
        Assert.Equal(HttpStatusCode.NotFound, snapInexistente.StatusCode);

        var formatoInvalido = await client.SendAsync(EstadoFinancieroApiFactory.Solicitud(
            HttpMethod.Post,
            $"/api/v1/reportes/financiero/programas/{programaId}/exportaciones",
            "FINANZAS",
            cuerpo: new SolicitarExportacionFinancieraRequest(null, "PDF")));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, formatoInvalido.StatusCode);

        var expInexistente = await client.SendAsync(EstadoFinancieroApiFactory.Solicitud(
            HttpMethod.Get, $"/api/v1/reportes/financiero/exportaciones/{Guid.NewGuid()}", "FINANZAS"));
        Assert.Equal(HttpStatusCode.NotFound, expInexistente.StatusCode);

        // Con worker desactivado, la exportación queda en PREPARANDO -> descargar responde 409 EXPORTACION_NO_LISTA.
        var expResp = await client.SendAsync(EstadoFinancieroApiFactory.Solicitud(
            HttpMethod.Post,
            $"/api/v1/reportes/financiero/programas/{programaId}/exportaciones",
            "FINANZAS",
            cuerpo: new SolicitarExportacionFinancieraRequest(null, "CSV")));
        Assert.Equal(HttpStatusCode.Accepted, expResp.StatusCode);
        var exp = await expResp.Content.ReadFromJsonAsync<ExportacionEstadoFinancieroDto>(Web);

        var descargaTemprana = await client.SendAsync(EstadoFinancieroApiFactory.Solicitud(
            HttpMethod.Get, $"/api/v1/reportes/financiero/exportaciones/{exp!.ExportacionId}/archivo", "FINANZAS"));
        Assert.Equal(HttpStatusCode.Conflict, descargaTemprana.StatusCode);
        Assert.Contains("EXPORTACION_NO_LISTA", await descargaTemprana.Content.ReadAsStringAsync());
    }
}
