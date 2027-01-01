using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Comites;
using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;

namespace Ascenso.S3.PostulacionEvaluacion.Infrastructure.Integracion;

/// <summary>
/// Adaptador HTTP resiliente S3 -> S2 para obtener la plantilla de rúbrica vigente de un programa
/// al abrir el periodo de evaluación (RF-07 · HU-07.1, HU-07.2, ADR-02, ADR-26).
/// Cuando <c>Integracion:S2:BaseUrl</c> no está configurada o S2 responde 404/no disponible,
/// devuelve <c>null</c> para que S3 falle cerrado con HTTP 503 (<c>RUBRICA_NO_DISPONIBLE</c>).
/// </summary>
public sealed class FuenteRubricaS2Http : IFuenteRubrica
{
    public const int TimeoutSegundos = 3;
    public const int MaxReintentosIdempotentes = 2;

    private static readonly Guid UsuarioTecnicoS3PorDefecto = new("00000000-0000-0000-0000-000000000003");
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _httpClient;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly EstadoCircuitoCatalogoS2 _circuito;
    private readonly string? _baseUrl;
    private readonly string _actorUsuarioIdTecnico;
    private readonly string _actorRolTecnico;

    public FuenteRubricaS2Http(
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
            ? "DIRECCION"
            : configuration["Integracion:S2:ActorRol"]!.Trim();
    }

    public async Task<RubricaAplicada?> VigenteAsync(Guid programa, Guid ciclo, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(_baseUrl) || _circuito.EstaAbierto())
        {
            return null;
        }

        var ruta = $"/api/v1/programas/{programa}/rubrica";
        for (var intento = 0; intento <= MaxReintentosIdempotentes; intento++)
        {
            try
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(TimeSpan.FromSeconds(TimeoutSegundos));

                using var req = CrearSolicitudGet($"{_baseUrl}{ruta}");
                using var resp = await _httpClient.SendAsync(req, cts.Token);

                if (resp.StatusCode == HttpStatusCode.NotFound)
                {
                    _circuito.RegistrarExito();
                    return null;
                }

                if (resp.StatusCode == HttpStatusCode.OK)
                {
                    _circuito.RegistrarExito();
                    var dto = await resp.Content.ReadFromJsonAsync<RubricaProgramaS2Response>(JsonOptions, ct);
                    if (dto?.Criterios is not { Count: > 0 })
                    {
                        return null;
                    }

                    var criterios = dto.Criterios
                        .Select(c => new CriterioAplicado(
                            c.Id == Guid.Empty ? Guid.NewGuid() : c.Id,
                            c.Nombre,
                            c.Peso,
                            c.Minimo,
                            c.Maximo))
                        .ToArray();

                    return new RubricaAplicada(
                        Guid.NewGuid(),
                        ciclo,
                        dto.Version,
                        criterios,
                        dto.MetodoConsolidacion,
                        dto.UmbralDiscrepancia);
                }

                var statusInt = (int)resp.StatusCode;
                if (statusInt >= 500 || resp.StatusCode == HttpStatusCode.RequestTimeout || resp.StatusCode == HttpStatusCode.TooManyRequests)
                {
                    continue;
                }

                _circuito.RegistrarFallo();
                return null;
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                // Reintentar hasta MaxReintentosIdempotentes.
            }
            catch (HttpRequestException)
            {
                // Reintentar hasta MaxReintentosIdempotentes.
            }
        }

        _circuito.RegistrarFallo();
        return null;
    }

    private HttpRequestMessage CrearSolicitudGet(string urlCompleta)
    {
        var req = new HttpRequestMessage(HttpMethod.Get, urlCompleta);
        var httpContext = _httpContextAccessor.HttpContext;

        var correlationId = httpContext?.Request.Headers["X-Correlation-Id"].FirstOrDefault();
        req.Headers.TryAddWithoutValidation(
            "X-Correlation-Id",
            string.IsNullOrWhiteSpace(correlationId) ? Guid.NewGuid().ToString() : correlationId);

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

        return req;
    }

    private sealed record CriterioRubricaS2Response(
        Guid Id,
        string Nombre,
        decimal Peso,
        decimal Minimo,
        decimal Maximo);

    private sealed record RubricaProgramaS2Response(
        Guid ProgramaId,
        int Version,
        string? MetodoConsolidacion,
        decimal? UmbralDiscrepancia,
        IReadOnlyList<CriterioRubricaS2Response>? Criterios);
}
