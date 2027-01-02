/**
 * Suite E2E 02 — Jornada integrada real a través de Gateway YARP + S1..S6 + PostgreSQL + MongoDB + RabbitMQ + Mailpit:
 * - Autenticación 2FA real vía S1 + Keycloak + Mailpit (RF-37)
 * - Gestión de periodo, universidad, costos, programa, rúbrica (HU-07.1), donante y aporte en S2 (RF-11..14, RF-38)
 * - Verificación de idempotencia de reservas/liberaciones sin doble liberación en S2 (SEGURIDAD_INTERSERVICIOS c y f)
 * - Publicación de ciclo y postulación en S3 con validación S3->S2 y S3->S4 + guardia duplicada H-3 (RF-01, RF-02, RF-05)
 * - Flujo OTP real en S1 vía Mailpit con verificación anti-replay (SEGURIDAD_INTERSERVICIOS d)
 * - Proyecciones CQRS en S6 (Estado Financiero RF-23, Consolidado RF-34, Indicadores RF-40)
 */

import test from "node:test";
import assert from "node:assert/strict";
import crypto from "node:crypto";
import {
  cargarConfigE2E,
  autenticarCon2Fa,
  crearTokenM2M,
  httpJson,
  assertStatus,
  obtenerCodigoDeMailpit,
  esperarCondicion,
} from "./helpers.mjs";

const cfg = cargarConfigE2E();
const sufijo = crypto.randomBytes(3).toString("hex");
const codigoPeriodo = "2027-1";

let sesionDireccion = null;
let sesionPostulante = null;
let universidadId = null;
let programaId = null;
let donanteId = null;
let cicloId = null;

test("02.1 S1 + Keycloak + Mailpit: Login 2FA real de Dirección y creación de usuario Postulante", async () => {
  sesionDireccion = await autenticarCon2Fa(cfg, cfg.direccionCorreo, cfg.direccionPassword);
  assert.ok(sesionDireccion.accessToken, "Dirección debe recibir accessToken válido");

  // Consultar tipos de usuario predefinidos para obtener el ID de POSTULANTE
  const tiposRes = await httpJson(`${cfg.gatewayUrl}/api/v1/tipos-usuario`, {
    token: sesionDireccion.accessToken,
  });
  assertStatus(tiposRes, 200, "Listar tipos de usuario");
  const tipoPostulante = (tiposRes.json ?? []).find(
    (t) => String(t.nombre ?? t.nombreNormalizado ?? "").toUpperCase() === "POSTULANTE"
  );
  assert.ok(tipoPostulante?.id, "Debe existir el tipo predefinido POSTULANTE en S1");

  // Crear postulante único para esta corrida E2E
  const numCedula = String(20_000_000 + Math.floor(Math.random() * 9_000_000));
  const correoPost = `postulante.e2e.${sufijo}@ascenso.org`;
  const passPost = "AscensoPost2026!";

  const crearUserRes = await httpJson(`${cfg.gatewayUrl}/api/v1/usuarios`, {
    method: "POST",
    token: sesionDireccion.accessToken,
    body: {
      cedula: `V-${numCedula}`,
      nombreCompleto: `Carlos Postulante ${sufijo}`,
      correo: correoPost,
      telefono: "+584120001122",
      tipoUsuarioIds: [tipoPostulante.id],
      canalPreferido: "CORREO",
      contrasenaTemporal: passPost,
    },
  });
  assertStatus(crearUserRes, 201, "Crear usuario POSTULANTE en S1");

  // Autenticar postulante (no requiere 2FA obligatorio)
  sesionPostulante = await autenticarCon2Fa(cfg, correoPost, passPost);
  assert.ok(sesionPostulante.accessToken, "Postulante debe recibir accessToken válido");
});

