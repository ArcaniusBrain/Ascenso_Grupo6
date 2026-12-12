using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.S3.PostulacionEvaluacion.Application.Puertos;
using Ascenso.SharedKernel.TiposBase;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;

namespace Ascenso.S3.PostulacionEvaluacion.Infrastructure.Integracion;

/// <summary>
/// Estado compartido del circuit breaker ligero hacia S4 (ADR-26):
/// 3 fallos consecutivos abren el circuito durante 15 segundos.
/// </summary>
public sealed class EstadoCircuitoBeneficiosS4
{
    public const int UmbralFallosCircuito = 3;
    public static readonly TimeSpan DuracionCircuitoAbierto = TimeSpan.FromSeconds(15);

    private readonly TimeProvider _timeProvider;
    private int _fallosConsecutivos;
    private DateTimeOffset? _circuitoAbiertoHastaUtc;
    private readonly object _lock = new();

    public EstadoCircuitoBeneficiosS4(TimeProvider? timeProvider = null)
    {
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public bool EstaAbierto()
    {
        lock (_lock)
        {
            if (_circuitoAbiertoHastaUtc is null)
            {
                return false;
            }

            if (_timeProvider.GetUtcNow() >= _circuitoAbiertoHastaUtc.Value)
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
                _circuitoAbiertoHastaUtc = _timeProvider.GetUtcNow().Add(DuracionCircuitoAbierto);
            }
        }
    }
}

/// <summary>
/// Cliente HTTP síncrono resiliente S3 -> S4 para prevención de doble beneficio (HU-01.2, R39, ADR-02, ADR-26).
/// Aplica timeout de 3 segundos por intento, máximo 2 reintentos en GET idempotente, circuit breaker (3 fallos / 15 s)
/// y política fail-closed con código SERVICIO_BENEFICIOS_NO_DISPONIBLE (HTTP 503).
/// Soporta retrocompatibilidad tanto para el esquema mínimo { tieneBecaActiva, consultadoEnUtc }
/// como para el esquema ampliado con beneficios[].
/// </summary>
public sealed class ConsultaBeneficiosPersonaHttp : IConsultaBeneficiosPersona
{
    public const int TimeoutSegundos = 3;
    public const int MaxReintentosIdempotentes = 2;
    public const string CodigoServicioNoDisponible = "SERVICIO_BENEFICIOS_NO_DISPONIBLE";

    private static readonly Guid UsuarioTecnicoS3PorDefecto = new("00000000-0000-0000-0000-000000000003");
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _httpClient;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly EstadoCircuitoBeneficiosS4 _circuito;
    private readonly string? _baseUrl;
    private readonly string? _bearerToken;
    private readonly string _actorUsuarioIdTecnico;
    private readonly string _actorRolTecnico;

    public ConsultaBeneficiosPersonaHttp(
        HttpClient httpClient,
        IConfiguration configuration,
        IHttpContextAccessor httpContextAccessor,
        EstadoCircuitoBeneficiosS4 circuito)
    {
        _httpClient = httpClient;
        _httpContextAccessor = httpContextAccessor;
        _circuito = circuito;
        _baseUrl = configuration["Integracion:S4:BaseUrl"]?.TrimEnd('/');
        _bearerToken = string.IsNullOrWhiteSpace(configuration["Integracion:S4:BearerToken"])
            ? null
            : configuration["Integracion:S4:BearerToken"]!.Trim();
        _actorUsuarioIdTecnico = string.IsNullOrWhiteSpace(configuration["Integracion:S4:ActorUsuarioId"])
            ? UsuarioTecnicoS3PorDefecto.ToString()
            : configuration["Integracion:S4:ActorUsuarioId"]!.Trim();
        _actorRolTecnico = string.IsNullOrWhiteSpace(configuration["Integracion:S4:ActorRol"])
            ? "SISTEMA"
            : configuration["Integracion:S4:ActorRol"]!.Trim();
    }

