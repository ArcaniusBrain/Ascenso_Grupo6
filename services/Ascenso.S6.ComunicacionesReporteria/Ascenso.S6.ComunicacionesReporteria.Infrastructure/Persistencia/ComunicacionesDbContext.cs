using System.Globalization;
using Ascenso.Messaging.Outbox;
using Ascenso.S6.ComunicacionesReporteria.Domain.Agregados;
using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;
using Ascenso.SharedKernel.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Persistencia;

/// <summary>
/// DbContext exclusivo de S6 Comunicaciones y Reportería (schema aislado s6_comunicaciones en PostgreSQL, ADR-05).
/// Incluye Outbox/Inbox y RegistroDecision append-only (ADR-12, ADR-13, D-6).
/// </summary>
public sealed class ComunicacionesDbContext : DbContext
{
    public const string Schema = "s6_comunicaciones";

    public DbSet<ConsentimientoDonante> ConsentimientosDonante => Set<ConsentimientoDonante>();
    public DbSet<SolicitudReporteImpacto> SolicitudesReporteImpacto => Set<SolicitudReporteImpacto>();
    public DbSet<PeriodoCalendarioProyeccion> ProyeccionPeriodos => Set<PeriodoCalendarioProyeccion>();
    public DbSet<AporteImpactoProyeccion> ProyeccionAportes => Set<AporteImpactoProyeccion>();
    public DbSet<BecarioImpactoProyeccion> ProyeccionBecarios => Set<BecarioImpactoProyeccion>();
    public DbSet<DesembolsoImpactoProyeccion> ProyeccionDesembolsos => Set<DesembolsoImpactoProyeccion>();
    public DbSet<ReporteAcademicoImpactoProyeccion> ProyeccionReportesAcademicos => Set<ReporteAcademicoImpactoProyeccion>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();
    public DbSet<ConfiguracionNotificacionPrograma> ConfiguracionesNotificacionPrograma => Set<ConfiguracionNotificacionPrograma>();
    public DbSet<RegistroEnvio> RegistrosEnvio => Set<RegistroEnvio>();
    public DbSet<ContactoUsuarioNotificacionEntidad> NotifContactosUsuario => Set<ContactoUsuarioNotificacionEntidad>();
    public DbSet<CorrelacionReferenciaNotificacionEntidad> NotifCorrelacionReferencias => Set<CorrelacionReferenciaNotificacionEntidad>();
    public DbSet<CoordinadorProgramaNotificacionEntidad> NotifCoordinadoresPrograma => Set<CoordinadorProgramaNotificacionEntidad>();
    public DbSet<VencimientoRecordatorioProyeccionEntidad> NotifVencimientosProyeccion => Set<VencimientoRecordatorioProyeccionEntidad>();
    public DbSet<Consulta> Consultas => Set<Consulta>();
    public DbSet<MensajeConsulta> ConsultaMensajes => Set<MensajeConsulta>();

    public ComunicacionesDbContext(DbContextOptions<ComunicacionesDbContext> options) : base(options)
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

        modelBuilder.Entity<ConsentimientoDonante>(builder =>
        {
            builder.ToTable("consentimientos_donante");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(x => x.BecarioId).HasColumnName("becario_id").IsRequired();
            builder.Property(x => x.DonanteId).HasColumnName("donante_id").IsRequired();
            builder.Property(x => x.AceptadoEnUtc).HasColumnName("aceptado_en_utc").IsRequired();
            builder.ConfigurarVersionExplicita<ConsentimientoDonante, Guid>();

            // R36/A6 y HU-33.2 E4: un único consentimiento irrevocable por (becario, donante).
            builder.HasIndex(x => new { x.BecarioId, x.DonanteId })
                .IsUnique()
                .HasDatabaseName("ix_consentimientos_donante_becario_donante_unico");
        });

