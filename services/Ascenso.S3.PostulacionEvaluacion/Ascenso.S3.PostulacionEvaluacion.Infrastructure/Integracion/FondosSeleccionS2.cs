using System.Net.Http.Json;
using Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Comites;
using Ascenso.S3.PostulacionEvaluacion.Application.Puertos;
using Ascenso.S3.PostulacionEvaluacion.Domain.Servicios;
using Ascenso.SharedKernel.TiposBase;
using Microsoft.Extensions.Configuration;

namespace Ascenso.S3.PostulacionEvaluacion.Infrastructure.Integracion;

internal sealed class FondosSeleccionS2(HttpClient http, IConfiguration config, IConsultorCatalogoS2 catalogo)
    : IFondosSeleccion
{
    private sealed record Saldo(decimal? Disponible, int? CupoDisponible);
    private static ExcepcionDeDominio Indisponible() =>
        new("No se pudo verificar la disponibilidad de S2.", "FONDOS_NO_DISPONIBLES");

    public async Task<Fondos> ConsultarAsync(Guid programa, CancellationToken ct)
    {
        var token = config["Integracion:S2:TokenFondos"];
        var raiz = config["Integracion:S2:BaseUrl"]?.TrimEnd('/');
        if (string.IsNullOrWhiteSpace(token) || !Uri.TryCreate(raiz, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttps && !uri.IsLoopback)) throw Indisponible();
        var datos = await catalogo.ObtenerProgramaAsync(programa, ct);
        if (datos is not { Activo: true, MontoPeriodo: > 0, DuracionPeriodos: > 0 } || datos.ProgramaId != programa) throw Indisponible();
        using var req = new HttpRequestMessage(HttpMethod.Get, $"{raiz}/internal/v1/fondos/{programa}/disponibilidad");
        req.Headers.Authorization = new("Bearer", token);
        try
        {
            using var respuesta = await http.SendAsync(req, ct);
            if (!respuesta.IsSuccessStatusCode) throw Indisponible();
            var saldo = await respuesta.Content.ReadFromJsonAsync<Saldo>(ct);
            if (saldo?.Disponible is not decimal monto || saldo.CupoDisponible is not int cupo) throw Indisponible();
            // S2 reserva el importe de toda la duración al emitir la oferta (HU-12.1).
            return new(monto, cupo, datos.MontoPeriodo * datos.DuracionPeriodos.Value);
        }
        catch (Exception e) when (!ct.IsCancellationRequested &&
            e is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            throw Indisponible();
        }
    }
}