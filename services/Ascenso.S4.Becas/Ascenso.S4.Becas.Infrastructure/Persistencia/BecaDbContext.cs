using Ascenso.Messaging.Outbox;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.SharedKernel.Trazabilidad;
using Ascenso.SharedKernel.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.S4.Becas.Infrastructure.Persistencia;

public sealed class BecaDbContext(DbContextOptions<BecaDbContext> options) : DbContext(options)
{
    public const string Schema = "s4_becas";

    public DbSet<Beca> Becas => Set<Beca>();
    public DbSet<TramoBeca> TramosBeca => Set<TramoBeca>();
    public DbSet<Desembolso> Desembolsos => Set<Desembolso>();
    public DbSet<Pago> Pagos => Set<Pago>();
    public DbSet<DatosPago> DatosPagos => Set<DatosPago>();
    public DbSet<ConsultaDatosPago> BitacoraConsultasDatosPago => Set<ConsultaDatosPago>();
    public DbSet<Oferta> Ofertas => Set<Oferta>();
    public DbSet<VentanaRenovacion> VentanasRenovacion => Set<VentanaRenovacion>();
    public DbSet<SolicitudRenovacion> SolicitudesRenovacion => Set<SolicitudRenovacion>();
    public DbSet<ExcepcionRenovacion> ExcepcionesRenovacion => Set<ExcepcionRenovacion>();
    public DbSet<BeneficiosPersona> BeneficiosPersonas => Set<BeneficiosPersona>();
    public DbSet<BeneficioVigente> BeneficiosVigentes => Set<BeneficioVigente>();
    public DbSet<ReferenciaPersona> ReferenciasPersonas => Set<ReferenciaPersona>();
    public DbSet<ReferenciaPrograma> ReferenciasProgramas => Set<ReferenciaPrograma>();
    public DbSet<ReferenciaUniversidad> ReferenciasUniversidades => Set<ReferenciaUniversidad>();
    public DbSet<ReferenciaCostoMatricula> CostosMatriculaVigentes => Set<ReferenciaCostoMatricula>();
    public DbSet<ReferenciaPostulacionSeleccionada> PostulacionesSeleccionadas => Set<ReferenciaPostulacionSeleccionada>();
    public DbSet<ConsecuenciaPermanencia> ConsecuenciasPermanencia => Set<ConsecuenciaPermanencia>();
    public DbSet<ReferenciaPoliticaConsecuencias> PoliticasConsecuencias => Set<ReferenciaPoliticaConsecuencias>();
    public DbSet<CasoIncumplimientoLocal> CasosIncumplimiento => Set<CasoIncumplimientoLocal>();
    public DbSet<ReferenciaCumplimientoBeca> CumplimientosBecas => Set<ReferenciaCumplimientoBeca>();
    public DbSet<InicioPeriodo> IniciosPeriodo => Set<InicioPeriodo>();
    public DbSet<SolicitudPausa> SolicitudesPausa => Set<SolicitudPausa>();
    public DbSet<ReferenciaPausaPrograma> ReferenciasPausaProgramas => Set<ReferenciaPausaPrograma>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();
    public DbSet<RegistroDecision> RegistrosDecision => Set<RegistroDecision>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        if (Database.ProviderName?.Contains("Npgsql", StringComparison.OrdinalIgnoreCase) == true)
        {
            modelBuilder.HasDefaultSchema(Schema);
        }

