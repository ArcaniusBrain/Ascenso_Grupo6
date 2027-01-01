using Ascenso.S4.Becas.Application.CasosDeUso.Ofertas;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Servicios;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.S4.Becas.Infrastructure.Persistencia;

/// <summary>
/// Consulta los beneficios vigentes y ofertas pendientes de una persona en <c>s4_becas</c>
/// para la frontera privada S3 -> S4 de prevención de doble beneficio (HU-01.2, C2, C3, R39, S6).
/// Aplica <see cref="PoliticaEstadoBeca.CuentaComoActiva"/> (excluye <c>Inactiva</c>, <c>Revocada</c> y <c>Concluida</c>).
/// </summary>
public sealed class ConsultaBeneficiosVigentesPersonaEfCore(BecaDbContext db)
    : IConsultaBeneficiosVigentesPersona
{
    public async Task<IReadOnlyList<BeneficioVigenteInternoDto>> ListarVigentesAsync(
        Guid personaId,
        string? codigoPeriodo,
        CancellationToken ct = default)
    {
        var resultado = new List<BeneficioVigenteInternoDto>();
        var becasAgregadas = new HashSet<Guid>();
        var ofertasAgregadas = new HashSet<Guid>();

        var becasPersona = await db.Becas
            .AsNoTracking()
            .Include(b => b.Tramos)
            .Where(b => b.PostulanteId == personaId)
            .ToListAsync(ct);

        var becasPorId = becasPersona.ToDictionary(b => b.Id);

        // 1. Beneficios registrados en el agregado BeneficiosPersona que siguen contando como activos.
        var agregado = await db.BeneficiosPersonas
            .AsNoTracking()
            .Include(bp => bp.Beneficios)
            .FirstOrDefaultAsync(bp => bp.PostulanteId == personaId, ct);

        if (agregado is not null)
        {
            foreach (var b in agregado.Beneficios.Where(x => x.CuentaComoActiva))
            {
                if (!string.IsNullOrWhiteSpace(codigoPeriodo)
                    && !string.Equals(b.Periodo.Valor, codigoPeriodo, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var estadoTexto = "Activa";
                if (becasPorId.TryGetValue(b.BecaId, out var becaAsociada))
                {
                    if (!PoliticaEstadoBeca.CuentaComoActiva(becaAsociada.Estado))
                    {
                        continue;
                    }

                    estadoTexto = becaAsociada.Estado.ToString();
                }

                resultado.Add(new BeneficioVigenteInternoDto(
                    BecaId: b.BecaId,
                    OfertaId: b.OfertaId,
                    ProgramaId: b.ProgramaId,
                    CodigoPeriodo: b.Periodo.Valor,
                    Alcance: MapearAlcance(b.Alcance),
                    MontoPeriodo: b.MontoPeriodo.Cantidad,
                    Moneda: b.MontoPeriodo.Moneda,
                    Estado: estadoTexto));

                becasAgregadas.Add(b.BecaId);
                ofertasAgregadas.Add(b.OfertaId);
            }
        }

        // 2. Becas vigentes en s4_becas que no estuviesen ya reflejadas en BeneficiosPersona.
        foreach (var beca in becasPersona.Where(b => PoliticaEstadoBeca.CuentaComoActiva(b.Estado) && !becasAgregadas.Contains(b.Id)))
        {
            var tramo = !string.IsNullOrWhiteSpace(codigoPeriodo)
                ? beca.Tramos.FirstOrDefault(t => string.Equals(t.Periodo.Valor, codigoPeriodo, StringComparison.OrdinalIgnoreCase))
                : beca.Tramos.OrderByDescending(t => t.Periodo.Valor).FirstOrDefault();

            if (tramo is null && !string.IsNullOrWhiteSpace(codigoPeriodo))
            {
                continue;
            }

            resultado.Add(new BeneficioVigenteInternoDto(
                BecaId: beca.Id,
                OfertaId: beca.OfertaId,
                ProgramaId: beca.ProgramaId,
                CodigoPeriodo: tramo?.Periodo.Valor ?? codigoPeriodo ?? string.Empty,
                Alcance: MapearAlcance(beca.Alcance),
                MontoPeriodo: tramo?.MontoAprobado.Cantidad ?? 0m,
                Moneda: tramo?.MontoAprobado.Moneda ?? "USD",
                Estado: beca.Estado.ToString()));

            becasAgregadas.Add(beca.Id);
            ofertasAgregadas.Add(beca.OfertaId);
        }

        // 3. Ofertas pendientes de respuesta (cuentan para no doble beneficio en HU-01.2 / C2).
        var ofertasPendientes = await db.Ofertas
            .AsNoTracking()
            .Where(o => o.PostulanteId == personaId && o.Estado == EstadoOferta.Pendiente)
            .ToListAsync(ct);

        if (ofertasPendientes.Count > 0)
        {
            var programaIds = ofertasPendientes.Select(o => o.ProgramaId).Distinct().ToList();
            var alcancesPorPrograma = await db.ReferenciasProgramas
                .AsNoTracking()
                .Where(p => programaIds.Contains(p.ProgramaId))
                .ToDictionaryAsync(p => p.ProgramaId, p => p.Alcance, ct);

            foreach (var oferta in ofertasPendientes.Where(o => !ofertasAgregadas.Contains(o.Id)))
            {
                if (!string.IsNullOrWhiteSpace(codigoPeriodo)
                    && !string.Equals(oferta.Periodo.Valor, codigoPeriodo, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var alcance = alcancesPorPrograma.TryGetValue(oferta.ProgramaId, out var a)
                    ? MapearAlcance(a)
                    : "PARCIAL";

                resultado.Add(new BeneficioVigenteInternoDto(
                    BecaId: null,
                    OfertaId: oferta.Id,
                    ProgramaId: oferta.ProgramaId,
                    CodigoPeriodo: oferta.Periodo.Valor,
                    Alcance: alcance,
                    MontoPeriodo: oferta.Monto.Cantidad,
                    Moneda: oferta.Monto.Moneda,
                    Estado: "OfertaPendiente"));

                ofertasAgregadas.Add(oferta.Id);
            }
        }

        return resultado;
    }

    private static string MapearAlcance(Alcance alcance) =>
        alcance == Alcance.Completo ? "COMPLETO" : "PARCIAL";
}
