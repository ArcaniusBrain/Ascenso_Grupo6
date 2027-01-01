using System.Text.Json;
using Ascenso.Messaging.Outbox;
using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;
using Ascenso.S3.PostulacionEvaluacion.Domain.ValueObjects;
using Ascenso.SharedKernel.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Ascenso.S3.PostulacionEvaluacion.Infrastructure.Persistencia;

/// <summary>
/// DbContext exclusivo de S3 Postulación y Evaluación (schema aislado s3_postulacion_evaluacion en PostgreSQL, ADR-05).
/// Incluye Outbox/Inbox, RegistroDecision append-only (ADR-12, ADR-13, D-6) y auditoría append-only de accesos denegados.
/// </summary>
public sealed class PostulacionEvaluacionDbContext : DbContext
{
    public const string Schema = "s3_postulacion_evaluacion";

    public DbSet<CicloPostulacion> CiclosPostulacion => Set<CicloPostulacion>();
    public DbSet<Postulante> Postulantes => Set<Postulante>();
    public DbSet<ConflictoInteres> Conflictos => Set<ConflictoInteres>();

    public DbSet<Postulacion> Postulaciones => Set<Postulacion>();
    public DbSet<AuditoriaAccesoDenegado> AuditoriaAccesosDenegados => Set<AuditoriaAccesoDenegado>();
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

        modelBuilder.Entity<Comite>(builder =>
        {
            builder.ToTable("comites");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(x => x.ProgramaId).HasColumnName("programa_id");
            builder.HasIndex(x => x.ProgramaId).IsUnique().HasDatabaseName("ux_comites_programa");
            builder.Property(x => x.AutorId).HasColumnName("autor_id");
            builder.Property(x => x.Autor).HasColumnName("autor");
            builder.Property(x => x.ModificadoEnUtc).HasColumnName("modificado_en_utc");
            builder.ConfigurarVersionExplicita<Comite, Guid>();
            builder.OwnsMany(x => x.Miembros, miembros =>
            {
                miembros.ToJson("miembros");
            });
            builder.Navigation(x => x.Miembros).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<ConflictoInteres>(b =>
        {
            b.ToTable("conflictos_interes");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).ValueGeneratedNever();
            b.HasIndex(x => new { x.UsuarioId, x.PostulanteId }).IsUnique().HasDatabaseName("ux_conflicto_usuario_postulante");
            b.ConfigurarVersionExplicita<ConflictoInteres, Guid>();
        });
        ConfigurarCicloPostulacion(modelBuilder);
        ConfigurarPostulante(modelBuilder);
        ConfigurarPostulacion(modelBuilder);
        ConfigurarAuditoriaAccesosDenegados(modelBuilder);
    }

