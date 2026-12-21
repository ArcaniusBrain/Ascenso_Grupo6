import { Campo, type CampoProps } from "@/components/ui/Campo";

/**
 * Fecha sin hora (`AAAA-MM-DD`). Las fechas límite se entienden en UTC-4 hasta las 23:59 del día (R20); la regla la
 * aplica el servidor, aquí solo se elige el día.
 */
export function CampoFecha(props: Omit<CampoProps, "type">) {
  return <Campo type="date" {...props} />;
}
