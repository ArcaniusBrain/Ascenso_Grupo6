using Ascenso.Messaging.Outbox;
using Ascenso.S2.CatalogoFondos.Domain.Agregados;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.S2.CatalogoFondos.Infrastructure.Persistencia;

/// <summary>
/// DbContext exclusivo de S2 Catálogo y Fondos (schema aislado s2_catalogo_fondos en PostgreSQL, ADR-05).
/// Incluye Outbox/Inbox y RegistroDecision append-only (ADR-12, ADR-13, D-6).
/// </summary>
public sealed class CatalogoFondosDbContext : DbContext
{
    public const string Schema = "s2_catalogo_fondos";

    public DbSet<CalendarioAcademico> CalendariosAcademicos => Set<CalendarioAcademico>();
    public DbSet<PeriodoAcademico> PeriodosAcademicos => Set<PeriodoAcademico>();
    public DbSet<InicioInscripcionesPeriodo> IniciosInscripcionesPeriodo => Set<InicioInscripcionesPeriodo>();
    public DbSet<UniversidadAliada> UniversidadesAliadas => Set<UniversidadAliada>();
    public DbSet<CarreraElegible> CarrerasElegibles => Set<CarreraElegible>();
    public DbSet<CostoMatricula> CostosMatricula => Set<CostoMatricula>();
    public DbSet<Programa> Programas => Set<Programa>();
    public DbSet<RestriccionElegibilidad> RestriccionesElegibilidad => Set<RestriccionElegibilidad>();
    public DbSet<AsociacionDonantePrograma> AsociacionesDonantesPrograma => Set<AsociacionDonantePrograma>();
    public DbSet<Donante> Donantes => Set<Donante>();
    public DbSet<Aporte> Aportes => Set<Aporte>();
    public DbSet<PresupuestoPrograma> PresupuestosPrograma => Set<PresupuestoPrograma>();
    public DbSet<CupoCiclo> CuposCiclo => Set<CupoCiclo>();
    public DbSet<ReservaPresupuesto> ReservasPresupuesto => Set<ReservaPresupuesto>();
    public DbSet<OperacionIdempotenteCatalogo> OperacionesIdempotentes => Set<OperacionIdempotenteCatalogo>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();

    public CatalogoFondosDbContext(DbContextOptions<CatalogoFondosDbContext> options) : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        if (Database.ProviderName?.Contains("Npgsql", StringComparison.OrdinalIgnoreCase) == true)
        {
            modelBuilder.HasDefaultSchema(Schema);
        }

        modelBuilder.ConfigurarOutboxEInbox();
        modelBuilder.ConfigurarRegistroDecisiones();
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CatalogoFondosDbContext).Assembly);
    }
}
