using Ascenso.Messaging.Outbox;
using Ascenso.S5.SeguimientoAcademico.Domain.Agregados;
using Ascenso.SharedKernel.Trazabilidad;
using Ascenso.SharedKernel.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.S5.SeguimientoAcademico.Infrastructure.Persistencia;

/// <summary>Contexto de S5 sobre el schema propio s5_seguimiento (ADR-05).</summary>
public sealed class SeguimientoDbContext(DbContextOptions<SeguimientoDbContext> options) : DbContext(options)
{
    public const string Schema = "s5_seguimiento";

    public DbSet<PlazoReporte> PlazosReporte => Set<PlazoReporte>();
    public DbSet<ReporteAcademico> ReportesAcademicos => Set<ReporteAcademico>();
    public DbSet<ReferenciaBecaSeguimiento> ReferenciasBecas => Set<ReferenciaBecaSeguimiento>();
    public DbSet<ReferenciaPeriodoRegistrado> ReferenciasPeriodos => Set<ReferenciaPeriodoRegistrado>();
    public DbSet<ReferenciaUniversidadAliada> ReferenciasUniversidades => Set<ReferenciaUniversidadAliada>();
    public DbSet<ReferenciaPersonaBecaria> ReferenciasPersonas => Set<ReferenciaPersonaBecaria>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();
    public DbSet<RegistroDecision> RegistrosDecision => Set<RegistroDecision>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        if (Database.ProviderName?.Contains("Npgsql", StringComparison.OrdinalIgnoreCase) == true)
        {
            modelBuilder.HasDefaultSchema(Schema);
        }

        modelBuilder.Entity<PlazoReporte>(builder =>
        {
            builder.ToTable("plazos_reporte");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(x => x.ProgramaId).HasColumnName("programa_id").IsRequired();
            builder.Property(x => x.Periodo)
                .HasColumnName("codigo_periodo")
                .HasConversion(p => p.Valor, v => new CodigoPeriodo(v))
                .HasMaxLength(20)
                .IsRequired();
            builder.Property(x => x.FechaLimite)
                .HasColumnName("fecha_limite")
                .HasConversion(f => f.Fecha, v => new FechaLimite(v))
                .IsRequired();
            builder.ConfigurarVersionExplicita<PlazoReporte, Guid>();

            // DDD_v3.3 §986: un único plazo por programa y periodo, también frente a dos coordinadores simultáneos.
            builder.HasIndex(x => new { x.ProgramaId, x.Periodo })
                .IsUnique()
                .HasDatabaseName("ux_plazos_reporte_programa_periodo");
        });

        modelBuilder.Entity<ReporteAcademico>(builder =>
        {
            builder.ToTable("reportes_academicos");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(x => x.BecaId).HasColumnName("beca_id").IsRequired();
            builder.Property(x => x.Periodo)
                .HasColumnName("codigo_periodo")
                .HasConversion(p => p.Valor, v => new CodigoPeriodo(v))
                .HasMaxLength(20)
                .IsRequired();
            builder.Property(x => x.Promedio)
                .HasColumnName("promedio")
                .HasConversion(p => p.Valor, v => new Promedio(v))
                .HasPrecision(5, 2)
                .IsRequired();
            builder.Property(x => x.MateriasAprobadas).HasColumnName("materias_aprobadas").IsRequired();
            builder.Property(x => x.MateriasReprobadas).HasColumnName("materias_reprobadas").IsRequired();
            builder.OwnsOne(x => x.Matricula, matricula =>
            {
                matricula.Property(m => m.TextoOriginal).HasColumnName("estado_matricula_original").HasMaxLength(200).IsRequired();
                matricula.Property(m => m.Clasificacion)
                    .HasColumnName("estado_matricula_clasificado")
                    .HasConversion<string>()
                    .HasMaxLength(20)
                    .IsRequired();
            });
            builder.Navigation(x => x.Matricula).IsRequired();
            builder.Property(x => x.Origen).HasColumnName("origen").HasConversion<string>().HasMaxLength(30).IsRequired();
            builder.Property(x => x.UniversidadOrigenId).HasColumnName("universidad_origen_id");
            builder.Property(x => x.AutorId).HasColumnName("autor_id").IsRequired();
            builder.Property(x => x.EntregadoUtc).HasColumnName("entregado_utc").IsRequired();
            builder.Property(x => x.Tardio).HasColumnName("tardio").IsRequired();
            builder.ConfigurarVersionExplicita<ReporteAcademico, Guid>();

            builder.HasIndex(x => x.BecaId).HasDatabaseName("ix_reportes_academicos_beca");
            builder.HasIndex(x => new { x.Tardio, x.Periodo }).HasDatabaseName("ix_reportes_academicos_tardio_periodo");
        });

        modelBuilder.Entity<ReferenciaBecaSeguimiento>(builder =>
        {
            builder.ToTable("referencia_becas");
            builder.HasKey(x => x.BecaId);
            builder.Property(x => x.BecaId).HasColumnName("beca_id").ValueGeneratedNever();
            builder.Property(x => x.ProgramaId).HasColumnName("programa_id").IsRequired();
            builder.Property(x => x.UniversidadId).HasColumnName("universidad_id");
            builder.Property(x => x.PostulanteId).HasColumnName("postulante_id").IsRequired();
            builder.Property(x => x.PropietarioUsuarioId).HasColumnName("propietario_usuario_id").IsRequired();
            builder.Property(x => x.CodigoPeriodo).HasColumnName("codigo_periodo").HasMaxLength(20).IsRequired();
            builder.HasIndex(x => x.PropietarioUsuarioId).HasDatabaseName("ix_referencia_becas_propietario");
            builder.HasIndex(x => x.UniversidadId).HasDatabaseName("ix_referencia_becas_universidad");
            builder.HasIndex(x => x.ProgramaId).HasDatabaseName("ix_referencia_becas_programa");
        });

        modelBuilder.Entity<ReferenciaPeriodoRegistrado>(builder =>
        {
            builder.ToTable("referencia_periodos");
            builder.HasKey(x => x.CodigoPeriodo);
            builder.Property(x => x.CodigoPeriodo).HasColumnName("codigo_periodo").HasMaxLength(20).ValueGeneratedNever();
        });

        modelBuilder.Entity<ReferenciaUniversidadAliada>(builder =>
        {
            builder.ToTable("referencia_universidades");
            builder.HasKey(x => x.UniversidadId);
            builder.Property(x => x.UniversidadId).HasColumnName("universidad_id").ValueGeneratedNever();
            builder.Property(x => x.Nombre).HasColumnName("nombre").HasMaxLength(200).IsRequired();
            builder.Property(x => x.ViaDatosAcademicos).HasColumnName("via_datos_academicos").HasMaxLength(20).IsRequired();
        });

        modelBuilder.Entity<ReferenciaPersonaBecaria>(builder =>
        {
            builder.ToTable("referencia_personas");
            builder.HasKey(x => x.PostulanteId);
            builder.Property(x => x.PostulanteId).HasColumnName("postulante_id").ValueGeneratedNever();
            builder.Property(x => x.NombreCompleto).HasColumnName("nombre_completo").HasMaxLength(200).IsRequired();
        });

        modelBuilder.ConfigurarOutboxEInbox();
        modelBuilder.ConfigurarRegistroDecisiones();
    }
}