        modelBuilder.Entity<Beca>(builder =>
        {
            builder.ToTable("becas");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(x => x.PostulanteId).HasColumnName("postulante_id").IsRequired();
            builder.Property(x => x.ProgramaId).HasColumnName("programa_id").IsRequired();
            builder.Property(x => x.OfertaId).HasColumnName("oferta_id").IsRequired();
            // registrar-reporte-academico: universidad de la beca (solo el ID), copiada de la oferta (HU-24.2).
            builder.Property(x => x.UniversidadId).HasColumnName("universidad_id");
            builder.Property(x => x.Estado).HasColumnName("estado").HasConversion<string>().HasMaxLength(30).IsRequired();
            builder.Property(x => x.Alcance).HasColumnName("alcance").HasConversion<string>().HasMaxLength(20).IsRequired();
            builder.Property(x => x.Modalidad).HasColumnName("modalidad").HasConversion<string>().HasMaxLength(30).IsRequired();
            builder.Property(x => x.ExigeCompromiso).HasColumnName("exige_compromiso").IsRequired();
            builder.OwnsOne(x => x.Compromiso, owned =>
            {
                owned.Property(c => c.Condiciones).HasColumnName("compromiso_condiciones").HasMaxLength(4000);
                owned.Property(c => c.FirmadoEnUtc).HasColumnName("compromiso_firmado_en_utc");
            });
            builder.ConfigurarVersionExplicita<Beca, Guid>();

            builder.HasMany(x => x.Tramos)
                .WithOne()
                .HasForeignKey("beca_id")
                .OnDelete(DeleteBehavior.Cascade);

            builder.Navigation(x => x.Tramos).UsePropertyAccessMode(PropertyAccessMode.Field);

            // RF-21: historial de suspensiones y pausas dentro del agregado (DDD_v3.3 §11b).
            builder.HasMany(x => x.Suspensiones)
                .WithOne()
                .HasForeignKey("beca_id")
                .OnDelete(DeleteBehavior.Cascade);

            builder.Navigation(x => x.Suspensiones).UsePropertyAccessMode(PropertyAccessMode.Field);

            // RF-19 / RF-20: calendario de desembolsos dentro del agregado Beca (DDD_v3.3 §11b, §15.4).
            builder.HasMany(x => x.Desembolsos)
                .WithOne()
                .HasForeignKey("beca_id")
                .OnDelete(DeleteBehavior.Cascade);

            builder.Navigation(x => x.Desembolsos).UsePropertyAccessMode(PropertyAccessMode.Field);

            // RF-25 / HU-25.2: consecuencias por incumplimiento de permanencia dentro del agregado (DDD-18).
            builder.HasMany(x => x.ConsecuenciasPermanencia)
                .WithOne()
                .HasForeignKey("beca_id")
                .OnDelete(DeleteBehavior.Cascade);

            builder.Navigation(x => x.ConsecuenciasPermanencia).UsePropertyAccessMode(PropertyAccessMode.Field);

            // RF-26: solicitudes de renovación dentro del agregado Beca (DDD_v3.3 §11b, §15.11).
            builder.HasMany(x => x.SolicitudesRenovacion)
                .WithOne()
                .HasForeignKey("beca_id")
                .OnDelete(DeleteBehavior.Cascade);

            builder.Navigation(x => x.SolicitudesRenovacion).UsePropertyAccessMode(PropertyAccessMode.Field);

            // RF-26 / HU-26.2: excepciones del programa a la inactivación por no renovar (DDD-22).
            builder.HasMany(x => x.ExcepcionesRenovacion)
                .WithOne()
                .HasForeignKey("beca_id")
                .OnDelete(DeleteBehavior.Cascade);

            builder.Navigation(x => x.ExcepcionesRenovacion).UsePropertyAccessMode(PropertyAccessMode.Field);

            // RF-27 / HU-27.1: solicitudes de pausa dentro del agregado (DDD_v3.3 §11b, §15.12).
            builder.HasMany(x => x.SolicitudesPausa)
                .WithOne()
                .HasForeignKey("beca_id")
                .OnDelete(DeleteBehavior.Cascade);

            builder.Navigation(x => x.SolicitudesPausa).UsePropertyAccessMode(PropertyAccessMode.Field);
            builder.Ignore(x => x.EnPausa);

            builder.Ignore(x => x.SuspensionVigente);
            builder.Ignore(x => x.DesembolsosEnPausa);
            builder.Ignore(x => x.TotalDesembolsado);
            builder.Ignore(x => x.CompromisoPendiente);

            builder.HasIndex(x => x.PostulanteId).HasDatabaseName("ix_becas_postulante");
            builder.HasIndex(x => x.ProgramaId).HasDatabaseName("ix_becas_programa");
            builder.HasIndex(x => x.OfertaId).HasDatabaseName("ix_becas_oferta");
        });

        modelBuilder.Entity<Oferta>(builder =>
        {
            builder.ToTable("ofertas");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(x => x.PostulacionId).HasColumnName("postulacion_id").IsRequired();
            builder.Property(x => x.PostulanteId).HasColumnName("postulante_id").IsRequired();
            builder.Property(x => x.ProgramaId).HasColumnName("programa_id").IsRequired();
            builder.Property(x => x.UniversidadId).HasColumnName("universidad_id").IsRequired();
            builder.Property(x => x.CicloId).HasColumnName("ciclo_id").IsRequired();
            builder.Property(x => x.ReservaId).HasColumnName("reserva_id").IsRequired();

            builder.Property(x => x.Periodo)
                .HasColumnName("periodo")
                .HasConversion(p => p.Valor, v => new CodigoPeriodo(v))
                .HasMaxLength(20)
                .IsRequired();

            builder.OwnsOne(x => x.Monto, dinero =>
            {
                dinero.Property(d => d.Cantidad).HasColumnName("monto_cantidad").HasPrecision(18, 2).IsRequired();
                dinero.Property(d => d.Moneda).HasColumnName("monto_moneda").HasMaxLength(3).IsRequired();
            });
            builder.Navigation(x => x.Monto).IsRequired();

            builder.Property(x => x.DuracionPeriodos).HasColumnName("duracion_periodos").IsRequired();
            builder.Property(x => x.ExigeCompromiso).HasColumnName("exige_compromiso").IsRequired();

            builder.OwnsOne(x => x.Condiciones, cond =>
            {
                cond.Property(c => c.PromedioMinimo).HasColumnName("condiciones_promedio_minimo").HasPrecision(5, 2).IsRequired();
                cond.Property(c => c.HorasServicio).HasColumnName("condiciones_horas_servicio").IsRequired();
                cond.Property(c => c.ReportesExigidos).HasColumnName("condiciones_reportes_exigidos").HasMaxLength(1000).IsRequired();
            });
            builder.Navigation(x => x.Condiciones).IsRequired();

            builder.Property(x => x.FechaLimite)
                .HasColumnName("fecha_limite")
                .HasConversion(f => f.Fecha, d => new FechaLimite(d))
                .IsRequired();

            builder.Property(x => x.CartaReferencia).HasColumnName("carta_referencia").HasMaxLength(500);
            builder.Property(x => x.Estado).HasColumnName("estado").HasConversion<string>().HasMaxLength(20).IsRequired();
            builder.ConfigurarVersionExplicita<Oferta, Guid>();
            builder.Ignore(x => x.MontoTotal);

            builder.HasIndex(x => x.PostulanteId).HasDatabaseName("ix_ofertas_postulante");
            builder.HasIndex(x => x.ReservaId).HasDatabaseName("ix_ofertas_reserva");
            builder.HasIndex(x => new { x.PostulacionId, x.CicloId }).HasDatabaseName("ix_ofertas_postulacion_ciclo");
            builder.HasIndex(x => new { x.PostulacionId, x.CicloId })
                .IsUnique()
                .HasFilter("estado = 'Pendiente'")
                .HasDatabaseName("ux_ofertas_postulacion_ciclo_pendiente");
        });