        modelBuilder.Entity<SolicitudReporteImpacto>(builder =>
        {
            builder.ToTable("solicitudes_reporte_impacto");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(x => x.DonanteId).HasColumnName("donante_id").IsRequired();
            builder.Property(x => x.NombreDonante).HasColumnName("nombre_donante").HasMaxLength(200).IsRequired();

            builder.Property(x => x.Periodo)
                .HasColumnName("codigo_periodo")
                .HasConversion(p => p.Valor, s => new CodigoPeriodo(s))
                .HasMaxLength(20)
                .IsRequired();

            builder.Property(x => x.SolicitadoPorUsuarioId).HasColumnName("solicitado_por_usuario_id").IsRequired();
            builder.Property(x => x.RolSolicitante).HasColumnName("rol_solicitante").HasMaxLength(50).IsRequired();
            builder.Property(x => x.ProgramasAlcanceCsv).HasColumnName("programas_alcance_csv").HasMaxLength(2000);

            builder.Property(x => x.Estado)
                .HasColumnName("estado")
                .HasConversion<string>()
                .HasMaxLength(20)
                .IsRequired();

            builder.Property(x => x.MensajeEstado).HasColumnName("mensaje_estado").HasMaxLength(500);
            builder.Property(x => x.SolicitadoEnUtc).HasColumnName("solicitado_en_utc").IsRequired();
            builder.Property(x => x.CompletadoEnUtc).HasColumnName("completado_en_utc");
            builder.Property(x => x.ContenidoJson).HasColumnName("contenido_json");
            builder.ConfigurarVersionExplicita<SolicitudReporteImpacto, Guid>();

            builder.HasIndex(x => new { x.DonanteId, x.Periodo })
                .HasDatabaseName("ix_solicitudes_reporte_impacto_donante_periodo");
        });

        modelBuilder.Entity<PeriodoCalendarioProyeccion>(builder =>
        {
            builder.ToTable("proyeccion_periodos_calendario");
            builder.HasKey(x => x.CodigoPeriodo);
            builder.Property(x => x.CodigoPeriodo).HasColumnName("codigo_periodo").HasMaxLength(20);
        });

        modelBuilder.Entity<AporteImpactoProyeccion>(builder =>
        {
            builder.ToTable("proyeccion_aportes_impacto");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(x => x.DonanteId).HasColumnName("donante_id").IsRequired();
            builder.Property(x => x.NombreDonante).HasColumnName("nombre_donante").HasMaxLength(200).IsRequired();
            builder.Property(x => x.ProgramaId).HasColumnName("programa_id").IsRequired();
            builder.Property(x => x.NombrePrograma).HasColumnName("nombre_programa").HasMaxLength(200).IsRequired();
            builder.Property(x => x.CodigoPeriodo).HasColumnName("codigo_periodo").HasMaxLength(20).IsRequired();
            builder.Property(x => x.MontoAportado).HasColumnName("monto_aportado").HasPrecision(18, 2).IsRequired();
            builder.Property(x => x.Moneda).HasColumnName("moneda").HasMaxLength(3).IsRequired();

            builder.HasIndex(x => new { x.DonanteId, x.CodigoPeriodo })
                .HasDatabaseName("ix_proyeccion_aportes_donante_periodo");
        });

        modelBuilder.Entity<BecarioImpactoProyeccion>(builder =>
        {
            builder.ToTable("proyeccion_becarios_impacto");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(x => x.BecarioId).HasColumnName("becario_id").IsRequired();
            builder.Property(x => x.ProgramaId).HasColumnName("programa_id").IsRequired();
            builder.Property(x => x.NombreCompleto).HasColumnName("nombre_completo").HasMaxLength(200).IsRequired();
            builder.Property(x => x.Cedula).HasColumnName("cedula").HasMaxLength(40).IsRequired();
            builder.Property(x => x.Universidad).HasColumnName("universidad").HasMaxLength(200).IsRequired();
            builder.Property(x => x.Carrera).HasColumnName("carrera").HasMaxLength(200).IsRequired();
            builder.Property(x => x.IngresoFamiliarSensible).HasColumnName("ingreso_familiar_sensible").HasPrecision(18, 2);
            builder.Property(x => x.ComposicionFamiliarSensible).HasColumnName("composicion_familiar_sensible").HasMaxLength(500);

            builder.HasIndex(x => x.ProgramaId).HasDatabaseName("ix_proyeccion_becarios_programa");
        });

