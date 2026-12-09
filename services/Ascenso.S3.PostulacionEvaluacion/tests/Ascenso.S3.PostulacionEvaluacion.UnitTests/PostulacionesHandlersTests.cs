using Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Postulaciones;
using Ascenso.S3.PostulacionEvaluacion.Application.Puertos;
using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;
using Ascenso.S3.PostulacionEvaluacion.Domain.Repositorios;
using Ascenso.S3.PostulacionEvaluacion.Domain.Servicios;
using Ascenso.S3.PostulacionEvaluacion.Domain.ValueObjects;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.Trazabilidad;
using Ascenso.SharedKernel.ValueObjects;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Ascenso.S3.PostulacionEvaluacion.UnitTests;

public sealed class PostulacionesHandlersTests
{
    private static readonly Guid ProgramaIngenieriaId = Guid.Parse("11111111-1111-4111-8111-111111111101");
    private static readonly Guid ProgramaSaludId = Guid.Parse("11111111-1111-4111-8111-111111111102");
    private static readonly Guid UniversidadAId = Guid.Parse("22222222-2222-4222-8222-222222222201");
    private static readonly Guid Postulante1Id = Guid.Parse("31111111-1111-4111-8111-111111111101");
    private static readonly Guid Postulante2Id = Guid.Parse("31111111-1111-4111-8111-111111111102");
    private static readonly Guid EvaluadoraAsignadaId = Guid.Parse("41111111-1111-4111-8111-111111111101");
    private static readonly Guid EvaluadorNoAsignadoId = Guid.Parse("41111111-1111-4111-8111-111111111102");
    private static readonly Guid CoordinadorId = Guid.Parse("51111111-1111-4111-8111-111111111101");
    private static readonly Guid AdminFinancieroId = Guid.Parse("61111111-1111-4111-8111-111111111101");
    private static readonly DateTimeOffset AhoraCaracas = new(2026, 9, 15, 10, 0, 0, TimeSpan.FromHours(-4));

    private sealed class PostulanteRepoEnMemoria : IPostulanteRepository
    {
        public List<Postulante> Postulantes { get; } = [];

        public Task<Postulante?> ObtenerPorIdAsync(Guid postulanteId, CancellationToken ct = default)
            => Task.FromResult(Postulantes.FirstOrDefault(p => p.Id == postulanteId));

        public Task<Postulante?> ObtenerPorCedulaAsync(string cedulaNormalizada, CancellationToken ct = default)
            => Task.FromResult(Postulantes.FirstOrDefault(p =>
                string.Equals(p.Cedula.Numero, cedulaNormalizada, StringComparison.OrdinalIgnoreCase)));

        public Task<bool> ExisteCedulaAsync(string cedulaNormalizada, Guid? excluirPostulanteId = null, CancellationToken ct = default)
            => Task.FromResult(false);

        public Task AgregarAsync(Postulante postulante, CancellationToken ct = default)
        {
            Postulantes.Add(postulante);
            return Task.CompletedTask;
        }

        public Task<int> GuardarCambiosAsync(CancellationToken ct = default) => Task.FromResult(1);
    }

    private sealed class CicloRepoEnMemoria : ICicloPostulacionRepository
    {
        public List<CicloPostulacion> Ciclos { get; } = [];

        public Task<CicloPostulacion?> ObtenerPorIdAsync(Guid cicloId, CancellationToken ct = default)
            => Task.FromResult(Ciclos.FirstOrDefault(c => c.Id == cicloId));

        public Task<IReadOnlyList<CicloPostulacion>> ListarAsync(
            Guid? programaId = null,
            string? codigoPeriodo = null,
            bool soloPublicados = false,
            IReadOnlyCollection<Guid>? programasPermitidos = null,
            CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<CicloPostulacion>>(Ciclos);

        public Task AgregarAsync(CicloPostulacion ciclo, CancellationToken ct = default)
        {
            Ciclos.Add(ciclo);
            return Task.CompletedTask;
        }

        public Task<int> GuardarCambiosAsync(CancellationToken ct = default) => Task.FromResult(1);
    }

    private sealed class PostulacionRepoEnMemoria : IPostulacionRepository
    {
        public List<Postulacion> Postulaciones { get; } = [];