        modelBuilder.Entity<BeneficiosPersona>(builder =>
        {
            builder.ToTable("beneficios_persona");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(x => x.PostulanteId).HasColumnName("postulante_id").IsRequired();
            builder.ConfigurarVersionExplicita<BeneficiosPersona, Guid>();

            builder.HasMany(x => x.Beneficios)
                .WithOne()
                .HasForeignKey("beneficios_persona_id")
                .OnDelete(DeleteBehavior.Cascade);

            builder.Navigation(x => x.Beneficios).UsePropertyAccessMode(PropertyAccessMode.Field);
            builder.HasIndex(x => x.PostulanteId).IsUnique().HasDatabaseName("ux_beneficios_persona_postulante");
        });

        modelBuilder.Entity<BeneficioVigente>(builder =>
        {
            builder.ToTable("beneficios_vigentes");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property<Guid>("beneficios_persona_id").HasColumnName("beneficios_persona_id").IsRequired();
            builder.Property(x => x.BecaId).HasColumnName("beca_id").IsRequired();
            builder.Property(x => x.OfertaId).HasColumnName("oferta_id").IsRequired();
            builder.Property(x => x.ProgramaId).HasColumnName("programa_id").IsRequired();
            builder.Property(x => x.Alcance).HasColumnName("alcance").HasConversion<string>().HasMaxLength(20).IsRequired();

            builder.Property(x => x.Periodo)
                .HasColumnName("periodo")
                .HasConversion(p => p.Valor, v => new CodigoPeriodo(v))
                .HasMaxLength(20)
                .IsRequired();

            builder.OwnsOne(x => x.MontoPeriodo, dinero =>
            {
                dinero.Property(d => d.Cantidad).HasColumnName("monto_cantidad").HasPrecision(18, 2).IsRequired();
                dinero.Property(d => d.Moneda).HasColumnName("monto_moneda").HasMaxLength(3).IsRequired();
            });
            builder.Navigation(x => x.MontoPeriodo).IsRequired();

            builder.Property(x => x.CuentaComoActiva).HasColumnName("cuenta_como_activa").IsRequired();
            builder.HasIndex(x => x.BecaId).HasDatabaseName("ix_beneficios_vigentes_beca");
        });

        modelBuilder.Entity<Suspension>(builder =>
        {
            builder.ToTable("suspensiones_beca");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property<Guid>("beca_id").HasColumnName("beca_id").IsRequired();
            builder.Property(x => x.Tipo).HasColumnName("tipo").HasConversion<string>().HasMaxLength(20).IsRequired();

            builder.Property(x => x.Motivo)
                .HasColumnName("motivo")
                .HasConversion(j => j.Texto, v => new Justificacion(v))
                .HasMaxLength(2000)
                .IsRequired();

            builder.Property(x => x.AccionRequerida).HasColumnName("accion_requerida").HasMaxLength(2000).IsRequired();
            builder.Property(x => x.FechaRevision).HasColumnName("fecha_revision");
            builder.Property(x => x.InicioUtc).HasColumnName("inicio_utc").IsRequired();
            builder.Property(x => x.FinUtc).HasColumnName("fin_utc");
            builder.Property(x => x.AvisoRevisionEnviadoUtc).HasColumnName("aviso_revision_enviado_utc");
            builder.Ignore(x => x.EsIndefinida);
            builder.Ignore(x => x.EstaVigente);

            // Consulta del proceso programado de HU-21.3: suspensiones vigentes con revisión pendiente de aviso.
            builder.HasIndex(x => x.FechaRevision)
                .HasDatabaseName("ix_suspensiones_beca_revision_pendiente")
                .HasFilter("fin_utc IS NULL AND aviso_revision_enviado_utc IS NULL");
        });

