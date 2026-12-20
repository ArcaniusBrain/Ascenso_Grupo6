using Ascenso.S4.Becas.Application.CasosDeUso.Ofertas;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;
using Xunit;

namespace Ascenso.S4.Becas.UnitTests;

/// <summary>
/// «Mis ofertas» y bandeja del coordinador (mostrar-ofertas-compromiso-historial, design D4). Cada prueba nombra el
/// escenario de la spec delta de <c>ofertas</c> que cubre.
/// </summary>
public sealed class OfertasListadosTests
{
    private static readonly Guid Maria = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000011");
    private static readonly Guid Pedro = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000012");
    private static readonly Guid Carlos = Guid.Parse("c0000000-0000-0000-0000-000000000011");
    private static readonly Guid BecasIngenieria = Guid.Parse("bbbbbbbb-0000-0000-0000-000000000011");
    private static readonly Guid BecasSalud = Guid.Parse("bbbbbbbb-0000-0000-0000-000000000012");
    private static readonly Guid Universidad = Guid.Parse("dddddddd-0000-0000-0000-000000000011");

    private sealed class RelojPrueba(DateTimeOffset ahoraUtc) : IRelojNegocio
    {
        public DateTimeOffset AhoraUtc { get; set; } = ahoraUtc;
        public DateTimeOffset AhoraCaracas => RelojSistemaCaracas.ConvertirACaracas(AhoraUtc);
        public DateOnly HoyCaracas => DateOnly.FromDateTime(AhoraCaracas.DateTime);
    }

    private sealed class ConsultaEnMemoria : IConsultaListadosOfertas
    {
        public List<Oferta> Ofertas { get; } = [];
        public List<(PostulacionSeleccionadaDto Seleccion, string? Nombre, string? Cedula)> Selecciones { get; } = [];
        public Dictionary<Guid, string> Programas { get; } = new() { [BecasIngenieria] = "Becas Ingeniería" };

        public Task<IReadOnlyList<OfertaConProgramaLectura>> ListarPorPostulanteAsync(Guid postulanteId, CancellationToken ct = default)
        {
            IReadOnlyList<OfertaConProgramaLectura> lista = Ofertas
                .Where(o => o.PostulanteId == postulanteId)
                .Select(o => new OfertaConProgramaLectura(o, Programas.GetValueOrDefault(o.ProgramaId)))
                .ToList();
            return Task.FromResult(lista);
        }

        public Task<IReadOnlyList<PostulacionCandidataLectura>> ListarCandidatasPorProgramaAsync(Guid programaId, CancellationToken ct = default)
        {
            IReadOnlyList<PostulacionCandidataLectura> lista = Selecciones
                .Where(s => s.Seleccion.ProgramaId == programaId)
                .Select(s => new PostulacionCandidataLectura(
                    s.Seleccion,
                    s.Nombre,
                    s.Cedula,
                    Ofertas.Where(o => o.PostulacionId == s.Seleccion.PostulacionId).ToList()))
                .ToList();
            return Task.FromResult(lista);
        }
    }

    private static readonly DateTimeOffset El14DeOctubre = new(2026, 10, 14, 15, 0, 0, TimeSpan.FromHours(-4));

    private static Oferta CrearOferta(
        Guid postulanteId,
        Guid programaId,
        Guid? postulacionId = null,
        DateOnly? fechaLimite = null,
        EstadoOferta estado = EstadoOferta.Pendiente) =>
        new(
            Guid.NewGuid(),
            postulacionId ?? Guid.NewGuid(),
            postulanteId,
            programaId,
            Universidad,
            Guid.NewGuid(),
            Guid.NewGuid(),
            new CodigoPeriodo("2026-2"),
            new Dinero(1200m, "USD"),
            8,
            true,
            new CondicionesPermanencia(15m, 20, "Notas semestrales"),
            new FechaLimite(fechaLimite ?? new DateOnly(2026, 10, 15)),
            "ofertas/carta.pdf",
            estado);

    private static PostulacionSeleccionadaDto Seleccion(Guid postulanteId, Guid programaId, string estado = "EnEvaluacion") =>
        new(Guid.NewGuid(), postulanteId, programaId, Universidad, Guid.NewGuid(), "2026-2", estado);

    [Fact]
    public async Task Ofertas_PostulanteConUnaOfertaPendiente_LaVePendienteYPuedeAbrirla()
    {
        var consulta = new ConsultaEnMemoria();
        var oferta = CrearOferta(Maria, BecasIngenieria);
        consulta.Ofertas.Add(oferta);
        consulta.Ofertas.Add(CrearOferta(Pedro, BecasIngenieria));
        var handler = new ListarMisOfertasHandler(consulta, new RelojPrueba(El14DeOctubre));

        var mias = await handler.Handle(new ListarMisOfertasQuery(new ActorActual(Maria, "POSTULANTE")), CancellationToken.None);

        var fila = Assert.Single(mias);
        Assert.Equal(oferta.Id, fila.OfertaId);
        Assert.Equal("Becas Ingeniería", fila.NombrePrograma);
        Assert.Equal("Pendiente", fila.Estado);
        Assert.Equal(new DateOnly(2026, 10, 15), fila.FechaLimite);
        Assert.True(fila.PuedeResponder);
    }