        public Task<Postulacion?> ObtenerPorIdAsync(Guid postulacionId, CancellationToken ct = default)
            => Task.FromResult(Postulaciones.FirstOrDefault(p => p.Id == postulacionId));

        public Task<IReadOnlyList<Postulacion>> ListarPorPostulanteAsync(Guid postulanteId, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<Postulacion>>(
                Postulaciones.Where(p => p.PostulanteId == postulanteId).ToList());

        public Task<IReadOnlyList<Postulacion>> ListarPorProgramasAsync(
            IReadOnlyCollection<Guid>? programasPermitidos = null,
            Guid? evaluadorUsuarioId = null,
            Guid? cicloId = null,
            CancellationToken ct = default)
        {
            IEnumerable<Postulacion> q = Postulaciones;
            if (programasPermitidos is { Count: > 0 })
            {
                q = q.Where(p => programasPermitidos.Contains(p.ProgramaId));
            }

            if (evaluadorUsuarioId.HasValue)
            {
                q = q.Where(p => p.TieneEvaluadorAsignado(evaluadorUsuarioId.Value));
            }

            if (cicloId.HasValue)
            {
                q = q.Where(p => p.CicloId == cicloId.Value);
            }

            return Task.FromResult<IReadOnlyList<Postulacion>>(q.ToList());
        }

        public Task<IReadOnlyList<Postulacion>> ListarRetiradasPorCicloAsync(Guid cicloId, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<Postulacion>>(
                Postulaciones.Where(p => p.CicloId == cicloId && p.Estado == EstadoPostulacion.Retirada).ToList());

        public Task AgregarAsync(Postulacion postulacion, CancellationToken ct = default)
        {
            Postulaciones.Add(postulacion);
            return Task.CompletedTask;
        }

        public Task<int> GuardarCambiosAsync(CancellationToken ct = default) => Task.FromResult(1);
    }

    private sealed class CatalogoS2Stub : IConsultorCatalogoS2
    {
        public Dictionary<Guid, ResumenProgramaS2> Programas { get; } = new()
        {
            [ProgramaIngenieriaId] = new ResumenProgramaS2(
                ProgramaIngenieriaId,
                "Becas Ingeniería",
                AlcancePrograma.Parcial,
                PermiteAcumulacion: false,
                MontoPeriodo: 1000m,
                Moneda: "USD"),
            [ProgramaSaludId] = new ResumenProgramaS2(
                ProgramaSaludId,
                "Becas Salud",
                AlcancePrograma.Parcial,
                PermiteAcumulacion: true,
                MontoPeriodo: 400m,
                Moneda: "USD")
        };

        public Dictionary<Guid, ResumenUniversidadS2> Universidades { get; } = new()
        {
            [UniversidadAId] = new ResumenUniversidadS2(
                UniversidadAId,
                "Universidad A",
                Activa: true,
                CarrerasHabilitadas: ["Ingeniería Civil"],
                CostoMatriculaVigente: 2500m,
                MonedaMatricula: "USD",
                InicioInscripciones: new DateOnly(2026, 10, 15))
        };

        public Task<bool> PeriodoExisteAsync(string codigoPeriodo, CancellationToken ct = default) => Task.FromResult(true);
        public Task<bool> ProgramaExisteAsync(Guid programaId, CancellationToken ct = default) => Task.FromResult(Programas.ContainsKey(programaId));

        public Task<DateOnly?> ObtenerInicioInscripcionesUniversidadAsync(Guid universidadId, string codigoPeriodo, CancellationToken ct = default)
            => Task.FromResult(Universidades.TryGetValue(universidadId, out var u) ? u.InicioInscripciones : null);

        public Task<ResumenProgramaS2?> ObtenerProgramaAsync(Guid programaId, CancellationToken ct = default)
            => Task.FromResult(Programas.TryGetValue(programaId, out var p) ? p : null);

        public Task<ResumenUniversidadS2?> ObtenerUniversidadAliadaAsync(Guid universidadId, string codigoPeriodo, CancellationToken ct = default)
            => Task.FromResult(Universidades.TryGetValue(universidadId, out var u) ? u : null);
    }

    private sealed class ConsultaBeneficiosStub : IConsultaBeneficiosPersona
    {
        public Func<Guid, string, ResultadoBeneficiosPersonaS4>? Responder { get; set; }
        public Exception? ExcepcionALanzar { get; set; }

        public Task<ResultadoBeneficiosPersonaS4> ConsultarBeneficiosVigentesAsync(
            Guid postulanteId,
            string codigoPeriodo,
            CancellationToken ct = default)
        {
            if (ExcepcionALanzar is not null)
            {
                throw ExcepcionALanzar;
            }

            if (Responder is not null)
            {
                return Task.FromResult(Responder(postulanteId, codigoPeriodo));
            }

            return Task.FromResult(new ResultadoBeneficiosPersonaS4(
                TieneBecaActiva: false,
                ConsultadoEnUtc: AhoraCaracas.ToUniversalTime(),
                Beneficios: []));
        }
    }

    private sealed class UnidadAtomicaStub : IUnidadAtomicaPostulacionEvaluacion
    {
        public List<RegistroDecision> Decisiones { get; } = [];

        public async Task<RegistroDecision> ConfirmarConDecisionAsync(
            Func<CancellationToken, Task<RegistroDecision>> ejecutarOperacion,
            CancellationToken ct = default)
        {
            var decision = await ejecutarOperacion(ct);
            Decisiones.Add(decision);
            return decision;
        }
    }

    private sealed class AuditoriaAccesoDenegadoStub : IRegistroAuditoriaAccesoDenegado
    {
        public List<EntradaAuditoriaAccesoDenegado> Entradas { get; } = [];

        public Task RegistrarAsync(EntradaAuditoriaAccesoDenegado entrada, CancellationToken ct = default)
        {
            Entradas.Add(entrada);
            return Task.CompletedTask;
        }
    }

    private sealed class RelojFijo(DateTimeOffset ahoraCaracas) : IRelojNegocio
    {
        public DateTimeOffset AhoraCaracas { get; } = ahoraCaracas;
        public DateTimeOffset AhoraUtc => AhoraCaracas.ToUniversalTime();
        public DateOnly HoyCaracas => DateOnly.FromDateTime(AhoraCaracas.DateTime);
    }

    private static Postulante CrearPostulanteCompleto(Guid id, string cedula = "V-12345678")
    {
        var p = Postulante.CrearDesdeRegistro(
            id,
            new Cedula(cedula),
            new Contacto("estudiante@ucab.edu.ve", "+58 412 5551234"),
            AhoraCaracas.ToUniversalTime());

        p.ActualizarSeccionPersonalAcademica(
            AhoraCaracas.ToUniversalTime(),
            universidadId: UniversidadAId,
            condicion: CondicionMatricula.Matriculado,
            carrera: "Ingeniería Civil",
            periodoActual: new CodigoPeriodo("2026-2"));

        p.ActualizarSeccionSocioeconomica(
            AhoraCaracas.ToUniversalTime(),
            ingresoFamiliar: 400m,
            monedaIngreso: "USD",
            composicionFamiliar: 4);

        return p;
    }

    private static CicloPostulacion CrearCicloPublicado(Guid programaId, string codigoPeriodo = "2026-2")
    {
        var ciclo = CicloPostulacion.Crear(
            programaId,
            new CodigoPeriodo(codigoPeriodo),
            new DateOnly(2026, 9, 1),
            new DateOnly(2026, 9, 30),
            cupoNuevos: 20,
            criterios: null,
            documentos: [new DocumentoRequerido("Constancia de notas", true)]);
        ciclo.Publicar(AhoraCaracas.ToUniversalTime());
        return ciclo;
    }

    [Fact]
    public async Task CrearPostulacion_PerfilCompletoYConvocatoriaAbierta_CreaPostulacionYDecisionInmutable_HU01_1_E6()
    {
        var postulanteRepo = new PostulanteRepoEnMemoria();
        postulanteRepo.Postulantes.Add(CrearPostulanteCompleto(Postulante1Id));
        var cicloRepo = new CicloRepoEnMemoria();
        var ciclo = CrearCicloPublicado(ProgramaIngenieriaId);
        cicloRepo.Ciclos.Add(ciclo);
        var postulacionRepo = new PostulacionRepoEnMemoria();
        var unidadAtomica = new UnidadAtomicaStub();

        var handler = new CrearPostulacionHandler(
            postulanteRepo,
            cicloRepo,
            postulacionRepo,
            new CatalogoS2Stub(),
            new ConsultaBeneficiosStub(),
            unidadAtomica,
            new RelojFijo(AhoraCaracas));

        var dto = await handler.Handle(
            new CrearPostulacionCommand(new ActorActual(Postulante1Id, "POSTULANTE"), ciclo.Id),
            CancellationToken.None);

        Assert.Equal(EstadoPostulacion.Recibida, dto.Estado);
        Assert.Single(dto.Documentos);
        Assert.Equal(EstadoDocumentoCargado.Faltante, dto.Documentos[0].Estado);
        Assert.Single(unidadAtomica.Decisiones);
        Assert.Equal(TipoDecision.POSTULACION_RECIBIDA, unidadAtomica.Decisiones[0].Tipo);
        Assert.Equal(ProgramaIngenieriaId, unidadAtomica.Decisiones[0].ProgramaId);
        Assert.Equal(Postulante1Id, unidadAtomica.Decisiones[0].PropietarioUsuarioId);
    }

    [Fact]
    public async Task CrearPostulacion_PerfilIncompleto_BloqueaConMensajeLiteral_HU01_1_E7()
    {
        var postulante = Postulante.CrearDesdeRegistro(
            Postulante1Id,
            new Cedula("V-12345678"),
            new Contacto("estudiante@ucab.edu.ve", "+58 412 5551234"),
            AhoraCaracas.ToUniversalTime());
        postulante.ActualizarSeccionPersonalAcademica(
            AhoraCaracas.ToUniversalTime(),
            universidadId: UniversidadAId,
            condicion: CondicionMatricula.Matriculado,
            carrera: "Ingeniería Civil",
            periodoActual: new CodigoPeriodo("2026-2"));
        postulante.ActualizarSeccionSocioeconomica(
            AhoraCaracas.ToUniversalTime(),
            ingresoFamiliar: null,
            monedaIngreso: "USD",
            composicionFamiliar: 4);

        var postulanteRepo = new PostulanteRepoEnMemoria();
        postulanteRepo.Postulantes.Add(postulante);
        var cicloRepo = new CicloRepoEnMemoria();
        var ciclo = CrearCicloPublicado(ProgramaIngenieriaId);
        cicloRepo.Ciclos.Add(ciclo);

        var handler = new CrearPostulacionHandler(
            postulanteRepo,
            cicloRepo,
            new PostulacionRepoEnMemoria(),
            new CatalogoS2Stub(),
            new ConsultaBeneficiosStub(),
            new UnidadAtomicaStub(),
            new RelojFijo(AhoraCaracas));

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(
                new CrearPostulacionCommand(new ActorActual(Postulante1Id, "POSTULANTE"), ciclo.Id),
                CancellationToken.None));

        Assert.Equal("PERFIL_INCOMPLETO", ex.Codigo);
        Assert.Equal("Completa tu perfil antes de postular. Falta: ingreso familiar declarado.", ex.Message);
    }

