using System.Text.Json;
using Ascenso.S2.CatalogoFondos.Application.CasosDeUso.Donantes;
using Ascenso.S2.CatalogoFondos.Application.CasosDeUso.Programas;
using Ascenso.S2.CatalogoFondos.Application.CasosDeUso.Universidades;
using Ascenso.S2.CatalogoFondos.Domain.Agregados;

// Contratos HTTP de entrada de S2 en el espacio de nombres global para preservar
// compatibilidad directa con las pruebas de integración existentes.
public sealed record AbrirPeriodoRequest(string? CodigoPeriodo);

public sealed record RegistrarInicioInscripcionesRequest(
    Guid UniversidadId,
    string? NombreUniversidad,
    DateOnly? FechaInicio);

public sealed record MarcarPeriodoRequest(string CodigoPeriodo, Guid OperationId);

public sealed record RegistrarUniversidadRequest(
    string? Nombre,
    string? TerminosConvenio,
    ViaDatosAcademicos ViaDatosAcademicos,
    ContactoDesignadoDto? ContactoDesignado);

public sealed record ActualizarConvenioRequest(
    string? Nombre,
    string? TerminosConvenio,
    ViaDatosAcademicos ViaDatosAcademicos,
    ContactoDesignadoDto? ContactoDesignado);

public sealed record AgregarCarreraRequest(string? Nombre);

public sealed record RegistrarCostoMatriculaRequest(
    string CodigoPeriodo,
    decimal Monto,
    string? Moneda = "USD");

public sealed record RegistrarInicioInscripcionesUniversidadRequest(
    string CodigoPeriodo,
    DateOnly? FechaInicio);

public sealed record CrearProgramaRequest(
    string? Nombre,
    string? PeriodoInicio,
    int? CupoBecarios,
    int? DuracionPeriodos,
    decimal? MontoPorPeriodo,
    string? Moneda,
    ModalidadPago? ModalidadPago,
    AlcancePrograma? Alcance,
    bool PermiteAcumulacion = false);

public sealed record ActualizarConfiguracionProgramaRequest(
    string? Nombre,
    decimal? MontoPorPeriodo,
    string? Moneda,
    ModalidadPago? ModalidadPago,
    AlcancePrograma? Alcance,
    bool PermiteAcumulacion = false);

public sealed record AsociarDonanteProgramaRequest(Guid DonanteId);

public sealed record ConfigurarElegibilidadRequest(IReadOnlyList<RestriccionUniversidadInput>? Restricciones);

public sealed record ConfigurarCondicionesRequest(
    JsonElement? PromedioMinimo,
    bool ExigeHorasServicio,
    int? HorasServicio,
    IReadOnlyList<string>? ReportesExigidos,
    int? DuracionMaxPausaMeses,
    string? DescripcionRenovacion);

/// <summary>Cuerpo de <c>PUT /api/v1/programas/{programaId}/politica-consecuencias</c> (HU-25.1).</summary>
public sealed record ConfigurarPoliticaConsecuenciasRequest(
    IReadOnlyList<string>? Contempladas,
    string? Descripcion);

public sealed record ConfigurarCompromisoProgramaRequest(
    bool ExigeCompromiso,
    string? CondicionesCompromiso);

/// <summary>Cuerpo de <c>PUT /api/v1/programas/{programaId}/rubrica</c> (RF-07 · HU-07.1).</summary>
public sealed record ConfigurarRubricaProgramaRequest(
    IReadOnlyList<CriterioRubricaEntradaDto>? Criterios,
    string? MetodoConsolidacion = null,
    decimal? UmbralDiscrepancia = null);

public sealed record RegistrarDonanteRequest(
    string? Nombre,
    TipoDonante? Tipo,
    ContactoDonanteDto? Contacto);

public sealed record RegistrarAporteDesdeDonanteRequest(
    Guid ProgramaId,
    decimal? Cantidad,
    string? Moneda,
    string? CodigoPeriodo);

public sealed record RegistrarAporteProgramaRequest(
    Guid DonanteId,
    decimal? Cantidad,
    string? Moneda,
    string? CodigoPeriodo);

public sealed record ReservaInternaCommandRequest(
    Guid ProgramaId,
    Guid PostulacionId,
    Guid CicloId,
    Guid OperationId,
    string? CodigoPeriodo = null);

public sealed record ReservaRenovacionInternaCommandRequest(
    Guid ProgramaId,
    Guid BecaId,
    string CodigoPeriodo,
    decimal MontoSolicitado,
    string Moneda,
    Guid OperationId);

public sealed record LiberacionInternaCommandRequest(
    Guid OperationId,
    MotivoLiberacionReserva Motivo);
