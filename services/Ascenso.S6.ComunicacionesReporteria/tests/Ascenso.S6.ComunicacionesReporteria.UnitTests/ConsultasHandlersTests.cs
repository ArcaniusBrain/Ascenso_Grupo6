using Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.Consultas;
using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Agregados;
using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Repositorios;
using Ascenso.S6.ComunicacionesReporteria.Domain.Servicios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Xunit;

namespace Ascenso.S6.ComunicacionesReporteria.UnitTests;

public sealed class ConsultasHandlersTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 16, 15, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task HU_32_1_Escenario_7_MultiplesPostulacionesYBecasPropias_OfreceTodasYAsociaElegida()
    {
        var luciaId = Guid.NewGuid();
        var prog1 = Guid.NewGuid();
        var prog2 = Guid.NewGuid();
        var prog3 = Guid.NewGuid();
        var beca1 = Guid.NewGuid();
        var beca2 = Guid.NewGuid();
        var post3 = Guid.NewGuid();

        var repo = new RepositorioConsultasMemoria();
        var refs = new ConsultaReferenciasMemoria(
        [
            new ReferenciaConsultaDto(TipoSujetoConsulta.BECA, beca1, luciaId, prog1, "Activa"),
            new ReferenciaConsultaDto(TipoSujetoConsulta.BECA, beca2, luciaId, prog2, "Activa"),
            new ReferenciaConsultaDto(TipoSujetoConsulta.POSTULACION, post3, luciaId, prog3, "Recibida")
        ]);
        var uow = new UnidadTrabajoMemoria();
        var notificador = new NotificadorTiempoRealMemoria();
        var reloj = new RelojFijoConsultas(Ahora);
        var actorLucia = new ActorSolicitudComunicaciones(luciaId, "BECARIO");

        var listarRefsHandler = new ListarReferenciasPropiasHandler(refs);
        var opciones = await listarRefsHandler.Handle(new ListarReferenciasPropiasQuery(actorLucia), CancellationToken.None);
        Assert.Equal(3, opciones.Count);

        var crearHandler = new CrearConsultaHandler(repo, refs, uow, notificador, reloj);
        var detalle = await crearHandler.Handle(
            new CrearConsultaCommand(
                actorLucia,
                "Consulta sobre nueva postulación",
                "¿Falta algún recaudo?",
                new SujetoConsultaDto(TipoSujetoConsulta.POSTULACION, post3)),
            CancellationToken.None);

        Assert.Equal(prog3, detalle.ProgramaId);
        Assert.NotNull(detalle.Sujeto);
        Assert.Equal(TipoSujetoConsulta.POSTULACION, detalle.Sujeto!.Tipo);
        Assert.Equal(post3, detalle.Sujeto.ReferenciaId);
        Assert.Equal(1, uow.Guardados);
        Assert.Single(notificador.Avisos);
        Assert.Equal("ConsultaCreada", notificador.Avisos[0].TipoEvento);
    }

    [Fact]
    public async Task HU_32_1_Escenario_4_ReferenciaAjena_RechazaCon403()
    {
        var mariaId = Guid.NewGuid();
        var jorgeId = Guid.NewGuid();
        var progIng = Guid.NewGuid();
        var postMaria = Guid.NewGuid();
        var postJorge = Guid.NewGuid();

        var repo = new RepositorioConsultasMemoria();
        var refs = new ConsultaReferenciasMemoria(
        [
            new ReferenciaConsultaDto(TipoSujetoConsulta.POSTULACION, postMaria, mariaId, progIng, "Recibida"),
            new ReferenciaConsultaDto(TipoSujetoConsulta.POSTULACION, postJorge, jorgeId, progIng, "Recibida")
        ]);
        var uow = new UnidadTrabajoMemoria();
        var notificador = new NotificadorTiempoRealMemoria();
        var crearHandler = new CrearConsultaHandler(repo, refs, uow, notificador, new RelojFijoConsultas(Ahora));
        var actorMaria = new ActorSolicitudComunicaciones(mariaId, "POSTULANTE");

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            crearHandler.Handle(
                new CrearConsultaCommand(
                    actorMaria,
                    "Intento ajeno",
                    "Quiero consultar sobre la postulación de Jorge",
                    new SujetoConsultaDto(TipoSujetoConsulta.POSTULACION, postJorge)),
                CancellationToken.None));

        Assert.Equal(PoliticaAccesoConsultas.CodigoAccesoDenegado, ex.Codigo);
        Assert.Equal(0, uow.Guardados);
        Assert.Empty(notificador.Avisos);
    }

    [Fact]
    public async Task R44_CrearConsultaSinSujeto_InfiereProgramaUnicoYCreaSujetoNulo()
    {
        var mariaId = Guid.NewGuid();
        var progIng = Guid.NewGuid();
        var repo = new RepositorioConsultasMemoria();
        var refs = new ConsultaReferenciasMemoria(
        [
            new ReferenciaConsultaDto(TipoSujetoConsulta.POSTULACION, Guid.NewGuid(), mariaId, progIng, "Recibida")
        ]);
        var uow = new UnidadTrabajoMemoria();
        var notificador = new NotificadorTiempoRealMemoria();
        var crearHandler = new CrearConsultaHandler(repo, refs, uow, notificador, new RelojFijoConsultas(Ahora));

        var detalle = await crearHandler.Handle(
            new CrearConsultaCommand(
                new ActorSolicitudComunicaciones(mariaId, "POSTULANTE"),
                "Horario de oficina",
                "¿En qué horario atienden consultas presenciales?",
                Sujeto: null),
            CancellationToken.None);

        Assert.Null(detalle.Sujeto);
        Assert.Equal(progIng, detalle.ProgramaId);
        Assert.Equal(EstadoConsulta.ABIERTA, detalle.Estado);
    }

    [Fact]
    public async Task HU_32_2_Escenarios_6_Y_8_ListarConsultas_FiltraPorProgramaYDevuelveListaVacia()
    {
        var mariaId = Guid.NewGuid();
        var carlaId = Guid.NewGuid();
        var progIng = Guid.NewGuid();
        var progSalud = Guid.NewGuid();

        var repo = new RepositorioConsultasMemoria();
        await repo.AgregarAsync(Consulta.Crear(
            mariaId, "POSTULANTE", progIng, "Ingeniería", "¿Cuándo salen resultados?", null, Ahora));

        var listarHandler = new ListarConsultasHandler(repo);

        // Carla coordina solo Becas Salud -> no ve la consulta de Ingeniería y recibe lista vacía (Escenarios 6 y 8)
        var bandejaCarla = await listarHandler.Handle(
            new ListarConsultasQuery(new ActorSolicitudComunicaciones(carlaId, "COORDINADOR", [progSalud])),
            CancellationToken.None);

        Assert.Empty(bandejaCarla.Items);
        Assert.Equal(0, bandejaCarla.Total);

        // Coordinador de Ingeniería sí ve la consulta
        var bandejaIng = await listarHandler.Handle(
            new ListarConsultasQuery(new ActorSolicitudComunicaciones(Guid.NewGuid(), "COORDINADOR", [progIng])),
            CancellationToken.None);

        Assert.Single(bandejaIng.Items);
        Assert.Equal(1, bandejaIng.Total);
    }

    [Fact]
    public async Task HU_32_2_Escenarios_1_2_Y_3_ResponderYCerrar_PersistenYNotificanTiempoReal()
    {
        var mariaId = Guid.NewGuid();
        var coordId = Guid.NewGuid();
        var progIng = Guid.NewGuid();

        var repo = new RepositorioConsultasMemoria();
        var consulta = Consulta.Crear(mariaId, "POSTULANTE", progIng, "Resultado", "¿Cuándo sabré?", null, Ahora);
        await repo.AgregarAsync(consulta);

        var uow = new UnidadTrabajoMemoria();
        var notificador = new NotificadorTiempoRealMemoria();
        var reloj = new RelojFijoConsultas(Ahora.AddMinutes(10));
        var actorCoord = new ActorSolicitudComunicaciones(coordId, "COORDINADOR", [progIng]);

        var responderHandler = new ResponderConsultaHandler(repo, uow, notificador, reloj);
        var respondida = await responderHandler.Handle(
            new ResponderConsultaCommand(actorCoord, consulta.Id, "Los resultados salen el lunes.", VersionEsperada: 1),
            CancellationToken.None);

        Assert.Equal(EstadoConsulta.RESPONDIDA, respondida.Estado);
        Assert.Equal(2, respondida.Version);
        Assert.Equal(2, respondida.Mensajes.Count);
        Assert.Equal(1, uow.Guardados);
        Assert.Single(notificador.Avisos);
        Assert.Equal("RespuestaRegistrada", notificador.Avisos[0].TipoEvento);
        Assert.Equal("Los resultados salen el lunes.", notificador.Avisos[0].Mensaje?.Texto);

        reloj.Avanzar(TimeSpan.FromMinutes(15));
        var cerrarHandler = new CerrarConsultaHandler(repo, uow, notificador, reloj);
        var cerrada = await cerrarHandler.Handle(
            new CerrarConsultaCommand(actorCoord, consulta.Id, VersionEsperada: 2),
            CancellationToken.None);

        Assert.Equal(EstadoConsulta.CERRADA, cerrada.Estado);
        Assert.Equal(3, cerrada.Version);
        Assert.NotNull(cerrada.CerradaEnUtc);
        Assert.Equal(2, uow.Guardados);
        Assert.Equal(2, notificador.Avisos.Count);
        Assert.Equal("ConsultaCerrada", notificador.Avisos[1].TipoEvento);
    }

    [Fact]
    public async Task HU_32_2_Escenario_7_ConflictoDeVersionEsperada_RechazaConConcurrenciaConflicto()
    {
        var mariaId = Guid.NewGuid();
        var coord1 = Guid.NewGuid();
        var coord2 = Guid.NewGuid();
        var progIng = Guid.NewGuid();

        var repo = new RepositorioConsultasMemoria();
        var consulta = Consulta.Crear(mariaId, "POSTULANTE", progIng, "Resultado", "¿Cuándo sabré?", null, Ahora);
        await repo.AgregarAsync(consulta);

        var uow = new UnidadTrabajoMemoria();
        var notificador = new NotificadorTiempoRealMemoria();
        var reloj = new RelojFijoConsultas(Ahora.AddMinutes(5));
        var responderHandler = new ResponderConsultaHandler(repo, uow, notificador, reloj);

        // Primer coordinador responde con VersionEsperada = 1 -> pasa a Version = 2
        await responderHandler.Handle(
            new ResponderConsultaCommand(
                new ActorSolicitudComunicaciones(coord1, "COORDINADOR", [progIng]),
                consulta.Id,
                "Primera respuesta",
                VersionEsperada: 1),
            CancellationToken.None);

        // Segundo coordinador intenta responder con versión obsoleta = 1 -> CONCURRENCIA_CONFLICTO (409)
        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            responderHandler.Handle(
                new ResponderConsultaCommand(
                    new ActorSolicitudComunicaciones(coord2, "COORDINADOR", [progIng]),
                    consulta.Id,
                    "Segunda respuesta concurrente",
                    VersionEsperada: 1),
                CancellationToken.None));

        Assert.Equal(Consulta.CodigoConcurrenciaConflicto, ex.Codigo);
        Assert.Equal(1, uow.Guardados);
        Assert.Single(notificador.Avisos);
    }

    private sealed class RepositorioConsultasMemoria : IRepositorioConsultas
    {
        private readonly List<Consulta> _items = [];

        public Task<Consulta?> ObtenerPorIdAsync(Guid consultaId, CancellationToken ct = default) =>
            Task.FromResult(_items.FirstOrDefault(c => c.Id == consultaId));

        public Task<(IReadOnlyList<Consulta> Items, int Total)> ListarPorAutorAsync(
            Guid autorUsuarioId, EstadoConsulta? estado, Guid? programaId, int pagina, int tamanoPagina, CancellationToken ct = default)
        {
            var q = _items.Where(c => c.AutorUsuarioId == autorUsuarioId);
            if (estado.HasValue) q = q.Where(c => c.Estado == estado.Value);
            if (programaId.HasValue) q = q.Where(c => c.ProgramaId == programaId.Value);
            var ordered = q.OrderByDescending(c => c.ActualizadaEnUtc).ToList();
            return Task.FromResult<(IReadOnlyList<Consulta>, int)>(
                (ordered.Skip((pagina - 1) * tamanoPagina).Take(tamanoPagina).ToList(), ordered.Count));
        }

        public Task<(IReadOnlyList<Consulta> Items, int Total)> ListarPorProgramasAsync(
            IReadOnlyCollection<Guid> programasAsignados, EstadoConsulta? estado, Guid? programaId, int pagina, int tamanoPagina, CancellationToken ct = default)
        {
            var q = _items.Where(c => programasAsignados.Contains(c.ProgramaId));
            if (estado.HasValue) q = q.Where(c => c.Estado == estado.Value);
            if (programaId.HasValue) q = q.Where(c => c.ProgramaId == programaId.Value);
            var ordered = q.OrderByDescending(c => c.ActualizadaEnUtc).ToList();
            return Task.FromResult<(IReadOnlyList<Consulta>, int)>(
                (ordered.Skip((pagina - 1) * tamanoPagina).Take(tamanoPagina).ToList(), ordered.Count));
        }

        public Task AgregarAsync(Consulta consulta, CancellationToken ct = default)
        {
            _items.Add(consulta);
            return Task.CompletedTask;
        }
    }

    private sealed class ConsultaReferenciasMemoria(IReadOnlyList<ReferenciaConsultaDto> refs) : IConsultaReferenciasConsultas
    {
        public Task<IReadOnlyList<ReferenciaConsultaDto>> ListarReferenciasPorUsuarioAsync(Guid usuarioId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<ReferenciaConsultaDto>>(refs.Where(r => r.TitularUsuarioId == usuarioId).ToList());

        public Task<ReferenciaConsultaDto?> ObtenerReferenciaAsync(TipoSujetoConsulta tipo, Guid referenciaId, CancellationToken ct = default) =>
            Task.FromResult(refs.FirstOrDefault(r => r.Tipo == tipo && r.ReferenciaId == referenciaId));
    }

    private sealed class UnidadTrabajoMemoria : IUnidadTrabajoComunicaciones
    {
        public int Guardados { get; private set; }
        public Task<int> GuardarCambiosAsync(CancellationToken ct = default)
        {
            Guardados++;
            return Task.FromResult(1);
        }
    }

    private sealed class NotificadorTiempoRealMemoria : INotificadorTiempoRealConsultas
    {
        public List<AvisoConsultaTiempoRealDto> Avisos { get; } = [];
        public Task NotificarConsultaCreadaAsync(AvisoConsultaTiempoRealDto aviso, CancellationToken ct = default) { Avisos.Add(aviso); return Task.CompletedTask; }
        public Task NotificarRespuestaRegistradaAsync(AvisoConsultaTiempoRealDto aviso, CancellationToken ct = default) { Avisos.Add(aviso); return Task.CompletedTask; }
        public Task NotificarConsultaCerradaAsync(AvisoConsultaTiempoRealDto aviso, CancellationToken ct = default) { Avisos.Add(aviso); return Task.CompletedTask; }
    }

    private sealed class RelojFijoConsultas(DateTimeOffset ahora) : IRelojNegocio
    {
        private DateTimeOffset _ahora = ahora;
        public DateTimeOffset AhoraUtc => _ahora;
        public DateTimeOffset AhoraCaracas => _ahora.ToOffset(TimeSpan.FromHours(-4));
        public DateOnly HoyCaracas => DateOnly.FromDateTime(AhoraCaracas.DateTime);
        public void Avanzar(TimeSpan delta) => _ahora = _ahora.Add(delta);
    }
}