    [Fact]
    public async Task CrearPostulacion_DobleBeneficioCapa1_BloqueaConMensajeLiteral_HU01_2()
    {
        var postulanteRepo = new PostulanteRepoEnMemoria();
        postulanteRepo.Postulantes.Add(CrearPostulanteCompleto(Postulante1Id));
        var cicloRepo = new CicloRepoEnMemoria();
        var ciclo = CrearCicloPublicado(ProgramaIngenieriaId, "2026-2");
        cicloRepo.Ciclos.Add(ciclo);

        var consultaBeneficios = new ConsultaBeneficiosStub
        {
            Responder = (_, _) => new ResultadoBeneficiosPersonaS4(
                TieneBecaActiva: true,
                ConsultadoEnUtc: AhoraCaracas.ToUniversalTime(),
                Beneficios:
                [
                    new BeneficioVigenteS4(Guid.NewGuid(), null, ProgramaSaludId, "2026-2", "Parcial", 500m, "USD", "Activa")
                ])
        };

        var handler = new CrearPostulacionHandler(
            postulanteRepo,
            cicloRepo,
            new PostulacionRepoEnMemoria(),
            new CatalogoS2Stub(),
            consultaBeneficios,
            new UnidadAtomicaStub(),
            new RelojFijo(AhoraCaracas));

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(
                new CrearPostulacionCommand(new ActorActual(Postulante1Id, "POSTULANTE"), ciclo.Id),
                CancellationToken.None));

