using Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Postulantes;
using Ascenso.S3.PostulacionEvaluacion.Application.Puertos;
using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;
using Ascenso.S3.PostulacionEvaluacion.Domain.Repositorios;
using Ascenso.S3.PostulacionEvaluacion.Domain.ValueObjects;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;
using Xunit;

namespace Ascenso.S3.PostulacionEvaluacion.UnitTests;

public sealed class PostulantesHandlersTests
{
    private static readonly Guid Postulante1Id = Guid.Parse("31111111-1111-4111-8111-111111111101");
    private static readonly Guid Postulante2Id = Guid.Parse("31111111-1111-4111-8111-111111111102");
    private static readonly Guid UniversidadAliadaId = Guid.Parse("22222222-2222-4222-8222-222222222201");
    private static readonly Guid UniversidadNoAliadaId = Guid.Parse("22222222-2222-4222-8222-222222222299");
    private static readonly DateTimeOffset AhoraCaracas = new(2026, 9, 15, 10, 0, 0, TimeSpan.FromHours(-4));

    private sealed class PostulanteRepoEnMemoria : IPostulanteRepository
    {
        public List<Postulante> Postulantes { get; } = [];
        public int Guardados { get; private set; }

        public Task<Postulante?> ObtenerPorIdAsync(Guid postulanteId, CancellationToken ct = default)
            => Task.FromResult(Postulantes.FirstOrDefault(p => p.Id == postulanteId));

        public Task<Postulante?> ObtenerPorCedulaAsync(string cedulaNormalizada, CancellationToken ct = default)
            => Task.FromResult(Postulantes.FirstOrDefault(p =>
                string.Equals(p.Cedula.Numero, cedulaNormalizada, StringComparison.OrdinalIgnoreCase)));

        public Task<bool> ExisteCedulaAsync(
            string cedulaNormalizada,
            Guid? excluirPostulanteId = null,
            CancellationToken ct = default)
            => Task.FromResult(Postulantes.Any(p =>
                string.Equals(p.Cedula.Numero, cedulaNormalizada, StringComparison.OrdinalIgnoreCase) &&
                (!excluirPostulanteId.HasValue || p.Id != excluirPostulanteId.Value)));

        public Task AgregarAsync(Postulante postulante, CancellationToken ct = default)
        {
            Postulantes.Add(postulante);
            return Task.CompletedTask;
        }

        public Task<int> GuardarCambiosAsync(CancellationToken ct = default)
        {
            Guardados++;
            return Task.FromResult(1);
        }
    }

    private sealed class CatalogoS2Stub : IConsultorCatalogoS2
    {
        public Dictionary<Guid, ResumenUniversidadS2> Universidades { get; } = new()
        {
            [UniversidadAliadaId] = new ResumenUniversidadS2(
                UniversidadAliadaId,
                "Universidad A",
                Activa: true,
                CarrerasHabilitadas: ["Ingeniería Civil"],
                CostoMatriculaVigente: 2500m,
                MonedaMatricula: "USD")
        };

        public Task<bool> PeriodoExisteAsync(string codigoPeriodo, CancellationToken ct = default)
            => Task.FromResult(true);

        public Task<bool> ProgramaExisteAsync(Guid programaId, CancellationToken ct = default)
            => Task.FromResult(true);

        public Task<DateOnly?> ObtenerInicioInscripcionesUniversidadAsync(
            Guid universidadId,
            string codigoPeriodo,
            CancellationToken ct = default)
            => Task.FromResult<DateOnly?>(null);

        public Task<ResumenProgramaS2?> ObtenerProgramaAsync(Guid programaId, CancellationToken ct = default)
            => Task.FromResult<ResumenProgramaS2?>(null);

        public Task<ResumenUniversidadS2?> ObtenerUniversidadAliadaAsync(
            Guid universidadId,
            string codigoPeriodo,
            CancellationToken ct = default)
            => Task.FromResult(Universidades.TryGetValue(universidadId, out var u) ? u : null);
    }

    private sealed class RelojFijo(DateTimeOffset ahoraCaracas) : IRelojNegocio
    {
        public DateTimeOffset AhoraCaracas { get; } = ahoraCaracas;
        public DateTimeOffset AhoraUtc => AhoraCaracas.ToUniversalTime();
        public DateOnly HoyCaracas => DateOnly.FromDateTime(AhoraCaracas.DateTime);
    }

    private static Postulante CrearPostulanteRegistrado(Guid id, string cedula = "V-12345678")
        => Postulante.CrearDesdeRegistro(
            id,
            new Cedula(cedula),
            new Contacto("estudiante@ucab.edu.ve", "+58 412 5551234"),
            AhoraCaracas.ToUniversalTime());