    private static void ConfigurarCicloPostulacion(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Evaluacion>(b =>
        {
            b.ToTable("evaluaciones", Schema);
            b.HasKey(e => e.Id);
            b.ConfigurarVersionExplicita<Evaluacion, Guid>();
            b.HasIndex(e => new { e.PostulacionId, e.EvaluadorId }).IsUnique();
            b.HasOne<Postulacion>().WithMany().HasForeignKey(e => e.PostulacionId).OnDelete(DeleteBehavior.Restrict);
            b.Property(e => e.Puntuaciones).HasConversion(
                v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
                v => Array.AsReadOnly(JsonSerializer.Deserialize<Puntuacion[]>(v, (JsonSerializerOptions?)null)!))
                .Metadata.SetValueComparer(new ValueComparer<IReadOnlyList<Puntuacion>>(
                    (a,b) => a!.SequenceEqual(b!), a => a.Count, a => a.ToArray()));
        });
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
            builder.Property(c => c.RubricaAplicada).HasColumnName("rubrica_aplicada").HasConversion(
                v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
                v => JsonSerializer.Deserialize<RubricaAplicada>(v, (JsonSerializerOptions?)null));
            builder.Property(c => c.CierreRevision).HasColumnName("cierre_revision");
            builder.Property(c => c.AbiertoPor).HasColumnName("abierto_por");
            builder.Property(c => c.EvaluacionAbiertaUtc).HasColumnName("evaluacion_abierta_utc");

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

    private static void ConfigurarPostulante(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Postulante>(builder =>
        {
            builder.ToTable("postulantes");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();

            builder.Property(x => x.Cedula)
                .HasColumnName("cedula_normalizada")
                .HasConversion(c => c.Numero, s => new Cedula(s))
                .HasMaxLength(20)
                .IsRequired();

            builder.HasIndex(x => x.Cedula)
                .IsUnique()
                .HasDatabaseName("ux_postulantes_cedula_normalizada");

            builder.OwnsOne(x => x.Contacto, contacto =>
            {
                contacto.Property(c => c.Correo)
                    .HasColumnName("correo")
                    .HasMaxLength(200)
                    .IsRequired();

                contacto.Property(c => c.Telefono)
                    .HasColumnName("telefono")
                    .HasMaxLength(30)
                    .IsRequired();
            });
            builder.Navigation(x => x.Contacto).IsRequired();

            builder.Property(x => x.UniversidadId).HasColumnName("universidad_id");

            builder.Property(x => x.Condicion)
                .HasColumnName("condicion")
                .HasConversion<string>()
                .HasMaxLength(20);

            builder.ComplexProperty(x => x.PerfilAcademico, academico =>
            {
                academico.IsRequired();

                academico.Property(p => p.Carrera)
                    .HasColumnName("carrera")
                    .HasMaxLength(150);

                academico.Property(p => p.PeriodoActual)
                    .HasColumnName("periodo_actual")
                    .HasConversion(
                        p => p == null ? null : p.Valor,
                        s => string.IsNullOrWhiteSpace(s) ? null : new CodigoPeriodo(s))
                    .HasMaxLength(20);
            });

            builder.OwnsOne(x => x.DatosSocioeconomicos, socio =>
            {
                socio.Property(d => d.IngresoFamiliar)
                    .HasColumnName("ingreso_familiar")
                    .HasPrecision(14, 2);

                socio.Property(d => d.MonedaIngreso)
                    .HasColumnName("moneda_ingreso")
                    .HasMaxLength(10)
                    .IsRequired();

                socio.Property(d => d.ComposicionFamiliar)
                    .HasColumnName("composicion_familiar");
            });
            builder.Navigation(x => x.DatosSocioeconomicos).IsRequired();

            builder.Property(x => x.CreadoEnUtc).HasColumnName("creado_en_utc").IsRequired();
            builder.Property(x => x.ActualizadoEnUtc).HasColumnName("actualizado_en_utc").IsRequired();

            builder.ConfigurarVersionExplicita<Postulante, Guid>();
        });
    }

    private static void ConfigurarPostulacion(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Postulacion>(builder =>
        {
            builder.ToTable("postulaciones");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();

            builder.Property(x => x.PostulanteId).HasColumnName("postulante_id").IsRequired();
            builder.Property(x => x.CicloId).HasColumnName("ciclo_id").IsRequired();
            builder.Property(x => x.ProgramaId).HasColumnName("programa_id").IsRequired();

            builder.Property(x => x.CodigoPeriodo)
                .HasColumnName("codigo_periodo")
                .HasConversion(c => c.Valor, s => new CodigoPeriodo(s))
                .HasMaxLength(20)
                .IsRequired();

            builder.Property(x => x.Estado)
                .HasColumnName("estado")
                .HasConversion<string>()
                .HasMaxLength(30)
                .IsRequired();

            builder.Property(x => x.MotivoRetiro)
                .HasColumnName("motivo_retiro")
                .HasConversion<string>()
                .HasMaxLength(30);

            builder.Property(x => x.FechaPostulacionUtc).HasColumnName("fecha_postulacion_utc").IsRequired();
            builder.Property(x => x.FechaRetiroUtc).HasColumnName("fecha_retiro_utc");
            builder.Property(x => x.JustificacionRetiro).HasColumnName("justificacion_retiro").HasMaxLength(1000);
            builder.Property(x => x.OfertaPendienteId).HasColumnName("oferta_pendiente_id");

            var motivoComparer = new ValueComparer<MotivoNoElegibilidad?>(
                (a, b) => SerializarMotivoNoElegibilidad(a) == SerializarMotivoNoElegibilidad(b),
                m => m == null ? 0 : SerializarMotivoNoElegibilidad(m)!.GetHashCode(StringComparison.Ordinal),
                m => m == null ? null : DeserializarMotivoNoElegibilidad(SerializarMotivoNoElegibilidad(m)));

            builder.Property(x => x.MotivoNoElegibilidad)
                .HasColumnName("motivo_no_elegibilidad_json")
                .HasColumnType("text")
                .HasConversion(
                    m => SerializarMotivoNoElegibilidad(m),
                    s => DeserializarMotivoNoElegibilidad(s))
                .Metadata.SetValueComparer(motivoComparer);

            builder.Property(x => x.VerificadaEnUtc).HasColumnName("verificada_en_utc");
            builder.Property(x => x.ViaPromedioVerificado)
                .HasColumnName("promedio_via_entrada")
                .HasConversion<string>()
                .HasMaxLength(30);
            builder.Property(x => x.OrigenPromedioVerificado)
                .HasColumnName("promedio_origen")
                .HasMaxLength(200);

            builder.OwnsOne(x => x.CopiaPerfil, copia =>
            {
                copia.Property(c => c.TomadaEnUtc).HasColumnName("copia_tomada_en_utc").IsRequired();
                copia.Property(c => c.UniversidadId).HasColumnName("copia_universidad_id").IsRequired();
                copia.Property(c => c.Condicion)
                    .HasColumnName("copia_condicion")
                    .HasConversion<string>()
                    .HasMaxLength(20)
                    .IsRequired();
                copia.Property(c => c.Carrera)
                    .HasColumnName("copia_carrera")
                    .HasMaxLength(150)
                    .IsRequired();
                copia.Property(c => c.PeriodoActual)
                    .HasColumnName("copia_periodo_actual")
                    .HasConversion(p => p.Valor, s => new CodigoPeriodo(s))
                    .HasMaxLength(20)
                    .IsRequired();
                copia.Property(c => c.IngresoFamiliar)
                    .HasColumnName("copia_ingreso_familiar")
                    .HasPrecision(14, 2)
                    .IsRequired();
                copia.Property(c => c.MonedaIngreso)
                    .HasColumnName("copia_moneda_ingreso")
                    .HasMaxLength(10)
                    .IsRequired();
                copia.Property(c => c.ComposicionFamiliar)
                    .HasColumnName("copia_composicion_familiar")
                    .IsRequired();
            });
            builder.Navigation(x => x.CopiaPerfil).IsRequired();

            builder.ConfigurarVersionExplicita<Postulacion, Guid>();
            builder.Property(p => p.Consolidado).HasColumnName("consolidado").HasConversion(
                v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
                v => JsonSerializer.Deserialize<Consolidacion>(v, (JsonSerializerOptions?)null));
            builder.Property(p => p.Seleccion).HasColumnName("seleccion").HasConversion(
                v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
                v => JsonSerializer.Deserialize<Seleccion>(v, (JsonSerializerOptions?)null));
            builder.Property(p => p.Espera).HasColumnName("espera").HasConversion(
                v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
                v => JsonSerializer.Deserialize<ListaEspera>(v, (JsonSerializerOptions?)null));

            builder.HasOne<Postulante>()
                .WithMany()
                .HasForeignKey(x => x.PostulanteId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne<CicloPostulacion>()
                .WithMany()
                .HasForeignKey(x => x.CicloId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasMany(x => x.Documentos)
                .WithOne()
                .HasForeignKey(d => d.PostulacionId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.Navigation(x => x.Documentos).UsePropertyAccessMode(PropertyAccessMode.Field);

            builder.HasMany(x => x.EvaluadoresAsignados)
                .WithOne()
                .HasForeignKey(a => a.PostulacionId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.Navigation(x => x.EvaluadoresAsignados).UsePropertyAccessMode(PropertyAccessMode.Field);

            builder.HasIndex(x => x.PostulanteId)
                .HasDatabaseName("ix_postulaciones_postulante");

            builder.HasIndex(x => new { x.CicloId, x.Estado })
                .HasDatabaseName("ix_postulaciones_ciclo_estado");

            builder.HasIndex(x => new { x.ProgramaId, x.CodigoPeriodo })
                .HasDatabaseName("ix_postulaciones_programa_periodo");
        });

        modelBuilder.Entity<DocumentoCargado>(builder =>
        {
            builder.ToTable("postulacion_documentos");
            builder.HasKey(d => d.Id);
            builder.Property(d => d.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(d => d.PostulacionId).HasColumnName("postulacion_id").IsRequired();
            builder.Property(d => d.Nombre).HasColumnName("nombre").HasMaxLength(200).IsRequired();
            builder.Property(d => d.Obligatorio).HasColumnName("obligatorio").IsRequired();
            builder.Property(d => d.Estado)
                .HasColumnName("estado")
                .HasConversion<string>()
                .HasMaxLength(30)
                .IsRequired();

            builder.Property(d => d.Referencia)
                .HasColumnName("referencia_archivo")
                .HasConversion(
                    r => r == null ? null : r.RutaFirebase,
                    s => string.IsNullOrWhiteSpace(s) ? null : new ReferenciaArchivo(s))
                .HasMaxLength(500);

            builder.Property(d => d.NombreArchivoOriginal)
                .HasColumnName("nombre_archivo_original")
                .HasMaxLength(255);

            builder.Property(d => d.TipoMime)
                .HasColumnName("tipo_mime")
                .HasMaxLength(120);

            builder.Property(d => d.TamanoBytes)
                .HasColumnName("tamano_bytes");

            builder.Property(d => d.CargadoEnUtc)
                .HasColumnName("cargado_en_utc");

            builder.Property(d => d.MotivoRechazo)
                .HasColumnName("motivo_rechazo")
                .HasConversion(
                    j => j == null ? null : j.Texto,
                    s => string.IsNullOrWhiteSpace(s) ? null : new Justificacion(s))
                .HasMaxLength(1000);

            builder.Property(d => d.FechaLimiteResubida)
                .HasColumnName("fecha_limite_resubida")
                .HasConversion(
                    f => f == null ? (DateOnly?)null : f.Fecha,
                    d => d.HasValue ? new FechaLimite(d.Value) : null);

            builder.Property(d => d.RechazadoEnUtc)
                .HasColumnName("rechazado_en_utc");

            builder.Property(d => d.RechazadoPorUsuarioId)
                .HasColumnName("rechazado_por_usuario_id");

            builder.HasIndex(d => d.PostulacionId)
                .HasDatabaseName("ix_postulacion_documentos_postulacion");
        });

        modelBuilder.Entity<AsignacionEvaluador>(builder =>
        {
            builder.ToTable("postulacion_evaluadores_asignados");
            builder.HasKey(a => a.Id);
            builder.Property(a => a.Id).ValueGeneratedNever();
            builder.HasIndex(a => new { a.PostulacionId, a.EvaluadorUsuarioId }).IsUnique();
            builder.HasIndex(a => a.ReemplazaId).IsUnique();
            builder.Property(a => a.PostulacionId).HasColumnName("postulacion_id").IsRequired();
            builder.Property(a => a.EvaluadorUsuarioId).HasColumnName("evaluador_usuario_id").IsRequired();
        });
    }

    private static void ConfigurarAuditoriaAccesosDenegados(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AuditoriaAccesoDenegado>(builder =>
        {
            builder.ToTable("auditoria_accesos_denegados");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(x => x.ActorUsuarioId).HasColumnName("actor_usuario_id").IsRequired();
            builder.Property(x => x.ActorRol).HasColumnName("actor_rol").HasMaxLength(50).IsRequired();
            builder.Property(x => x.RecursoTipo).HasColumnName("recurso_tipo").HasMaxLength(80).IsRequired();
            builder.Property(x => x.RecursoId).HasColumnName("recurso_id").IsRequired();
            builder.Property(x => x.Accion).HasColumnName("accion").HasMaxLength(80).IsRequired();
            builder.Property(x => x.Motivo).HasColumnName("motivo").HasMaxLength(500).IsRequired();
            builder.Property(x => x.CorrelationId).HasColumnName("correlation_id").IsRequired();
            builder.Property(x => x.OcurridoEnUtc).HasColumnName("ocurrido_en_utc").IsRequired();

            builder.HasIndex(x => new { x.RecursoTipo, x.RecursoId, x.OcurridoEnUtc })
                .HasDatabaseName("ix_auditoria_accesos_denegados_recurso");
        });
    }

    private sealed record DetalleIncumplimientoSerializado(string CodigoRegla, string Mensaje);

    private static string? SerializarMotivoNoElegibilidad(MotivoNoElegibilidad? motivo)
    {
        if (motivo is null)
        {
            return null;
        }

        var items = motivo.Detalles
            .Select(d => new DetalleIncumplimientoSerializado(d.CodigoRegla, d.Mensaje))
            .ToArray();

        return JsonSerializer.Serialize(items);
    }

    private static MotivoNoElegibilidad? DeserializarMotivoNoElegibilidad(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        var items = JsonSerializer.Deserialize<List<DetalleIncumplimientoSerializado>>(json);
        if (items is null || items.Count == 0)
        {
            return null;
        }

        return new MotivoNoElegibilidad(
            items.Select(i => new DetalleIncumplimientoElegibilidad(i.CodigoRegla, i.Mensaje)));
    }
}