        modelBuilder.Entity<SolicitudPausa>(builder =>
        {
            builder.ToTable("solicitudes_pausa_beca");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property<Guid>("beca_id").HasColumnName("beca_id").IsRequired();
            builder.Property(x => x.Motivo).HasColumnName("motivo").HasConversion<string>().HasMaxLength(30).IsRequired();
            builder.Property(x => x.DuracionMeses).HasColumnName("duracion_meses").IsRequired();
            builder.Property(x => x.Explicacion)
                .HasColumnName("explicacion")
                .HasMaxLength(SolicitudPausa.LongitudMaximaExplicacion)
                .IsRequired();
            builder.Property(x => x.Estado).HasColumnName("estado").HasConversion<string>().HasMaxLength(20).IsRequired();
            builder.Property(x => x.SolicitanteUsuarioId).HasColumnName("solicitante_usuario_id").IsRequired();
            builder.Property(x => x.SolicitadaUtc).HasColumnName("solicitada_utc").IsRequired();
            builder.Property(x => x.ResueltaPorUsuarioId).HasColumnName("resuelta_por_usuario_id");
            builder.Property(x => x.ResueltaUtc).HasColumnName("resuelta_utc");
            builder.Property(x => x.JustificacionResolucion).HasColumnName("justificacion_resolucion").HasMaxLength(2000);
            builder.Property(x => x.SuspensionId).HasColumnName("suspension_id");
            builder.Ignore(x => x.EstaPendiente);

            // Listado del coordinador: solicitudes pendientes (HU-27.1 paso 6).
            builder.HasIndex(x => x.Estado).HasDatabaseName("ix_solicitudes_pausa_beca_estado");
        });

        modelBuilder.Entity<ReferenciaPausaPrograma>(builder =>
        {
            builder.ToTable("referencia_pausa_programas");
            builder.HasKey(x => x.ProgramaId);
            builder.Property(x => x.ProgramaId).HasColumnName("programa_id").ValueGeneratedNever();
            builder.Property(x => x.DuracionMaxPausaMeses).HasColumnName("duracion_max_pausa_meses").IsRequired();
            builder.Property(x => x.ActualizadoEnUtc).HasColumnName("actualizado_en_utc").IsRequired();
        });

        modelBuilder.Entity<ConsecuenciaPermanencia>(builder =>
        {
            builder.ToTable("consecuencias_permanencia");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property<Guid>("beca_id").HasColumnName("beca_id").IsRequired();
            builder.Property(x => x.EvaluacionCumplimientoId).HasColumnName("evaluacion_cumplimiento_id").IsRequired();

            builder.Property(x => x.CodigoPeriodo)
                .HasColumnName("codigo_periodo")
                .HasConversion(p => p.Valor, v => new CodigoPeriodo(v))
                .HasMaxLength(20)
                .IsRequired();

            builder.Property(x => x.CondicionesIncumplidas).HasColumnName("condiciones_incumplidas").ComoJson().IsRequired();
            builder.Property(x => x.Tipo).HasColumnName("tipo").HasConversion<string>().HasMaxLength(30).IsRequired();
            builder.Property(x => x.SiguientePaso).HasColumnName("siguiente_paso").HasMaxLength(2000).IsRequired();

            builder.Property(x => x.Justificacion)
                .HasColumnName("justificacion")
                .HasConversion(j => j.Texto, v => new Justificacion(v))
                .HasMaxLength(2000)
                .IsRequired();

            builder.Property(x => x.AutorId).HasColumnName("autor_id").IsRequired();
            builder.Property(x => x.AplicadaUtc).HasColumnName("aplicada_utc").IsRequired();

            // Una consecuencia por evaluación dentro de la beca (design.md §3, Anexo B HU-25.2 #1 provisional).
            builder.HasIndex("beca_id", nameof(ConsecuenciaPermanencia.EvaluacionCumplimientoId))
                .IsUnique()
                .HasDatabaseName("ux_consecuencias_permanencia_beca_evaluacion");
        });

        modelBuilder.Entity<ReferenciaPoliticaConsecuencias>(builder =>
        {
            builder.ToTable("referencia_politicas_consecuencias");
            builder.HasKey(x => x.ProgramaId);
            builder.Property(x => x.ProgramaId).HasColumnName("programa_id").ValueGeneratedNever();
            builder.Property(x => x.Contempladas).HasColumnName("contempladas").ComoJson().IsRequired();
            builder.Property(x => x.ActualizadoEnUtc).HasColumnName("actualizado_en_utc").IsRequired();
        });

        // RF-26 / HU-26.2: excepción del programa registrada por el coordinador (entidad de Beca).
        modelBuilder.Entity<ExcepcionRenovacion>(builder =>
        {
            builder.ToTable("excepciones_renovacion");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property<Guid>("beca_id").HasColumnName("beca_id").IsRequired();

            builder.Property(x => x.Periodo)
                .HasColumnName("codigo_periodo")
                .HasConversion(p => p.Valor, v => new CodigoPeriodo(v))
                .HasMaxLength(20)
                .IsRequired();

            builder.Property(x => x.Justificacion)
                .HasColumnName("justificacion")
                .HasConversion(j => j.Texto, v => new Justificacion(v))
                .HasMaxLength(2000)
                .IsRequired();

            builder.Property(x => x.RegistradaPor).HasColumnName("registrada_por").IsRequired();
            builder.Property(x => x.RegistradaUtc).HasColumnName("registrada_utc").IsRequired();

            builder.HasIndex("beca_id", nameof(ExcepcionRenovacion.Periodo))
                .IsUnique()
                .HasDatabaseName("ux_excepciones_renovacion_beca_periodo");
        });

