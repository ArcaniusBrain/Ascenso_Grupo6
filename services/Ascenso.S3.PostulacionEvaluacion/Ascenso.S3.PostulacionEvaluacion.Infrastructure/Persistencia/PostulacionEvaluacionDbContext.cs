using Ascenso.Messaging.Outbox;
using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;
using Ascenso.SharedKernel.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.S3.PostulacionEvaluacion.Infrastructure.Persistencia;

/// <summary>
/// DbContext exclusivo de S3 Postulación y Evaluación (schema aislado s3_postulacion_evaluacion en PostgreSQL, ADR-05).
/// Incluye Outbox/Inbox y RegistroDecision append-only (ADR-12, ADR-13, D-6).
/// </summary>
public sealed class PostulacionEvaluacionDbContext : DbContext
{
    public const string Schema = "s3_postulacion_evaluacion";

    public DbSet<CicloPostulacion> CiclosPostulacion => Set<CicloPostulacion>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();

    public PostulacionEvaluacionDbContext(DbContextOptions<PostulacionEvaluacionDbContext> options) : base(options)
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

        modelBuilder.Entity<CicloPostulacion>(builder =>
        {
            builder.ToTable("ciclos_postulacion");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(x => x.ProgramaId).HasColumnName("programa_id").IsRequired();

            builder.Property(x => x.CodigoPeriodo)
                .HasColumnName("codigo_periodo")
                .HasConversion(c => c.Valor, s => new CodigoPeriodo(s))
                .HasMaxLength(20)
                .IsRequired();

            builder.Property(x => x.FechaApertura).HasColumnName("fecha_apertura").IsRequired();
            builder.Property(x => x.FechaCierre).HasColumnName("fecha_cierre").IsRequired();
            builder.Property(x => x.CupoNuevos).HasColumnName("cupo_nuevos").IsRequired();
            builder.Property(x => x.Publicado).HasColumnName("publicado").IsRequired();
            builder.Property(x => x.FechaPublicacionUtc).HasColumnName("fecha_publicacion_utc");

            builder.ConfigurarVersionExplicita<CicloPostulacion, Guid>();

            builder.OwnsMany(x => x.Criterios, criterios =>
            {
                criterios.ToJson("criterios_json");
                criterios.Property(c => c.Tipo).HasConversion<string>().IsRequired();
                criterios.Property(c => c.Operador).HasConversion<string>().IsRequired();
                criterios.Property(c => c.Valor).IsRequired();
            });
            builder.Navigation(x => x.Criterios).UsePropertyAccessMode(PropertyAccessMode.Field);

            builder.OwnsMany(x => x.Documentos, documentos =>
            {
                documentos.ToJson("documentos_json");
                documentos.Property(d => d.Nombre).IsRequired();
                documentos.Property(d => d.Obligatorio).IsRequired();
            });
            builder.Navigation(x => x.Documentos).UsePropertyAccessMode(PropertyAccessMode.Field);

            builder.HasIndex(x => new { x.Publicado, x.FechaApertura, x.FechaCierre })
                .HasDatabaseName("ix_ciclos_postulacion_publicado_ventana");

            builder.HasIndex(x => new { x.ProgramaId, x.CodigoPeriodo })
                .HasDatabaseName("ix_ciclos_postulacion_programa_periodo");
        });
    }
}