    [Fact]
    public async Task Ofertas_PostulanteSinOfertas_NoVeOfertasDeOtrasPersonas()
    {
        var consulta = new ConsultaEnMemoria();
        consulta.Ofertas.Add(CrearOferta(Maria, BecasIngenieria));
        var handler = new ListarMisOfertasHandler(consulta, new RelojPrueba(El14DeOctubre));

        var mias = await handler.Handle(new ListarMisOfertasQuery(new ActorActual(Pedro, "POSTULANTE")), CancellationToken.None);

        Assert.Empty(mias);
    }

    [Fact]
    public async Task Ofertas_OfertaVencidaA_Las2359Utc4_SeVeExpiradaSinResponderYLasPendientesVanPrimero()
    {
        var consulta = new ConsultaEnMemoria();
        var vencida = CrearOferta(Maria, BecasIngenieria, fechaLimite: new DateOnly(2026, 10, 15));
        var vigente = CrearOferta(Maria, BecasSalud, fechaLimite: new DateOnly(2026, 10, 20));
        var rechazada = CrearOferta(Maria, BecasSalud, fechaLimite: new DateOnly(2026, 10, 30), estado: EstadoOferta.Rechazada);
        consulta.Ofertas.AddRange([vencida, rechazada, vigente]);
        // 16/10/2026 00:01 en UTC-4: la del 15/10 venció aunque la tarea de expiración no la haya procesado.
        var handler = new ListarMisOfertasHandler(consulta, new RelojPrueba(new DateTimeOffset(2026, 10, 16, 0, 1, 0, TimeSpan.FromHours(-4))));

        var mias = await handler.Handle(new ListarMisOfertasQuery(new ActorActual(Maria, "BECARIO")), CancellationToken.None);

        Assert.Equal([vigente.Id, rechazada.Id, vencida.Id], mias.Select(o => o.OfertaId));
        Assert.Equal("Expirada", mias[2].Estado);
        Assert.False(mias[2].PuedeResponder);
        Assert.Null(mias[1].NombrePrograma);
    }

    [Fact]
    public async Task Ofertas_CoordinadorPideMisOfertas_RecibeAccesoDenegado()
    {
        var handler = new ListarMisOfertasHandler(new ConsultaEnMemoria(), new RelojPrueba(El14DeOctubre));

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(new ListarMisOfertasQuery(new ActorActual(Carlos, "COORDINADOR", [BecasIngenieria])), CancellationToken.None));

