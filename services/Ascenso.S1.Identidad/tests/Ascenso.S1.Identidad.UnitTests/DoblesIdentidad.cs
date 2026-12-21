using Ascenso.S1.Identidad.Application.Puertos;
using Ascenso.S1.Identidad.Domain.Agregados;
using Ascenso.S1.Identidad.Domain.Repositorios;
using Ascenso.SharedKernel.Seguridad;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.ValueObjects;

namespace Ascenso.S1.Identidad.UnitTests;

internal sealed class RelojPruebaS1(DateTimeOffset inicialUtc) : IRelojNegocio
{
    public DateTimeOffset AhoraUtc { get; set; } = inicialUtc;
    public DateTimeOffset AhoraCaracas => AhoraUtc.ToOffset(TimeSpan.FromHours(-4));
    public DateOnly HoyCaracas => DateOnly.FromDateTime(AhoraCaracas.DateTime);
}

internal sealed class UsuarioRepositoryEnMemoria : IUsuarioRepository
{
    public List<Usuario> Items { get; } = [];

    public Task<Usuario?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        Task.FromResult(Items.FirstOrDefault(u => u.Id == id));

    public Task<Usuario?> ObtenerPorCedulaAsync(Cedula cedula, CancellationToken ct = default) =>
        Task.FromResult(Items.FirstOrDefault(u => u.Cedula == cedula));

    public Task<Usuario?> ObtenerPorCorreoAsync(string correo, CancellationToken ct = default) =>
        Task.FromResult(Items.FirstOrDefault(u => string.Equals(u.Contacto.Correo, correo, StringComparison.OrdinalIgnoreCase)));

    public Task<IReadOnlyList<Usuario>> ObtenerPorTipoAsync(Guid tipoUsuarioId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Usuario>>(Items.Where(u => u.TipoUsuarioIds.Contains(tipoUsuarioId)).ToList());

    public Task<IReadOnlyList<Usuario>> ObtenerTodosAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Usuario>>(Items.ToList());

    public Task<bool> ExistenUsuariosConTipoAsync(Guid tipoUsuarioId, CancellationToken ct = default) =>
        Task.FromResult(Items.Any(u => u.TipoUsuarioIds.Contains(tipoUsuarioId)));

    public Task AgregarAsync(Usuario usuario, CancellationToken ct = default)
    {
        Items.Add(usuario);
        return Task.CompletedTask;
    }
}

internal sealed class TipoUsuarioRepositoryEnMemoria : ITipoUsuarioRepository
{
    public List<TipoUsuario> Items { get; } = [];

    public Task<TipoUsuario?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        Task.FromResult(Items.FirstOrDefault(t => t.Id == id));

    public Task<TipoUsuario?> ObtenerPorNombreAsync(string nombre, CancellationToken ct = default) =>
        Task.FromResult(Items.FirstOrDefault(t => string.Equals(t.Nombre, nombre, StringComparison.OrdinalIgnoreCase)));

    public Task<IReadOnlyList<TipoUsuario>> ObtenerPorIdsAsync(IEnumerable<Guid> ids, CancellationToken ct = default)
    {
        var set = ids.ToHashSet();
        return Task.FromResult<IReadOnlyList<TipoUsuario>>(Items.Where(t => set.Contains(t.Id)).ToList());
    }

    public Task<IReadOnlyList<TipoUsuario>> ObtenerTodosAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<TipoUsuario>>(Items.ToList());

    public Task AgregarAsync(TipoUsuario tipoUsuario, CancellationToken ct = default)
    {
        Items.Add(tipoUsuario);
        return Task.CompletedTask;
    }

    public void Eliminar(TipoUsuario tipoUsuario) => Items.Remove(tipoUsuario);
}

internal sealed class Desafio2FaRepositoryEnMemoria : IDesafioSegundoFactorRepository
{
    public List<DesafioSegundoFactor> Items { get; } = [];

    public Task<DesafioSegundoFactor?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        Task.FromResult(Items.FirstOrDefault(d => d.Id == id));

    public Task<IReadOnlyList<DesafioSegundoFactor>> ObtenerActivosPorUsuarioAsync(Guid usuarioId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<DesafioSegundoFactor>>(
            Items.Where(d => d.UsuarioId == usuarioId && d.ConsumidoEnUtc is null && d.InvalidadoEnUtc is null).ToList());

    public Task AgregarAsync(DesafioSegundoFactor desafio, CancellationToken ct = default)
    {
        Items.Add(desafio);
        return Task.CompletedTask;
    }
}

internal sealed class DesafioOtpRepositoryEnMemoria : IDesafioOtpOperacionRepository
{
    public List<DesafioOtpOperacion> Items { get; } = [];

    public Task<DesafioOtpOperacion?> ObtenerPorIdAsync(Guid challengeId, CancellationToken ct = default) =>
        Task.FromResult(Items.FirstOrDefault(d => d.Id == challengeId));

