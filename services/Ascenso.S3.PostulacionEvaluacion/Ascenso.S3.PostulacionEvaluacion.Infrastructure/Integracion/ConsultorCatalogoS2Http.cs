using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.S3.PostulacionEvaluacion.Application.Puertos;
using Ascenso.S3.PostulacionEvaluacion.Domain.Servicios;
using Ascenso.SharedKernel.TiposBase;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;

namespace Ascenso.S3.PostulacionEvaluacion.Infrastructure.Integracion;

/// <summary>
/// Estado compartido del circuit breaker ligero hacia S2 (ADR-26).
/// </summary>
public sealed class EstadoCircuitoCatalogoS2
{
    private const int UmbralFallosCircuito = 3;
    private static readonly TimeSpan DuracionCircuitoAbierto = TimeSpan.FromSeconds(15);

    private int _fallosConsecutivos;
    private DateTimeOffset? _circuitoAbiertoHastaUtc;
    private readonly object _lock = new();

    public bool EstaAbierto()
    {
        lock (_lock)
        {
            if (_circuitoAbiertoHastaUtc is null)
            {
                return false;
            }

            if (DateTimeOffset.UtcNow >= _circuitoAbiertoHastaUtc.Value)
            {
                _circuitoAbiertoHastaUtc = null;
                _fallosConsecutivos = 0;
                return false;
            }

            return true;
        }
    }

    public void RegistrarExito()
    {
        lock (_lock)
        {
            _fallosConsecutivos = 0;
            _circuitoAbiertoHastaUtc = null;
        }
    }

    public void RegistrarFallo()
    {
        lock (_lock)
        {
            _fallosConsecutivos++;
            if (_fallosConsecutivos >= UmbralFallosCircuito)
            {
                _circuitoAbiertoHastaUtc = DateTimeOffset.UtcNow.Add(DuracionCircuitoAbierto);
            }
        }
    }
}

/// <summary>
/// Cliente resiliente S3 -> S2 para consultar existencia de periodos, programas y fechas de inicio
/// de inscripciones universitarias (ADR-02, ADR-26).
/// Aplica timeout de 3 segundos por intento, máximo 2 reintentos en GET idempotente, circuit breaker
/// y política fail-closed con código SERVICIO_CATALOGO_NO_DISPONIBLE (HTTP 503).
/// </summary>
public sealed class ConsultorCatalogoS2Http : IConsultorCatalogoS2
{
    public const int TimeoutSegundos = 3;
    public const int MaxReintentosIdempotentes = 2;
    public const string CodigoServicioNoDisponible = "SERVICIO_CATALOGO_NO_DISPONIBLE";

    private static readonly Guid UsuarioTecnicoS3PorDefecto = new("00000000-0000-0000-0000-000000000003");
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _httpClient;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly EstadoCircuitoCatalogoS2 _circuito;
    private readonly string? _baseUrl;
    private readonly string _actorUsuarioIdTecnico;
    private readonly string _actorRolTecnico;

    public ConsultorCatalogoS2Http(
        HttpClient httpClient,
        IConfiguration configuration,
        IHttpContextAccessor httpContextAccessor,
        EstadoCircuitoCatalogoS2 circuito)
    {
        _httpClient = httpClient;
        _httpContextAccessor = httpContextAccessor;
        _circuito = circuito;
        _baseUrl = configuration["Integracion:S2:BaseUrl"]?.TrimEnd('/');
        _actorUsuarioIdTecnico = string.IsNullOrWhiteSpace(configuration["Integracion:S2:ActorUsuarioId"])
            ? UsuarioTecnicoS3PorDefecto.ToString()
            : configuration["Integracion:S2:ActorUsuarioId"]!.Trim();
        _actorRolTecnico = string.IsNullOrWhiteSpace(configuration["Integracion:S2:ActorRol"])
            ? "COORDINADOR"
            : configuration["Integracion:S2:ActorRol"]!.Trim();
    }

    public async Task<bool> PeriodoExisteAsync(string codigoPeriodo, CancellationToken ct = default)
    {
        var ruta = $"/api/v1/periodos/{Uri.EscapeDataString(codigoPeriodo)}";
        using var resp = await EnviarGetConResilienciaAsync(ruta, ct);

        if (resp.StatusCode == HttpStatusCode.OK)
        {
            return true;
        }

        if (resp.StatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }

        throw CrearErrorNoDisponible($"S2 respondió HTTP {(int)resp.StatusCode} al consultar el periodo '{codigoPeriodo}'.");
    }

    public async Task<bool> ProgramaExisteAsync(Guid programaId, CancellationToken ct = default)
    {
        var ruta = $"/api/v1/programas/{programaId}";
        using var resp = await EnviarGetConResilienciaAsync(ruta, ct);

        if (resp.StatusCode == HttpStatusCode.OK)
        {
            return true;
        }

        if (resp.StatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }

        throw CrearErrorNoDisponible($"S2 respondió HTTP {(int)resp.StatusCode} al consultar el programa '{programaId}'.");
    }

