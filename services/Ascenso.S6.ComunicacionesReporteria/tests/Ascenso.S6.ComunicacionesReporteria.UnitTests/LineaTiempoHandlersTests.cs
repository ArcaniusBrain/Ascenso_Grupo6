using Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.LineaTiempo;
using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Servicios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Xunit;

namespace Ascenso.S6.ComunicacionesReporteria.UnitTests;

/// <summary>
/// Casos de uso de consulta de la línea de tiempo (RF-28, HU-28.1) con dobles de los puertos.
/// </summary>
public sealed class LineaTiempoHandlersTests
{
    private static readonly DateTimeOffset Base = new(2026, 9, 1, 12, 0, 0, TimeSpan.Zero);
    private readonly ConsultaLineaTiempoEnMemoria _consulta = new();
    private readonly RelojFijo _reloj = new(Base.AddDays(400));

    [Fact]
    public async Task Escenario_Beca_Recien_Otorgada_Devuelve_Solo_El_Otorgamiento()
    {
        var programa = Guid.NewGuid();
        var becaAna = _consulta.AgregarBeca(programa, Guid.NewGuid(), Base);
        _consulta.AgregarEvento(LineaTiempoBecaDominioTests.Evento(becaAna, "OFERTA_ACEPTADA", Base));

        var respuesta = await new ObtenerLineaTiempoBecaHandler(_consulta)
            .Handle(new ObtenerLineaTiempoBecaQuery(Coordinador(programa), becaAna, null, null), default);

        var evento = Assert.Single(respuesta.Eventos);
        Assert.Equal("Otorgamiento", evento.Etiqueta);
        Assert.Equal(1, respuesta.Total);
        Assert.Equal(50, respuesta.TamanoPagina);
    }

    [Fact]
    public async Task Escenario_Linea_De_Tiempo_Propia_Devuelve_Cuatro_Eventos_En_Orden()
    {
        var pedro = Guid.NewGuid();
        var beca = _consulta.AgregarBeca(Guid.NewGuid(), pedro, Base);
        _consulta.AgregarEvento(LineaTiempoBecaDominioTests.Evento(beca, "SUSPENSION", Base.AddDays(50)));
        _consulta.AgregarEvento(LineaTiempoBecaDominioTests.Evento(beca, "OFERTA_ACEPTADA", Base));
        _consulta.AgregarEvento(LineaTiempoBecaDominioTests.Evento(beca, "PAGO_CONFIRMADO", Base.AddDays(30)));
        _consulta.AgregarEvento(LineaTiempoBecaDominioTests.Evento(beca, "PAGO_CONFIRMADO", Base.AddDays(10)));

        var respuesta = await new ObtenerLineaTiempoBecaHandler(_consulta)
            .Handle(new ObtenerLineaTiempoBecaQuery(Becario(pedro), beca, 1, 50), default);

        Assert.Equal(4, respuesta.Eventos.Count);
        Assert.Equal(
            new[] { "OFERTA_ACEPTADA", "PAGO_CONFIRMADO", "PAGO_CONFIRMADO", "SUSPENSION" },
            respuesta.Eventos.Select(e => e.Tipo));
        Assert.True(respuesta.Eventos.Zip(respuesta.Eventos.Skip(1)).All(p => p.First.OcurridoEn <= p.Second.OcurridoEn));
    }