        // RF-26 / HU-26.2: última evaluación de cumplimiento por beca (proyección de CumplimientoEvaluado.v1 de S5).
        modelBuilder.Entity<ReferenciaCumplimientoBeca>(builder =>
        {
            builder.ToTable("referencia_cumplimiento_becas");
            builder.HasKey(x => x.BecaId);
            builder.Property(x => x.BecaId).HasColumnName("beca_id").ValueGeneratedNever();
            builder.Property(x => x.EvaluacionCumplimientoId).HasColumnName("evaluacion_id").IsRequired();
            builder.Property(x => x.CodigoPeriodo).HasColumnName("codigo_periodo").HasMaxLength(20).IsRequired();
            builder.Property(x => x.Resultado).HasColumnName("resultado").HasMaxLength(20).IsRequired();
            builder.Property(x => x.EvaluadoUtc).HasColumnName("evaluado_utc").IsRequired();
        });

        // HU-38.2: inicios de periodo recibidos de S2 (activar-becas-renovadas-al-iniciar-periodo).
        modelBuilder.Entity<InicioPeriodo>(builder =>
        {
            builder.ToTable("inicios_periodo");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(x => x.CodigoPeriodo).HasColumnName("codigo_periodo").HasMaxLength(20).IsRequired();
            builder.Property(x => x.MarcadoEnUtc).HasColumnName("marcado_en_utc").IsRequired();
            builder.Property(x => x.RecibidoUtc).HasColumnName("recibido_utc").IsRequired();
            builder.Property(x => x.CompletadoUtc).HasColumnName("completado_utc");
            builder.Property(x => x.ReemplazadoUtc).HasColumnName("reemplazado_utc");
            builder.HasIndex(x => x.MarcadoEnUtc).HasDatabaseName("ix_inicios_periodo_marcado");
        });

        modelBuilder.Entity<CasoIncumplimientoLocal>(builder =>
        {
            builder.ToTable("casos_incumplimiento");
            builder.HasKey(x => x.EvaluacionCumplimientoId);
            builder.Property(x => x.EvaluacionCumplimientoId).HasColumnName("evaluacion_cumplimiento_id").ValueGeneratedNever();
            builder.Property(x => x.ReporteId).HasColumnName("reporte_id").IsRequired();
            builder.Property(x => x.BecaId).HasColumnName("beca_id").IsRequired();
            builder.Property(x => x.CodigoPeriodo).HasColumnName("codigo_periodo").HasMaxLength(20).IsRequired();
            builder.Property(x => x.CondicionesIncumplidas).HasColumnName("condiciones_incumplidas").ComoJson().IsRequired();
            builder.Property(x => x.DetectadoUtc).HasColumnName("detectado_utc").IsRequired();
            builder.HasIndex(x => x.BecaId).HasDatabaseName("ix_casos_incumplimiento_beca");
        });

        // RF-26 / HU-26.1: ventana de renovación por programa y periodo (DDD_v3.3 §11a).
        modelBuilder.Entity<VentanaRenovacion>(builder =>
        {
            builder.ToTable("ventanas_renovacion");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(x => x.ProgramaId).HasColumnName("programa_id").IsRequired();

            builder.Property(x => x.Periodo)
                .HasColumnName("codigo_periodo")
                .HasConversion(p => p.Valor, v => new CodigoPeriodo(v))
                .HasMaxLength(20)
                .IsRequired();

            builder.OwnsOne(x => x.Fechas, fechas =>
            {
                fechas.Property(f => f.Apertura).HasColumnName("apertura").IsRequired();
                fechas.Property(f => f.Cierre).HasColumnName("cierre").IsRequired();
            });
            builder.Navigation(x => x.Fechas).IsRequired();

            builder.Property(x => x.DefinidaPor).HasColumnName("definida_por").IsRequired();
            builder.Property(x => x.DefinidaUtc).HasColumnName("definida_utc").IsRequired();

            // RF-26 / HU-26.2: el proceso de cierre marca la ventana cuando no quedan becas por resolver.
            builder.Property(x => x.CierreCompletadoUtc).HasColumnName("cierre_completado_utc");
            builder.HasIndex(x => x.CierreCompletadoUtc).HasDatabaseName("ix_ventanas_renovacion_cierre_completado");
            builder.ConfigurarVersionExplicita<VentanaRenovacion, Guid>();

            builder.HasIndex(x => new { x.ProgramaId, x.Periodo })
                .IsUnique()
                .HasDatabaseName("ux_ventanas_renovacion_programa_periodo");
        });

