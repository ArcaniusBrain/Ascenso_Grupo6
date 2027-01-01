## ADDED Requirements

### Requirement: Configuración y consulta de plantilla de rúbrica del programa (RF-07, HU-07.1, HU-07.2)

El servicio de Catálogo SHALL permitir al director o al coordinador responsable de un programa configurar su plantilla de rúbrica mediante `PUT /api/v1/programas/{programaId}/rubrica` y exponer su consulta mediante `GET /api/v1/programas/{programaId}/rubrica`, validando que existan criterios con nombres únicos, pesos positivos que sumen exactamente `100`, escalas con máximo mayor que mínimo y método de consolidación válido (`HU-07.1`).

#### Scenario: Guardado válido de plantilla de rúbrica y consulta para S3 (HU-07.1 E1, E8)
- **GIVEN** que un coordinador responsable de un programa envía criterios válidos cuyos pesos suman `100`, con método `PROMEDIO` y umbral `20`
- **WHEN** guarda la rúbrica mediante `PUT /api/v1/programas/{programaId}/rubrica` y luego se consulta por `GET`
- **THEN** el sistema persiste la rúbrica en versión `1`, la devuelve con todos sus criterios y al actualizarla incrementa la versión a `2`

#### Scenario: Rechazo de rúbrica inválida por pesos, escala, criterios duplicados o rol ajeno (HU-07.1 E2–E7)
- **GIVEN** una solicitud de configuración de rúbrica con suma distinta de `100`, criterios vacíos, nombres repetidos, escala inválida, peso menor o igual a `0`, método inválido o un actor que no es director ni coordinador del programa
- **WHEN** se envía a `PUT /api/v1/programas/{programaId}/rubrica`
- **THEN** el sistema rechaza la operación con el error y código HTTP correspondiente (`400` o `403`) sin alterar la rúbrica previa
