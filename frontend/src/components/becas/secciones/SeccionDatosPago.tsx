import { DatosPagoBeca } from "@/components/desembolsos/DatosPagoBeca";
import { obtenerDelServicio } from "@/lib/bff/servidor";
import { interpretarConsulta } from "@/lib/desembolsos/datosPago";
import type { ContextoSeccion } from "@/lib/becas/secciones";
import type { DatosPagoDto } from "@/lib/contratos/s4-desembolsos";

/**
 * Pestaña «Datos de pago» de «Mi beca» (HU-20.3; mostrar-desembolsos-pagos D6). Al titular se le cargan sus datos (su
 * consulta no queda en la bitácora); a Finanzas no, porque cada consulta suya se registra y la pide con un botón.
 */
export async function SeccionDatosPago({ ctx }: { ctx: ContextoSeccion }) {
  const consultaInicial = ctx.esTitular
    ? interpretarConsulta(
        await obtenerDelServicio<DatosPagoDto>(
          `/api/v1/becas/${encodeURIComponent(ctx.beca.becaId)}/datos-pago`,
          "No se pudo consultar tus datos de pago."
        )
      )
    : null;

  return (
    <DatosPagoBeca
      becaId={ctx.beca.becaId}
      estadoBeca={ctx.beca.estado}
      nombreTitular={ctx.beca.nombreTitular}
      esTitular={ctx.esTitular}
      consultaInicial={consultaInicial}
    />
  );
}