        Assert.Equal("DOBLE_BENEFICIO_NO_ACUMULABLE", ex.Codigo);
        Assert.Equal(
            "Ya tienes una beca activa en el periodo 2026-2. Este programa no permite acumular becas.",
            ex.Message);
    }

    [Fact]
    public async Task RetirarPostulacion_EnEvaluacion_BloqueaConMensajeLiteral_HU05_1_E2()
    {
        var postulante = CrearPostulanteCompleto(Postulante1Id);
        var ciclo = CrearCicloPublicado(ProgramaIngenieriaId);
        var postulacion = Postulacion.Crear(postulante, ciclo, AhoraCaracas.ToUniversalTime());
        postulacion.MarcarEnVerificacion();
        postulacion.MarcarEnEvaluacion();

        var postulacionRepo = new PostulacionRepoEnMemoria();
        postulacionRepo.Postulaciones.Add(postulacion);
        var unidadAtomica = new UnidadAtomicaStub();

        var handler = new RetirarPostulacionHandler(
            postulacionRepo,
            unidadAtomica,
            new AuditoriaAccesoDenegadoStub(),
            new RelojFijo(AhoraCaracas),
            NullLogger<RetirarPostulacionHandler>.Instance);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(
                new RetirarPostulacionCommand(
                    new ActorActual(Postulante1Id, "POSTULANTE"),
                    postulacion.Id,
                    Confirmado: true),
                CancellationToken.None));

