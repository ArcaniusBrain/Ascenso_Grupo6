using System.Text;
using System.Text.Json;
using Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.Auditoria;
using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Auditoria;
using Ascenso.S6.ComunicacionesReporteria.Domain.EstadoFinanciero;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Xunit;

namespace Ascenso.S6.ComunicacionesReporteria.UnitTests;

public sealed class AuditoriaExportacionHandlersTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 19, 15, 0, 0, TimeSpan.Zero);
    private static readonly ActorSolicitudComunicaciones Direccion = new(Guid.NewGuid(), "DIRECCION", null);

    [Theory]
    [InlineData("COORDINADOR")]
    [InlineData("FINANZAS")]
    [InlineData("EVALUADOR")]
    [InlineData("ENLACE_UNIVERSIDAD")]
    [InlineData("BECARIO")]
    [InlineData("POSTULANTE")]
    public async Task HU36_1_Escenario8_FA1_AccesoDenegadoOtrosRoles(string rol)
    {
        var doble = new DobleAuditoria();
        var programaId = Guid.NewGuid();
        doble.SembrarProgramaConDatos(programaId);

        var actor = new ActorSolicitudComunicaciones(Guid.NewGuid(), rol, [programaId]);
        var solicitar = new SolicitarExportacionAuditoriaHandler(doble, doble, doble, doble, new RelojFijo(Ahora));

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            solicitar.Handle(new SolicitarExportacionAuditoriaCommand(actor, "USO_FONDOS", programaId.ToString(), "CSV"), default));
        Assert.Equal("ACCESO_DENEGADO_AUDITORIA", ex.Codigo);
        Assert.Empty(doble.Exportaciones);
        Assert.Empty(doble.Encolados);

        var expId = Guid.NewGuid();
        var consultar = new ConsultarExportacionAuditoriaHandler(doble);
        var descargar = new DescargarArchivoExportacionAuditoriaHandler(doble, doble);
        Assert.Equal("ACCESO_DENEGADO_AUDITORIA", (await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            consultar.Handle(new ConsultarExportacionAuditoriaQuery(actor, expId), default))).Codigo);
        Assert.Equal("ACCESO_DENEGADO_AUDITORIA", (await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            descargar.Handle(new DescargarArchivoExportacionAuditoriaQuery(actor, expId), default))).Codigo);
    }

    [Fact]
    public async Task HU36_1_Escenario7_FA2_ProgramaInexistente()
    {
        var doble = new DobleAuditoria();
        var solicitar = new SolicitarExportacionAuditoriaHandler(doble, doble, doble, doble, new RelojFijo(Ahora));

        var exInexistente = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            solicitar.Handle(new SolicitarExportacionAuditoriaCommand(Direccion, "USO_FONDOS", Guid.NewGuid().ToString(), "CSV"), default));
        Assert.Equal("PROGRAMA_NO_ENCONTRADO", exInexistente.Codigo);
        Assert.Equal(MensajesAuditoria.ProgramaNoExiste, exInexistente.Message);

        var exInvalido = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            solicitar.Handle(new SolicitarExportacionAuditoriaCommand(Direccion, "USO_FONDOS", "no-es-guid", "CSV"), default));
        Assert.Equal("PROGRAMA_NO_ENCONTRADO", exInvalido.Codigo);
        Assert.Equal(MensajesAuditoria.ProgramaNoExiste, exInvalido.Message);
        Assert.Empty(doble.Exportaciones);
    }

    [Fact]
    public async Task HU36_1_Escenario5_FA4_SinDecisionesParaExportar()
    {
        var doble = new DobleAuditoria();
        var programaId = Guid.NewGuid();
        doble.SembrarProgramaConDatos(programaId);

        var solicitar = new SolicitarExportacionAuditoriaHandler(doble, doble, doble, doble, new RelojFijo(Ahora));
        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            solicitar.Handle(new SolicitarExportacionAuditoriaCommand(Direccion, "REGISTRO_DECISIONES", programaId.ToString(), "CSV"), default));

        Assert.Equal("SIN_DECISIONES_PARA_EXPORTAR", ex.Codigo);
        Assert.Equal(MensajesAuditoria.SinDecisiones, ex.Message);
        Assert.Empty(doble.Exportaciones);
    }

    [Fact]
    public async Task HU36_1_Escenario6_ExportarNoModificaRegistroDecisiones()
    {
        var doble = new DobleAuditoria();
        var programaId = Guid.NewGuid();
        doble.SembrarProgramaConDatos(programaId);
        var original = new DecisionAuditoriaEntrada(
            Guid.NewGuid(), "SUSPENSION", "BECA", Guid.NewGuid().ToString(), programaId,
            Guid.NewGuid(), "COORDINADOR", false, Ahora.AddDays(-2), "Motivo original", "Activa", "Suspendida", "S4");
        doble.Decisiones.Add(original);

        var solicitar = new SolicitarExportacionAuditoriaHandler(doble, doble, doble, doble, new RelojFijo(Ahora));
        var generar = new GenerarExportacionAuditoriaHandler(doble, doble, doble, doble, new RelojFijo(Ahora));

        var dto = await solicitar.Handle(
            new SolicitarExportacionAuditoriaCommand(Direccion, "REGISTRO_DECISIONES", programaId.ToString(), "JSON"), default);
        await generar.Handle(new GenerarExportacionAuditoriaCommand(dto.ExportacionId), default);

        Assert.Single(doble.Decisiones);
        Assert.Equal(original, doble.Decisiones[0]);
    }

    [Fact]
    public async Task HU36_1_Escenario9_FA5_EnPreparacion()
    {
        var doble = new DobleAuditoria();
        var programaId = Guid.NewGuid();
        doble.SembrarProgramaConDatos(programaId);

        var solicitar = new SolicitarExportacionAuditoriaHandler(doble, doble, doble, doble, new RelojFijo(Ahora));
        var dto = await solicitar.Handle(
            new SolicitarExportacionAuditoriaCommand(Direccion, "USO_FONDOS", programaId.ToString(), null), default);

        Assert.Equal("PREPARANDO", dto.Estado);
        Assert.Equal("CSV", dto.Formato);
        Assert.Equal(MensajesAuditoria.ExportacionEnCurso, dto.MensajeEstado);
        Assert.Null(dto.EnlaceDescarga);
        Assert.Contains(dto.ExportacionId, doble.Encolados);

        var descargar = new DescargarArchivoExportacionAuditoriaHandler(doble, doble);
        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            descargar.Handle(new DescargarArchivoExportacionAuditoriaQuery(Direccion, dto.ExportacionId), default));
        Assert.Equal("EXPORTACION_NO_LISTA", ex.Codigo);
        Assert.Equal(MensajesAuditoria.ExportacionEnCurso, ex.Message);
    }

    [Fact]
    public async Task HU36_1_Escenario3_FA6_FalloSinArchivoIncompleto()
    {
        var doble = new DobleAuditoria { SimularFalloCargaHechos = true };
        var programaId = Guid.NewGuid();
        doble.SembrarProgramaConDatos(programaId);

        var solicitar = new SolicitarExportacionAuditoriaHandler(doble, doble, doble, doble, new RelojFijo(Ahora));
        var generar = new GenerarExportacionAuditoriaHandler(doble, doble, doble, doble, new RelojFijo(Ahora));
        var descargar = new DescargarArchivoExportacionAuditoriaHandler(doble, doble);

        var dto = await solicitar.Handle(
            new SolicitarExportacionAuditoriaCommand(Direccion, "USO_FONDOS", null, "JSON"), default);
        await generar.Handle(new GenerarExportacionAuditoriaCommand(dto.ExportacionId), default);

        var estado = doble.Exportaciones[dto.ExportacionId];
        Assert.Equal(EstadoExportacionAuditoria.FALLIDO, estado.Estado);
        Assert.Equal(MensajesAuditoria.ExportacionFallida, estado.MensajeEstado);
        Assert.Empty(doble.Archivos);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            descargar.Handle(new DescargarArchivoExportacionAuditoriaQuery(Direccion, dto.ExportacionId), default));
        Assert.Equal("EXPORTACION_FALLIDA", ex.Codigo);
        Assert.Equal(MensajesAuditoria.ExportacionFallida, ex.Message);
    }

    [Fact]
    public async Task ValidacionTipoYFormato_Y_CorrelacionMetodoPorPago()
    {
        var doble = new DobleAuditoria();
        var programaId = Guid.NewGuid();
        var pago1 = Guid.NewGuid();
        var pago2 = Guid.NewGuid();
        doble.SembrarProgramaConDatos(programaId, pago1, pago2);
        doble.MetodosPorPago[pago1] = "Transferencia bancaria";
        // pago2 sin método -> debe salir "No especificado"

        var solicitar = new SolicitarExportacionAuditoriaHandler(doble, doble, doble, doble, new RelojFijo(Ahora));
        var generar = new GenerarExportacionAuditoriaHandler(doble, doble, doble, doble, new RelojFijo(Ahora));
        var descargar = new DescargarArchivoExportacionAuditoriaHandler(doble, doble);

        Assert.Equal("TIPO_EXPORTACION_INVALIDO", (await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            solicitar.Handle(new SolicitarExportacionAuditoriaCommand(Direccion, "INVALIDO", null, "CSV"), default))).Codigo);
        Assert.Equal("FORMATO_EXPORTACION_INVALIDO", (await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            solicitar.Handle(new SolicitarExportacionAuditoriaCommand(Direccion, "USO_FONDOS", null, "XLSX"), default))).Codigo);

        var dto = await solicitar.Handle(
            new SolicitarExportacionAuditoriaCommand(Direccion, "USO_FONDOS", programaId.ToString(), "JSON"), default);
        await generar.Handle(new GenerarExportacionAuditoriaCommand(dto.ExportacionId), default);
        var archivo = await descargar.Handle(new DescargarArchivoExportacionAuditoriaQuery(Direccion, dto.ExportacionId), default);

        using var doc = JsonDocument.Parse(Encoding.UTF8.GetString(archivo.Contenido));
        var desembolsos = doc.RootElement.GetProperty("programas")[0].GetProperty("desembolsos");
        var metodos = Enumerable.Range(0, desembolsos.GetArrayLength())
            .Select(i => desembolsos[i].GetProperty("metodo").GetString())
            .ToList();

        Assert.Contains("Transferencia bancaria", metodos);
        Assert.Contains(SanitizadorAuditoria.MetodoNoEspecificado, metodos);
    }

    private sealed class RelojFijo(DateTimeOffset ahora) : IRelojNegocio
    {
        public DateTimeOffset AhoraUtc => ahora;
        public DateTimeOffset AhoraCaracas => ahora.ToOffset(TimeSpan.FromHours(-4));
        public DateOnly HoyCaracas => DateOnly.FromDateTime(AhoraCaracas.DateTime);
    }

    private sealed class DobleAuditoria
        : IProyeccionAuditoriaFondos,
          IConsultaAuditoriaDecisiones,
          IRepositorioExportacionesAuditoria,
          IAlmacenamientoExportacionAuditoria,
          IColaExportacionesAuditoria
    {
        public Dictionary<Guid, DatosEstadoFinanciero> Hechos { get; } = [];
        public List<DecisionAuditoriaEntrada> Decisiones { get; } = [];
        public Dictionary<Guid, string> MetodosPorPago { get; } = [];
        public Dictionary<Guid, ExportacionAuditoria> Exportaciones { get; } = [];
        public Dictionary<Guid, ArchivoExportacionAuditoria> Archivos { get; } = [];
        public List<Guid> Encolados { get; } = [];
        public bool SimularFalloCargaHechos { get; set; }

        public void SembrarProgramaConDatos(Guid programaId, params Guid[] pagoIds)
        {
            var becaId = Guid.NewGuid();
            var pagos = pagoIds
                .Select(pid => new HechoPagoFinanciero(
                    pid, becaId, programaId, 500m, "USD", true, null, Guid.NewGuid(), new DateOnly(2026, 10, 1), "BECARIO", "2026-2"))
                .ToList();

            Hechos[programaId] = new DatosEstadoFinanciero(
                programaId,
                [new HechoAporteFinanciero(Guid.NewGuid(), programaId, "2026-2", 10_000m, "USD")],
                [],
                [],
                [],
                pagos);
        }

        public Task<bool> ExisteProgramaAsync(Guid programaId, CancellationToken ct = default) =>
            Task.FromResult(Hechos.ContainsKey(programaId) || Decisiones.Any(d => d.ProgramaId == programaId));

        public Task<IReadOnlyList<Guid>> ListarProgramasConocidosAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Guid>>(
                Hechos.Keys.Union(Decisiones.Where(d => d.ProgramaId.HasValue).Select(d => d.ProgramaId!.Value)).ToList());

        public Task<DatosEstadoFinanciero> CargarHechosProgramaAsync(Guid programaId, CancellationToken ct = default)
        {
            if (SimularFalloCargaHechos)
            {
                throw new InvalidOperationException("Fallo simulado de lectura.");
            }

            return Task.FromResult(Hechos[programaId]);
        }

        public Task<IReadOnlyList<DecisionAuditoriaEntrada>> ConsultarDecisionesAsync(Guid? programaId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<DecisionAuditoriaEntrada>>(
                Decisiones.Where(d => !programaId.HasValue || d.ProgramaId == programaId.Value).ToList());

        public Task<bool> ExistenDecisionesAsync(Guid? programaId, CancellationToken ct = default) =>
            Task.FromResult(Decisiones.Any(d => !programaId.HasValue || d.ProgramaId == programaId.Value));

        public Task<IReadOnlyDictionary<Guid, string>> ObtenerMetodosPorPagoAsync(IReadOnlyCollection<Guid> pagoIds, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, string>>(
                MetodosPorPago.Where(kv => pagoIds.Contains(kv.Key)).ToDictionary(kv => kv.Key, kv => kv.Value));

        public Task GuardarExportacionAsync(ExportacionAuditoria exportacion, CancellationToken ct = default)
        {
            Exportaciones[exportacion.ExportacionId] = exportacion;
            return Task.CompletedTask;
        }

        public Task<ExportacionAuditoria?> ObtenerExportacionAsync(Guid exportacionId, CancellationToken ct = default) =>
            Task.FromResult(Exportaciones.GetValueOrDefault(exportacionId));

        public Task<IReadOnlyList<Guid>> ListarExportacionesPreparandoAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Guid>>(
                Exportaciones.Values.Where(e => e.Estado == EstadoExportacionAuditoria.PREPARANDO).Select(e => e.ExportacionId).ToList());

        public Task GuardarArchivoAsync(ArchivoExportacionAuditoria archivo, CancellationToken ct = default)
        {
            Archivos[archivo.ExportacionId] = archivo;
            return Task.CompletedTask;
        }

        public Task<ArchivoExportacionAuditoria?> ObtenerArchivoAsync(Guid exportacionId, CancellationToken ct = default) =>
            Task.FromResult(Archivos.GetValueOrDefault(exportacionId));

        public ValueTask EncolarAsync(Guid exportacionId, CancellationToken ct = default)
        {
            Encolados.Add(exportacionId);
            return ValueTask.CompletedTask;
        }
    }
}