    [Fact]
    public async Task Orden_Por_Defecto_Es_Ascendente_Y_Desc_Trae_Los_Ultimos_Primero()
    {
        // mostrar-linea-tiempo D3: la sección de «Mi beca» pide orden=desc&tamanoPagina=4.
        var pedro = Guid.NewGuid();
        var beca = _consulta.AgregarBeca(Guid.NewGuid(), pedro, Base);
        string[] tipos = ["OFERTA_ACEPTADA", "PAGO_CONFIRMADO", "PAGO_CONFIRMADO", "REPORTE_ACADEMICO", "SUSPENSION", "PAGO_CONFIRMADO"];
        for (var i = 0; i < tipos.Length; i++)
        {
            _consulta.AgregarEvento(LineaTiempoBecaDominioTests.Evento(beca, tipos[i], Base.AddDays(i * 10)));
        }

        var handler = new ObtenerLineaTiempoBecaHandler(_consulta);
        var porDefecto = await handler.Handle(new ObtenerLineaTiempoBecaQuery(Becario(pedro), beca, null, null), default);
        var asc = await handler.Handle(new ObtenerLineaTiempoBecaQuery(Becario(pedro), beca, null, null, "asc"), default);
        var desc = await handler.Handle(new ObtenerLineaTiempoBecaQuery(Becario(pedro), beca, 1, 4, "desc"), default);

        Assert.Equal(tipos, porDefecto.Eventos.Select(e => e.Tipo));
        Assert.Equal(tipos, asc.Eventos.Select(e => e.Tipo));
        Assert.Equal(new[] { "PAGO_CONFIRMADO", "SUSPENSION", "REPORTE_ACADEMICO", "PAGO_CONFIRMADO" }, desc.Eventos.Select(e => e.Tipo));
        Assert.True(desc.Eventos.Zip(desc.Eventos.Skip(1)).All(p => p.First.OcurridoEn >= p.Second.OcurridoEn));
        Assert.Equal(6, desc.Total);
    }

    [Theory]
    [InlineData("x")]
    [InlineData("descendente")]
    public async Task Orden_Distinto_De_Asc_O_Desc_Da_Error_De_Validacion(string orden)
    {
        var pedro = Guid.NewGuid();
        var beca = _consulta.AgregarBeca(Guid.NewGuid(), pedro, Base);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => new ObtenerLineaTiempoBecaHandler(_consulta)
            .Handle(new ObtenerLineaTiempoBecaQuery(Becario(pedro), beca, null, null, orden), default));