        // RF-26 / HU-26.1: solicitud de renovación (entidad de Beca). La reserva solo existe si excede la duración original.
        modelBuilder.Entity<SolicitudRenovacion>(builder =>
        {
            builder.ToTable("solicitudes_renovacion");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property<Guid>("beca_id").HasColumnName("beca_id").IsRequired();
            builder.Property(x => x.VentanaRenovacionId).HasColumnName("ventana_renovacion_id").IsRequired();

            builder.Property(x => x.Periodo)
                .HasColumnName("codigo_periodo")
                .HasConversion(p => p.Valor, v => new CodigoPeriodo(v))
                .HasMaxLength(20)
                .IsRequired();

            builder.OwnsOne(x => x.MontoComprometido, dinero =>
            {
                dinero.Property(d => d.Cantidad).HasColumnName("monto").HasPrecision(18, 2).IsRequired();
                dinero.Property(d => d.Moneda).HasColumnName("moneda").HasMaxLength(3).IsRequired();
            });
            builder.Navigation(x => x.MontoComprometido).IsRequired();

            builder.Property(x => x.ExcedeDuracionOriginal).HasColumnName("excede_duracion_original").IsRequired();
            builder.Property(x => x.ReservaId).HasColumnName("reserva_id");
            builder.Property(x => x.OperationId).HasColumnName("operation_id").IsRequired();
            builder.Property(x => x.Estado).HasColumnName("estado").HasConversion<string>().HasMaxLength(20).IsRequired();
            builder.Property(x => x.SolicitadaPor).HasColumnName("solicitada_por").IsRequired();
            builder.Property(x => x.SolicitadaUtc).HasColumnName("solicitada_utc").IsRequired();

            // RF-26 / HU-26.2: resolución de la solicitud por el coordinador.
            builder.Property(x => x.ResueltaPor).HasColumnName("resuelta_por");
            builder.Property(x => x.ResueltaUtc).HasColumnName("resuelta_utc");
            builder.Property(x => x.JustificacionResolucion).HasColumnName("justificacion_resolucion").HasMaxLength(2000);
            builder.Property(x => x.OperationIdResolucion).HasColumnName("operation_id_resolucion");
            builder.Ignore(x => x.EstaPendiente);

            builder.HasIndex("beca_id", nameof(SolicitudRenovacion.Periodo))
                .IsUnique()
                .HasDatabaseName("ux_solicitudes_renovacion_beca_periodo");
            builder.HasIndex(x => x.ReservaId)
                .IsUnique()
                .HasFilter("reserva_id IS NOT NULL")
                .HasDatabaseName("ux_solicitudes_renovacion_reserva");
        });

        modelBuilder.Entity<TramoBeca>(builder =>
        {
            builder.ToTable("tramos_beca");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property<Guid>("beca_id").HasColumnName("beca_id").IsRequired();

            builder.Property(x => x.Periodo)
                .HasColumnName("periodo")
                .HasConversion(p => p.Valor, v => new CodigoPeriodo(v))
                .HasMaxLength(20)
                .IsRequired();

            builder.OwnsOne(x => x.MontoAprobado, dinero =>
            {
                dinero.Property(d => d.Cantidad).HasColumnName("monto_cantidad").HasPrecision(18, 2).IsRequired();
                dinero.Property(d => d.Moneda).HasColumnName("monto_moneda").HasMaxLength(3).IsRequired();
            });
            builder.Navigation(x => x.MontoAprobado).IsRequired();

            builder.Property(x => x.Origen).HasColumnName("origen").HasConversion<string>().HasMaxLength(20).IsRequired();
            builder.HasIndex(x => x.Periodo).HasDatabaseName("ix_tramos_beca_periodo");
        });

        modelBuilder.Entity<Desembolso>(builder =>
        {
            builder.ToTable("desembolsos_beca");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property<Guid>("beca_id").HasColumnName("beca_id").IsRequired();

            builder.Property(x => x.Periodo)
                .HasColumnName("periodo")
                .HasConversion(p => p.Valor, v => new CodigoPeriodo(v))
                .HasMaxLength(20)
                .IsRequired();

            builder.Property(x => x.FechaPrevista).HasColumnName("fecha_prevista").IsRequired();

            builder.OwnsOne(x => x.Monto, dinero =>
            {
                dinero.Property(d => d.Cantidad).HasColumnName("monto_cantidad").HasPrecision(18, 2).IsRequired();
                dinero.Property(d => d.Moneda).HasColumnName("monto_moneda").HasMaxLength(3).IsRequired();
            });
            builder.Navigation(x => x.Monto).IsRequired();

            builder.Property(x => x.Destinatario).HasColumnName("destinatario").HasConversion<string>().HasMaxLength(20).IsRequired();
            builder.Property(x => x.Estado).HasColumnName("estado").HasConversion<string>().HasMaxLength(20).IsRequired();
            builder.HasMany(x => x.Pagos)
                .WithOne()
                .HasForeignKey("desembolso_id")
                .OnDelete(DeleteBehavior.Cascade);
            builder.Navigation(x => x.Pagos).UsePropertyAccessMode(PropertyAccessMode.Field);
            builder.HasIndex("beca_id", nameof(Desembolso.Periodo)).HasDatabaseName("ix_desembolsos_beca_beca_periodo");
        });

