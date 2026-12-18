using Ascenso.SharedKernel.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Ascenso.S5.SeguimientoAcademico.Infrastructure.Persistencia;

/// <summary>
/// Siembra de desarrollo de las referencias que aún no tienen evento productor (design.md §4): periodos,
/// universidades, personas y condiciones de permanencia de programas configurados antes de RF-25. Los datos vienen de la sección <c>SembradoDesarrollo</c> de la configuración, de modo
/// que no se inventan identificadores. Solo se ejecuta en el entorno Development (Program.cs) y es idempotente.
/// </summary>
public static class SembradorReferenciasDesarrollo
{
    public const string Seccion = "SembradoDesarrollo";

    public sealed class Opciones
    {
        public List<string> Periodos { get; set; } = [];
        public List<UniversidadSembrada> Universidades { get; set; } = [];
        public List<PersonaSembrada> Personas { get; set; } = [];
        public List<CondicionesSembradas> Condiciones { get; set; } = [];
    }

    /// <summary>
    /// Condiciones de permanencia de un programa de S2 que todavía no publicó <c>CondicionesPermanenciaConfiguradas.v1</c>
    /// (RF-25, design.md §3). El <c>ProgramaId</c> debe ser el real de S2: no se inventan programas.
    /// </summary>
    public sealed class CondicionesSembradas
    {
        public Guid ProgramaId { get; set; }
        public decimal PromedioMinimo { get; set; }
        public bool ExigeHorasServicio { get; set; }
        public int? HorasServicio { get; set; }
        public List<string> ReportesExigidos { get; set; } = [];
    }

    public sealed class UniversidadSembrada
    {
        public Guid UniversidadId { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public string ViaDatosAcademicos { get; set; } = "MANUAL";
    }

    public sealed class PersonaSembrada
    {
        public Guid PostulanteId { get; set; }
        public string NombreCompleto { get; set; } = string.Empty;
    }

    public static Opciones LeerOpciones(IConfiguration configuration) =>
        configuration.GetSection(Seccion).Get<Opciones>() ?? new Opciones();

    /// <summary>Inserta lo que falte y devuelve cuántas filas agregó.</summary>
    public static async Task<int> SembrarAsync(SeguimientoDbContext db, Opciones opciones, CancellationToken ct = default)
    {
        var agregadas = 0;

        foreach (var codigo in opciones.Periodos.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => new CodigoPeriodo(p).Valor).Distinct())
        {
            if (!await db.ReferenciasPeriodos.AnyAsync(p => p.CodigoPeriodo == codigo, ct))
            {
                db.ReferenciasPeriodos.Add(new ReferenciaPeriodoRegistrado { CodigoPeriodo = codigo });
                agregadas++;
            }
        }

        foreach (var universidad in opciones.Universidades.Where(u => u.UniversidadId != Guid.Empty && !string.IsNullOrWhiteSpace(u.Nombre)))
        {
            if (!await db.ReferenciasUniversidades.AnyAsync(u => u.UniversidadId == universidad.UniversidadId, ct))
            {
                db.ReferenciasUniversidades.Add(new ReferenciaUniversidadAliada
                {
                    UniversidadId = universidad.UniversidadId,
                    Nombre = universidad.Nombre.Trim(),
                    ViaDatosAcademicos = universidad.ViaDatosAcademicos.Trim().ToUpperInvariant()
                });
                agregadas++;
            }
        }

        foreach (var persona in opciones.Personas.Where(p => p.PostulanteId != Guid.Empty && !string.IsNullOrWhiteSpace(p.NombreCompleto)))
        {
            if (!await db.ReferenciasPersonas.AnyAsync(p => p.PostulanteId == persona.PostulanteId, ct))
            {
                db.ReferenciasPersonas.Add(new ReferenciaPersonaBecaria
                {
                    PostulanteId = persona.PostulanteId,
                    NombreCompleto = persona.NombreCompleto.Trim()
                });
                agregadas++;
            }
        }

        foreach (var condiciones in opciones.Condiciones.Where(c => c.ProgramaId != Guid.Empty && c.PromedioMinimo >= 0m))
        {
            // Nunca pisa una foto real recibida por evento: solo agrega programas que S5 no conoce.
            if (!await db.ReferenciasCondicionesPrograma.AnyAsync(c => c.ProgramaId == condiciones.ProgramaId, ct))
            {
                db.ReferenciasCondicionesPrograma.Add(new ReferenciaCondicionesPrograma
                {
                    ProgramaId = condiciones.ProgramaId,
                    PromedioMinimo = condiciones.PromedioMinimo,
                    ExigeHorasServicio = condiciones.ExigeHorasServicio,
                    HorasServicio = condiciones.ExigeHorasServicio ? condiciones.HorasServicio : null,
                    ReportesExigidos = string.Join(
                        ReferenciaCondicionesPrograma.SeparadorReportes,
                        condiciones.ReportesExigidos.Select(r => (r ?? string.Empty).Trim()).Where(r => r.Length > 0)),
                    // Fecha mínima segura: cualquier foto real de S2 la reemplaza.
                    ActualizadoEnUtc = DateTimeOffset.UnixEpoch
                });
                agregadas++;
            }
        }

        if (agregadas > 0)
        {
            await db.SaveChangesAsync(ct);
        }

        return agregadas;
    }
}
