using Ascenso.Messaging.Outbox;
using Ascenso.Messaging.Outbox.RabbitMq;
using Ascenso.S4.Becas.Application.CasosDeUso.GestionBeca;
using Ascenso.S4.Becas.Application.CasosDeUso.Ofertas;
using Ascenso.S4.Becas.Application.CasosDeUso.Pausas;
using Ascenso.S4.Becas.Application.CasosDeUso.Renovaciones;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Repositorios;
using Ascenso.S4.Becas.Infrastructure.Integracion;
using Ascenso.S4.Becas.Infrastructure.Mensajeria;
using Ascenso.S4.Becas.Infrastructure.Persistencia;
using Ascenso.S4.Becas.Infrastructure.Seguridad;
using Ascenso.S4.Becas.Infrastructure.TareasProgramadas;
using Ascenso.SharedKernel.Tiempo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Ascenso.S4.Becas.Infrastructure;

public static class DependencyInjection
{
    public const string NombreProductor = "s4-becas";

    public static IServiceCollection AddS4Infrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        Action<DbContextOptionsBuilder>? configurarDbContext = null)
    {
        services.AddSingleton<AppendOnlyRegistroDecisionInterceptor>();
        services.AddDbContext<BecaDbContext>((sp, options) =>
        {
            options.AddInterceptors(sp.GetRequiredService<AppendOnlyRegistroDecisionInterceptor>());

            if (configurarDbContext is not null)
            {
                configurarDbContext(options);
                return;
            }

            var connectionString = configuration.GetConnectionString("BecasDb");
            if (!string.IsNullOrWhiteSpace(connectionString))
            {
                options.UseNpgsql(connectionString, npgsql =>
                {
                    npgsql.MigrationsHistoryTable("__ef_migrations_history", BecaDbContext.Schema);
                });
            }
        });

        services.AddScoped<IConsultaHistorialBecas, ConsultaHistorialBecasEfCore>();

        // RF-15 / RF-16: emisión, consulta, expiración, aceptación y rechazo de ofertas, regla C2 (D-3) y activación S10.
        services.AddScoped<IOfertaRepository, OfertaRepositoryEfCore>();
        services.AddScoped<IBeneficiosPersonaRepository, BeneficiosPersonaRepositoryEfCore>();
        services.AddScoped<IReferenciaProgramaOferta, ReferenciaProgramaOfertaEfCore>();
        services.AddScoped<IConsultaCostoMatricula, ConsultaCostoMatriculaEfCore>();
        services.AddScoped<IBecaPorOfertaRepository, BecaPorOfertaRepositoryEfCore>();
        services.AddScoped<IUnidadTrabajoOfertas, UnidadTrabajoOfertasEfCore>();
        // mostrar-ofertas-compromiso-historial: «Mis ofertas» y bandeja del coordinador (solo lectura).
        services.AddScoped<IConsultaListadosOfertas, ConsultaListadosOfertasEfCore>();
        services.AddScoped<IConsultaPostulacionSeleccionada, ConsultaPostulacionSeleccionadaEfCore>();
        services.TryAddScoped<IConsultaEstadoPostulacion, ConsultaPostulacionSeleccionadaEfCore>();
        services.AddScoped<IConsultaBeneficiosVigentesPersona, ConsultaBeneficiosVigentesPersonaEfCore>();
        services.TryAddScoped<IAlmacenamientoArchivos, AlmacenamientoArchivosSimulado>();
        services.AddHttpClient<IClienteReservasS2, ClienteReservasS2Http>();
        services.Configure<SeguridadInternaS4Options>(
            configuration.GetSection(SeguridadInternaS4Options.SectionName));
        services.AddSingleton<ValidadorScopeInternoS4>();
        services.AddScoped<ExpirarOfertasVencidasJob>();

        // RF-19 / RF-20 / RF-21: calendario, pagos, datos de pago, suspensión, reanudación y aviso de revisión.
        services.TryAddSingleton<IRelojNegocio>(new RelojSistemaCaracas(TimeProvider.System));
        services.AddScoped<IBecaRepository, BecaRepositoryEfCore>();
        services.AddScoped<IVentanaRenovacionRepository, VentanaRenovacionRepositoryEfCore>();
        services.AddScoped<IConsultaCumplimientoBeca, ConsultaCumplimientoBecaEfCore>();
        services.AddScoped<IConsultaSolicitudesRenovacion, ConsultaSolicitudesRenovacionEfCore>();
        services.AddScoped<IConsultaCierreRenovacion, ConsultaCierreRenovacionEfCore>();
        services.AddScoped<ProcesarCierreVentanasRenovacionJob>();
        services.AddScoped<InicioPeriodoEfCore>();
        services.AddScoped<IInicioPeriodoRepositorio>(sp => sp.GetRequiredService<InicioPeriodoEfCore>());
        services.AddScoped<IConsultaInicioPeriodo>(sp => sp.GetRequiredService<InicioPeriodoEfCore>());
        services.AddScoped<ProcesarInicioPeriodoJob>();
        services.AddScoped<IDatosPagoRepository, DatosPagoRepositoryEfCore>();
        services.AddScoped<IReferenciaPersonasBeca, ReferenciaPersonasBecaEfCore>();
        services.AddScoped<IConsultaCompromisoPrograma, ConsultaCompromisoProgramaEfCore>();
        services.AddScoped<IConsultaReferenciasCalendario, ConsultaReferenciasCalendarioEfCore>();
        services.AddScoped<IConsultaBandejaDesembolsos, ConsultaBandejaDesembolsosEfCore>();
        services.AddScoped<IConsultaReferenciasResumenBeca, ConsultaReferenciasResumenBecaEfCore>();
        services.AddScoped<IConsultaPresupuestoProgramaDesembolso, ConsultaPresupuestoProgramaDesembolsoEfCore>();
        services.TryAddSingleton<ICifradorDatosPago, CifradorDatosPagoAesGcm>();
        services.AddScoped<IUnidadTrabajoBecas, UnidadTrabajoBecasEfCore>();
        services.AddScoped<VigilarRevisionesSuspensionJob>();

        // RF-22: llamada privada S4 -> S1 para validar y consumir el código de un solo uso (ADR-02, n.º 3).
        services.TryAddSingleton(TimeProvider.System);
        services.AddHttpClient(ProveedorTokenServicioKeycloak.NombreCliente);
        services.AddSingleton<IProveedorTokenServicio, ProveedorTokenServicioKeycloak>();
        services.AddHttpClient<IValidadorOtp, ValidadorOtpS1Http>();

        services.AddOutboxRabbitMqDispatcher<BecaDbContext>(configuration, NombreProductor);

        // excluir-beca-revocada-del-doble-beneficio: S4 consume su propio BecaRevocada.v1 para actualizar
        // BeneficiosPersona en una transacción aparte, con Inbox idempotente (DDD_v3.3, tabla de eventos; ADR-13).
        services.AddScoped<ProcesadorEventosBeneficios>();
        services.AddScoped<ProyectorCumplimientoBecas>();
        services.AddScoped<ProcesadorInicioPeriodo>();
        services.AddScoped<ProcesadorCostoMatricula>();
        services.AddScoped<ProcesadorReferenciasExternasS4>();

        // aplicar-consecuencia-incumplimiento (RF-25, HU-25.2): proyecciones locales de la política de consecuencias
        // (S2) y de los casos "No cumple" (S5), con Inbox, en la misma cola del consumidor de S4.
        services.AddScoped<IConsultaPoliticasConsecuencias, ConsultaPoliticasConsecuenciasEfCore>();
        services.AddScoped<IConsultaCasosIncumplimiento, ConsultaCasosIncumplimientoEfCore>();
        services.AddScoped<ProcesadorReferenciasConsecuencias>();

        // pausar-y-reactivar-beca (RF-27): duración máxima de pausa proyectada desde S2, lecturas de la pausa y
        // proceso programado de aviso y vencimiento (HU-27.1, HU-27.2).
        services.AddScoped<IConsultaDuracionMaxPausa, ConsultaDuracionMaxPausaEfCore>();
        services.AddScoped<IConsultaPausasBeca, ConsultaPausasBecaEfCore>();
        services.AddScoped<ProcesadorCondicionesPrograma>();
        services.AddScoped<VigilarPausasJob>();
        services.AddHostedService<ConsumidorEventosBecaRabbitMqWorker>();

        // mostrar-gestion-estado-beca (RF-21, HU-21.3): bandeja de suspensiones vigentes del coordinador.
        services.AddScoped<IConsultaSuspensionesBeca, ConsultasSuspensionesEfCore>();

        services.AddS4TareasProgramadas(configuration);

        return services;
    }
}