test("02.2 S2 Catálogo, Fondos y Rúbrica (RF-11..14, RF-38, HU-07.1) + propagación RabbitMQ", async () => {
  assert.ok(sesionDireccion?.accessToken, "Requiere sesión de Dirección del paso 02.1");
  const token = sesionDireccion.accessToken;

  // Asegurar periodo 2027-1 abierto y actual (idempotente)
  const periodosRes = await httpJson(`${cfg.gatewayUrl}/api/v1/periodos`, { token });
  assertStatus(periodosRes, 200, "Listar periodos S2");
  const listaPeriodos = Array.isArray(periodosRes.json)
    ? periodosRes.json
    : (periodosRes.json?.periodos ?? []);
  const existePeriodo = listaPeriodos.some((p) => (p.codigo ?? p.codigoPeriodo) === codigoPeriodo);
  if (!existePeriodo) {
    const abrirRes = await httpJson(`${cfg.gatewayUrl}/api/v1/periodos`, {
      method: "POST",
      token,
      body: { codigoPeriodo },
    });
    assertStatus(abrirRes, [201, 409], "Abrir periodo académico");
  }
  const marcarRes = await httpJson(`${cfg.gatewayUrl}/api/v1/periodos/actual`, {
    method: "POST",
    token,
    body: { codigoPeriodo, operationId: crypto.randomUUID() },
  });
  assertStatus(marcarRes, 200, "Marcar periodo actual");

  // Registrar universidad aliada + carrera + costo de matrícula + inicio de inscripciones
  const uniRes = await httpJson(`${cfg.gatewayUrl}/api/v1/universidades`, {
    method: "POST",
    token,
    body: {
      nombre: `Universidad E2E ${sufijo}`,
      terminosConvenio: "Convenio marco de becas E2E",
      viaDatosAcademicos: "MANUAL",
      contactoDesignado: {
        nombreCompleto: "Ana Enlace",
        correo: `enlace.${sufijo}@uni.edu.ve`,
        telefono: "+582125550101",
      },
    },
  });
  assertStatus(uniRes, 201, "Registrar universidad aliada");
  universidadId = uniRes.json.id;

  const carreraRes = await httpJson(`${cfg.gatewayUrl}/api/v1/universidades/${universidadId}/carreras`, {
    method: "POST",
    token,
    body: { nombre: "Ingeniería Informática" },
  });
  assertStatus(carreraRes, 201, "Agregar carrera elegible");

  const costoRes = await httpJson(`${cfg.gatewayUrl}/api/v1/universidades/${universidadId}/costos-matricula`, {
    method: "POST",
    token,
    body: { codigoPeriodo, monto: 2500, moneda: "USD" },
  });
  assertStatus(costoRes, 201, "Registrar costo de matrícula");

  const fechaInscripciones = new Date(Date.now() + 90 * 86400 * 1000).toISOString().slice(0, 10);
  const inicioInscRes = await httpJson(`${cfg.gatewayUrl}/api/v1/universidades/${universidadId}/inicios-inscripciones`, {
    method: "POST",
    token,
    body: { codigoPeriodo, fechaInicio: fechaInscripciones },
  });
  assertStatus(inicioInscRes, 201, "Registrar inicio de inscripciones universitarias");

  // Crear donante + programa + asociar donante + registrar aporte
  const donRes = await httpJson(`${cfg.gatewayUrl}/api/v1/donantes`, {
    method: "POST",
    token,
    body: {
      nombre: `Fundación Donante E2E ${sufijo}`,
      tipo: "ORGANIZACION",
      contacto: {
        correo: `donante.${sufijo}@empresa.com`,
        telefono: "+582125550202",
      },
    },
  });
  assertStatus(donRes, 201, "Registrar donante");
  donanteId = donRes.json.id;

  const progRes = await httpJson(`${cfg.gatewayUrl}/api/v1/programas`, {
    method: "POST",
    token,
    body: {
      nombre: `Programa Talento E2E ${sufijo}`,
      periodoInicio: codigoPeriodo,
      cupoBecarios: 5,
      duracionPeriodos: 2,
      montoPorPeriodo: 1000,
      moneda: "USD",
      modalidadPago: "SEMESTRAL",
      alcance: "PARCIAL",
      permiteAcumulacion: false,
    },
  });
  assertStatus(progRes, 201, "Crear programa de becas");
  programaId = progRes.json.id;

  const asocRes = await httpJson(`${cfg.gatewayUrl}/api/v1/programas/${programaId}/donantes`, {
    method: "POST",
    token,
    body: { donanteId },
  });
  assertStatus(asocRes, 200, "Asociar donante a programa");

  const aporteRes = await httpJson(`${cfg.gatewayUrl}/api/v1/programas/${programaId}/aportes`, {
    method: "POST",
    token,
    body: {
      donanteId,
      cantidad: 15000,
      moneda: "USD",
      codigoPeriodo,
    },
  });
  assertStatus(aporteRes, 200, "Registrar aporte al programa");

  // Configurar rúbrica (HU-07.1, pesos = 100%)
  const rubricaRes = await httpJson(`${cfg.gatewayUrl}/api/v1/programas/${programaId}/rubrica`, {
    method: "PUT",
    token,
    body: {
      criterios: [
        { nombre: "Mérito Académico", peso: 60, minimo: 0, maximo: 100 },
        { nombre: "Necesidad Socioeconómica", peso: 40, minimo: 0, maximo: 100 },
      ],
      metodoConsolidacion: "PROMEDIO_SIMPLE",
      umbralDiscrepancia: 15,
    },
  });
  assertStatus(rubricaRes, 200, "Configurar rúbrica del programa");

  // Verificar presupuesto disponible en S2
  const presRes = await httpJson(`${cfg.gatewayUrl}/api/v1/programas/${programaId}/presupuesto`, { token });
  assertStatus(presRes, 200, "Consultar presupuesto del programa");
  assert.ok(Number(presRes.json.presupuestoDisponible) >= 15000, "El presupuesto disponible debe reflejar el aporte registrado");
});

