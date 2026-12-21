using Ascenso.Messaging.Outbox;
using Ascenso.S4.Becas.Application.CasosDeUso.HistorialBecas;
using Ascenso.S4.Becas.Infrastructure;
using Ascenso.S4.Becas.Infrastructure.Persistencia;
using Ascenso.S4.Becas.Infrastructure.TareasProgramadas;
using Ascenso.SharedKernel.TiposBase;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddAuthentication();
builder.Services.AddAuthorization();
builder.Services.AddMediatR(cfg =>
    cfg.RegisterServicesFromAssembly(typeof(ConsultarHistorialBecasHandler).Assembly));

builder.Services.AddS4Infrastructure(builder.Configuration);

var app = builder.Build();

if (args.Contains("--migrar", StringComparer.OrdinalIgnoreCase))
{
    using var alcance = app.Services.CreateScope();
    var db = alcance.ServiceProvider.GetRequiredService<BecaDbContext>();
    await db.Database.MigrateAsync();

    // Tablas de Hangfire en s4_becas, creadas con el rol de migración (HU-21.3).
    if (db.Database.IsNpgsql() && db.Database.GetConnectionString() is { Length: > 0 } cadena)
    {
        TareasProgramadasS4.InstalarAlmacenamiento(cadena);
    }

    Console.WriteLine($"S4 migrado correctamente (schema '{BecaDbContext.Schema}').");
    return;
}

app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        var error = context.Features.Get<IExceptionHandlerFeature>()?.Error;

        var (status, title, code, detail) = error switch
        {
            ExcepcionPersistenciaDecision ex => (
                StatusCodes.Status500InternalServerError, "No se registró la decisión", ex.Codigo, ex.Message),
            ExcepcionDeDominio ex => MapearExcepcionDeDominio(ex),
            DbUpdateConcurrencyException => (
                StatusCodes.Status409Conflict,
                "Conflicto de concurrencia",
                "CONCURRENCIA_BECA",
                "La beca fue modificada por otro usuario. Recarga e intenta nuevamente."),
            BadHttpRequestException ex => (
                StatusCodes.Status400BadRequest, "Solicitud inválida", "SOLICITUD_INVALIDA", ex.Message),
            _ => (
                StatusCodes.Status500InternalServerError, "Error interno del servidor", "ERROR_INTERNO", "Ocurrió un error inesperado.")
        };

        var problema = new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = detail,
            Instance = context.Request.Path
        };
        problema.Extensions["code"] = code;

        context.Response.StatusCode = status;
        await context.Response.WriteAsJsonAsync(problema, options: null, contentType: "application/problem+json");
    });
});
app.UseStatusCodePages();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", () => Results.Ok(new { status = "Healthy", service = "Ascenso.S4.Becas" }));
app.MapControllers();

app.Run();

