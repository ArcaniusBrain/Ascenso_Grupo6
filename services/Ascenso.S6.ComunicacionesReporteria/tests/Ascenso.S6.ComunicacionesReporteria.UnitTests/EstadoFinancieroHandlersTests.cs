using System.Text;
using Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.EstadoFinanciero;
using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Domain.EstadoFinanciero;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Xunit;

namespace Ascenso.S6.ComunicacionesReporteria.UnitTests;

public sealed class EstadoFinancieroHandlersTests
{
    private static readonly DateTimeOffset T0 = new(2026, 9, 1, 12, 0, 0, TimeSpan.Zero);

    private static ActorSolicitudComunicaciones Finanzas(params Guid[] programas) =>
        new(Guid.NewGuid(), "FINANZAS", programas.Length == 0 ? null : programas);

    private static ActorSolicitudComunicaciones Direccion() =>
        new(Guid.NewGuid(), "DIRECCION", null);

    [Theory]
    [InlineData("COORDINADOR")]
    [InlineData("EVALUADOR")]
    [InlineData("BECARIO")]
    [InlineData("POSTULANTE")]
    [InlineData("ENLACE_UNIVERSIDAD")]
    public async Task HU23_1_FA4_AccesoDenegadoOtrosRolesYProgramaFueraDeAlcance(string rol)
    {
        var programaId = Guid.NewGuid();
        var doble = new DobleAlmacenFinanciero();
        var reloj = new RelojFijo(T0);

        var consulta = new ConsultarEstadoFinancieroHandler(doble, doble, reloj);
        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            consulta.Handle(new ConsultarEstadoFinancieroQuery(new ActorSolicitudComunicaciones(Guid.NewGuid(), rol), programaId), default));
        Assert.Equal("ACCESO_DENEGADO_REPORTES", ex.Codigo);

