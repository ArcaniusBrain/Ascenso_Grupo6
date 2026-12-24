using Ascenso.S6.ComunicacionesReporteria.Domain.Agregados;
using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;

namespace Ascenso.S6.ComunicacionesReporteria.Domain.Repositorios;

/// <summary>
/// Repositorio de los agregados <see cref="ConfiguracionNotificacionPrograma"/> y <see cref="RegistroEnvio"/>
/// en el schema transaccional de S6 (s6_comunicaciones).
/// </summary>
public interface IRepositorioNotificaciones
{
    Task<ConfiguracionNotificacionPrograma?> ObtenerConfiguracionPorProgramaAsync(
        Guid programaId,
        CancellationToken ct = default);

    Task<IReadOnlyList<ConfiguracionNotificacionPrograma>> ListarConfiguracionesConRecordatoriosAsync(
        CancellationToken ct = default);

    Task AgregarConfiguracionAsync(
        ConfiguracionNotificacionPrograma configuracion,
        CancellationToken ct = default);

    Task<RegistroEnvio?> ObtenerEnvioPorIdAsync(
        Guid envioId,
        CancellationToken ct = default);

    Task<bool> ExisteEnvioPorClaveAsync(
        ClaveIdempotenciaEnvio clave,
        CancellationToken ct = default);

    Task<IReadOnlySet<ClaveIdempotenciaEnvio>> ObtenerClavesExistentesAsync(
        IReadOnlyCollection<ClaveIdempotenciaEnvio> claves,
        CancellationToken ct = default);

    Task AgregarEnvioAsync(
        RegistroEnvio envio,
        CancellationToken ct = default);

    Task AgregarEnviosAsync(
        IEnumerable<RegistroEnvio> envios,
        CancellationToken ct = default);

    Task<IReadOnlyList<RegistroEnvio>> ListarEnviosPendientesAsync(
        int tamanoLote,
        CancellationToken ct = default);

    Task<IReadOnlyList<RegistroEnvio>> ListarEnviosFallidosPorLoteAsync(
        Guid loteId,
        CancellationToken ct = default);

    Task<IReadOnlyList<RegistroEnvio>> ConsultarRegistrosEnvioAsync(
        Guid? programaId,
        Guid? loteId,
        EstadoEnvio? estado,
        string? hito,
        int pagina,
        int tamanoPagina,
        CancellationToken ct = default);
}
