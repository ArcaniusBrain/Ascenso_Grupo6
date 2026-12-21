import type { Metadata } from "next";
import Link from "next/link";
import { redirect } from "next/navigation";
import { ChevronLeft, ChevronRight } from "lucide-react";
import { leerSesionServidor } from "@/lib/auth/cookies";
import { extraerUsuarioPublico } from "@/lib/auth/session";
import { cargarListaPeriodosServidor } from "@/lib/bff/periodo";
import { obtenerDelServicio } from "@/lib/bff/servidor";
import { FranjaEstado } from "@/components/layout/FranjaEstado";
import { Aviso } from "@/components/ui/Aviso";
import { Boton } from "@/components/ui/Boton";
import { Campo } from "@/components/ui/Campo";
import { CampoSelect } from "@/components/ui/CampoSelect";
import { Estado } from "@/components/ui/Estado";
import { TablaResponsive } from "@/components/ui/TablaResponsive";
import { BandejaDesembolsosVista } from "@/components/desembolsos/BandejaDesembolsosVista";
import { EnlaceTerciario } from "@/components/desembolsos/EnlaceTerciario";
import {
  OPCIONES_ESTADO,
  claveMes,
  consultaBandeja,
  consultaCalendarios,
  desplazarMes,
  mesActual,
  nombreMes,
  parsearEstado,
  parsearMes,
  resumenBandeja,
  type MesBandeja,
} from "@/lib/desembolsos/bandeja";
import { desdeBandeja } from "@/lib/desembolsos/estados";
import { etiquetaEstadoBeca, tonoEstadoBeca } from "@/lib/becas/presentacion";
import { formatearMoneda } from "@/lib/formato";
import type { CalendarioBecaResumenDto, DesembolsoBandejaDto } from "@/lib/contratos/s4-desembolsos";
import type { ProgramaResumenDto } from "@/lib/contratos/s2";

export const metadata: Metadata = { title: "Desembolsos" };

interface Parametros {
  vista?: string;
  mes?: string;
  programa?: string;
  estado?: string;
  periodo?: string;
  incompletos?: string;
}

const ENLACE_PESTANA = "ascenso-focus shrink-0 border-b-2 pb-3 text-etiqueta font-medium whitespace-nowrap";

function enlaceMes(mes: MesBandeja, p: Parametros): string {
  const q = new URLSearchParams({ mes: claveMes(mes) });
  if (p.programa) q.set("programa", p.programa);
  if (p.estado) q.set("estado", p.estado);
  return `/desembolsos?${q.toString()}`;
}

/**
 * Entrada de Finanzas (Figma 10, nodo 29:629, y Figma 15, nodo 78:916; design §14 de la base y D1 de
 * mostrar-desembolsos-pagos). Las pestañas de vista, la casilla y la fila de calendario siguen los bloques 78:1209,
 * 78:1210 y 78:1175. Ninguna de las dos vistas tiene botón primario: las acciones son por fila.
 * - «Desembolsos»: los del mes de sus programas, con Registrar pago, Confirmar, Resolver y Ver detalle;
 * - «Calendarios»: becas de un periodo con lo aprobado y lo programado, para abrir la beca y definir su calendario.
 * Otro rol que abra la dirección recibe el mensaje de S4 sin datos (HU-20.1 FA-7).
 */