test("02.3 S2 Idempotencia de reservas y compensación sin doble liberación (SEGURIDAD_INTERSERVICIOS c y f)", async () => {
  assert.ok(programaId, "Requiere programaId del paso 02.2");

  const tokReservar = crearTokenM2M(cfg.internaSigningKey, "fondos.reservar");
  const tokLiberar = crearTokenM2M(cfg.internaSigningKey, "fondos.liberar");
  const postulacionSimuladaId = crypto.randomUUID();
  const cicloSimuladoId = crypto.randomUUID();
  const opReservar = crypto.randomUUID();

  // Dos reservas con mismo operationId -> idempotente (misma reservaId)
  const r1 = await httpJson(`${cfg.s2Url}/internal/v1/fondos/reservas`, {
    method: "POST",
    token: tokReservar,
    body: { programaId, postulacionId: postulacionSimuladaId, cicloId: cicloSimuladoId, operationId: opReservar, codigoPeriodo },
  });
  assertStatus(r1, 200, "Primera reserva de fondos");

  const r2 = await httpJson(`${cfg.s2Url}/internal/v1/fondos/reservas`, {
    method: "POST",
    token: tokReservar,
    body: { programaId, postulacionId: postulacionSimuladaId, cicloId: cicloSimuladoId, operationId: opReservar, codigoPeriodo },
  });
  assertStatus(r2, 200, "Reintento idempotente de reserva");
  assert.equal(r1.json.reservaId, r2.json.reservaId, "La reserva repetida con mismo operationId debe devolver el mismo reservaId");

  // Compensación/liberación repetida -> sin doble liberación
  const opLiberar = crypto.randomUUID();
  const l1 = await httpJson(`${cfg.s2Url}/internal/v1/fondos/reservas/${r1.json.reservaId}/liberar`, {
    method: "POST",
    token: tokLiberar,
    body: { operationId: opLiberar, motivo: "COMPENSACION" },
  });
  assertStatus(l1, 200, "Primera liberación de reserva");

  const l2 = await httpJson(`${cfg.s2Url}/internal/v1/fondos/reservas/${r1.json.reservaId}/liberar`, {
    method: "POST",
    token: tokLiberar,
    body: { operationId: opLiberar, motivo: "COMPENSACION" },
  });
  assertStatus(l2, 200, "Liberación repetida idempotente (sin doble liberación)");

  const presFinal = await httpJson(`${cfg.gatewayUrl}/api/v1/programas/${programaId}/presupuesto`, {
    token: sesionDireccion.accessToken,
  });
  assertStatus(presFinal, 200, "Presupuesto tras liberación idempotente");
  assert.equal(Number(presFinal.json.presupuestoDisponible), 15000, "El saldo disponible no debe inflarse por doble liberación");
});