    public Task<IReadOnlyList<DesafioOtpOperacion>> ObtenerActivosPorTernaAsync(
        Guid usuarioId,
        TipoOperacionSensible operacion,
        string recursoId,
        CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<DesafioOtpOperacion>>(
            Items.Where(d =>
                    d.UsuarioId == usuarioId
                    && d.Operacion == operacion
                    && d.RecursoId == recursoId
                    && d.ConsumidoEnUtc is null
                    && d.InvalidadoEnUtc is null)
                .ToList());

    public Task AgregarAsync(DesafioOtpOperacion desafio, CancellationToken ct = default)
    {
        Items.Add(desafio);
        return Task.CompletedTask;
    }
}

internal sealed class BloqueoOtpRepositoryEnMemoria : IBloqueoOtpOperacionRepository
{
    public List<BloqueoOtpOperacion> Items { get; } = [];

    public Task<BloqueoOtpOperacion?> ObtenerPorTernaAsync(
        Guid usuarioId,
        TipoOperacionSensible operacion,
        string recursoId,
        CancellationToken ct = default) =>
        Task.FromResult(Items.FirstOrDefault(b =>
            b.UsuarioId == usuarioId && b.Operacion == operacion && b.RecursoId == recursoId));

    public Task AgregarAsync(BloqueoOtpOperacion bloqueo, CancellationToken ct = default)
    {
        Items.Add(bloqueo);
        return Task.CompletedTask;
    }
}

internal sealed class KeycloakFalso : IProveedorIdentidadKeycloak
{
    public bool CredencialesValidas { get; set; } = true;
    public List<string> SesionesCerradas { get; } = [];
    public List<string> UsuariosCreados { get; } = [];

    public Task<ResultadoValidacionCredenciales> ValidarCredencialesAsync(string correo, string contrasena, CancellationToken ct = default) =>
        Task.FromResult(CredencialesValidas
            ? new ResultadoValidacionCredenciales(true, $"kc-{correo}", "token-kc", "refresh-kc")
            : new ResultadoValidacionCredenciales(false));

    public Task<string> CrearUsuarioAsync(string correo, string nombreCompleto, string? contrasenaTemporal, CancellationToken ct = default)
    {
        var id = $"kc-{Guid.NewGuid():N}";
        UsuariosCreados.Add(correo);
        return Task.FromResult(id);
    }

    public Task CerrarSesionesUsuarioAsync(string keycloakUserId, CancellationToken ct = default)
    {
        SesionesCerradas.Add(keycloakUserId);
        return Task.CompletedTask;
    }
}

internal sealed class CanalEnvioCodigoFalso : ICanalEnvioCodigo
{
    public bool FallarEnvio { get; set; }
    public List<(CanalCodigo Canal, string Destino, string Codigo, bool EsRecuperacion)> Envios { get; } = [];

    public Task EnviarCodigoSegundoFactorAsync(
        CanalCodigo canal,
        string destino,
        string codigo,
        int vigenciaMinutos,
        bool esRecuperacion,
        CancellationToken ct = default)
    {
        if (FallarEnvio)
        {
            throw new ExcepcionEnvioCodigo("Servicio de correo temporalmente caído.");
        }

        Envios.Add((canal, destino, codigo, esRecuperacion));
        return Task.CompletedTask;
    }
}

internal sealed class GeneradorCodigoFijo(string codigo = "123456") : IGeneradorCodigoSeguro
{
    public string CodigoActual { get; set; } = codigo;
    public string GenerarCodigoNumerico(int longitud = 6) => CodigoActual;
}

internal sealed class ServicioSesionFalso : IServicioSesionAutenticada
{
    public int SesionesEmitidas { get; private set; }

    public Task<SesionAutenticadaDto> EmitirSesionAsync(
        Usuario usuario,
        IReadOnlyList<TipoUsuario> tipos,
        bool segundoFactorVerificado,
        string? accessTokenKeycloak,
        CancellationToken ct = default)
    {
        SesionesEmitidas++;
        return Task.FromResult(new SesionAutenticadaDto(
            usuario.Id,
            usuario.Contacto.Correo,
            usuario.NombreCompleto,
            tipos.Select(t => t.Nombre).ToArray(),
            tipos.SelectMany(t => t.Permisos).Distinct().ToArray(),
            segundoFactorVerificado,
            usuario.SelloSeguridad,
            $"jwt-{usuario.Id:N}",
            DateTimeOffset.UtcNow.AddHours(1),
            usuario.Cedula.Numero,
            usuario.UniversidadId,
            usuario.ProgramasAsignados.OrderBy(p => p).ToArray()));
    }
}

internal sealed class UnidadTrabajoIdentidadFalsa : IUnidadTrabajoIdentidad
{
    public int Guardados { get; private set; }

    public Task GuardarCambiosAsync(CancellationToken ct = default)
    {
        Guardados++;
        return Task.CompletedTask;
    }
}