        modelBuilder.Entity<Pago>(builder =>
        {
            builder.ToTable("pagos_beca");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property<Guid>("desembolso_id").HasColumnName("desembolso_id").IsRequired();
            builder.Property(x => x.Fecha).HasColumnName("fecha").IsRequired();

            builder.OwnsOne(x => x.Monto, dinero =>
            {
                dinero.Property(d => d.Cantidad).HasColumnName("monto_cantidad").HasPrecision(18, 2).IsRequired();
                dinero.Property(d => d.Moneda).HasColumnName("monto_moneda").HasMaxLength(3).IsRequired();
            });
            builder.Navigation(x => x.Monto).IsRequired();

            builder.Property(x => x.Metodo).HasColumnName("metodo").HasMaxLength(120).IsRequired();
            builder.Property(x => x.Destinatario).HasColumnName("destinatario").HasConversion<string>().HasMaxLength(20).IsRequired();
            builder.Property(x => x.Estado).HasColumnName("estado").HasConversion<string>().HasMaxLength(20).IsRequired();
            builder.Property(x => x.RegistradoPorUsuarioId).HasColumnName("registrado_por_usuario_id").IsRequired();
            builder.Property(x => x.RegistradoPorNombre).HasColumnName("registrado_por_nombre").HasMaxLength(200).IsRequired();
            builder.Property(x => x.RegistradoEnUtc).HasColumnName("registrado_en_utc").IsRequired();
            builder.Property(x => x.ConfirmadoPorUsuarioId).HasColumnName("confirmado_por_usuario_id");
            builder.Property(x => x.ConfirmadoPorNombre).HasColumnName("confirmado_por_nombre").HasMaxLength(200);
            builder.Property(x => x.ConfirmadoEnUtc).HasColumnName("confirmado_en_utc");
            builder.Property(x => x.TipoIncidencia).HasColumnName("tipo_incidencia").HasConversion<string>().HasMaxLength(20);
            builder.Property(x => x.IncidenciaRegistradaPorUsuarioId).HasColumnName("incidencia_registrada_por_usuario_id");
            builder.Property(x => x.IncidenciaRegistradaPorNombre).HasColumnName("incidencia_registrada_por_nombre").HasMaxLength(200);
            builder.Property(x => x.IncidenciaRegistradaEnUtc).HasColumnName("incidencia_registrada_en_utc");
            builder.Property(x => x.DescripcionResolucion).HasColumnName("descripcion_resolucion").HasMaxLength(1000);
            builder.Property(x => x.PagoAnteriorId).HasColumnName("pago_anterior_id");
            builder.HasIndex("desembolso_id", nameof(Pago.Estado)).HasDatabaseName("ix_pagos_beca_desembolso_estado");
        });

