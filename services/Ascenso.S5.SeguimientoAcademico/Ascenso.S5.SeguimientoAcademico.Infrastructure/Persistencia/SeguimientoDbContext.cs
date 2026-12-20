using Ascenso.Messaging.Outbox;
using Ascenso.S5.SeguimientoAcademico.Domain.Agregados;
using Ascenso.S5.SeguimientoAcademico.Domain.Recepcion;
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
    public DbSet<EvaluacionCumplimiento> EvaluacionesCumplimiento => Set<EvaluacionCumplimiento>();
    public DbSet<ReferenciaCondicionesPrograma> ReferenciasCondicionesPrograma => Set<ReferenciaCondicionesPrograma>();
    public DbSet<LoteReportes> LotesReportes => Set<LoteReportes>();
    public DbSet<FilaLoteReportes> FilasLoteReportes => Set<FilaLoteReportes>();
    public DbSet<CodigoEstudianteAsignado> CodigosEstudiante => Set<CodigoEstudianteAsignado>();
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

            // HU-24.3 FA-5: un solo reporte por API para cada beca y periodo, también con dos procesos simultáneos.
            // Los del becario y del enlace coexisten con él.
            builder.HasIndex(x => new { x.BecaId, x.Periodo })
                .IsUnique()
                .HasFilter($"origen = '{nameof(OrigenReporte.API_UNIVERSIDAD)}'")
                .HasDatabaseName("ux_reportes_academicos_api_beca_periodo");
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
            builder.Property(x => x.ActualizadoEnUtc).HasColumnName("actualizado_en_utc");
        });

        modelBuilder.Entity<ReferenciaPersonaBecaria>(builder =>
        {
            builder.ToTable("referencia_personas");
            builder.HasKey(x => x.PostulanteId);
            builder.Property(x => x.PostulanteId).HasColumnName("postulante_id").ValueGeneratedNever();
            builder.Property(x => x.NombreCompleto).HasColumnName("nombre_completo").HasMaxLength(200).IsRequired();
        });

        modelBuilder.Entity<EvaluacionCumplimiento>(builder =>
        {
            builder.ToTable("evaluaciones_cumplimiento");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(x => x.ReporteId).HasColumnName("reporte_id").IsRequired();
            builder.Property(x => x.BecaId).HasColumnName("beca_id").IsRequired();
            builder.Property(x => x.ProgramaId).HasColumnName("programa_id").IsRequired();
            builder.Property(x => x.Periodo)
                .HasColumnName("codigo_periodo")
                .HasConversion(p => p.Valor, v => new CodigoPeriodo(v))
                .HasMaxLength(20)
                .IsRequired();
            builder.Property(x => x.Resultado).HasColumnName("resultado").HasConversion<string>().HasMaxLength(20).IsRequired();
            builder.Property(x => x.EvaluadorId).HasColumnName("evaluador_id").IsRequired();
            builder.Property(x => x.EvaluadoUtc).HasColumnName("evaluado_utc").IsRequired();
            // HU-25.2: consecuencia aplicada en S4, reflejada al consumir ConsecuenciaPermanenciaAplicada.v1 (design.md §7).
            builder.Property(x => x.Consecuencia).HasColumnName("consecuencia").HasConversion<string>().HasMaxLength(30);
            builder.Property(x => x.SiguientePaso).HasColumnName("siguiente_paso").HasMaxLength(2000);
            builder.Property(x => x.ConsecuenciaAplicadaUtc).HasColumnName("consecuencia_aplicada_utc");
            builder.Ignore(x => x.CondicionesIncumplidas);
            builder.ConfigurarVersionExplicita<EvaluacionCumplimiento, Guid>();

            builder.OwnsMany(x => x.Resultados, resultado =>
            {
                resultado.ToTable("resultados_condicion");
                resultado.Property<Guid>("EvaluacionId").HasColumnName("evaluacion_id");
                resultado.WithOwner().HasForeignKey("EvaluacionId");
                resultado.HasKey("EvaluacionId", nameof(ResultadoCondicion.Orden));
                resultado.Property(r => r.Orden).HasColumnName("orden").ValueGeneratedNever();
                resultado.Property(r => r.Condicion).HasColumnName("condicion").HasMaxLength(300).IsRequired();
                resultado.Property(r => r.Cumple).HasColumnName("cumple").IsRequired();
            });
            builder.Navigation(x => x.Resultados).UsePropertyAccessMode(PropertyAccessMode.Field);

            // HU-25.1 FA-5 / E8 (Anexo A): una sola evaluación válida por reporte, también entre sesiones simultáneas.
            builder.HasIndex(x => x.ReporteId).IsUnique().HasDatabaseName("ux_evaluaciones_cumplimiento_reporte");
            builder.HasIndex(x => new { x.ProgramaId, x.Resultado }).HasDatabaseName("ix_evaluaciones_cumplimiento_programa_resultado");
        });

        modelBuilder.Entity<ReferenciaCondicionesPrograma>(builder =>
        {
            builder.ToTable("referencia_condiciones_programa");
            builder.HasKey(x => x.ProgramaId);
            builder.Property(x => x.ProgramaId).HasColumnName("programa_id").ValueGeneratedNever();
            builder.Property(x => x.PromedioMinimo).HasColumnName("promedio_minimo").HasPrecision(5, 2).IsRequired();
            builder.Property(x => x.ExigeHorasServicio).HasColumnName("exige_horas_servicio").IsRequired();
            builder.Property(x => x.HorasServicio).HasColumnName("horas_servicio");
            builder.Property(x => x.ReportesExigidos).HasColumnName("reportes_exigidos").HasMaxLength(2000).IsRequired();
            builder.Property(x => x.ActualizadoEnUtc).HasColumnName("actualizado_en_utc").IsRequired();
        });

        // Recepción de los envíos por API (HU-24.3). No son agregados del DDD: guardan lo recibido y su resultado.
        modelBuilder.Entity<LoteReportes>(builder =>
        {
            builder.ToTable("lotes_reportes");
            builder.HasKey(x => new { x.UniversidadId, x.LoteId });
            builder.Property(x => x.UniversidadId).HasColumnName("universidad_id");
            builder.Property(x => x.LoteId).HasColumnName("lote_id");
            builder.Property(x => x.CodigoPeriodo).HasColumnName("codigo_periodo").HasMaxLength(20).IsRequired();
            builder.Property(x => x.EmisorId).HasColumnName("emisor_id").IsRequired();
            builder.Property(x => x.RecibidoUtc).HasColumnName("recibido_utc").IsRequired();
            builder.Property(x => x.Huella).HasColumnName("huella").HasMaxLength(64).IsRequired();
            builder.Property(x => x.Recibidos).HasColumnName("recibidos").IsRequired();
            builder.Property(x => x.Estado).HasColumnName("estado").HasConversion<string>().HasMaxLength(20).IsRequired();
            builder.HasMany(x => x.Filas).WithOne().HasForeignKey(f => new { f.UniversidadId, f.LoteId });
        });

        modelBuilder.Entity<FilaLoteReportes>(builder =>
        {
            builder.ToTable("lotes_reportes_filas");
            builder.HasKey(x => new { x.UniversidadId, x.LoteId, x.Numero });
            builder.Property(x => x.UniversidadId).HasColumnName("universidad_id");
            builder.Property(x => x.LoteId).HasColumnName("lote_id");
            builder.Property(x => x.Numero).HasColumnName("numero").ValueGeneratedNever();
            // Sin límite de longitud: se guarda lo que envió la universidad y la regla se aplica al procesar la fila.
            builder.Property(x => x.CodigoEstudiante).HasColumnName("codigo_estudiante");
            builder.Property(x => x.Promedio).HasColumnName("promedio");
            builder.Property(x => x.MateriasAprobadas).HasColumnName("materias_aprobadas");
            builder.Property(x => x.MateriasReprobadas).HasColumnName("materias_reprobadas");
            builder.Property(x => x.EstadoMatricula).HasColumnName("estado_matricula");
            builder.Property(x => x.Motivo).HasColumnName("motivo");
            builder.Property(x => x.Tardio).HasColumnName("tardio").IsRequired();
            builder.Property(x => x.MatriculaReconocida).HasColumnName("matricula_reconocida").IsRequired();

            // Un proceso nunca pisa el resultado que otro acaba de escribir.
            builder.Property(x => x.Resultado)
                .HasColumnName("resultado").HasConversion<string>().HasMaxLength(20).IsRequired().IsConcurrencyToken();
            builder.Property(x => x.Completada).HasColumnName("completada").IsRequired().IsConcurrencyToken();
        });

        modelBuilder.Entity<CodigoEstudianteAsignado>(builder =>
        {
            builder.ToTable("codigos_estudiante");
            builder.HasKey(x => new { x.UniversidadId, x.PostulanteId });
            builder.Property(x => x.UniversidadId).HasColumnName("universidad_id");
            builder.Property(x => x.PostulanteId).HasColumnName("postulante_id");
            builder.Property(x => x.Codigo).HasColumnName("codigo").HasMaxLength(CodigoEstudiante.LongitudMaxima).IsRequired();
            builder.Property(x => x.CodigoNormalizado)
                .HasColumnName("codigo_normalizado").HasMaxLength(CodigoEstudiante.LongitudMaxima).IsRequired();
            builder.Property(x => x.AsignadoPor).HasColumnName("asignado_por").IsRequired();
            builder.Property(x => x.AsignadoUtc).HasColumnName("asignado_utc").IsRequired();
            builder.HasIndex(x => new { x.UniversidadId, x.CodigoNormalizado })
                .IsUnique()
                .HasDatabaseName("ux_codigos_estudiante_universidad_codigo");
        });

        modelBuilder.ConfigurarOutboxEInbox();
        modelBuilder.ConfigurarRegistroDecisiones();
    }
}