        Assert.Equal("ACCESO_DENEGADO_OFERTA", ex.Codigo);
    }

    [Fact]
    public async Task Candidatas_CoordinadorVeLasPostulacionesSeleccionadasDeSuPrograma()
    {
        var consulta = new ConsultaEnMemoria();
        var sel = Seleccion(Maria, BecasIngenieria);
        consulta.Selecciones.Add((sel, "María Gómez", "V-12345678"));
        consulta.Selecciones.Add((Seleccion(Pedro, BecasSalud), "Pedro Pérez", "V-2"));
        var handler = new ListarPostulacionesCandidatasHandler(consulta, new RelojPrueba(El14DeOctubre));

        var filas = await handler.Handle(
            new ListarPostulacionesCandidatasQuery(new ActorActual(Carlos, "COORDINADOR", [BecasIngenieria]), BecasIngenieria),
            CancellationToken.None);

        var fila = Assert.Single(filas);
        Assert.Equal(sel.PostulacionId, fila.PostulacionId);
        Assert.Equal("María Gómez", fila.NombrePostulante);
        Assert.Equal("V-12345678", fila.Cedula);
        Assert.Null(fila.Oferta);
        Assert.True(fila.PuedeGenerarOferta);
    }

    [Fact]
    public async Task Candidatas_UnaPostulacionConOfertaPendiente_NoOfreceGenerarOtra()
    {
        var consulta = new ConsultaEnMemoria();
        var sel = Seleccion(Maria, BecasIngenieria);
        consulta.Selecciones.Add((sel, null, null));
        var rechazadaAntes = CrearOferta(Maria, BecasIngenieria, sel.PostulacionId, new DateOnly(2026, 10, 30), EstadoOferta.Rechazada);
        var pendiente = CrearOferta(Maria, BecasIngenieria, sel.PostulacionId, new DateOnly(2026, 10, 15));
        consulta.Ofertas.AddRange([rechazadaAntes, pendiente]);
        var handler = new ListarPostulacionesCandidatasHandler(consulta, new RelojPrueba(El14DeOctubre));

        var fila = Assert.Single(await handler.Handle(
            new ListarPostulacionesCandidatasQuery(new ActorActual(Carlos, "COORDINADOR", [BecasIngenieria]), BecasIngenieria),
            CancellationToken.None));

        Assert.Equal(pendiente.Id, fila.Oferta!.OfertaId);
        Assert.Equal("Pendiente", fila.Oferta.Estado);
        Assert.Equal(new DateOnly(2026, 10, 15), fila.Oferta.FechaLimite);
        Assert.False(fila.PuedeGenerarOferta);
        // Persona sin proyectar (H9): nombre y cédula nulos.
        Assert.Null(fila.NombrePostulante);
        Assert.Null(fila.Cedula);
    }

    [Fact]
    public async Task Candidatas_LaOfertaExpiradaApareceComoExpirada()
    {
        var consulta = new ConsultaEnMemoria();
        var sel = Seleccion(Maria, BecasIngenieria);
        consulta.Selecciones.Add((sel, "María Gómez", "V-1"));
        var expirada = CrearOferta(Maria, BecasIngenieria, sel.PostulacionId, new DateOnly(2026, 10, 15), EstadoOferta.Expirada);
        consulta.Ofertas.Add(expirada);
        var handler = new ListarPostulacionesCandidatasHandler(
            consulta, new RelojPrueba(new DateTimeOffset(2026, 10, 16, 9, 0, 0, TimeSpan.FromHours(-4))));

        var fila = Assert.Single(await handler.Handle(
            new ListarPostulacionesCandidatasQuery(new ActorActual(Carlos, "COORDINADOR", [BecasIngenieria]), BecasIngenieria),
            CancellationToken.None));

        Assert.Equal("Expirada", fila.Oferta!.Estado);
        Assert.True(fila.PuedeGenerarOferta);
    }

    [Fact]
    public async Task Candidatas_PendienteVencidaSinProcesar_SeVeExpiradaPeroNoOfreceGenerarHastaQueExpire()
    {
        var consulta = new ConsultaEnMemoria();
        var sel = Seleccion(Maria, BecasIngenieria);
        consulta.Selecciones.Add((sel, "María Gómez", "V-1"));
        consulta.Ofertas.Add(CrearOferta(Maria, BecasIngenieria, sel.PostulacionId, new DateOnly(2026, 10, 15)));
        var handler = new ListarPostulacionesCandidatasHandler(
            consulta, new RelojPrueba(new DateTimeOffset(2026, 10, 16, 9, 0, 0, TimeSpan.FromHours(-4))));

        var fila = Assert.Single(await handler.Handle(
            new ListarPostulacionesCandidatasQuery(new ActorActual(Carlos, "COORDINADOR", [BecasIngenieria]), BecasIngenieria),
            CancellationToken.None));

        Assert.Equal("Expirada", fila.Oferta!.Estado);
        // La emisión rechazaría «Esta postulación ya tiene una oferta pendiente.» mientras la tarea no la expire.
        Assert.False(fila.PuedeGenerarOferta);
    }

    [Fact]
    public async Task Candidatas_PostulacionRetiradaOAceptada_NoOfreceGenerarOferta()
    {
        var consulta = new ConsultaEnMemoria();
        var retirada = Seleccion(Pedro, BecasIngenieria, "Retirada");
        var aceptada = Seleccion(Maria, BecasIngenieria);
        consulta.Selecciones.Add((retirada, "Pedro Pérez", "V-2"));
        consulta.Selecciones.Add((aceptada, "María Gómez", "V-1"));
        consulta.Ofertas.Add(CrearOferta(Maria, BecasIngenieria, aceptada.PostulacionId, estado: EstadoOferta.Aceptada));
        var handler = new ListarPostulacionesCandidatasHandler(consulta, new RelojPrueba(El14DeOctubre));

        var filas = await handler.Handle(
            new ListarPostulacionesCandidatasQuery(new ActorActual(Carlos, "COORDINADOR", [BecasIngenieria]), BecasIngenieria),
            CancellationToken.None);

        Assert.Equal(["María Gómez", "Pedro Pérez"], filas.Select(f => f.NombrePostulante));
        Assert.All(filas, f => Assert.False(f.PuedeGenerarOferta));
        Assert.Equal("Aceptada", filas[0].Oferta!.Estado);
    }

    [Fact]
    public async Task Candidatas_CoordinadorDeOtroPrograma_RecibeElLiteralYNingunaPostulacion()
    {
        var consulta = new ConsultaEnMemoria();
        consulta.Selecciones.Add((Seleccion(Maria, BecasIngenieria), "María Gómez", "V-1"));
        var handler = new ListarPostulacionesCandidatasHandler(consulta, new RelojPrueba(El14DeOctubre));

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => handler.Handle(
            new ListarPostulacionesCandidatasQuery(new ActorActual(Carlos, "COORDINADOR", [BecasSalud]), BecasIngenieria),
            CancellationToken.None));

        Assert.Equal("PROGRAMA_NO_ASIGNADO", ex.Codigo);
        Assert.Equal("No tienes permiso para gestionar este programa.", ex.Message);
    }

    [Fact]
    public async Task Candidatas_OtroRol_RecibeAccesoDenegado()
    {
        var handler = new ListarPostulacionesCandidatasHandler(new ConsultaEnMemoria(), new RelojPrueba(El14DeOctubre));

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => handler.Handle(
            new ListarPostulacionesCandidatasQuery(new ActorActual(Maria, "POSTULANTE"), BecasIngenieria),
            CancellationToken.None));

        Assert.Equal("ACCESO_DENEGADO_OFERTA", ex.Codigo);
    }
}