    public async Task<DateOnly?> ObtenerInicioInscripcionesUniversidadAsync(
        Guid universidadId,
        string codigoPeriodo,
        CancellationToken ct = default)
    {
        var ruta = $"/api/v1/universidades/{universidadId}/inicios-inscripciones/{Uri.EscapeDataString(codigoPeriodo)}";
        using var resp = await EnviarGetConResilienciaAsync(ruta, ct);

        if (resp.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        if (resp.StatusCode == HttpStatusCode.OK)
        {
            var dto = await resp.Content.ReadFromJsonAsync<InicioInscripcionesS2Response>(JsonOptions, ct);
            return dto?.FechaInicio;
        }

        throw CrearErrorNoDisponible(
            $"S2 respondió HTTP {(int)resp.StatusCode} al consultar el inicio de inscripciones de la universidad '{universidadId}'.");
    }

    public async Task<ResumenProgramaS2?> ObtenerProgramaAsync(
        Guid programaId,
        CancellationToken ct = default)
    {
        var ruta = $"/api/v1/programas/{programaId}";
        using var resp = await EnviarGetConResilienciaAsync(ruta, ct);

        if (resp.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        if (resp.StatusCode == HttpStatusCode.OK)
        {
            var dto = await resp.Content.ReadFromJsonAsync<ProgramaDetalleS2Response>(JsonOptions, ct);
            if (dto is null)
            {
                return null;
            }

            IReadOnlyCollection<Guid>? universidadesPermitidas = null;
            IReadOnlyCollection<string>? carrerasPermitidas = null;

            if (dto.Restricciones is { Count: > 0 })
            {
                universidadesPermitidas = dto.Restricciones
                    .Select(r => r.UniversidadId)
                    .Where(id => id != Guid.Empty)
                    .Distinct()
                    .ToArray();

                var carreras = dto.Restricciones
                    .Where(r => r.Carreras is { Count: > 0 })
                    .SelectMany(r => r.Carreras!)
                    .Where(c => !string.IsNullOrWhiteSpace(c))
                    .Select(c => c.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToArray();

                if (carreras.Length > 0)
                {
                    carrerasPermitidas = carreras;
                }
            }

            return new ResumenProgramaS2(
                ProgramaId: dto.Id,
                Nombre: dto.Nombre,
                Alcance: PoliticaDobleBeneficio.ParseAlcance(dto.Alcance),
                PermiteAcumulacion: dto.PermiteAcumulacion,
                MontoPeriodo: dto.MontoPorPeriodo,
                Moneda: string.IsNullOrWhiteSpace(dto.Moneda) ? "USD" : dto.Moneda.Trim().ToUpperInvariant(),
                UniversidadesPermitidas: universidadesPermitidas,
                CarrerasPermitidas: carrerasPermitidas,
                Activo: true) { DuracionPeriodos = dto.DuracionPeriodos };
        }

        throw CrearErrorNoDisponible(
            $"S2 respondió HTTP {(int)resp.StatusCode} al consultar el detalle del programa '{programaId}'.");
    }

    public async Task<ResumenUniversidadS2?> ObtenerUniversidadAliadaAsync(
        Guid universidadId,
        string codigoPeriodo,
        CancellationToken ct = default)
    {
        var ruta = $"/api/v1/universidades/{universidadId}";
        using var resp = await EnviarGetConResilienciaAsync(ruta, ct);

        if (resp.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        if (resp.StatusCode == HttpStatusCode.OK)
        {
            var dto = await resp.Content.ReadFromJsonAsync<UniversidadDetalleS2Response>(JsonOptions, ct);
            if (dto is null)
            {
                return null;
            }

            var periodoLimpio = (codigoPeriodo ?? string.Empty).Trim();
            var costoVigente = dto.CostosVigentes?
                .FirstOrDefault(c => string.Equals(
                    (c.CodigoPeriodo ?? string.Empty).Trim(),
                    periodoLimpio,
                    StringComparison.OrdinalIgnoreCase));

            var carrerasHabilitadas = dto.Carreras?
                .Where(c => !string.IsNullOrWhiteSpace(c.Nombre))
                .Select(c => c.Nombre.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            return new ResumenUniversidadS2(
                UniversidadId: dto.Id,
                Nombre: dto.Nombre,
                Activa: true,
                CarrerasHabilitadas: carrerasHabilitadas,
                CostoMatriculaVigente: costoVigente?.Monto,
                MonedaMatricula: costoVigente?.Moneda,
                InicioInscripciones: null);
        }

        throw CrearErrorNoDisponible(
            $"S2 respondió HTTP {(int)resp.StatusCode} al consultar la universidad aliada '{universidadId}'.");
    }

    private async Task<HttpResponseMessage> EnviarGetConResilienciaAsync(string rutaRelativa, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(_baseUrl))
        {
            throw CrearErrorNoDisponible("No está configurada la URL base de S2 (Integracion:S2:BaseUrl).");
        }

        if (_circuito.EstaAbierto())
        {
            throw CrearErrorNoDisponible("El circuito hacia el servicio de catálogo (S2) está abierto temporalmente.");
        }

        string? ultimoError = null;
        for (var intento = 0; intento <= MaxReintentosIdempotentes; intento++)
        {
            try
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(TimeSpan.FromSeconds(TimeoutSegundos));

                using var req = CrearSolicitudGet($"{_baseUrl}{rutaRelativa}");
                var resp = await _httpClient.SendAsync(req, cts.Token);

                if (resp.StatusCode == HttpStatusCode.OK || resp.StatusCode == HttpStatusCode.NotFound)
                {
                    _circuito.RegistrarExito();
                    return resp;
                }

                var statusInt = (int)resp.StatusCode;
                if (statusInt >= 500 || resp.StatusCode == HttpStatusCode.RequestTimeout || resp.StatusCode == HttpStatusCode.TooManyRequests)
                {
                    ultimoError = $"S2 respondió HTTP {statusInt}.";
                    resp.Dispose();
                    continue;
                }

                // Error 4xx inesperado (p. ej. 401/403): no reintentar; fallar cerrado.
                _circuito.RegistrarFallo();
                resp.Dispose();
                throw CrearErrorNoDisponible($"S2 respondió HTTP {statusInt} para '{rutaRelativa}'.");
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                ultimoError = $"Timeout de {TimeoutSegundos}s consultando S2.";
            }
            catch (HttpRequestException ex)
            {
                ultimoError = ex.Message;
            }
        }

        _circuito.RegistrarFallo();
        throw CrearErrorNoDisponible(ultimoError ?? "Error de comunicación con S2.");
    }

    private HttpRequestMessage CrearSolicitudGet(string urlCompleta)
    {
        var req = new HttpRequestMessage(HttpMethod.Get, urlCompleta);
        var httpContext = _httpContextAccessor.HttpContext;

        var correlationId = httpContext?.Request.Headers["X-Correlation-Id"].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(correlationId))
        {
            correlationId = Guid.NewGuid().ToString();
        }
        req.Headers.TryAddWithoutValidation("X-Correlation-Id", correlationId);

        var authHeader = httpContext?.Request.Headers.Authorization.FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(authHeader) && AuthenticationHeaderValue.TryParse(authHeader, out var parsedAuth))
        {
            req.Headers.Authorization = parsedAuth;
        }

        var actorUsuarioId = httpContext?.Request.Headers["X-Actor-Usuario-Id"].FirstOrDefault();
        var actorRol = httpContext?.Request.Headers["X-Actor-Rol"].FirstOrDefault();

        req.Headers.TryAddWithoutValidation(
            "X-Actor-Usuario-Id",
            string.IsNullOrWhiteSpace(actorUsuarioId) ? _actorUsuarioIdTecnico : actorUsuarioId);

        req.Headers.TryAddWithoutValidation(
            "X-Actor-Rol",
            string.IsNullOrWhiteSpace(actorRol) ? _actorRolTecnico : actorRol);

        var actorProgramas = httpContext?.Request.Headers["X-Actor-Programas"].FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(actorProgramas))
        {
            req.Headers.TryAddWithoutValidation("X-Actor-Programas", actorProgramas);
        }

        return req;
    }

    private static ExcepcionDeDominio CrearErrorNoDisponible(string detalle) =>
        new(
            $"El servicio de catálogo (S2) no está disponible en este momento. {detalle}",
            CodigoServicioNoDisponible);

    private sealed record InicioInscripcionesS2Response(DateOnly? FechaInicio);

    private sealed record RestriccionElegibilidadS2Response(
        Guid UniversidadId,
        IReadOnlyList<string>? Carreras);

    private sealed record ProgramaDetalleS2Response(
        Guid Id,
        string Nombre,
        decimal MontoPorPeriodo,
        int? DuracionPeriodos,
        string Moneda,
        string Alcance,
        bool PermiteAcumulacion,
        IReadOnlyList<RestriccionElegibilidadS2Response>? Restricciones);

    private sealed record CarreraElegibleS2Response(Guid Id, string Nombre);

    private sealed record CostoMatriculaRegistroS2Response(
        string CodigoPeriodo,
        decimal Monto,
        string Moneda);

    private sealed record UniversidadDetalleS2Response(
        Guid Id,
        string Nombre,
        IReadOnlyList<CarreraElegibleS2Response>? Carreras,
        IReadOnlyList<CostoMatriculaRegistroS2Response>? CostosVigentes);
}
