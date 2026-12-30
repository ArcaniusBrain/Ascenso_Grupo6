"use client";

import { useState, type FormEvent } from "react";
import Link from "next/link";
import { RefreshCw } from "lucide-react";
import { FranjaEstado } from "@/components/layout/FranjaEstado";
import { Aviso } from "@/components/ui/Aviso";
import { Boton, clasesBoton } from "@/components/ui/Boton";
import { Campo } from "@/components/ui/Campo";
import { CampoSelect, type OpcionSelect } from "@/components/ui/CampoSelect";
import { Estado } from "@/components/ui/Estado";
import { SeccionPanel } from "@/components/ui/SeccionPanel";
import type { UsuarioSesionPublico } from "@/lib/auth/session";
import { ErrorApiAscenso } from "@/lib/bff/client";
import type { UniversidadResumenDto } from "@/lib/contratos/s2";
import {
  actualizarMiPerfilBff,
  obtenerMiPerfilBff,
  type CondicionMatricula,
  type PerfilPostulanteDto,
} from "@/lib/contratos/s3";
import {
  esPerfilCompletandoRegistro,
  MENSAJE_COMPLETANDO_REGISTRO,
} from "@/lib/postulaciones/presentacion";

const OPCIONES_CONDICION: OpcionSelect[] = [
  { valor: "Matriculado", etiqueta: "Matriculado" },
  { valor: "Admitido", etiqueta: "Admitido" },
];

