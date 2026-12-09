using Ascenso.Contracts.Eventos;
using Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Ciclos;
using Ascenso.S3.PostulacionEvaluacion.Application.Puertos;
using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;
using Ascenso.S3.PostulacionEvaluacion.Domain.Repositorios;
using Ascenso.S3.PostulacionEvaluacion.Domain.ValueObjects;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;
using Xunit;

namespace Ascenso.S3.PostulacionEvaluacion.UnitTests;

public sealed class CiclosHandlersTests
{
    private static readonly Guid ProgramaIngenieriaId = Guid.Parse("11111111-1111-4111-8111-111111111101");
    private static readonly Guid ProgramaArtesId = Guid.Parse("11111111-1111-4111-8111-111111111102");
    private static readonly Guid UniversidadAId = Guid.Parse("22222222-2222-4222-8222-222222222201");

    private sealed class RepositorioCiclosEnMemoria : ICicloPostulacionRepository
    {
        public List<CicloPostulacion> Ciclos { get; } = [];
        public int Guardados { get; private set; }

        public Task<CicloPostulacion?> ObtenerPorIdAsync(Guid cicloId, CancellationToken ct = default)
            => Task.FromResult(Ciclos.FirstOrDefault(c => c.Id == cicloId));

        public Task<IReadOnlyList<CicloPostulacion>> ListarAsync(
            Guid? programaId = null,
            string? codigoPeriodo = null,
            bool soloPublicados = false,
            IReadOnlyCollection<Guid>? programasPermitidos = null,
            CancellationToken ct = default)
        {
            IEnumerable<CicloPostulacion> query = Ciclos;

            if (programaId.HasValue)
            {
                query = query.Where(c => c.ProgramaId == programaId.Value);
            }

            if (!string.IsNullOrWhiteSpace(codigoPeriodo))
            {
                query = query.Where(c => string.Equals(c.CodigoPeriodo.Valor, codigoPeriodo.Trim(), StringComparison.OrdinalIgnoreCase));
            }

            if (soloPublicados)
            {
                query = query.Where(c => c.Publicado);
            }

            if (programasPermitidos is not null)
            {
                query = query.Where(c => programasPermitidos.Contains(c.ProgramaId));
            }

            return Task.FromResult<IReadOnlyList<CicloPostulacion>>(query.ToList());
        }

        public Task AgregarAsync(CicloPostulacion ciclo, CancellationToken ct = default)
        {
            Ciclos.Add(ciclo);
            return Task.CompletedTask;
        }

        public Task<int> GuardarCambiosAsync(CancellationToken ct = default)
        {
            Guardados++;
            return Task.FromResult(1);
        }
    }

    private sealed class ConsultorCatalogoS2Stub : IConsultorCatalogoS2
    {
        public HashSet<string> PeriodosExistentes { get; } = ["2026-2"];
        public HashSet<Guid> ProgramasExistentes { get; } = [ProgramaIngenieriaId, ProgramaArtesId];
        public Dictionary<(Guid, string), DateOnly?> IniciosInscripciones { get; } = [];
        public int ConsultasInicioInscripciones { get; private set; }

        public Task<bool> PeriodoExisteAsync(string codigoPeriodo, CancellationToken ct = default)
            => Task.FromResult(PeriodosExistentes.Contains(codigoPeriodo));

        public Task<bool> ProgramaExisteAsync(Guid programaId, CancellationToken ct = default)
            => Task.FromResult(ProgramasExistentes.Contains(programaId));

        public Task<DateOnly?> ObtenerInicioInscripcionesUniversidadAsync(
            Guid universidadId,
            string codigoPeriodo,
            CancellationToken ct = default)
        {
            ConsultasInicioInscripciones++;
            return Task.FromResult(IniciosInscripciones.TryGetValue((universidadId, codigoPeriodo), out var fecha) ? fecha : null);
        }

        public Task<ResumenProgramaS2?> ObtenerProgramaAsync(Guid programaId, CancellationToken ct = default)
            => Task.FromResult<ResumenProgramaS2?>(null);

        public Task<ResumenUniversidadS2?> ObtenerUniversidadAliadaAsync(
            Guid universidadId,
            string codigoPeriodo,
            CancellationToken ct = default)
            => Task.FromResult<ResumenUniversidadS2?>(null);
    }

    private sealed record EventoOutboxCapturado(string EventType, int SchemaVersion, object Payload);