        modelBuilder.Entity<DatosPago>(builder =>
        {
            builder.ToTable("datos_pago");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(x => x.BecarioId).HasColumnName("becario_id").IsRequired();
            builder.Property(x => x.UltimaActualizacionPorUsuarioId).HasColumnName("ultima_actualizacion_por_usuario_id").IsRequired();
            builder.Property(x => x.UltimaActualizacionPorNombre).HasColumnName("ultima_actualizacion_por_nombre").HasMaxLength(200).IsRequired();
            builder.Property(x => x.UltimaActualizacionEnUtc).HasColumnName("ultima_actualizacion_en_utc").IsRequired();
            builder.ConfigurarVersionExplicita<DatosPago, Guid>();

            builder.OwnsOne(x => x.Cuenta, cuenta =>
            {
                cuenta.Property(c => c.Titular).HasColumnName("titular").HasMaxLength(200).IsRequired();
                cuenta.Property(c => c.CedulaTitular)
                    .HasColumnName("cedula_titular")
                    .HasConversion(c => c.Numero, v => new Cedula(v))
                    .HasMaxLength(20)
                    .IsRequired();
                cuenta.Property(c => c.Banco).HasColumnName("banco").HasMaxLength(120).IsRequired();
                cuenta.Property(c => c.TipoCuenta).HasColumnName("tipo_cuenta").HasMaxLength(50).IsRequired();
                cuenta.Property(c => c.TelefonoPagoMovil).HasColumnName("telefono_pago_movil").HasMaxLength(30);
                cuenta.Property(c => c.BancoPagoMovil).HasColumnName("banco_pago_movil").HasMaxLength(120);

                cuenta.OwnsOne(c => c.Numero, num =>
                {
                    num.Property(n => n.ValorCifrado).HasColumnName("numero_cuenta_cifrado").HasMaxLength(1000).IsRequired();
                    num.Property(n => n.UltimosDigitos).HasColumnName("numero_cuenta_ultimos_digitos").HasMaxLength(4).IsRequired();
                });
                cuenta.Navigation(c => c.Numero).IsRequired();
            });
            builder.Navigation(x => x.Cuenta).IsRequired();

            builder.HasMany(x => x.Consultas)
                .WithOne()
                .HasForeignKey(c => c.DatosPagoId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.Navigation(x => x.Consultas).UsePropertyAccessMode(PropertyAccessMode.Field);

            builder.HasIndex(x => x.BecarioId).IsUnique().HasDatabaseName("ux_datos_pago_becario");
        });

        modelBuilder.Entity<ConsultaDatosPago>(builder =>
        {
            builder.ToTable("bitacora_consultas_datos_pago");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(x => x.DatosPagoId).HasColumnName("datos_pago_id").IsRequired();
            builder.Property(x => x.UsuarioId).HasColumnName("usuario_id").IsRequired();
            builder.Property(x => x.UsuarioNombre).HasColumnName("usuario_nombre").HasMaxLength(200).IsRequired();
            builder.Property(x => x.Rol).HasColumnName("rol").HasMaxLength(40).IsRequired();
            builder.Property(x => x.Motivo).HasColumnName("motivo").HasMaxLength(500).IsRequired();
            builder.Property(x => x.ConsultadoEnUtc).HasColumnName("consultado_en_utc").IsRequired();
            builder.HasIndex(x => new { x.DatosPagoId, x.ConsultadoEnUtc }).HasDatabaseName("ix_bitacora_consultas_datos_pago_fecha");
        });

        modelBuilder.Entity<ReferenciaPersona>(builder =>
        {
            builder.ToTable("referencia_personas");
            builder.HasKey(x => x.PersonaId);
            builder.Property(x => x.PersonaId).HasColumnName("persona_id").ValueGeneratedNever();
            builder.Property(x => x.Cedula).HasColumnName("cedula").HasMaxLength(20).IsRequired();
            builder.Property(x => x.NombreCompleto).HasColumnName("nombre_completo").HasMaxLength(200).IsRequired();
            builder.HasIndex(x => x.Cedula).IsUnique().HasDatabaseName("ux_referencia_personas_cedula");
        });

        modelBuilder.Entity<ReferenciaPrograma>(builder =>
        {
            builder.ToTable("referencia_programas");
            builder.HasKey(x => x.ProgramaId);
            builder.Property(x => x.ProgramaId).HasColumnName("programa_id").ValueGeneratedNever();
            builder.Property(x => x.Nombre).HasColumnName("nombre").HasMaxLength(200).IsRequired();
            builder.Property(x => x.Alcance).HasColumnName("alcance").HasConversion<string>().HasMaxLength(20).IsRequired();
            builder.Property(x => x.Modalidad)
                .HasColumnName("modalidad")
                .HasConversion<string>()
                .HasMaxLength(30);
            builder.Property(x => x.MontoPorPeriodo)
                .HasColumnName("monto_por_periodo")
                .HasPrecision(18, 2);
            builder.Property(x => x.PresupuestoAprobado)
                .HasColumnName("presupuesto_aprobado")
                .HasPrecision(18, 2);
            builder.Property(x => x.DesembolsadoBase)
                .HasColumnName("desembolsado_base")
                .HasPrecision(18, 2)
                .HasDefaultValue(0m)
                .IsRequired();
            builder.Property(x => x.ExigeCompromiso).HasColumnName("exige_compromiso").IsRequired();
            builder.Property(x => x.TieneCondicionesPermanencia).HasColumnName("tiene_condiciones_permanencia").IsRequired();
            builder.Property(x => x.PromedioMinimo).HasColumnName("promedio_minimo").HasMaxLength(20);
            builder.Property(x => x.HorasServicio).HasColumnName("horas_servicio");
            builder.Property(x => x.ReportesExigidos).HasColumnName("reportes_exigidos").HasMaxLength(1000);
            builder.Property(x => x.CondicionesCompromiso).HasColumnName("condiciones_compromiso").HasMaxLength(4000);
        });

        modelBuilder.Entity<ReferenciaUniversidad>(builder =>
        {
            builder.ToTable("referencia_universidades");
            builder.HasKey(x => x.UniversidadId);
            builder.Property(x => x.UniversidadId).HasColumnName("universidad_id").ValueGeneratedNever();
            builder.Property(x => x.Nombre).HasColumnName("nombre").HasMaxLength(200).IsRequired();
        });

        modelBuilder.Entity<ReferenciaCostoMatricula>(builder =>
        {
            builder.ToTable("costos_matricula_vigentes");
            builder.HasKey(x => new { x.UniversidadId, x.CodigoPeriodo });
            builder.Property(x => x.UniversidadId).HasColumnName("universidad_id").ValueGeneratedNever();
            builder.Property(x => x.CodigoPeriodo).HasColumnName("codigo_periodo").HasMaxLength(20).ValueGeneratedNever();
            builder.Property(x => x.MontoCantidad).HasColumnName("monto_cantidad").HasPrecision(18, 2).IsRequired();
            builder.Property(x => x.Moneda).HasColumnName("monto_moneda").HasMaxLength(3).IsRequired();
            builder.Property(x => x.VersionRegistro).HasColumnName("version_registro").HasDefaultValue(0).IsRequired();
            builder.Property(x => x.ActualizadoUtc).HasColumnName("actualizado_utc").IsRequired();
        });

        modelBuilder.Entity<ReferenciaPostulacionSeleccionada>(builder =>
        {
            builder.ToTable("postulaciones_seleccionadas");
            builder.HasKey(x => x.PostulacionId);
            builder.Property(x => x.PostulacionId).HasColumnName("postulacion_id").ValueGeneratedNever();
            builder.Property(x => x.PostulanteId).HasColumnName("postulante_id").IsRequired();
            builder.Property(x => x.ProgramaId).HasColumnName("programa_id").IsRequired();
            builder.Property(x => x.UniversidadId).HasColumnName("universidad_id").IsRequired();
            builder.Property(x => x.CicloId).HasColumnName("ciclo_id").IsRequired();
            builder.Property(x => x.CodigoPeriodo).HasColumnName("codigo_periodo").HasMaxLength(20).IsRequired();
            builder.Property(x => x.OrigenSeleccion).HasColumnName("origen_seleccion").HasMaxLength(40).IsRequired();
            builder.Property(x => x.EstadoPostulacion).HasColumnName("estado_postulacion").HasMaxLength(40).IsRequired();
            builder.Property(x => x.ActualizadoUtc).HasColumnName("actualizado_utc").IsRequired();
            builder.HasIndex(x => x.ProgramaId).HasDatabaseName("ix_postulaciones_seleccionadas_programa");
        });

        modelBuilder.ConfigurarOutboxEInbox();
        modelBuilder.ConfigurarRegistroDecisiones();
    }
}