    [Fact]
    public async Task ObtenerMiPerfil_CuandoAunNoExistePostulante_RetornaCompletandoRegistro_ADR30()
    {
        var repo = new PostulanteRepoEnMemoria();
        var handler = new ObtenerMiPerfilHandler(repo);

        var dto = await handler.Handle(
            new ObtenerMiPerfilQuery(new ActorActual(Postulante1Id, "POSTULANTE")),
            CancellationToken.None);

        Assert.Equal("COMPLETANDO_REGISTRO", dto.EstadoRegistro);
        Assert.Equal(Postulante1Id, dto.UsuarioId);
        Assert.False(dto.SeccionesCompletas);
    }

    [Fact]
    public async Task ActualizarMiPerfil_CompletarAmbasSeccionesConUniversidadAliada_MarcaCompletas_HU01_1_E2()
    {
        var repo = new PostulanteRepoEnMemoria();
        repo.Postulantes.Add(CrearPostulanteRegistrado(Postulante1Id));

        var handler = new ActualizarMiPerfilHandler(repo, new CatalogoS2Stub(), new RelojFijo(AhoraCaracas));

        var dto = await handler.Handle(
            new ActualizarMiPerfilCommand(
                Actor: new ActorActual(Postulante1Id, "POSTULANTE"),
                UniversidadId: UniversidadAliadaId,
                Condicion: CondicionMatricula.Matriculado,
                Carrera: "Ingeniería Civil",
                PeriodoActual: "2026-2",
                IngresoFamiliar: 400m,
                MonedaIngreso: "USD",
                ComposicionFamiliar: 4),
            CancellationToken.None);

        Assert.Equal("ACTIVO", dto.EstadoRegistro);
        Assert.True(dto.SeccionPersonalAcademicaCompleta);
        Assert.True(dto.SeccionSocioeconomicaCompleta);
        Assert.True(dto.SeccionesCompletas);
        Assert.Empty(dto.CamposFaltantes);
        Assert.Equal(1, repo.Guardados);
    }

    [Fact]
    public async Task ActualizarMiPerfil_GuardadoParcialSinCarrera_ConservaDatosYReportaFaltaCompletarCarrera_HU01_1_E3_E13()
    {
        var repo = new PostulanteRepoEnMemoria();
        repo.Postulantes.Add(CrearPostulanteRegistrado(Postulante1Id));

        var handler = new ActualizarMiPerfilHandler(repo, new CatalogoS2Stub(), new RelojFijo(AhoraCaracas));

        var dto = await handler.Handle(
            new ActualizarMiPerfilCommand(
                Actor: new ActorActual(Postulante1Id, "POSTULANTE"),
                UniversidadId: UniversidadAliadaId,
                Condicion: CondicionMatricula.Matriculado,
                Carrera: null,
                PeriodoActual: "2026-2"),
            CancellationToken.None);

        Assert.False(dto.SeccionPersonalAcademicaCompleta);
        Assert.Equal("Falta completar: carrera.", dto.MensajeFaltantesPersonalAcademica);
        Assert.Equal(UniversidadAliadaId, dto.UniversidadId);
        Assert.Equal("2026-2", dto.PeriodoActual);
    }

    [Fact]
    public async Task ActualizarMiPerfil_UniversidadNoAliada_RechazaConMensajeLiteral_HU01_1_E4()
    {
        var repo = new PostulanteRepoEnMemoria();
        repo.Postulantes.Add(CrearPostulanteRegistrado(Postulante1Id));

        var handler = new ActualizarMiPerfilHandler(repo, new CatalogoS2Stub(), new RelojFijo(AhoraCaracas));

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(
                new ActualizarMiPerfilCommand(
                    Actor: new ActorActual(Postulante1Id, "POSTULANTE"),
                    UniversidadId: UniversidadNoAliadaId,
                    Condicion: CondicionMatricula.Matriculado),
                CancellationToken.None));

        Assert.Equal("UNIVERSIDAD_NO_ALIADA", ex.Codigo);
        Assert.Equal(
            "Solo pueden postular estudiantes matriculados o admitidos en una universidad aliada.",
            ex.Message);
        Assert.Equal(0, repo.Guardados);
    }

    [Fact]
    public async Task ActualizarMiPerfil_CedulaDuplicadaEnOtraCuenta_RechazaConMensajeLiteral_HU01_1_E14()
    {
        var repo = new PostulanteRepoEnMemoria();
        repo.Postulantes.Add(CrearPostulanteRegistrado(Postulante1Id, "V-12345678"));
        repo.Postulantes.Add(CrearPostulanteRegistrado(Postulante2Id, "V-87654321"));

        var handler = new ActualizarMiPerfilHandler(repo, new CatalogoS2Stub(), new RelojFijo(AhoraCaracas));

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(
                new ActualizarMiPerfilCommand(
                    Actor: new ActorActual(Postulante2Id, "POSTULANTE"),
                    Cedula: "V-12345678"),
                CancellationToken.None));

        Assert.Equal("CEDULA_DUPLICADA", ex.Codigo);
        Assert.Equal("Ya existe una cuenta registrada con esta cédula.", ex.Message);
        Assert.Equal(0, repo.Guardados);
    }
}