    public async Task<ResultadoBeneficiosPersonaS4> ConsultarBeneficiosVigentesAsync(
        Guid postulanteId,
        string codigoPeriodo,
        CancellationToken ct = default)
    {
        var queryPeriodo = string.IsNullOrWhiteSpace(codigoPeriodo)
            ? string.Empty
            : $"?codigoPeriodo={Uri.EscapeDataString(codigoPeriodo.Trim())}";

        var ruta = $"/internal/v1/beneficios-persona/{postulanteId}/vigentes{queryPeriodo}";

        using var resp = await EnviarGetConResilienciaAsync(ruta, ct);

        BeneficiosPersonaS4Response? dto;
        try
        {
            dto = await resp.Content.ReadFromJsonAsync<BeneficiosPersonaS4Response>(JsonOptions, ct);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            _circuito.RegistrarFallo();
            throw CrearErrorNoDisponible($"Respuesta JSON inválida de S4 al consultar beneficios: {ex.Message}");
        }

        if (dto is null)
        {
            _circuito.RegistrarFallo();
            throw CrearErrorNoDisponible("S4 devolvió una respuesta vacía al consultar beneficios vigentes.");
        }

        var beneficios = dto.Beneficios is { Count: > 0 }
            ? dto.Beneficios
                .Select(b => new BeneficioVigenteS4(
                    BecaId: b.BecaId,
                    OfertaId: b.OfertaId,
                    ProgramaId: b.ProgramaId,
                    CodigoPeriodo: b.CodigoPeriodo ?? string.Empty,
                    Alcance: b.Alcance ?? "PARCIAL",
                    MontoPeriodo: b.MontoPeriodo,
                    Moneda: string.IsNullOrWhiteSpace(b.Moneda) ? "USD" : b.Moneda.Trim().ToUpperInvariant(),
                    Estado: b.Estado ?? string.Empty))
                .ToArray()
            : Array.Empty<BeneficioVigenteS4>();

        var detalleIncompletoConBecaActiva = dto.TieneBecaActiva && beneficios.Length == 0;

        return new ResultadoBeneficiosPersonaS4(
            TieneBecaActiva: dto.TieneBecaActiva,
            ConsultadoEnUtc: dto.ConsultadoEnUtc,
            Beneficios: beneficios,
            DetalleIncompletoConBecaActiva: detalleIncompletoConBecaActiva);
    }

    private async Task<HttpResponseMessage> EnviarGetConResilienciaAsync(string rutaRelativa, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(_baseUrl))
        {
            throw CrearErrorNoDisponible("No está configurada la URL base de S4 (Integracion:S4:BaseUrl).");
        }

        if (_circuito.EstaAbierto())
        {
            throw CrearErrorNoDisponible("El circuito hacia el servicio de becas (S4) está abierto temporalmente.");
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

                if (resp.StatusCode == HttpStatusCode.OK)
                {
                    _circuito.RegistrarExito();
                    return resp;
                }

                var statusInt = (int)resp.StatusCode;
                if (statusInt >= 500 ||
                    resp.StatusCode == HttpStatusCode.RequestTimeout ||
                    resp.StatusCode == HttpStatusCode.TooManyRequests)
                {
                    ultimoError = $"S4 respondió HTTP {statusInt}.";
                    resp.Dispose();
                    continue;
                }

                // Error 4xx (incluyendo 401/403/404): no reintentar; fallar cerrado (R39).
                _circuito.RegistrarFallo();
                resp.Dispose();
                throw CrearErrorNoDisponible($"S4 respondió HTTP {statusInt} para '{rutaRelativa}'.");
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                ultimoError = $"Timeout de {TimeoutSegundos}s consultando S4.";
            }
            catch (HttpRequestException ex)
            {
                ultimoError = ex.Message;
            }
        }

        _circuito.RegistrarFallo();
        throw CrearErrorNoDisponible(ultimoError ?? "Error de comunicación con S4.");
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

        if (!string.IsNullOrWhiteSpace(_bearerToken))
        {
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _bearerToken);
        }
        else
        {
            var authHeader = httpContext?.Request.Headers.Authorization.FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(authHeader) && AuthenticationHeaderValue.TryParse(authHeader, out var parsedAuth))
            {
                req.Headers.Authorization = parsedAuth;
            }
        }

        var actorUsuarioId = httpContext?.Request.Headers["X-Actor-Usuario-Id"].FirstOrDefault();
        var actorRol = httpContext?.Request.Headers["X-Actor-Rol"].FirstOrDefault();

        req.Headers.TryAddWithoutValidation(
            "X-Actor-Usuario-Id",
            string.IsNullOrWhiteSpace(actorUsuarioId) ? _actorUsuarioIdTecnico : actorUsuarioId);

        req.Headers.TryAddWithoutValidation(
            "X-Actor-Rol",
            string.IsNullOrWhiteSpace(actorRol) ? _actorRolTecnico : actorRol);

        return req;
    }

    private static ExcepcionDeDominio CrearErrorNoDisponible(string detalle) =>
        new(
            $"No fue posible verificar tus beneficios vigentes en este momento. {detalle}",
            CodigoServicioNoDisponible);

    private sealed record BeneficioVigenteS4Response(
        Guid? BecaId,
        Guid? OfertaId,
        Guid? ProgramaId,
        string? CodigoPeriodo,
        string? Alcance,
        decimal MontoPeriodo,
        string? Moneda,
        string? Estado);

    private sealed record BeneficiosPersonaS4Response(
        bool TieneBecaActiva,
        DateTimeOffset ConsultadoEnUtc,
        List<BeneficioVigenteS4Response>? Beneficios);
}