test("02.4 S3 ↔ S2 ↔ S4: Asignación de programa a Coordinador, ciclo, perfil, postulación, guardia duplicada H-3 y retiro (RF-01, RF-02, RF-05)", async () => {
  assert.ok(programaId && universidadId && sesionPostulante?.accessToken, "Requiere pasos previos");

  // Dirección asigna el nuevo programa a la coordinadora semilla (HU-37.1) y ella inicia sesión con 2FA real
  const coordId = "11111111-1111-4111-8111-111111111102";
  const asignarProg = await httpJson(`${cfg.gatewayUrl}/api/v1/usuarios/${coordId}/programas`, {
    method: "PUT",
    token: sesionDireccion.accessToken,
    body: { programaIds: [programaId] },
  });
  assertStatus(asignarProg, 200, "Asignar programa a coordinadora en S1");

  const sesionCoordinador = await autenticarCon2Fa(
    cfg,
    process.env.E2E_COORDINADOR_CORREO ?? "laura.coordinadora@ascenso.org",
    process.env.E2E_COORDINADOR_PASSWORD ?? "AscensoDev2026!"
  );

  const hoy = new Date();
  const apertura = new Date(hoy.getTime() - 86400 * 1000).toISOString().slice(0, 10);
  const cierre = new Date(hoy.getTime() + 30 * 86400 * 1000).toISOString().slice(0, 10);

  // Crear y publicar ciclo como Coordinador asignado (S3 consulta síncronamente a S2)
  const crearCiclo = await httpJson(`${cfg.gatewayUrl}/api/v1/ciclos`, {
    method: "POST",
    token: sesionCoordinador.accessToken,
    body: {
      programaId,
      codigoPeriodo,
      fechaApertura: apertura,
      fechaCierre: cierre,
      cupoNuevos: 3,
      criterios: [],
      documentos: [],
    },
  });
  assertStatus(crearCiclo, 201, "Crear ciclo de postulación en S3 (valida contra S2)");
  cicloId = crearCiclo.json.id;

  const publicarCiclo = await httpJson(`${cfg.gatewayUrl}/api/v1/ciclos/${cicloId}/publicar`, {
    method: "POST",
    token: sesionCoordinador.accessToken,
    body: {},
  });
  assertStatus(publicarCiclo, 200, "Publicar ciclo en S3");

  // Perfil del postulante
  const perfilRes = await httpJson(`${cfg.gatewayUrl}/api/v1/postulantes/mi-perfil`, {
    method: "PUT",
    token: sesionPostulante.accessToken,
    body: {
      cedula: sesionPostulante.cedula ?? `V-29${Math.floor(100000 + Math.random() * 899999)}`,
      correo: sesionPostulante.correo,
      telefono: "+584120001122",
      universidadId,
      condicion: "Matriculado",
      carrera: "Ingeniería Informática",
      periodoActual: codigoPeriodo,
      ingresoFamiliar: 450,
      monedaIngreso: "USD",
      composicionFamiliar: 4,
    },
  });
  assertStatus(perfilRes, [200, 201], "Guardar perfil de postulante en S3");

  // Primera postulación (S3 consulta síncronamente S4 beneficios-persona HU-01.2)
  const post1 = await httpJson(`${cfg.gatewayUrl}/api/v1/postulaciones`, {
    method: "POST",
    token: sesionPostulante.accessToken,
    body: { cicloId, documentos: [] },
  });
  assertStatus(post1, 201, "Crear primera postulación en S3 (valida S3->S4 doble beneficio)");
  const postulacionId = post1.json.id;

  // Guardia H-3: segunda postulación activa al mismo ciclo -> 409 POSTULACION_DUPLICADA_CICLO
  const postDup = await httpJson(`${cfg.gatewayUrl}/api/v1/postulaciones`, {
    method: "POST",
    token: sesionPostulante.accessToken,
    body: { cicloId, documentos: [] },
  });
  assertStatus(postDup, 409, "Guardia H-3 debe bloquear postulación duplicada activa en mismo ciclo");
  assert.equal(postDup.json?.code, "POSTULACION_DUPLICADA_CICLO");

  // Retiro voluntario (RF-05) y nueva postulación permitida
  const retiro = await httpJson(`${cfg.gatewayUrl}/api/v1/postulaciones/${postulacionId}/retirar`, {
    method: "POST",
    token: sesionPostulante.accessToken,
    body: { confirmado: true, justificacion: "Ajuste de documentos E2E" },
  });
  assertStatus(retiro, 200, "Retirar postulación voluntariamente (RF-05)");

  const post2 = await httpJson(`${cfg.gatewayUrl}/api/v1/postulaciones`, {
    method: "POST",
    token: sesionPostulante.accessToken,
    body: { cicloId, documentos: [] },
  });
  assertStatus(post2, 201, "Volver a postular tras retiro voluntario debe permitirse");
});