export function FormularioMiPerfil({
  usuario,
  perfilInicial,
  universidades,
  errorInicial,
}: {
  usuario: UsuarioSesionPublico;
  perfilInicial: PerfilPostulanteDto | null;
  universidades: UniversidadResumenDto[];
  errorInicial: string | null;
}) {
  const [perfil, setPerfil] = useState<PerfilPostulanteDto | null>(perfilInicial);
  const [reintentando, setReintentando] = useState(false);

  // Sección 1: personales y académicas
  const [cedula, setCedula] = useState(perfilInicial?.cedula ?? "");
  const [correo, setCorreo] = useState(perfilInicial?.correo ?? usuario.correo ?? "");
  const [telefono, setTelefono] = useState(perfilInicial?.telefono ?? "");
  const [universidadId, setUniversidadId] = useState(perfilInicial?.universidadId ?? "");
  const [condicion, setCondicion] = useState<string>(perfilInicial?.condicion ?? "");
  const [carrera, setCarrera] = useState(perfilInicial?.carrera ?? "");
  const [periodoActual, setPeriodoActual] = useState(perfilInicial?.periodoActual ?? "");
  const [guardandoPersonal, setGuardandoPersonal] = useState(false);
  const [avisoPersonal, setAvisoPersonal] = useState<{ tono: "exito" | "peligro"; texto: string } | null>(null);

  // Sección 2: socioeconómicas
  const [ingresoFamiliar, setIngresoFamiliar] = useState(
    perfilInicial?.ingresoFamiliar !== null && perfilInicial?.ingresoFamiliar !== undefined
      ? String(perfilInicial.ingresoFamiliar)
      : ""
  );
  const [monedaIngreso, setMonedaIngreso] = useState(perfilInicial?.monedaIngreso ?? "USD");
  const [composicionFamiliar, setComposicionFamiliar] = useState(
    perfilInicial?.composicionFamiliar !== null && perfilInicial?.composicionFamiliar !== undefined
      ? String(perfilInicial.composicionFamiliar)
      : ""
  );
  const [guardandoSocio, setGuardandoSocio] = useState(false);
  const [avisoSocio, setAvisoSocio] = useState<{ tono: "exito" | "peligro"; texto: string } | null>(null);

  const [errorGeneral, setErrorGeneral] = useState<string | null>(errorInicial);

  const completandoRegistro = esPerfilCompletandoRegistro(perfil);
  const opcionesUniversidad: OpcionSelect[] = universidades.map((u) => ({
    valor: u.id,
    etiqueta: u.nombre,
  }));

  function sincronizarCampos(nuevo: PerfilPostulanteDto) {
    setPerfil(nuevo);
    setCedula(nuevo.cedula ?? "");
    setCorreo(nuevo.correo ?? usuario.correo ?? "");
    setTelefono(nuevo.telefono ?? "");
    setUniversidadId(nuevo.universidadId ?? "");
    setCondicion(nuevo.condicion ?? "");
    setCarrera(nuevo.carrera ?? "");
    setPeriodoActual(nuevo.periodoActual ?? "");
    setIngresoFamiliar(
      nuevo.ingresoFamiliar !== null && nuevo.ingresoFamiliar !== undefined
        ? String(nuevo.ingresoFamiliar)
        : ""
    );
    setMonedaIngreso(nuevo.monedaIngreso ?? "USD");
    setComposicionFamiliar(
      nuevo.composicionFamiliar !== null && nuevo.composicionFamiliar !== undefined
        ? String(nuevo.composicionFamiliar)
        : ""
    );
  }

  async function manejarReintentarPerfil() {
    setReintentando(true);
    setErrorGeneral(null);
    try {
      const actualizado = await obtenerMiPerfilBff();
      sincronizarCampos(actualizado);
    } catch (err) {
      setErrorGeneral(err instanceof ErrorApiAscenso ? err.message : "No se pudo consultar tu perfil.");
    } finally {
      setReintentando(false);
    }
  }

  async function guardarSeccionPersonalAcademica(e: FormEvent<HTMLFormElement>) {
    e.preventDefault();
    setGuardandoPersonal(true);
    setAvisoPersonal(null);
    try {
      const actualizado = await actualizarMiPerfilBff({
        cedula: cedula.trim() || null,
        correo: correo.trim() || null,
        telefono: telefono.trim() || null,
        universidadId: universidadId || null,
        condicion: (condicion || null) as CondicionMatricula | null,
        carrera: carrera.trim() || null,
        periodoActual: periodoActual.trim() || null,
      });
      sincronizarCampos(actualizado);
      setAvisoPersonal({
        tono: "exito",
        texto: actualizado.seccionPersonalAcademicaCompleta
          ? "Datos personales y académicos guardados correctamente."
          : actualizado.mensajeFaltantesPersonalAcademica ?? "Sección guardada parcialmente.",
      });
    } catch (err) {
      setAvisoPersonal({
        tono: "peligro",
        texto: err instanceof ErrorApiAscenso ? err.message : "No se pudo guardar la sección.",
      });
    } finally {
      setGuardandoPersonal(false);
    }
  }

  async function guardarSeccionSocioeconomica(e: FormEvent<HTMLFormElement>) {
    e.preventDefault();
    setGuardandoSocio(true);
    setAvisoSocio(null);
    try {
      const ingresoNum = ingresoFamiliar.trim() === "" ? null : Number(ingresoFamiliar);
      const compNum = composicionFamiliar.trim() === "" ? null : Number(composicionFamiliar);
      const actualizado = await actualizarMiPerfilBff({
        ingresoFamiliar: ingresoNum !== null && !Number.isNaN(ingresoNum) ? ingresoNum : null,
        monedaIngreso: monedaIngreso.trim() || null,
        composicionFamiliar: compNum !== null && !Number.isNaN(compNum) ? compNum : null,
      });
      sincronizarCampos(actualizado);
      setAvisoSocio({
        tono: "exito",
        texto: actualizado.seccionSocioeconomicaCompleta
          ? "Datos socioeconómicos guardados correctamente."
          : actualizado.mensajeFaltantesSocioeconomica ?? "Sección guardada parcialmente.",
      });
    } catch (err) {
      setAvisoSocio({
        tono: "peligro",
        texto: err instanceof ErrorApiAscenso ? err.message : "No se pudo guardar la sección socioeconómica.",
      });
    } finally {
      setGuardandoSocio(false);
    }
  }

  return (
    <FranjaEstado
      tono={perfil?.seccionesCompletas ? "logrado" : "inicio"}
      usuario={usuario}
      titulo="Mi perfil de postulante"
      subtitulo="Puedes guardar cada sección por separado. Completa ambas para postular a una convocatoria abierta."
      estadoBadge={
        perfil ? (
          <Estado
            texto={
              completandoRegistro
                ? "Completando registro"
                : perfil.seccionesCompletas
                  ? "Perfil completo"
                  : "Perfil incompleto"
            }
            tono={completandoRegistro ? "info" : perfil.seccionesCompletas ? "exito" : "alerta"}
          />
        ) : undefined
      }
      acciones={
        <Link href="/postulaciones" className={clasesBoton("secundarioSobreColor")}>
          Volver a postulaciones
        </Link>
      }
    >
      <div className="flex flex-col gap-10">
        {errorGeneral ? <Aviso tono="peligro">{errorGeneral}</Aviso> : null}

        {completandoRegistro ? (
          <div className="flex flex-col items-start gap-4">
            <Aviso tono="info" titulo="Preparando tu perfil inicial">
              {MENSAJE_COMPLETANDO_REGISTRO}
            </Aviso>
            <Boton
              variante="primario"
              cargando={reintentando}
              onClick={() => void manejarReintentarPerfil()}
              icono={<RefreshCw className="size-4" aria-hidden="true" />}
            >
              Reintentar
            </Boton>
          </div>
        ) : (
          <>
            <SeccionPanel
              titulo="1. Datos personales y académicos"
              accion={
                <Estado
                  texto={perfil?.seccionPersonalAcademicaCompleta ? "Completa" : "Incompleta"}
                  tono={perfil?.seccionPersonalAcademicaCompleta ? "exito" : "alerta"}
                />
              }
            >
              <form
                onSubmit={guardarSeccionPersonalAcademica}
                className="flex flex-col gap-5 pt-4"
                noValidate
              >
                {avisoPersonal ? <Aviso tono={avisoPersonal.tono}>{avisoPersonal.texto}</Aviso> : null}
                {perfil?.mensajeFaltantesPersonalAcademica && !perfil.seccionPersonalAcademicaCompleta ? (
                  <Aviso tono="alerta">{perfil.mensajeFaltantesPersonalAcademica}</Aviso>
                ) : null}

                <div className="grid grid-cols-1 gap-4 md:grid-cols-2">
                  <Campo
                    etiqueta="Cédula"
                    placeholder="Ej. V-28123456"
                    value={cedula}
                    onChange={(e) => setCedula(e.target.value)}
                    disabled={guardandoPersonal}
                  />
                  <Campo
                    etiqueta="Correo electrónico"
                    type="email"
                    value={correo}
                    onChange={(e) => setCorreo(e.target.value)}
                    disabled={guardandoPersonal}
                  />
                  <Campo
                    etiqueta="Teléfono de contacto"
                    placeholder="Ej. +58 412 0000000"
                    value={telefono}
                    onChange={(e) => setTelefono(e.target.value)}
                    disabled={guardandoPersonal}
                  />
                  <CampoSelect
                    etiqueta="Universidad aliada"
                    placeholder="Selecciona tu universidad"
                    opciones={opcionesUniversidad}
                    value={universidadId}
                    onChange={(e) => setUniversidadId(e.target.value)}
                    disabled={guardandoPersonal}
                  />
                  <CampoSelect
                    etiqueta="Condición de matrícula"
                    placeholder="Selecciona tu condición"
                    opciones={OPCIONES_CONDICION}
                    value={condicion}
                    onChange={(e) => setCondicion(e.target.value)}
                    disabled={guardandoPersonal}
                  />
                  <Campo
                    etiqueta="Carrera"
                    placeholder="Ej. Ingeniería Informática"
                    value={carrera}
                    onChange={(e) => setCarrera(e.target.value)}
                    disabled={guardandoPersonal}
                  />
                  <Campo
                    etiqueta="Periodo actual"
                    placeholder="Ej. 2026-2"
                    value={periodoActual}
                    onChange={(e) => setPeriodoActual(e.target.value)}
                    disabled={guardandoPersonal}
                  />
                </div>

                <div className="flex flex-wrap justify-end gap-3 pt-2">
                  <Boton type="submit" variante="primario" cargando={guardandoPersonal}>
                    Guardar datos personales y académicos
                  </Boton>
                </div>
              </form>
            </SeccionPanel>

            <SeccionPanel
              titulo="2. Datos socioeconómicos"
              accion={
                <Estado
                  texto={perfil?.seccionSocioeconomicaCompleta ? "Completa" : "Incompleta"}
                  tono={perfil?.seccionSocioeconomicaCompleta ? "exito" : "alerta"}
                />
              }
            >
              <form
                onSubmit={guardarSeccionSocioeconomica}
                className="flex flex-col gap-5 pt-4"
                noValidate
              >
                <p className="text-pequeno text-[var(--color-text-muted)]">
                  Información confidencial: solo visible para ti y los responsables asignados a tu postulación.
                </p>
                {avisoSocio ? <Aviso tono={avisoSocio.tono}>{avisoSocio.texto}</Aviso> : null}
                {perfil?.mensajeFaltantesSocioeconomica && !perfil.seccionSocioeconomicaCompleta ? (
                  <Aviso tono="alerta">{perfil.mensajeFaltantesSocioeconomica}</Aviso>
                ) : null}

                <div className="grid grid-cols-1 gap-4 md:grid-cols-3">
                  <Campo
                    etiqueta="Ingreso familiar declarado"
                    type="number"
                    min={0}
                    step="0.01"
                    value={ingresoFamiliar}
                    onChange={(e) => setIngresoFamiliar(e.target.value)}
                    disabled={guardandoSocio}
                  />
                  <Campo
                    etiqueta="Moneda"
                    placeholder="USD"
                    value={monedaIngreso}
                    onChange={(e) => setMonedaIngreso(e.target.value)}
                    disabled={guardandoSocio}
                  />
                  <Campo
                    etiqueta="Composición familiar (integrantes)"
                    type="number"
                    min={1}
                    step={1}
                    value={composicionFamiliar}
                    onChange={(e) => setComposicionFamiliar(e.target.value)}
                    disabled={guardandoSocio}
                  />
                </div>

                <div className="flex flex-wrap justify-end gap-3 pt-2">
                  <Boton type="submit" variante="secundario" cargando={guardandoSocio}>
                    Guardar datos socioeconómicos
                  </Boton>
                </div>
              </form>
            </SeccionPanel>
          </>
        )}
      </div>
    </FranjaEstado>
  );
}
