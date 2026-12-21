/**
 * Contratos de desembolsos, pagos y datos de pago de S4 (RF-19, RF-20; `contracts/openapi.yaml`), copiados de los DTO
 * de `Ascenso.S4.Becas.Application` (mostrar-desembolsos-pagos D1). Las fechas sin hora llegan como `AAAA-MM-DD`.
 */

export type EstadoDesembolso = "Programado" | "Aplazado" | "Pagado" | "ConIncidencia" | "Cancelado";
export type EstadoPago = "Registrado" | "Confirmado" | "Fallido" | "Devuelto";
export type DestinatarioDesembolso = "Becario" | "Universidad";
export type TipoIncidencia = "Fallido" | "Devuelto";

/** Pago de un desembolso (`PagoDesembolsoDto`). */
export interface PagoDesembolsoDto {
  id: string;
  fecha: string;
  monto: number;
  moneda: string;
  metodo: string;
  destinatario: DestinatarioDesembolso;
  estado: EstadoPago;
  registradoPorNombre: string;
  registradoEnUtc: string;
  confirmadoPorNombre: string | null;
  confirmadoEnUtc: string | null;
  tipoIncidencia: TipoIncidencia | null;
  incidenciaRegistradaPorNombre: string | null;
  incidenciaRegistradaEnUtc: string | null;
  descripcionResolucion: string | null;
  pagoAnteriorId: string | null;
}

/** Desembolso del calendario de una beca (`DesembolsoCalendarioDto`). */
export interface DesembolsoCalendarioDto {
  id: string;
  codigoPeriodo: string;
  fechaPrevista: string;
  monto: number;
  moneda: string;
  destinatario: DestinatarioDesembolso;
  destinatarioNombre: string;
  estado: EstadoDesembolso;
  pagos?: PagoDesembolsoDto[] | null;
}

/** Tramo aprobado y total programado sin cancelados (`TramoCalendarioDto`). */
export interface TramoCalendarioDto {
  codigoPeriodo: string;
  montoAprobado: number;
  totalProgramado: number;
  moneda: string;
  origen: string;
}

/** `GET /api/v1/becas/{becaId}/calendario-desembolsos` (HU-19.1). */
export interface CalendarioDesembolsosDto {
  becaId: string;
  postulanteId: string;
  programaId: string;
  estadoBeca: string;
  modalidad: string | null;
  montoPorPeriodoPrograma: number | null;
  programaConfigurado: boolean;
  puedeEditar: boolean;
  motivoNoEditable: string | null;
  version: number;
  tramos: TramoCalendarioDto[];
  desembolsos: DesembolsoCalendarioDto[];
}

/** Cuerpo de `PUT /api/v1/becas/{becaId}/calendario-desembolsos`. */
export interface DefinirCalendarioRequest {
  codigoPeriodo: string;
  versionEsperada: number;
  desembolsos: { fechaPrevista: string; monto: number; moneda?: string }[];
}

/** Cuerpo de `POST /api/v1/becas/{becaId}/desembolsos/{desembolsoId}/pagos` (HU-20.1 paso 2). */
export interface RegistrarPagoRequest {
  fecha: string;
  monto: number;
  moneda: string;
  metodo: string;
  destinatario: "becario" | "universidad";
  operationId: string;
}

export interface PagoRegistradoRespuesta {
  pagoId: string;
  desembolsoId: string;
  becaId: string;
  estado: string;
  monto: number;
  moneda: string;
  destinatario: string;
  fecha: string;
  version: number;
}

export interface OtpDeOperacion {
  challengeId: string;
  codigo: string;
}

/** Cuerpo de `POST /api/v1/becas/{becaId}/pagos` (HU-20.1 paso 4). */
export interface ConfirmarPagoRequest {
  desembolsoId: string;
  pagoId: string;
  operationId: string;
  otp: OtpDeOperacion;
}