export default async function DesembolsosPage({ searchParams }: { searchParams: Promise<Parametros> }) {
  const sesion = await leerSesionServidor();
  if (!sesion) {
    redirect("/login");
  }
  const usuario = extraerUsuarioPublico(sesion);
  const p = await searchParams;
  const vista = p.vista === "calendarios" ? "calendarios" : "desembolsos";
  const mes = parsearMes(p.mes) ?? mesActual(new Date());
  const estado = parsearEstado(p.estado);
  const soloIncompletos = p.incompletos === "1";

  const [listaPeriodos, programas] = await Promise.all([
    cargarListaPeriodosServidor(),
    obtenerDelServicio<ProgramaResumenDto[]>("/api/v1/programas", "No se pudo consultar los programas."),
  ]);
  const periodoActual = listaPeriodos?.periodoActual ?? null;
  const periodo = p.periodo || periodoActual || listaPeriodos?.periodos[0]?.codigo || null;

  const asignados = new Set(usuario.programasAsignados ?? []);
  const opcionesPrograma = programas.ok
    ? programas.datos
        .filter((x) => asignados.size === 0 || asignados.has(x.id))
        .map((x) => ({ valor: x.id, etiqueta: x.nombre }))
    : [];
  const programaId = opcionesPrograma.some((o) => o.valor === p.programa) ? (p.programa ?? null) : null;

  const [bandeja, calendarios] = await Promise.all([
    vista === "desembolsos"
      ? obtenerDelServicio<DesembolsoBandejaDto[]>(
          `/api/v1/desembolsos${consultaBandeja({ mes, programaId, estado })}`,
          "No se pudo consultar los desembolsos."
        )
      : null,
    vista === "calendarios" && periodo
      ? obtenerDelServicio<CalendarioBecaResumenDto[]>(
          `/api/v1/becas/calendarios${consultaCalendarios(periodo, programaId, soloIncompletos)}`,
          "No se pudo consultar los calendarios."
        )
      : null,
  ]);

  const subtitulo =
    vista === "desembolsos"
      ? bandeja?.ok
        ? resumenBandeja(mes, bandeja.datos.map(desdeBandeja))
        : nombreMes(mes)
      : `Becas de ${periodo ?? "el periodo"} con lo aprobado y lo programado.`;

  return (
    <FranjaEstado tono="logrado" usuario={usuario} periodoActual={periodoActual} titulo="Desembolsos" subtitulo={subtitulo}>
      <nav aria-label="Vistas de desembolsos" className="mb-8 flex gap-6 overflow-x-auto border-b border-[var(--color-border-default)]">
        {(
          [
            { id: "desembolsos", etiqueta: "Desembolsos", href: "/desembolsos" },
            { id: "calendarios", etiqueta: "Calendarios", href: "/desembolsos?vista=calendarios" },
          ] as const
        ).map((t) => (
          <Link
            key={t.id}
            href={t.href}
            aria-current={t.id === vista ? "page" : undefined}
            className={`${ENLACE_PESTANA} ${
              t.id === vista
                ? "border-[var(--color-bg-brand)] text-[var(--color-text-primary)]"
                : "border-transparent text-[var(--color-text-muted)] hover:text-[var(--color-text-primary)]"
            }`}
          >
            {t.etiqueta}
          </Link>
        ))}
      </nav>

      <div className="flex flex-col gap-8">
        {!programas.ok ? <Aviso tono="alerta">{programas.mensaje}</Aviso> : null}

        {vista === "desembolsos" ? (
          <>
            <form method="get" action="/desembolsos" className="grid grid-cols-1 items-end gap-4 md:grid-cols-[1fr_1fr_1fr_auto]">
              <Campo etiqueta="Mes" type="month" name="mes" defaultValue={claveMes(mes)} />
              <CampoSelect etiqueta="Programa" name="programa" defaultValue={programaId ?? ""} placeholder="Todos" opciones={opcionesPrograma} />
              <CampoSelect
                etiqueta="Estado"
                name="estado"
                defaultValue={estado ?? ""}
                placeholder="Todos"
                opciones={OPCIONES_ESTADO.map((o) => ({ valor: o.valor, etiqueta: o.etiqueta }))}
              />
              <Boton type="submit" variante="secundario">
                Filtrar
              </Boton>
            </form>
            <div className="flex items-center justify-between gap-4">
              <EnlaceTerciario href={enlaceMes(desplazarMes(mes, -1), p)}>
                <ChevronLeft className="size-[1.125rem]" aria-hidden="true" />
                {nombreMes(desplazarMes(mes, -1))}
              </EnlaceTerciario>
              <EnlaceTerciario href={enlaceMes(desplazarMes(mes, 1), p)}>
                {nombreMes(desplazarMes(mes, 1))}
                <ChevronRight className="size-[1.125rem]" aria-hidden="true" />
              </EnlaceTerciario>
            </div>
            {bandeja && !bandeja.ok ? (
              <Aviso tono="peligro">{bandeja.mensaje}</Aviso>
            ) : bandeja ? (
              <BandejaDesembolsosVista filas={bandeja.datos} textoVacio={`No hay desembolsos para ${nombreMes(mes).toLowerCase()} con estos filtros.`} />
            ) : null}
          </>
        ) : (
          <>
            <form method="get" action="/desembolsos" className="grid grid-cols-1 items-end gap-4 md:grid-cols-[1fr_1fr_auto_auto]">
              <input type="hidden" name="vista" value="calendarios" />
              <CampoSelect
                etiqueta="Periodo"
                name="periodo"
                defaultValue={periodo ?? ""}
                opciones={(listaPeriodos?.periodos ?? []).map((x) => ({ valor: x.codigo, etiqueta: x.codigo }))}
              />
              <CampoSelect etiqueta="Programa" name="programa" defaultValue={programaId ?? ""} placeholder="Todos" opciones={opcionesPrograma} />
              <label className="flex h-11 cursor-pointer items-center gap-2 text-cuerpo whitespace-nowrap text-[var(--color-text-secondary)]">
                <input
                  type="checkbox"
                  name="incompletos"
                  value="1"
                  defaultChecked={soloIncompletos}
                  className="ascenso-focus size-[1.125rem] shrink-0 cursor-pointer accent-[var(--color-bg-brand)]"
                />
                Solo becas activas por programar
              </label>
              <Boton type="submit" variante="secundario">
                Filtrar
              </Boton>
            </form>
            {!periodo ? <Aviso tono="info">Elige un periodo para ver los calendarios.</Aviso> : null}
            {calendarios && !calendarios.ok ? <Aviso tono="peligro">{calendarios.mensaje}</Aviso> : null}
            {calendarios?.ok ? (
              <TablaResponsive<CalendarioBecaResumenDto>
                titulo={`Calendarios ${periodo}`}
                filas={calendarios.datos}
                claveFila={(c) => c.becaId}
                vacio={`No hay becas en ${periodo} con estos filtros.`}
                columnas={[
                  { id: "becario", encabezado: "Becario", principal: true, celda: (c) => c.becarioNombre },
                  { id: "programa", encabezado: "Programa", anchoRem: 10.5, celda: (c) => c.programaNombre },
                  {
                    id: "estado",
                    encabezado: "Estado",
                    anchoRem: 8,
                    celda: (c) => <Estado texto={etiquetaEstadoBeca(c.estadoBeca)} tono={tonoEstadoBeca(c.estadoBeca)} />,
                  },
                  {
                    id: "aprobado",
                    encabezado: "Aprobado",
                    anchoRem: 7,
                    alineacion: "fin",
                    celda: (c) => (
                      <span className="whitespace-nowrap text-[var(--color-text-primary)]">{formatearMoneda(c.montoAprobado, c.moneda)}</span>
                    ),
                  },
                  {
                    id: "programado",
                    encabezado: "Programado",
                    anchoRem: 7,
                    alineacion: "fin",
                    celda: (c) => (
                      <span className="font-semibold whitespace-nowrap text-[var(--color-text-primary)]">
                        {formatearMoneda(c.totalProgramado, c.moneda)}
                      </span>
                    ),
                  },
                ]}
                acciones={(c) => <EnlaceTerciario href={`/becas/${encodeURIComponent(c.becaId)}?pestana=desembolsos`}>Abrir beca</EnlaceTerciario>}
              />
            ) : null}
          </>
        )}
      </div>
    </FranjaEstado>
  );
}