        modelBuilder.Entity<DesembolsoImpactoProyeccion>(builder =>
        {
            builder.ToTable("proyeccion_desembolsos_impacto");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(x => x.ProgramaId).HasColumnName("programa_id").IsRequired();
            builder.Property(x => x.CodigoPeriodo).HasColumnName("codigo_periodo").HasMaxLength(20).IsRequired();
            builder.Property(x => x.Monto).HasColumnName("monto").HasPrecision(18, 2).IsRequired();
            builder.Property(x => x.Moneda).HasColumnName("moneda").HasMaxLength(3).IsRequired();
            builder.Property(x => x.Estado).HasColumnName("estado").HasConversion<string>().HasMaxLength(20).IsRequired();

            builder.HasIndex(x => new { x.ProgramaId, x.CodigoPeriodo })
                .HasDatabaseName("ix_proyeccion_desembolsos_programa_periodo");
        });

        modelBuilder.Entity<ReporteAcademicoImpactoProyeccion>(builder =>
        {
            builder.ToTable("proyeccion_reportes_academicos_impacto");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(x => x.BecarioId).HasColumnName("becario_id").IsRequired();
            builder.Property(x => x.ProgramaId).HasColumnName("programa_id").IsRequired();
            builder.Property(x => x.CodigoPeriodo).HasColumnName("codigo_periodo").HasMaxLength(20).IsRequired();
            builder.Property(x => x.Promedio).HasColumnName("promedio").HasPrecision(6, 2).IsRequired();
            builder.Property(x => x.MateriasAprobadas).HasColumnName("materias_aprobadas").IsRequired();
            builder.Property(x => x.MateriasReprobadas).HasColumnName("materias_reprobadas").IsRequired();
            builder.Property(x => x.Origen).HasColumnName("origen").HasConversion<string>().HasMaxLength(20).IsRequired();

            builder.HasIndex(x => new { x.ProgramaId, x.CodigoPeriodo })
                .HasDatabaseName("ix_proyeccion_academicos_programa_periodo");
        });