static (int Status, string Title, string Code, string Detail) MapearExcepcionDeDominio(ExcepcionDeDominio ex) =>
    ex.Codigo switch
    {
        "OPERATION_ID_INVALIDO" or "CONSECUENCIA_INVALIDA" or "FILTRO_DESEMBOLSOS_INVALIDO"
            => (StatusCodes.Status400BadRequest, "Solicitud inválida", ex.Codigo, ex.Message),
        "NO_AUTENTICADO"
            => (StatusCodes.Status401Unauthorized, "No autenticado", ex.Codigo, ex.Message),
        "ACCESO_DENEGADO_BECA" or "ACCESO_DENEGADO_OFERTA" or "ACCESO_DENEGADO_CALENDARIO"
            or "ACCESO_DENEGADO_DATOS_PAGO" or "SOLO_TITULAR_MODIFICA_DATOS_PAGO"
            or "PROGRAMA_NO_ASIGNADO" or "SOLO_TITULAR_FIRMA_COMPROMISO"
            => (StatusCodes.Status403Forbidden, "Acceso denegado", ex.Codigo, ex.Message),
        "BECA_NO_ENCONTRADA" or "SUSPENSION_NO_VIGENTE" or "OFERTA_NO_ENCONTRADA" or "PROGRAMA_NO_ENCONTRADO"
            or "POSTULACION_NO_ENCONTRADA" or "DESEMBOLSO_NO_ENCONTRADO" or "PAGO_NO_ENCONTRADO" or "DATOS_PAGO_NO_ENCONTRADOS"
            or "CASO_INCUMPLIMIENTO_NO_ENCONTRADO"
            or "VENTANA_RENOVACION_NO_ENCONTRADA" or "SOLICITUD_RENOVACION_NO_ENCONTRADA" or "SOLICITUD_PAUSA_NO_ENCONTRADA"
            => (StatusCodes.Status404NotFound, "Recurso no encontrado", ex.Codigo, ex.Message),
        "BECA_YA_SUSPENDIDA" or "BECA_NO_ACTIVA" or "BECA_NO_SUSPENDIDA" or "BECA_EN_PAUSA" or "BECA_ESTADO_FINAL"
            or "BECA_SUSPENDIDA" or "BECA_REVOCADA" or "BECA_CONCLUIDA" or "BECA_INACTIVA"
            or "BECA_NO_REVOCABLE" or "TRANSICION_BECA_NO_PERMITIDA"
            or "CONCURRENCIA_BECA" or "CONCURRENCIA_CALENDARIO" or "CONCURRENCIA_DATOS_PAGO"
            or "REVOCACION_NO_CONFIRMADA" or "CONFIRMACION_NO_COMPLETADA"
            or "OFERTA_YA_ACEPTADA" or "OFERTA_YA_RECHAZADA" or "OFERTA_NO_DISPONIBLE"
            or "DOBLE_BENEFICIO_PROGRAMA_COMPLETO" or "DOBLE_BENEFICIO_TOPE_MATRICULA" or "CONCURRENCIA_OFERTA"
            or "OFERTA_DUPLICADA_PENDIENTE" or "POSTULACION_ESTADO_INVALIDO" or "PRESUPUESTO_O_CUPO_INSUFICIENTE"
            or "COMPROMISO_YA_FIRMADO" or "COMPROMISO_BECA_NO_OTORGADA" or "COMPROMISO_PENDIENTE"
            or "DESEMBOLSO_YA_CONFIRMADO" or "DESEMBOLSO_YA_MARCADO_INCIDENCIA" or "PAGO_PENDIENTE_EXISTENTE"
            or "PAGO_NO_CONFIRMADO" or "DESEMBOLSO_SIN_INCIDENCIA" or "DESEMBOLSO_ESTADO_INVALIDO"
            or "EXCEDE_PRESUPUESTO_PROGRAMA" or "CONSECUENCIA_YA_APLICADA" or "BECA_EN_ESTADO_FINAL"
            or "VENTANA_YA_DEFINIDA" or "SOLICITUD_RENOVACION_DUPLICADA" or "PRESUPUESTO_RENOVACION_INSUFICIENTE"
            or "SOLICITUD_YA_RESUELTA" or "BECA_NO_ACTIVA_PARA_RENOVAR" or "EXCEPCION_RENOVACION_NO_APLICA"
            or "PAUSA_BECA_NO_ACTIVA" or "PAUSA_BECA_YA_NO_ACTIVA" or "SOLICITUD_PAUSA_YA_RESUELTA" or "PAUSA_NO_VIGENTE"
            => (StatusCodes.Status409Conflict, "Conflicto con el estado de la beca", ex.Codigo, ex.Message),
        "OTP_BLOQUEADO"
            => (StatusCodes.Status429TooManyRequests, "Demasiados intentos fallidos", ex.Codigo, ex.Message),
        "OTP_NO_DISPONIBLE" or "RESERVA_S2_NO_DISPONIBLE" or "CARTA_NO_GUARDADA" or "PAUSA_SIN_DURACION_MAXIMA"
            => (StatusCodes.Status503ServiceUnavailable, "Servicio externo no disponible", ex.Codigo, ex.Message),
        "PROGRAMA_NO_EXIGE_COMPROMISO" or "COMPROMISO_CONDICIONES_NO_DEFINIDAS" or "COMPROMISO_CONDICIONES_EXCEDIDAS"
            or "PROGRAMA_SIN_MONTO_NI_MODALIDAD" or "CALENDARIO_SUPERA_APROBADO" or "DESEMBOLSO_MONTO_INVALIDO"
            or "TRAMO_PERIODO_NO_ENCONTRADO" or "DESEMBOLSOS_VACIOS" or "MONEDA_DESEMBOLSO_INCOMPATIBLE"
            or "METODO_DESEMBOLSO_OBLIGATORIO" or "DESTINATARIO_NO_COINCIDE_MODALIDAD" or "PAGO_SUPERA_APROBADO"
            or "TIPO_INCIDENCIA_OBLIGATORIO" or "DESCRIPCION_RESOLUCION_OBLIGATORIA"
            or "DATOS_PAGO_INVALIDOS" or "OTP_INVALIDO" or "CEDULA_INVALIDA"
            or "SIGUIENTE_PASO_OBLIGATORIO" or "CONSECUENCIA_NO_CONTEMPLADA" or "CASO_NO_CORRESPONDE"
            => (StatusCodes.Status422UnprocessableEntity, "Regla de negocio incumplida", ex.Codigo, ex.Message),
        _ => (StatusCodes.Status422UnprocessableEntity, "Regla de negocio incumplida", ex.Codigo, ex.Message)
    };

public partial class Program;