        Assert.Equal("RETIRO_NO_PERMITIDO", ex.Codigo);
        Assert.Equal("Tu postulación ya está en evaluación. No se puede retirar.", ex.Message);
        Assert.Equal(EstadoPostulacion.EnEvaluacion, postulacion.Estado);
        Assert.Empty(unidadAtomica.Decisiones);
    }

    [Fact]
    public async Task CrearPostulacion_MultiplesPostulacionesYRepostulacionTrasRechazo_Permitidas_HU01_1_E15_E16()
    {
        var postulanteRepo = new PostulanteRepoEnMemoria();
        var postulante = CrearPostulanteCompleto(Postulante1Id);
        postulanteRepo.Postulantes.Add(postulante);

        var cicloRepo = new CicloRepoEnMemoria();
        var cicloAnterior = CrearCicloPublicado(ProgramaIngenieriaId, "2026-1");
        var cicloIng = CrearCicloPublicado(ProgramaIngenieriaId, "2026-2");
        var cicloSalud = CrearCicloPublicado(ProgramaSaludId, "2026-2");
        cicloRepo.Ciclos.AddRange([cicloAnterior, cicloIng, cicloSalud]);

        var postulacionRepo = new PostulacionRepoEnMemoria();
        var rechazadaPrevia = Postulacion.Crear(postulante, cicloAnterior, AhoraCaracas.AddMonths(-6).ToUniversalTime());
        rechazadaPrevia.MarcarEnVerificacion();
        rechazadaPrevia.MarcarEnEvaluacion();
        rechazadaPrevia.MarcarRechazada();
        postulacionRepo.Postulaciones.Add(rechazadaPrevia);

        var unidadAtomica = new UnidadAtomicaStub();
        var handler = new CrearPostulacionHandler(
            postulanteRepo,
            cicloRepo,
            postulacionRepo,
            new CatalogoS2Stub(),
            new ConsultaBeneficiosStub(),
            unidadAtomica,
            new RelojFijo(AhoraCaracas));

        var dtoIng = await handler.Handle(
            new CrearPostulacionCommand(new ActorActual(Postulante1Id, "POSTULANTE"), cicloIng.Id),
            CancellationToken.None);
        var dtoSalud = await handler.Handle(
            new CrearPostulacionCommand(new ActorActual(Postulante1Id, "POSTULANTE"), cicloSalud.Id),
            CancellationToken.None);

        Assert.Equal(EstadoPostulacion.Recibida, dtoIng.Estado);
        Assert.Equal(EstadoPostulacion.Recibida, dtoSalud.Estado);

        var listaHandler = new ObtenerMisPostulacionesHandler(postulacionRepo);
        var misPostulaciones = await listaHandler.Handle(
            new ObtenerMisPostulacionesQuery(new ActorActual(Postulante1Id, "POSTULANTE")),
            CancellationToken.None);

        Assert.Equal(3, misPostulaciones.Count);
    }