/** Cuerpo de `POST /api/v1/desembolsos/{desembolsoId}/marcar-incidencia` (HU-20.2). */
export interface MarcarIncidenciaRequest {
  tipo: TipoIncidencia;
  operationId: string;
}

export interface IncidenciaRegistradaRespuesta {
  desembolsoId: string;
  estado: string;
  operationId: string;
  autorNombre: string | null;
  fechaIncidenciaUtc: string | null;
  version: number | null;
}

/** Cuerpo de `POST /api/v1/desembolsos/{desembolsoId}/resolver` (HU-20.2). */
export interface ResolverDesembolsoRequest {
  descripcionResolucion: string;
  fechaNuevoPago: string;
  montoNuevoPago: number;
  moneda: string;
  metodoNuevoPago: string;
  destinatario: "becario" | "universidad";
  operationId: string;
  otp: OtpDeOperacion;
}

/** Entrada de la bitácora de consultas de los datos de pago (DDD-12). */
export interface ConsultaDatosPagoDto {
  id: string;
  usuarioId: string;
  usuarioNombre: string;
  rol: string;
  motivo: string;
  consultadoEnUtc: string;
}

/** `GET /api/v1/becas/{becaId}/datos-pago` (HU-20.3): la cuenta llega siempre enmascarada. */
export interface DatosPagoDto {
  datosPagoId: string;
  becaId: string;
  becarioId: string;
  titular: string;
  cedulaTitular: string;
  banco: string;
  tipoCuenta: string;
  numeroCuentaEnmascarado: string;
  telefonoPagoMovil: string | null;
  bancoPagoMovil: string | null;
  ultimaActualizacionPorUsuarioId: string;
  ultimaActualizacionPorNombre: string;
  ultimaActualizacionEnUtc: string;
  puedeModificar: boolean;
  version: number;
  consultas: ConsultaDatosPagoDto[];
  motivoNoModificable?: string | null;
}

/** Cuerpo de `PUT /api/v1/becas/{becaId}/datos-pago` (HU-20.3). */
export interface GuardarDatosPagoRequest {
  titular: string;
  cedulaTitular: string | null;
  banco: string;
  tipoCuenta: string;
  numeroCuenta: string;
  telefonoPagoMovil: string | null;
  bancoPagoMovil: string | null;
  operationId: string;
  otp: OtpDeOperacion;
}

export interface PagoPendienteBandejaDto {
  pagoId: string;
  fecha: string;
  monto: number;
  moneda: string;
  metodo: string;
}

/** Fila de `GET /api/v1/desembolsos` (bandeja de Finanzas, Figma 10). */
export interface DesembolsoBandejaDto {
  desembolsoId: string;
  becaId: string;
  programaId: string;
  programaNombre: string;
  becarioNombre: string;
  codigoPeriodo: string;
  fechaPrevista: string;
  monto: number;
  moneda: string;
  destinatario: DestinatarioDesembolso;
  destinatarioNombre: string;
  estado: EstadoDesembolso;
  estadoBeca: string;
  tipoIncidencia: TipoIncidencia | null;
  pagoPendiente: PagoPendienteBandejaDto | null;
}

/** Fila de `GET /api/v1/becas/calendarios` (HU-19.1 paso 1). */
export interface CalendarioBecaResumenDto {
  becaId: string;
  programaId: string;
  programaNombre: string;
  becarioNombre: string;
  estadoBeca: string;
  codigoPeriodo: string;
  montoAprobado: number;
  totalProgramado: number;
  moneda: string;
}

export interface PagoConfirmadoRespuesta {
  pagoId: string;
  desembolsoId: string;
  estado: string;
  version: number | null;
}

export interface DesembolsoResueltoRespuesta {
  desembolsoId: string;
  pagoId: string;
  estado: string;
  operationId: string;
  descripcionResolucion: string | null;
  autorNombre: string | null;
  fechaResolucionUtc: string | null;
  version: number | null;
}