        Assert.Equal(PaginacionLineaTiempo.CodigoPaginacionInvalida, ex.Codigo);
        Assert.Equal("El orden debe ser asc o desc.", ex.Message);
    }

    [Fact]
    public async Task Beca_Ajena_Da_No_Encontrado()
    {
        var beca = _consulta.AgregarBeca(Guid.NewGuid(), Guid.NewGuid(), Base);
        _consulta.AgregarEvento(LineaTiempoBecaDominioTests.Evento(beca, "OFERTA_ACEPTADA", Base));

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => new ObtenerLineaTiempoBecaHandler(_consulta)
            .Handle(new ObtenerLineaTiempoBecaQuery(Becario(Guid.NewGuid()), beca, null, null), default));

        Assert.Equal(PoliticaAccesoLineaTiempo.CodigoNoEncontrada, ex.Codigo);
        Assert.Equal(PoliticaAccesoLineaTiempo.MensajeNoEncontrada, ex.Message);
    }

    [Fact]
    public async Task Evento_De_Beca_Ajena_Da_No_Encontrado()
    {
        var programa = Guid.NewGuid();
        var beca = _consulta.AgregarBeca(programa, Guid.NewGuid(), Base);
        var evento = LineaTiempoBecaDominioTests.Evento(beca, "SUSPENSION", Base);
        _consulta.AgregarEvento(evento);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => new ObtenerEventoLineaTiempoHandler(_consulta)
            .Handle(new ObtenerEventoLineaTiempoQuery(Coordinador(Guid.NewGuid()), beca, evento.RegistroDecisionId), default));

        Assert.Equal(PoliticaAccesoLineaTiempo.CodigoNoEncontrada, ex.Codigo);

        var visible = await new ObtenerEventoLineaTiempoHandler(_consulta)
            .Handle(new ObtenerEventoLineaTiempoQuery(Coordinador(programa), beca, evento.RegistroDecisionId), default);
        Assert.Equal(evento.RegistroDecisionId, visible.Evento.EventoId);
        // actualizadoEnUtc es la última proyección de la beca, no la hora de la consulta (v1.3 §7.2).
        Assert.NotEqual(_reloj.AhoraUtc, visible.ActualizadoEnUtc);
    }

    [Theory]
    [InlineData(0, 50)]
    [InlineData(1, 0)]
    [InlineData(1, 201)]
    public async Task Paginacion_Fuera_De_Rango_Da_Error_De_Validacion(int pagina, int tamano)
    {
        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => new ListarBecasConsultablesHandler(_consulta, _reloj)
            .Handle(new ListarBecasConsultablesQuery(Becario(Guid.NewGuid()), null, pagina, tamano), default));

        Assert.Equal(PaginacionLineaTiempo.CodigoPaginacionInvalida, ex.Codigo);
    }

    [Fact]
    public async Task Rol_No_Habilitado_Da_Acceso_Denegado()
    {
        var actor = new ActorSolicitudComunicaciones(Guid.NewGuid(), "DIRECCION");

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => new ListarBecasConsultablesHandler(_consulta, _reloj)
            .Handle(new ListarBecasConsultablesQuery(actor, null, null, null), default));

        Assert.Equal(PoliticaAccesoLineaTiempo.CodigoAccesoDenegado, ex.Codigo);
    }

    [Fact]
    public async Task Escenario_Becario_Con_Mas_De_Una_Beca_La_Lista_Trae_Sus_Dos_Becas()
    {
        var pedro = Guid.NewGuid();
        var ingenieria = _consulta.AgregarBeca(Guid.NewGuid(), pedro, Base);
        var salud = _consulta.AgregarBeca(Guid.NewGuid(), pedro, Base.AddDays(1));
        _consulta.AgregarBeca(Guid.NewGuid(), Guid.NewGuid(), Base);

        var respuesta = await new ListarBecasConsultablesHandler(_consulta, _reloj)
            .Handle(new ListarBecasConsultablesQuery(Becario(pedro), null, null, null), default);

        Assert.Equal(2, respuesta.Total);
        Assert.Equal(new[] { ingenieria, salud }.Order(), respuesta.Items.Select(i => i.BecaId).Order());
        Assert.All(respuesta.Items, i => Assert.Equal(TimeSpan.FromHours(-4), i.OtorgadaEn!.Value.Offset));
    }

    private static ActorSolicitudComunicaciones Becario(Guid usuarioId) => new(usuarioId, "BECARIO");

    private static ActorSolicitudComunicaciones Coordinador(Guid programa) =>
        new(Guid.NewGuid(), "COORDINADOR", [programa]);

    [Fact]
    public async Task Lista_De_Becas_ActualizadoEnUtc_Es_La_Ultima_Proyeccion_No_La_Hora_De_Consulta()
    {
        var pedro = Guid.NewGuid();
        var programa = Guid.NewGuid();
        _consulta.AgregarBeca(programa, pedro, Base);
        _consulta.AgregarBeca(programa, pedro, Base.AddDays(3));

        var respuesta = await new ListarBecasConsultablesHandler(_consulta, _reloj)
            .Handle(new ListarBecasConsultablesQuery(Becario(pedro), null, null, null), default);

        Assert.Equal(Base.AddDays(3), respuesta.ActualizadoEnUtc);
        Assert.NotEqual(_reloj.AhoraUtc, respuesta.ActualizadoEnUtc);
    }

    [Fact]
    public async Task Lista_Vacia_ActualizadoEnUtc_Es_La_Hora_De_Consulta()
    {
        var respuesta = await new ListarBecasConsultablesHandler(_consulta, _reloj)
            .Handle(new ListarBecasConsultablesQuery(Becario(Guid.NewGuid()), null, null, null), default);

        Assert.Equal(_reloj.AhoraUtc, respuesta.ActualizadoEnUtc);
    }

    private sealed class RelojFijo(DateTimeOffset ahora) : IRelojNegocio
    {
        public DateTimeOffset AhoraUtc => ahora;
        public DateTimeOffset AhoraCaracas => RelojSistemaCaracas.ConvertirACaracas(ahora);
        public DateOnly HoyCaracas => DateOnly.FromDateTime(AhoraCaracas.DateTime);
    }

    /// <summary>Doble del puerto de lectura que aplica la misma regla de alcance del dominio.</summary>
    private sealed class ConsultaLineaTiempoEnMemoria : IConsultaLineaTiempo
    {
        private readonly List<CabeceraLineaTiempoBeca> _cabeceras = [];
        private readonly List<EventoLineaTiempo> _eventos = [];

        public Guid AgregarBeca(Guid programa, Guid titular, DateTimeOffset otorgada)
        {
            var cabecera = new CabeceraLineaTiempoBeca(Guid.NewGuid(), programa, titular, otorgada, otorgada);
            _cabeceras.Add(cabecera);
            return cabecera.BecaId;
        }

        public void AgregarEvento(EventoLineaTiempo evento) => _eventos.Add(evento);

        public Task<PaginaResultados<BecaConsultableLineaTiempo>> ListarBecasAsync(
            AlcanceLineaTiempo alcance, Guid? programaId, int pagina, int tamanoPagina, CancellationToken ct = default)
        {
            var visibles = _cabeceras
                .Where(c => PoliticaAccesoLineaTiempo.PuedeVer(alcance, c))
                .Where(c => programaId is null || c.ProgramaId == programaId)
                .ToArray();
            var items = visibles
                .Skip((pagina - 1) * tamanoPagina)
                .Take(tamanoPagina)
                .Select(c => new BecaConsultableLineaTiempo(
                    c.BecaId, c.ProgramaId, c.OtorgadaEnUtc, null, _eventos.Count(e => e.BecaId == c.BecaId)))
                .ToArray();
            DateTimeOffset? ultima = visibles.Length == 0 ? null : visibles.Max(c => c.ActualizadoEnUtc);
            return Task.FromResult(new PaginaResultados<BecaConsultableLineaTiempo>(items, visibles.Length, ultima));
        }

        public Task<PaginaLineaTiempoBeca?> ObtenerLineaTiempoAsync(
            AlcanceLineaTiempo alcance, Guid becaId, int pagina, int tamanoPagina, bool descendente = false, CancellationToken ct = default)
        {
            var cabecera = Visible(alcance, becaId);
            if (cabecera is null)
            {
                return Task.FromResult<PaginaLineaTiempoBeca?>(null);
            }

            var eventos = OrdenLineaTiempo.Ordenar(_eventos.Where(e => e.BecaId == becaId), descendente);
            var pag = eventos.Skip((pagina - 1) * tamanoPagina).Take(tamanoPagina).ToArray();
            return Task.FromResult<PaginaLineaTiempoBeca?>(new PaginaLineaTiempoBeca(cabecera, pag, eventos.Count));
        }

        public Task<EventoLineaTiempoVisible?> ObtenerEventoAsync(
            AlcanceLineaTiempo alcance, Guid becaId, Guid eventoId, CancellationToken ct = default)
        {
            var cabecera = Visible(alcance, becaId);
            var evento = cabecera is null
                ? null
                : _eventos.FirstOrDefault(e => e.BecaId == becaId && e.RegistroDecisionId == eventoId);
            return Task.FromResult(evento is null ? null : new EventoLineaTiempoVisible(evento, cabecera!.ActualizadoEnUtc));
        }

        private CabeceraLineaTiempoBeca? Visible(AlcanceLineaTiempo alcance, Guid becaId) =>
            _cabeceras.FirstOrDefault(c => c.BecaId == becaId && PoliticaAccesoLineaTiempo.PuedeVer(alcance, c));
    }
}