        // Finanzas restringido a otro programa -> 403.
        var finanzasRestringido = Finanzas(Guid.NewGuid());
        var exAlcance = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            consulta.Handle(new ConsultarEstadoFinancieroQuery(finanzasRestringido, programaId), default));
        Assert.Equal("ACCESO_DENEGADO_REPORTES", exAlcance.Codigo);

        // Sin autenticar -> NO_AUTENTICADO.
        var exAuth = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            consulta.Handle(new ConsultarEstadoFinancieroQuery(new ActorSolicitudComunicaciones(Guid.Empty, "FINANZAS"), programaId), default));
        Assert.Equal("NO_AUTENTICADO", exAuth.Codigo);
    }

    [Fact]
    public async Task HU23_1_Escenario5_ExportacionUsaSnapshotInmutableTrasNuevosMovimientos()
    {
        var programaId = Guid.NewGuid();
        var becaId = Guid.NewGuid();
        var doble = new DobleAlmacenFinanciero
        {
            Hechos = new DatosEstadoFinanciero(
                programaId,
                [new HechoAporteFinanciero(Guid.NewGuid(), programaId, "2026-2", 100_000m, "USD")],
                [new HechoOfertaFinanciera(Guid.NewGuid(), programaId, 60_000m, 60_000m, "USD", EstadoOfertaFinanciera.ACEPTADA)],
                [new HechoBecaFinanciera(becaId, programaId, "USD", [new TransicionBecaFinanciera(Guid.NewGuid(), EstadoBecaFinanciera.Activa, T0)], null)],
                [],
                [new HechoPagoFinanciero(Guid.NewGuid(), becaId, programaId, 40_000m, "USD", true, null)])
        };
        var reloj = new RelojFijo(T0);

        var dto = await new ConsultarEstadoFinancieroHandler(doble, doble, reloj)
            .Handle(new ConsultarEstadoFinancieroQuery(Finanzas(programaId), programaId), default);
        Assert.Equal(40_000m, dto.Desembolsado);

        // Entra un pago posterior a la consulta.
        doble.Hechos = doble.Hechos with
        {
            Pagos = [.. doble.Hechos.Pagos, new HechoPagoFinanciero(Guid.NewGuid(), becaId, programaId, 10_000m, "USD", true, null)]
        };

        var exp = await new SolicitarExportacionEstadoFinancieroHandler(doble, doble, doble, reloj)
            .Handle(new SolicitarExportacionEstadoFinancieroCommand(Direccion(), programaId, dto.SnapshotId, "CSV"), default);

        Assert.Equal("PREPARANDO", exp.Estado);
        Assert.Equal(MensajesEstadoFinanciero.ExportacionEnCurso, exp.Mensaje);
        Assert.Contains(exp.ExportacionId, doble.Encoladas);

        await new GenerarExportacionEstadoFinancieroHandler(doble, doble, reloj)
            .Handle(new GenerarExportacionEstadoFinancieroCommand(exp.ExportacionId), default);

        var lista = await new ConsultarExportacionEstadoFinancieroHandler(doble)
            .Handle(new ConsultarExportacionEstadoFinancieroQuery(Direccion(), exp.ExportacionId), default);
        Assert.Equal("LISTO", lista.Estado);
        Assert.Equal(MensajesEstadoFinanciero.ExportacionLista, lista.Mensaje);
        Assert.NotNull(lista.RutaDescarga);

        var archivo = await new DescargarArchivoExportacionFinancieraHandler(doble, doble)
            .Handle(new DescargarArchivoExportacionFinancieraQuery(Direccion(), exp.ExportacionId), default);
        var csv = Encoding.UTF8.GetString(archivo.Contenido);
        Assert.Contains("40000,00", csv);
        Assert.DoesNotContain("50000,00", csv);
    }

    [Fact]
    public async Task SolicitarExportacion_SnapshotInexistenteOFormatoInvalido_Falla()
    {
        var programaId = Guid.NewGuid();
        var doble = new DobleAlmacenFinanciero
        {
            Hechos = new DatosEstadoFinanciero(programaId, [], [], [], [], [])
        };
        var reloj = new RelojFijo(T0);
        var handler = new SolicitarExportacionEstadoFinancieroHandler(doble, doble, doble, reloj);

        var exSnap = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(new SolicitarExportacionEstadoFinancieroCommand(Direccion(), programaId, Guid.NewGuid(), "CSV"), default));
        Assert.Equal("SNAPSHOT_NO_ENCONTRADO", exSnap.Codigo);

        // Snapshot de otro programa -> SNAPSHOT_NO_ENCONTRADO.
        var otroPrograma = Guid.NewGuid();
        var snapOtro = new SnapshotEstadoFinanciero(
            Guid.NewGuid(),
            otroPrograma,
            CalculadoraEstadoFinanciero.Calcular(new DatosEstadoFinanciero(otroPrograma, [], [], [], [], [])),
            T0,
            Guid.NewGuid());
        await doble.GuardarSnapshotAsync(snapOtro);
        var exAjeno = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(new SolicitarExportacionEstadoFinancieroCommand(Direccion(), programaId, snapOtro.SnapshotId, "CSV"), default));
        Assert.Equal("SNAPSHOT_NO_ENCONTRADO", exAjeno.Codigo);

        var exFormato = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(new SolicitarExportacionEstadoFinancieroCommand(Direccion(), programaId, null, "PDF"), default));
        Assert.Equal("FORMATO_EXPORTACION_INVALIDO", exFormato.Codigo);
    }

    [Fact]
    public async Task HU23_1_Escenario8_DescargaAntesDeListoYLuegoFalloControlado()
    {
        var programaId = Guid.NewGuid();
        var doble = new DobleAlmacenFinanciero
        {
            Hechos = new DatosEstadoFinanciero(programaId, [], [], [], [], [])
        };
        var reloj = new RelojFijo(T0);

        var exp = await new SolicitarExportacionEstadoFinancieroHandler(doble, doble, doble, reloj)
            .Handle(new SolicitarExportacionEstadoFinancieroCommand(Finanzas(), programaId, null, "JSON"), default);

        var exNoLista = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            new DescargarArchivoExportacionFinancieraHandler(doble, doble)
                .Handle(new DescargarArchivoExportacionFinancieraQuery(Finanzas(), exp.ExportacionId), default));
        Assert.Equal("EXPORTACION_NO_LISTA", exNoLista.Codigo);

        // Simular fallo al persistir el archivo -> queda en FALLIDO.
        doble.FallarAlGuardarArchivo = true;
        await new GenerarExportacionEstadoFinancieroHandler(doble, doble, reloj)
            .Handle(new GenerarExportacionEstadoFinancieroCommand(exp.ExportacionId), default);

        var fallida = await new ConsultarExportacionEstadoFinancieroHandler(doble)
            .Handle(new ConsultarExportacionEstadoFinancieroQuery(Finanzas(), exp.ExportacionId), default);
        Assert.Equal("FALLIDO", fallida.Estado);
        Assert.Equal(MensajesEstadoFinanciero.ExportacionFallida, fallida.Mensaje);
    }

    private sealed class RelojFijo(DateTimeOffset ahora) : IRelojNegocio
    {
        public DateTimeOffset AhoraUtc => ahora;
        public DateTimeOffset AhoraCaracas => ahora.ToOffset(TimeSpan.FromHours(-4));
        public DateOnly HoyCaracas => DateOnly.FromDateTime(AhoraCaracas.DateTime);
    }

    private sealed class DobleAlmacenFinanciero
        : IProyeccionEstadoFinanciero, IRepositorioExportacionesFinancieras, IAlmacenamientoExportacionFinanciera, IColaExportacionesFinancieras
    {
        public DatosEstadoFinanciero Hechos { get; set; } = new(Guid.NewGuid(), [], [], [], [], []);
        public bool FallarAlGuardarArchivo { get; set; }
        public List<Guid> Encoladas { get; } = [];
        private readonly Dictionary<Guid, SnapshotEstadoFinanciero> _snapshots = [];
        private readonly Dictionary<Guid, ExportacionEstadoFinanciero> _exportaciones = [];
        private readonly Dictionary<Guid, ArchivoExportacionFinanciera> _archivos = [];

        public Task<DatosEstadoFinanciero> CargarHechosProgramaAsync(Guid programaId, CancellationToken ct = default) =>
            Task.FromResult(Hechos with { ProgramaId = programaId });

        public Task GuardarSnapshotAsync(SnapshotEstadoFinanciero snapshot, CancellationToken ct = default)
        {
            _snapshots[snapshot.SnapshotId] = snapshot;
            return Task.CompletedTask;
        }

        public Task<SnapshotEstadoFinanciero?> ObtenerSnapshotAsync(Guid snapshotId, CancellationToken ct = default) =>
            Task.FromResult(_snapshots.GetValueOrDefault(snapshotId));

        public Task GuardarExportacionAsync(ExportacionEstadoFinanciero exportacion, CancellationToken ct = default)
        {
            _exportaciones[exportacion.ExportacionId] = exportacion;
            return Task.CompletedTask;
        }

        public Task<ExportacionEstadoFinanciero?> ObtenerExportacionAsync(Guid exportacionId, CancellationToken ct = default) =>
            Task.FromResult(_exportaciones.GetValueOrDefault(exportacionId));

        public Task<IReadOnlyList<Guid>> ListarExportacionesPreparandoAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Guid>>(
                _exportaciones.Values.Where(e => e.Estado == EstadoExportacionFinanciera.PREPARANDO).Select(e => e.ExportacionId).ToList());

        public Task GuardarArchivoAsync(ArchivoExportacionFinanciera archivo, CancellationToken ct = default)
        {
            if (FallarAlGuardarArchivo)
            {
                throw new InvalidOperationException("Error simulado de almacenamiento");
            }

            _archivos[archivo.ExportacionId] = archivo;
            return Task.CompletedTask;
        }

        public Task<ArchivoExportacionFinanciera?> ObtenerArchivoAsync(Guid exportacionId, CancellationToken ct = default) =>
            Task.FromResult(_archivos.GetValueOrDefault(exportacionId));

        public ValueTask EncolarAsync(Guid exportacionId, CancellationToken ct = default)
        {
            Encoladas.Add(exportacionId);
            return ValueTask.CompletedTask;
        }
    }
}