    [Fact]
    public async Task CrearPostulacion_IndisponibilidadS4_RechazaFailClosedSinCrearPostulacion_HU01_2_R39()
    {
        var postulanteRepo = new PostulanteRepoEnMemoria();
        postulanteRepo.Postulantes.Add(CrearPostulanteCompleto(Postulante1Id));
        var cicloRepo = new CicloRepoEnMemoria();
        var ciclo = CrearCicloPublicado(ProgramaIngenieriaId);
        cicloRepo.Ciclos.Add(ciclo);
        var postulacionRepo = new PostulacionRepoEnMemoria();
        var unidadAtomica = new UnidadAtomicaStub();

        var consultaBeneficios = new ConsultaBeneficiosStub
        {
            ExcepcionALanzar = new HttpRequestException("Timeout S4")
        };

        var handler = new CrearPostulacionHandler(
            postulanteRepo,
            cicloRepo,
            postulacionRepo,
            new CatalogoS2Stub(),
            consultaBeneficios,
            unidadAtomica,
            new RelojFijo(AhoraCaracas));

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(
                new CrearPostulacionCommand(new ActorActual(Postulante1Id, "POSTULANTE"), ciclo.Id),
                CancellationToken.None));

        Assert.Equal("SERVICIO_BENEFICIOS_NO_DISPONIBLE", ex.Codigo);
        Assert.Empty(postulacionRepo.Postulaciones);
        Assert.Empty(unidadAtomica.Decisiones);
    }

    [Fact]
    public async Task ObtenerPostulacionDetalle_VisibilidadSocioeconomicaYAuditoriaAccesoDenegado_HU01_1_E5_E8_E9()
    {
        var postulante = CrearPostulanteCompleto(Postulante1Id);
        var ciclo = CrearCicloPublicado(ProgramaIngenieriaId);
        var postulacion = Postulacion.Crear(postulante, ciclo, AhoraCaracas.ToUniversalTime());
        postulacion.AsignarEvaluador(EvaluadoraAsignadaId);

        var postulacionRepo = new PostulacionRepoEnMemoria();
        postulacionRepo.Postulaciones.Add(postulacion);
        var auditoria = new AuditoriaAccesoDenegadoStub();

        var handler = new ObtenerPostulacionDetalleHandler(
            postulacionRepo,
            auditoria,
            new RelojFijo(AhoraCaracas),
            NullLogger<ObtenerPostulacionDetalleHandler>.Instance);

        // E5: Evaluadora asignada ve datos socioeconómicos
        var dtoEvaluadora = await handler.Handle(
            new ObtenerPostulacionDetalleQuery(new ActorActual(EvaluadoraAsignadaId, "EVALUADOR"), postulacion.Id),
            CancellationToken.None);
        Assert.NotNull(dtoEvaluadora.CopiaPerfil.DatosSocioeconomicos);
        Assert.Equal(400m, dtoEvaluadora.CopiaPerfil.DatosSocioeconomicos!.IngresoFamiliar);

        // E5: Admin financiero NO ve datos socioeconómicos
        var dtoFinanciero = await handler.Handle(
            new ObtenerPostulacionDetalleQuery(new ActorActual(AdminFinancieroId, "ADMIN_FINANCIERO"), postulacion.Id),
            CancellationToken.None);
        Assert.Null(dtoFinanciero.CopiaPerfil.DatosSocioeconomicos);

        // E9: Evaluador NO asignado NO ve datos socioeconómicos y queda auditoría append-only
        var dtoNoAsignado = await handler.Handle(
            new ObtenerPostulacionDetalleQuery(new ActorActual(EvaluadorNoAsignadoId, "EVALUADOR"), postulacion.Id),
            CancellationToken.None);
        Assert.Null(dtoNoAsignado.CopiaPerfil.DatosSocioeconomicos);
        Assert.Single(auditoria.Entradas);
        Assert.Equal(EvaluadorNoAsignadoId, auditoria.Entradas[0].ActorUsuarioId);

        // E8: Aislamiento horizontal entre postulantes → 403 + auditoría append-only
        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(
                new ObtenerPostulacionDetalleQuery(new ActorActual(Postulante2Id, "POSTULANTE"), postulacion.Id),
                CancellationToken.None));
        Assert.Equal("ACCESO_DENEGADO_POSTULACION", ex.Codigo);
        Assert.Equal(2, auditoria.Entradas.Count);
        Assert.Equal(Postulante2Id, auditoria.Entradas[1].ActorUsuarioId);
    }

    [Fact]
    public async Task RetirarPostulacion_CancelacionConfirmacion_MantieneEstadoIntactoSinDecision_HU05_1_E3()
    {
        var postulante = CrearPostulanteCompleto(Postulante1Id);
        var ciclo = CrearCicloPublicado(ProgramaIngenieriaId);
        var postulacion = Postulacion.Crear(postulante, ciclo, AhoraCaracas.ToUniversalTime());
        postulacion.MarcarEnVerificacion();

        var postulacionRepo = new PostulacionRepoEnMemoria();
        postulacionRepo.Postulaciones.Add(postulacion);
        var unidadAtomica = new UnidadAtomicaStub();
        var auditoria = new AuditoriaAccesoDenegadoStub();

        var handler = new RetirarPostulacionHandler(
            postulacionRepo,
            unidadAtomica,
            auditoria,
            new RelojFijo(AhoraCaracas),
            NullLogger<RetirarPostulacionHandler>.Instance);

        var resultado = await handler.Handle(
            new RetirarPostulacionCommand(
                new ActorActual(Postulante1Id, "POSTULANTE"),
                postulacion.Id,
                Confirmado: false),
            CancellationToken.None);

        Assert.False(resultado.RetiroEjecutado);
        Assert.Equal(EstadoPostulacion.EnVerificacion, resultado.Estado);
        Assert.Equal(EstadoPostulacion.EnVerificacion, postulacion.Estado);
        Assert.Empty(unidadAtomica.Decisiones);
    }

    [Fact]
    public async Task RetirarPostulacion_ConConfirmacion_TransicionaARetiradaYRegistraDecision_HU05_1_E1()
    {
        var postulante = CrearPostulanteCompleto(Postulante1Id);
        var ciclo = CrearCicloPublicado(ProgramaIngenieriaId);
        var postulacion = Postulacion.Crear(postulante, ciclo, AhoraCaracas.ToUniversalTime());

        var postulacionRepo = new PostulacionRepoEnMemoria();
        postulacionRepo.Postulaciones.Add(postulacion);
        var unidadAtomica = new UnidadAtomicaStub();
        var auditoria = new AuditoriaAccesoDenegadoStub();

        var handler = new RetirarPostulacionHandler(
            postulacionRepo,
            unidadAtomica,
            auditoria,
            new RelojFijo(AhoraCaracas),
            NullLogger<RetirarPostulacionHandler>.Instance);

        var resultado = await handler.Handle(
            new RetirarPostulacionCommand(
                new ActorActual(Postulante1Id, "POSTULANTE"),
                postulacion.Id,
                Confirmado: true,
                Justificacion: "Acepté otra oportunidad académica."),
            CancellationToken.None);

        Assert.True(resultado.RetiroEjecutado);
        Assert.Equal(EstadoPostulacion.Retirada, resultado.Estado);
        Assert.Equal(MotivoRetiro.Voluntario, resultado.MotivoRetiro);
        Assert.NotNull(resultado.FechaRetiroUtc);
        Assert.Single(unidadAtomica.Decisiones);
        Assert.Equal(TipoDecision.RETIRO, unidadAtomica.Decisiones[0].Tipo);
        Assert.Equal(ProgramaIngenieriaId, unidadAtomica.Decisiones[0].ProgramaId);
        Assert.Equal(Postulante1Id, unidadAtomica.Decisiones[0].PropietarioUsuarioId);
    }

    [Fact]
    public async Task RetirarPostulacion_SobrePostulacionAjena_NiegaRegistraAuditoriaYConservaEstado_HU05_1_E7()
    {
        var postulante = CrearPostulanteCompleto(Postulante1Id);
        var ciclo = CrearCicloPublicado(ProgramaIngenieriaId);
        var postulacion = Postulacion.Crear(postulante, ciclo, AhoraCaracas.ToUniversalTime());

        var postulacionRepo = new PostulacionRepoEnMemoria();
        postulacionRepo.Postulaciones.Add(postulacion);
        var unidadAtomica = new UnidadAtomicaStub();
        var auditoria = new AuditoriaAccesoDenegadoStub();

        var handler = new RetirarPostulacionHandler(
            postulacionRepo,
            unidadAtomica,
            auditoria,
            new RelojFijo(AhoraCaracas),
            NullLogger<RetirarPostulacionHandler>.Instance);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(
                new RetirarPostulacionCommand(
                    new ActorActual(Postulante2Id, "POSTULANTE"),
                    postulacion.Id,
                    Confirmado: true),
                CancellationToken.None));

        Assert.Equal("ACCESO_DENEGADO_RETIRO", ex.Codigo);
        Assert.Equal(EstadoPostulacion.Recibida, postulacion.Estado);
        Assert.Single(auditoria.Entradas);
        Assert.Equal("RETIRAR", auditoria.Entradas[0].Accion);
        Assert.Empty(unidadAtomica.Decisiones);
    }

    [Fact]
    public async Task ListarRetirosPorCiclo_ConYSinResultados_RetornaHistorialOMensajeLiteral_HU05_1_E4_E5_E6()
    {
        var postulante = CrearPostulanteCompleto(Postulante1Id);
        var cicloConRetiros = CrearCicloPublicado(ProgramaIngenieriaId, "2026-1");
        var cicloSinRetiros = CrearCicloPublicado(ProgramaIngenieriaId, "2026-2");

        var postulacionRetirada = Postulacion.Crear(postulante, cicloConRetiros, AhoraCaracas.AddDays(-5).ToUniversalTime());
        postulacionRetirada.RetirarVoluntariamente(Postulante1Id, "Motivo personal", AhoraCaracas.AddDays(-2).ToUniversalTime());

        var cicloRepo = new CicloRepoEnMemoria();
        cicloRepo.Ciclos.AddRange([cicloConRetiros, cicloSinRetiros]);
        var postulacionRepo = new PostulacionRepoEnMemoria();
        postulacionRepo.Postulaciones.Add(postulacionRetirada);

        var handler = new ListarRetirosPorCicloHandler(cicloRepo, postulacionRepo);
        var coordinador = new ActorActual(CoordinadorId, "COORDINADOR", [ProgramaIngenieriaId]);

        var conRetiros = await handler.Handle(
            new ListarRetirosPorCicloQuery(coordinador, cicloConRetiros.Id),
            CancellationToken.None);
        Assert.Single(conRetiros.Retiros);
        Assert.Null(conRetiros.Mensaje);
        Assert.Equal(EstadoPostulacion.Retirada, conRetiros.Retiros[0].Estado);
        Assert.Equal(MotivoRetiro.Voluntario, conRetiros.Retiros[0].MotivoRetiro);
        Assert.NotNull(conRetiros.Retiros[0].FechaRetiroUtc);

        var sinRetiros = await handler.Handle(
            new ListarRetirosPorCicloQuery(coordinador, cicloSinRetiros.Id),
            CancellationToken.None);
        Assert.Empty(sinRetiros.Retiros);
        Assert.Equal("No hay postulaciones retiradas en este ciclo.", sinRetiros.Mensaje);
    }

    [Fact]
    public async Task ListarRetirosPorCiclo_NoCoordinadorConCicloInexistente_RetornaAccesoDenegadoAntesDeConsultarCiclo()
    {
        var cicloRepo = new CicloRepoEnMemoria();
        var postulacionRepo = new PostulacionRepoEnMemoria();
        var handler = new ListarRetirosPorCicloHandler(cicloRepo, postulacionRepo);

        var postulante = new ActorActual(Postulante1Id, "POSTULANTE");
        var cicloInexistenteId = Guid.NewGuid();

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(
                new ListarRetirosPorCicloQuery(postulante, cicloInexistenteId),
                CancellationToken.None));

        Assert.Equal("ACCESO_DENEGADO_CICLOS", ex.Codigo);
    }
}
