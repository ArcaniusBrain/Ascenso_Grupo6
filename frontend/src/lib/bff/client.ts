export interface ProblemDetailsCliente {
  status: number;
  title?: string;
  detail?: string;
  code?: string;
}

export class ErrorApiAscenso extends Error {
  readonly status: number;
  readonly code: string;
  readonly title: string;

  constructor(problem: ProblemDetailsCliente) {
    super(problem.detail ?? problem.title ?? "No se pudo completar la operación.");
    this.name = "ErrorApiAscenso";
    this.status = problem.status;
    this.code = problem.code ?? "ERROR_API";
    this.title = problem.title ?? "Error";
  }
}

/**
 * Cliente HTTP del navegador para llamar al BFF de Next.js (/api/bff/api/v1/...).
 * Las cookies HttpOnly viajan automáticamente en el mismo origen; el navegador nunca ve JWTs.
 */
export async function llamarApiBff<TResponse>(
  rutaApiV1: string,
  init?: Omit<RequestInit, "body"> & { body?: unknown }
): Promise<TResponse> {
  const rutaLimpia = rutaApiV1.startsWith("/") ? rutaApiV1 : `/${rutaApiV1}`;
  const url = rutaLimpia.startsWith("/api/auth/")
    ? rutaLimpia
    : `/api/bff${rutaLimpia}`;

  const headers = new Headers(init?.headers);
  if (init?.body !== undefined && !headers.has("Content-Type")) {
    headers.set("Content-Type", "application/json; charset=utf-8");
  }

  const response = await fetch(url, {
    ...init,
    cache: init?.cache ?? "no-store",
    headers,
    body:
      init?.body === undefined
        ? undefined
        : typeof init.body === "string"
          ? init.body
          : JSON.stringify(init.body),
    credentials: "same-origin",
  });

  if (response.status === 204) {
    return undefined as TResponse;
  }

  const text = await response.text();
  let parsed: unknown = null;
  if (text) {
    try {
      parsed = JSON.parse(text);
    } catch {
      parsed = null;
    }
  }

  if (!response.ok) {
    const problem = (parsed ?? {}) as Partial<ProblemDetailsCliente>;
    throw new ErrorApiAscenso({
      status: response.status,
      title: problem.title,
      detail: problem.detail,
      code: problem.code,
    });
  }

  return parsed as TResponse;
}

/**
 * Nombre del archivo que propone `Content-Disposition`: primero `filename*` (RFC 5987, admite tildes), luego
 * `filename`; `null` si la cabecera no trae ninguno (`mostrar-estado-financiero-auditoria`, design D6).
 */
export function extraerNombreArchivo(contentDisposition: string | null | undefined): string | null {
  if (!contentDisposition) {
    return null;
  }

  const extendido = /filename\*\s*=\s*([^;]+)/i.exec(contentDisposition);
  if (extendido) {
    const valor = extendido[1].trim().replace(/^"(.*)"$/, "$1");
    const separador = valor.indexOf("''");
    const codificado = separador >= 0 ? valor.slice(separador + 2) : valor;
    try {
      const nombre = decodeURIComponent(codificado);
      if (nombre) {
        return nombre;
      }
    } catch {
      // Codificación inválida: se intenta con `filename`.
    }
  }

  const simple = /(?:^|;)\s*filename\s*=\s*("([^"]*)"|[^;]*)/i.exec(contentDisposition);
  const nombre = (simple?.[2] ?? simple?.[1] ?? "").trim();
  return nombre || null;
}

export interface ArchivoDescargado {
  blob: Blob;
  nombreArchivo: string;
}

/**
 * Descarga un archivo por el BFF sin salir de la vista (design D6): si el servicio responde con error, lanza
 * `ErrorApiAscenso` con su mensaje tal cual (por ejemplo, `409` «La exportación se está generando.»); si no, devuelve
 * los bytes y el nombre de `Content-Disposition` o, si no viene, `nombrePorDefecto`. Reutilizable por otros bloques.
 */
export async function descargarArchivoBff(rutaApiV1: string, nombrePorDefecto = "archivo"): Promise<ArchivoDescargado> {
  const rutaLimpia = rutaApiV1.startsWith("/") ? rutaApiV1 : `/${rutaApiV1}`;
  const response = await fetch(`/api/bff${rutaLimpia}`, { method: "GET", credentials: "same-origin" });

  if (!response.ok) {
    let problem: Partial<ProblemDetailsCliente> = {};
    try {
      problem = JSON.parse(await response.text()) as Partial<ProblemDetailsCliente>;
    } catch {
      problem = {};
    }
    throw new ErrorApiAscenso({
      status: response.status,
      title: problem.title,
      detail: problem.detail,
      code: problem.code,
    });
  }

  return {
    blob: await response.blob(),
    nombreArchivo: extraerNombreArchivo(response.headers.get("content-disposition")) ?? nombrePorDefecto,
  };
}

/** Entrega el archivo al navegador con un enlace temporal y libera la memoria al terminar. */
export function guardarArchivoEnNavegador({ blob, nombreArchivo }: ArchivoDescargado): void {
  const url = URL.createObjectURL(blob);
  const enlace = document.createElement("a");
  enlace.href = url;
  enlace.download = nombreArchivo;
  enlace.rel = "noopener";
  document.body.appendChild(enlace);
  enlace.click();
  enlace.remove();
  setTimeout(() => URL.revokeObjectURL(url), 0);
}