    private sealed class EscritorOutboxStub : IEscritorOutboxPostulacionEvaluacion
    {
        public List<EventoOutboxCapturado> Eventos { get; } = [];

        public Task RegistrarEventoAsync<TEvento>(
            Guid eventId,
            string eventType,
            int schemaVersion,
            TEvento payload,
            Guid correlationId,
            Guid causationId,
            DateTimeOffset occurredAtUtc,
            CancellationToken ct = default)
        {
            Eventos.Add(new EventoOutboxCapturado(eventType, schemaVersion, payload!));
            return Task.CompletedTask;
        }
    }

    private sealed class RelojFijo : IRelojNegocio
    {
        public RelojFijo(DateTimeOffset ahoraCaracas)
        {
            AhoraCaracas = ahoraCaracas;
        }

        public DateTimeOffset AhoraUtc => AhoraCaracas.ToUniversalTime();
        public DateTimeOffset AhoraCaracas { get; }
        public DateOnly HoyCaracas => DateOnly.FromDateTime(AhoraCaracas.DateTime);
    }

    [Fact]
    public async Task HU02_1_Escenario9_Coordinador_De_Otro_Programa_No_Configura_Ni_Consulta_Borrador_Ajeno()
    {
        var repo = new RepositorioCiclosEnMemoria();
        var ciclo = CicloPostulacion.Crear(
            ProgramaIngenieriaId,
            new CodigoPeriodo("2026-2"),
            new DateOnly(2026, 10, 1),
            new DateOnly(2026, 10, 31),
            cupoNuevos: 20);
        await repo.AgregarAsync(ciclo);

        var coordinadorArtes = new ActorActual(Guid.NewGuid(), "COORDINADOR", [ProgramaArtesId]);

        var actualizarHandler = new ActualizarCicloHandler(repo);
        var exActualizar = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => actualizarHandler.Handle(
            new ActualizarCicloCommand(coordinadorArtes, ciclo.Id, CupoNuevos: 30),
            CancellationToken.None));
        Assert.Equal("ACCESO_DENEGADO_CICLOS", exActualizar.Codigo);
        Assert.Equal(20, ciclo.CupoNuevos);

