# Tasks

## 1. Corregir la prueba intermitente

- [x] 1.1 Usar en `RenovacionesApiTests` una base SQLite en archivo temporal, con una conexión por contexto y limpieza al terminar. Verificación: la prueba repetida dentro del mismo proceso pasa de 24 fallos en 600 ejecuciones a 0 en 1000.

## 2. Verificación

- [x] 2.1 Ejecutar las pruebas de S4 y `openspec validate --all --strict`. Verificación: sin fallos ni errores.