test("02.5 S1 OTP real vía Mailpit + verificación idempotente y bloqueo de replay (SEGURIDAD_INTERSERVICIOS d)", async () => {
  assert.ok(sesionDireccion?.accessToken, "Requiere sesión de Dirección");
  const recursoId = crypto.randomUUID();
  const inicio = Date.now();

  const challengeRes = await httpJson(`${cfg.gatewayUrl}/api/v1/otp/challenges`, {
    method: "POST",
    token: sesionDireccion.accessToken,
    body: {
      operacion: "CONFIRMAR_PAGO",
      resourceId: recursoId,
      canal: "CORREO",
    },
  });
  assertStatus(challengeRes, 200, "Solicitar desafío OTP en S1");
  const { challengeId } = challengeRes.json;

  const { codigo } = await obtenerCodigoDeMailpit(cfg.mailpitUrl, cfg.direccionCorreo, inicio);
  const tokOtp = crearTokenM2M(cfg.internaSigningKey, "otp.consumir");
  const op1 = crypto.randomUUID();

  // Primer consumo -> 200
  const c1 = await httpJson(`${cfg.s1Url}/internal/v1/otp/validar-y-consumir`, {
    method: "POST",
    token: tokOtp,
    body: {
      usuarioId: sesionDireccion.usuarioId,
      operacion: "CONFIRMAR_PAGO",
      recursoId,
      challengeId,
      codigo,
      operationId: op1,
    },
  });
  assertStatus(c1, 200, "Primer consumo de OTP válido");
  assert.equal(c1.json?.consumido, true);

  // Replay con operationId diferente -> denegado (409/422/400)
  const replay = await httpJson(`${cfg.s1Url}/internal/v1/otp/validar-y-consumir`, {
    method: "POST",
    token: tokOtp,
    body: {
      usuarioId: sesionDireccion.usuarioId,
      operacion: "CONFIRMAR_PAGO",
      recursoId,
      challengeId,
      codigo,
      operationId: crypto.randomUUID(),
    },
  });
  assert.ok(
    replay.status >= 400 && replay.status < 500,
    `OTP replay debe ser rechazado con 4xx, recibido ${replay.status}: ${replay.text}`
  );
});

test("02.6 S6 Proyecciones CQRS MongoDB vía RabbitMQ: Estado Financiero (RF-23), Consolidado (RF-34) e Indicadores (RF-40)", async () => {
  assert.ok(programaId && sesionDireccion?.accessToken, "Requiere pasos previos");
  const token = sesionDireccion.accessToken;

  // Esperar consistencia eventual del aporte (15000 USD) proyectado vía RabbitMQ en S6
  const estadoFin = await esperarCondicion(
    async () => {
      const res = await httpJson(`${cfg.gatewayUrl}/api/v1/reportes/financiero/programas/${programaId}`, { token });
      if (res.status === 200 && res.json && Number(res.json.presupuestoTotal ?? 0) >= 15000) {
        return res.json;
      }
      return null;
    },
    { timeoutMs: 20000, intervaloMs: 600, descripcion: "proyección AporteRegistrado.v1 en S6 reportes/financiero" }
  );
  assert.ok(Number(estadoFin.presupuestoTotal) >= 15000, "Estado financiero en S6 debe reflejar los 15.000 USD aportados");

  const consolidado = await httpJson(`${cfg.gatewayUrl}/api/v1/reportes/institucional`, {
    method: "POST",
    token,
    body: {},
  });
  assertStatus(consolidado, [200, 201, 202], "Solicitar reporte consolidado institucional (RF-34)");

  const indicadores = await httpJson(`${cfg.gatewayUrl}/api/v1/indicadores`, { token });
  assertStatus(indicadores, 200, "Consultar panel de indicadores Dirección (RF-40)");
});