        var obtenerHandler = new ObtenerCicloHandler(repo);
        var exObtener = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => obtenerHandler.Handle(
            new ObtenerCicloQuery(coordinadorArtes, ciclo.Id),
            CancellationToken.None));
        Assert.Equal("ACCESO_DENEGADO_CICLOS", exObtener.Codigo);
    }

    [Fact]
    public async Task HU02_1_Escenario11_Usuario_Sin_Rol_Coordinador_No_Crea_Ni_Configura_Ciclos()
    {
        var repo = new RepositorioCiclosEnMemoria();
        var catalogo = new ConsultorCatalogoS2Stub();
        var evaluador = new ActorActual(Guid.NewGuid(), "EVALUADOR", [ProgramaIngenieriaId]);

        var crearHandler = new CrearCicloHandler(repo, catalogo);
        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => crearHandler.Handle(
            new CrearCicloCommand(
                evaluador,
                ProgramaIngenieriaId,
                "2026-2",
                new DateOnly(2026, 10, 1),
                new DateOnly(2026, 10, 31),
                20),
            CancellationToken.None));

        Assert.Equal("ACCESO_DENEGADO_CICLOS", ex.Codigo);
        Assert.Empty(repo.Ciclos);
    }

    [Fact]
    public async Task HU02_1_Escenario12_Periodo_Academico_Inexistente_Rechazado_Sin_Crear_Ciclo()
    {
        var repo = new RepositorioCiclosEnMemoria();
        var catalogo = new ConsultorCatalogoS2Stub();
        var coordinador = new ActorActual(Guid.NewGuid(), "COORDINADOR", [ProgramaIngenieriaId]);

        var crearHandler = new CrearCicloHandler(repo, catalogo);
        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => crearHandler.Handle(
            new CrearCicloCommand(
                coordinador,
                ProgramaIngenieriaId,
                "2027-1",
                new DateOnly(2027, 3, 1),
                new DateOnly(2027, 3, 31),
                20),
            CancellationToken.None));

        Assert.Equal("PERIODO_NO_ENCONTRADO", ex.Codigo);
        Assert.Empty(repo.Ciclos);
        Assert.Equal(0, repo.Guardados);
    }

    [Fact]
    public async Task HU02_2_Escenario7_Evaluadora_Sin_Rol_Coordinador_No_Publica_Ciclo()
    {
        var repo = new RepositorioCiclosEnMemoria();
        var outbox = new EscritorOutboxStub();
        var reloj = new RelojFijo(new DateTimeOffset(2026, 9, 20, 10, 0, 0, RelojSistemaCaracas.DesfaseCaracas));

        var ciclo = CicloPostulacion.Crear(
            ProgramaIngenieriaId,
            new CodigoPeriodo("2026-2"),
            new DateOnly(2026, 10, 1),
            new DateOnly(2026, 10, 31),
            cupoNuevos: 20);
        await repo.AgregarAsync(ciclo);

        var evaluadora = new ActorActual(Guid.NewGuid(), "EVALUADOR", [ProgramaIngenieriaId]);
        var publicarHandler = new PublicarCicloHandler(repo, outbox, reloj);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => publicarHandler.Handle(
            new PublicarCicloCommand(evaluadora, ciclo.Id),
            CancellationToken.None));

        Assert.Equal("ACCESO_DENEGADO_CICLOS", ex.Codigo);
        Assert.False(ciclo.Publicado);
        Assert.Empty(outbox.Eventos);
    }

    [Fact]
    public async Task HU02_2_Escenario1_Publicar_Ciclo_Encola_CicloPublicadoV1_En_Outbox()
    {
        var repo = new RepositorioCiclosEnMemoria();
        var outbox = new EscritorOutboxStub();
        var reloj = new RelojFijo(new DateTimeOffset(2026, 9, 20, 10, 0, 0, RelojSistemaCaracas.DesfaseCaracas));

        var ciclo = CicloPostulacion.Crear(
            ProgramaIngenieriaId,
            new CodigoPeriodo("2026-2"),
            new DateOnly(2026, 10, 1),
            new DateOnly(2026, 10, 31),
            cupoNuevos: 20,
            criterios: [new CriterioElegibilidad(TipoCriterioElegibilidad.PROMEDIO_MINIMO, OperadorCriterio.MAYOR_O_IGUAL, "14")],
            documentos: [new DocumentoRequerido("Identificación", obligatorio: true)]);
        await repo.AgregarAsync(ciclo);

        var coordinador = new ActorActual(Guid.NewGuid(), "COORDINADOR", [ProgramaIngenieriaId]);
        var publicarHandler = new PublicarCicloHandler(repo, outbox, reloj);

        var dto = await publicarHandler.Handle(new PublicarCicloCommand(coordinador, ciclo.Id), CancellationToken.None);

        Assert.True(dto.Publicado);
        Assert.Equal(1, dto.Version);
        Assert.Equal(1, repo.Guardados);

        var capturado = Assert.Single(outbox.Eventos);
        Assert.Equal("CicloPublicado.v1", capturado.EventType);
        Assert.Equal(1, capturado.SchemaVersion);

        var payload = Assert.IsType<CicloPublicadoV1>(capturado.Payload);
        Assert.Equal(ciclo.Id, payload.CicloId);
        Assert.Equal(ProgramaIngenieriaId, payload.ProgramaId);
        Assert.Equal("2026-2", payload.CodigoPeriodo);
        Assert.Equal(20, payload.CupoNuevos);
        Assert.Equal(new DateOnly(2026, 10, 1), payload.Apertura);
        Assert.Equal(new DateOnly(2026, 10, 31), payload.Cierre);
    }

    [Fact]
    public async Task HU02_2_Escenario3_Listado_Vacio_Devuelve_Mensaje_Literal_Para_Postulantes()
    {
        var repo = new RepositorioCiclosEnMemoria();
        // Existe un borrador no publicado: debe seguir oculto al postulante (HU-02.2 Escenario 2 y 3).
        await repo.AgregarAsync(CicloPostulacion.Crear(
            ProgramaIngenieriaId,
            new CodigoPeriodo("2026-2"),
            new DateOnly(2026, 10, 1),
            new DateOnly(2026, 10, 31),
            cupoNuevos: 20));

        var postulante = new ActorActual(Guid.NewGuid(), "POSTULANTE");
        var listarHandler = new ListarCiclosHandler(repo);

        var resultado = await listarHandler.Handle(new ListarCiclosQuery(postulante), CancellationToken.None);

        Assert.Empty(resultado.Ciclos);
        Assert.Equal("No hay convocatorias publicadas en este momento.", resultado.Mensaje);
    }

    [Fact]
    public async Task EvaluarVentanaCicloHandler_Consulta_Fecha_Universitaria_En_S2_Y_Aplica_Politica()
    {
        var repo = new RepositorioCiclosEnMemoria();
        var catalogo = new ConsultorCatalogoS2Stub();
        catalogo.IniciosInscripciones[(UniversidadAId, "2026-2")] = new DateOnly(2026, 10, 10);

        var reloj = new RelojFijo(new DateTimeOffset(2026, 10, 15, 10, 0, 0, RelojSistemaCaracas.DesfaseCaracas));

        var ciclo = CicloPostulacion.Crear(
            ProgramaIngenieriaId,
            new CodigoPeriodo("2026-2"),
            new DateOnly(2026, 10, 1),
            new DateOnly(2026, 10, 31),
            cupoNuevos: 20);
        ciclo.Publicar(new DateTimeOffset(2026, 9, 15, 14, 0, 0, TimeSpan.Zero));
        await repo.AgregarAsync(ciclo);

        var postulante = new ActorActual(Guid.NewGuid(), "POSTULANTE");
        var handler = new EvaluarVentanaCicloHandler(repo, catalogo, reloj);
        var ventana = await handler.Handle(new EvaluarVentanaCicloQuery(postulante, ciclo.Id, UniversidadAId), CancellationToken.None);

        Assert.False(ventana.AdmitePostulaciones);
        Assert.Equal("UNIVERSIDAD_INSCRIPCIONES_INICIADAS", ventana.CodigoEstado);
        Assert.True(ventana.InscripcionesUniversidadIniciadas);
        Assert.Equal(new DateOnly(2026, 10, 10), ventana.InicioInscripcionesUniversidad);
        Assert.Equal(1, catalogo.ConsultasInicioInscripciones);
    }

    [Fact]
    public async Task EvaluarVentanaCicloHandler_Exige_Autenticacion_Y_Oculta_Borrador_Sin_Consultar_S2()
    {
        var repo = new RepositorioCiclosEnMemoria();
        var catalogo = new ConsultorCatalogoS2Stub();
        catalogo.IniciosInscripciones[(UniversidadAId, "2026-2")] = new DateOnly(2026, 10, 10);

        var reloj = new RelojFijo(new DateTimeOffset(2026, 10, 15, 10, 0, 0, RelojSistemaCaracas.DesfaseCaracas));

        var borrador = CicloPostulacion.Crear(
            ProgramaIngenieriaId,
            new CodigoPeriodo("2026-2"),
            new DateOnly(2026, 10, 1),
            new DateOnly(2026, 10, 31),
            cupoNuevos: 20);
        await repo.AgregarAsync(borrador);

        var handler = new EvaluarVentanaCicloHandler(repo, catalogo, reloj);

        var exSinAuth = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(new EvaluarVentanaCicloQuery(null, borrador.Id, UniversidadAId), CancellationToken.None));
        Assert.Equal("NO_AUTENTICADO", exSinAuth.Codigo);

        var postulante = new ActorActual(Guid.NewGuid(), "POSTULANTE");
        var exPostulante = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(new EvaluarVentanaCicloQuery(postulante, borrador.Id, UniversidadAId), CancellationToken.None));
        Assert.Equal("CICLO_NO_ENCONTRADO", exPostulante.Codigo);

        var coordinadorAjeno = new ActorActual(Guid.NewGuid(), "COORDINADOR", [ProgramaArtesId]);
        var exAjeno = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(new EvaluarVentanaCicloQuery(coordinadorAjeno, borrador.Id, UniversidadAId), CancellationToken.None));
        Assert.Equal("CICLO_NO_ENCONTRADO", exAjeno.Codigo);

        var coordinadorPropio = new ActorActual(Guid.NewGuid(), "COORDINADOR", [ProgramaIngenieriaId]);
        var ventanaBorrador = await handler.Handle(
            new EvaluarVentanaCicloQuery(coordinadorPropio, borrador.Id, UniversidadAId),
            CancellationToken.None);
        Assert.False(ventanaBorrador.AdmitePostulaciones);
        Assert.Equal("CICLO_NO_PUBLICADO", ventanaBorrador.CodigoEstado);

        Assert.Equal(0, catalogo.ConsultasInicioInscripciones);
    }
}