        ConfigurarModuloNotificaciones(modelBuilder);
        ConfigurarModuloConsultas(modelBuilder);
    }

    private static void ConfigurarModuloNotificaciones(ModelBuilder modelBuilder)
    {
        var comparadorCanales = new ValueComparer<List<CanalNotificacionTipo>>(
            (a, b) => (a ?? new List<CanalNotificacionTipo>()).SequenceEqual(b ?? new List<CanalNotificacionTipo>()),
            c => c.Aggregate(0, (h, v) => HashCode.Combine(h, v.GetHashCode())),
            c => c.ToList());

        var comparadorDias = new ValueComparer<List<int>>(
            (a, b) => (a ?? new List<int>()).SequenceEqual(b ?? new List<int>()),
            c => c.Aggregate(0, (h, v) => HashCode.Combine(h, v.GetHashCode())),
            c => c.ToList());

        modelBuilder.Entity<ConfiguracionNotificacionPrograma>(builder =>
        {
            builder.ToTable("configuraciones_notificacion_programa");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(x => x.ProgramaId).HasColumnName("programa_id").IsRequired();
            builder.Property(x => x.ActualizadoEnUtc).HasColumnName("actualizado_en_utc").IsRequired();

            builder.Ignore(x => x.CanalesAdicionales);
            builder.Ignore(x => x.DiasAnticipacionRecordatorio);

            builder.Property<List<CanalNotificacionTipo>>("_canalesAdicionales")
                .HasColumnName("canales_adicionales")
                .HasMaxLength(200)
                .HasConversion(
                    v => string.Join(',', v.Select(c => c.ToString())),
                    s => string.IsNullOrWhiteSpace(s)
                        ? new List<CanalNotificacionTipo>()
                        : s.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                            .Select(x => Enum.Parse<CanalNotificacionTipo>(x, ignoreCase: true))
                            .ToList())
                .Metadata.SetValueComparer(comparadorCanales);

            builder.Property<List<int>>("_diasAnticipacionRecordatorio")
                .HasColumnName("dias_anticipacion_recordatorio")
                .HasMaxLength(200)
                .HasConversion(
                    v => string.Join(',', v.Select(d => d.ToString(CultureInfo.InvariantCulture))),
                    s => string.IsNullOrWhiteSpace(s)
                        ? new List<int>()
                        : s.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                            .Select(x => int.Parse(x, CultureInfo.InvariantCulture))
                            .ToList())
                .Metadata.SetValueComparer(comparadorDias);

            builder.ConfigurarVersionExplicita<ConfiguracionNotificacionPrograma, Guid>();

            builder.HasIndex(x => x.ProgramaId)
                .IsUnique()
                .HasDatabaseName("ix_configuraciones_notificacion_programa_unico");
        });

        modelBuilder.Entity<AsignacionComiteLocal>(b =>
        {
            b.ToTable("notif_asignaciones_comite");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).ValueGeneratedNever();
            b.Property(x => x.Version).IsConcurrencyToken();
            b.HasIndex(x => new { x.CicloId, x.EvaluadorId, x.Vigente });
        });
        modelBuilder.Entity<CierreComiteLocal>(b =>
        {
            b.ToTable("notif_cierres_comite");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).ValueGeneratedNever();
            b.Property(x => x.Version).IsConcurrencyToken();
            b.HasIndex(x => x.CierreRevision);
        });
        modelBuilder.Entity<RegistroEnvio>(builder =>
        {
            builder.ToTable("registros_envio");
            builder.Property(x => x.VerificacionComiteId).HasColumnName("verificacion_comite_id");
            builder.Property(x => x.DiaValidado).HasColumnName("dia_validado");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(x => x.ProgramaId).HasColumnName("programa_id").IsRequired();
            builder.Property(x => x.DestinatarioId).HasColumnName("destinatario_id").IsRequired();
            builder.Property(x => x.DestinatarioDireccion).HasColumnName("destinatario_direccion").HasMaxLength(320);
            builder.Property(x => x.Hito).HasColumnName("hito").HasMaxLength(100).IsRequired();
            builder.Property(x => x.AnticipacionDias).HasColumnName("anticipacion_dias").IsRequired();
            builder.Property(x => x.SujetoId).HasColumnName("sujeto_id").IsRequired();
            builder.Property(x => x.Canal).HasColumnName("canal").HasConversion<string>().HasMaxLength(30).IsRequired();
            builder.Property(x => x.LoteId).HasColumnName("lote_id");
            builder.Property(x => x.Asunto).HasColumnName("asunto").HasMaxLength(300).IsRequired();
            builder.Property(x => x.Cuerpo).HasColumnName("cuerpo").IsRequired();
            builder.Property(x => x.Estado).HasColumnName("estado").HasConversion<string>().HasMaxLength(20).IsRequired();
            builder.Property(x => x.Intentos).HasColumnName("intentos").IsRequired();
            builder.Property(x => x.DetalleError).HasColumnName("detalle_error").HasMaxLength(1000);
            builder.Property(x => x.CreadoEnUtc).HasColumnName("creado_en_utc").IsRequired();
            builder.Property(x => x.ActualizadoEnUtc).HasColumnName("actualizado_en_utc").IsRequired();
            builder.Property(x => x.EntregadoEnUtc).HasColumnName("entregado_en_utc");
            builder.Ignore(x => x.ClaveIdempotencia);
            builder.ConfigurarVersionExplicita<RegistroEnvio, Guid>();

            builder.HasIndex(x => new { x.DestinatarioId, x.Hito, x.AnticipacionDias, x.SujetoId, x.Canal })
                .IsUnique()
                .HasDatabaseName("ix_registros_envio_idempotencia_unico");

            builder.HasIndex(x => x.Estado)
                .HasDatabaseName("ix_registros_envio_estado");

            builder.HasIndex(x => x.LoteId)
                .HasDatabaseName("ix_registros_envio_lote");

            builder.HasIndex(x => x.ProgramaId)
                .HasDatabaseName("ix_registros_envio_programa");
        });

        modelBuilder.Entity<ContactoUsuarioNotificacionEntidad>(builder =>
        {
            builder.ToTable("notif_contactos_usuario");
            builder.HasKey(x => x.UsuarioId);
            builder.Property(x => x.UsuarioId).HasColumnName("usuario_id").ValueGeneratedNever();
            builder.Property(x => x.Correo).HasColumnName("correo").HasMaxLength(320);
            builder.Property(x => x.Telefono).HasColumnName("telefono").HasMaxLength(50);
            builder.Property(x => x.TipoUsuario).HasColumnName("tipo_usuario").HasMaxLength(50);
            builder.Property(x => x.NombreCompleto).HasColumnName("nombre_completo").HasMaxLength(200);
            builder.Property(x => x.ActualizadoEnUtc).HasColumnName("actualizado_en_utc").IsRequired();
        });

        modelBuilder.Entity<CorrelacionReferenciaNotificacionEntidad>(builder =>
        {
            builder.ToTable("notif_correlacion_referencias");
            builder.HasKey(x => new { x.TipoReferencia, x.ReferenciaId });
            builder.Property(x => x.TipoReferencia).HasColumnName("tipo_referencia").HasMaxLength(30).IsRequired();
            builder.Property(x => x.ReferenciaId).HasColumnName("referencia_id").ValueGeneratedNever();
            builder.Property(x => x.PostulanteId).HasColumnName("postulante_id").IsRequired();
            builder.Property(x => x.ProgramaId).HasColumnName("programa_id").IsRequired();
            builder.Property(x => x.CicloId).HasColumnName("ciclo_id");
            builder.Property(x => x.EstadoActual).HasColumnName("estado_actual").HasMaxLength(60);
            builder.Property(x => x.ActualizadoEnUtc).HasColumnName("actualizado_en_utc").IsRequired();

            builder.HasIndex(x => new { x.TipoReferencia, x.CicloId, x.ProgramaId })
                .HasDatabaseName("ix_notif_correlacion_ciclo_programa");
        });

        modelBuilder.Entity<CoordinadorProgramaNotificacionEntidad>(builder =>
        {
            builder.ToTable("notif_coordinadores_programa");
            builder.HasKey(x => new { x.ProgramaId, x.CoordinadorUsuarioId });
            builder.Property(x => x.ProgramaId).HasColumnName("programa_id").ValueGeneratedNever();
            builder.Property(x => x.CoordinadorUsuarioId).HasColumnName("coordinador_usuario_id").ValueGeneratedNever();
            builder.Property(x => x.RegistradoEnUtc).HasColumnName("registrado_en_utc").IsRequired();
        });

        modelBuilder.Entity<VencimientoRecordatorioProyeccionEntidad>(builder =>
        {
            builder.ToTable("notif_vencimientos_proyeccion");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(x => x.TipoPlazo).HasColumnName("tipo_plazo").HasConversion<string>().HasMaxLength(40).IsRequired();
            builder.Property(x => x.SujetoId).HasColumnName("sujeto_id").IsRequired();
            builder.Property(x => x.DestinatarioId).HasColumnName("destinatario_id").IsRequired();
            builder.Property(x => x.ProgramaId).HasColumnName("programa_id").IsRequired();
            builder.Property(x => x.NombrePlazo).HasColumnName("nombre_plazo").HasMaxLength(200).IsRequired();
            builder.Property(x => x.FechaLimiteUtc4).HasColumnName("fecha_limite_utc4").IsRequired();
            builder.Property(x => x.EstadoCaso).HasColumnName("estado_caso").HasMaxLength(60).IsRequired();
            builder.Property(x => x.Cumplido).HasColumnName("cumplido").IsRequired();
            builder.Property(x => x.ActualizadoEnUtc).HasColumnName("actualizado_en_utc").IsRequired();

            builder.HasIndex(x => new { x.TipoPlazo, x.SujetoId, x.DestinatarioId })
                .IsUnique()
                .HasDatabaseName("ix_notif_vencimientos_clave_unica");

            builder.HasIndex(x => new { x.Cumplido, x.FechaLimiteUtc4 })
                .HasDatabaseName("ix_notif_vencimientos_activos");
        });
    }

    private static void ConfigurarModuloConsultas(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Consulta>(builder =>
        {
            builder.ToTable("consultas");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(x => x.AutorUsuarioId).HasColumnName("autor_usuario_id").IsRequired();
            builder.Property(x => x.ProgramaId).HasColumnName("programa_id").IsRequired();
            builder.Property(x => x.Asunto).HasColumnName("asunto").HasMaxLength(300).IsRequired();
            builder.Property(x => x.Estado).HasColumnName("estado").HasConversion<string>().HasMaxLength(20).IsRequired();
            builder.Property(x => x.CreadaEnUtc).HasColumnName("creada_en_utc").IsRequired();
            builder.Property(x => x.ActualizadaEnUtc).HasColumnName("actualizada_en_utc").IsRequired();
            builder.Property(x => x.CerradaEnUtc).HasColumnName("cerrada_en_utc");
            builder.ConfigurarVersionExplicita<Consulta, Guid>();

            builder.OwnsOne(x => x.Sujeto, sujeto =>
            {
                sujeto.Property(s => s.Tipo)
                    .HasColumnName("sujeto_tipo")
                    .HasConversion<string>()
                    .HasMaxLength(30);
                sujeto.Property(s => s.ReferenciaId)
                    .HasColumnName("sujeto_referencia_id");
            });

            builder.HasMany(x => x.Mensajes)
                .WithOne()
                .HasForeignKey(m => m.ConsultaId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.Navigation(x => x.Mensajes).UsePropertyAccessMode(PropertyAccessMode.Field);

            builder.HasIndex(x => new { x.AutorUsuarioId, x.ActualizadaEnUtc })
                .HasDatabaseName("ix_consultas_autor_actualizada");

            builder.HasIndex(x => new { x.ProgramaId, x.Estado, x.ActualizadaEnUtc })
                .HasDatabaseName("ix_consultas_programa_estado_actualizada");
        });

        modelBuilder.Entity<MensajeConsulta>(builder =>
        {
            builder.ToTable("consulta_mensajes");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(x => x.ConsultaId).HasColumnName("consulta_id").IsRequired();
            builder.Property(x => x.AutorUsuarioId).HasColumnName("autor_usuario_id").IsRequired();
            builder.Property(x => x.AutorRol).HasColumnName("autor_rol").HasMaxLength(50).IsRequired();
            builder.Property(x => x.Texto).HasColumnName("texto").IsRequired();
            builder.Property(x => x.EnviadoEnUtc).HasColumnName("enviado_en_utc").IsRequired();

            builder.HasIndex(x => new { x.ConsultaId, x.EnviadoEnUtc })
                .HasDatabaseName("ix_consulta_mensajes_consulta_enviado");
        });
    }
}
