# Tasks

## 1. llama.cpp builds

- [x] 1.1 Crear `eng/llama.cpp/version.env` (`v1.1.0`, su commit y la versión mayor de GCC) y `eng/llama.cpp/build.sh` según las decisiones 2 y 3; verificar que compila las dos variantes con las seis herramientas en `cpu/bin/` y `cuda/bin/` (midiendo tiempo y disco), que `--version` de las dos indica la versión `1.1.0` y GCC 14 y que sus herramientas se ejecutan sin `LD_LIBRARY_PATH`, que repetirlo no descarga las fuentes ni recompila, que `build.sh cpu` no necesita `nvcc`, que un commit que no coincide con la etiqueta falla sin compilar y que con un GCC de otra versión mayor (por ejemplo, el 11.5 del sistema), o sin otro requisito, termina con el código `2`
- [x] 1.2 Ejecutar las herramientas sobre los modelos de referencia según la decisión 4, comprobar que la variante `cpu` no ve ninguna GPU y que la `cuda` ejecuta el modelo en la GPU, y anotar las órdenes y opciones que funcionan
- [x] 1.3 Documentar el oráculo: `README.md` (requisitos, incluido GCC 14, y `build.sh`), hoja de ruta (versión, compilador, rutas y órdenes comprobadas, `llama-cli` fuera del oráculo, cabecera de los fixtures, paso 3 de la Fase 0 y criterio nuevo del Hito 0) y `AGENTS.md` (`artifacts/llama.cpp/` y cabecera de los fixtures); verificar que las órdenes documentadas funcionan tal como están escritas, `dotnet build Simply.slnx -warnaserror`, `dotnet test Simply.slnx` y `openspec validate --all --strict`

## 2. Derived models in the catalog

- [x] 2.1 Hacer opcional el origen de `ModelEntry` (`Repository`, `Revision` y `DerivedFrom`) y validarlo al cargar el catálogo según la decisión 5; probar en `Simply.Core.Tests` un derivado válido, uno con los dos orígenes, uno sin ninguno, uno que deriva de un modelo desconocido y uno que deriva de otro derivado
- [x] 2.2 Tratar los derivados en `ModelDownloader` (los verifica si están; si faltan o no coinciden, da un error con el modelo de origen y el script, sin ninguna petición HTTP) y centralizar cómo se obtiene un modelo para los mensajes de `ModelStore.GetDownloadedPath` y `simply list --verify`; probarlo en `Simply.Core.Tests` y `Simply.Cli.Tests`
- [x] 2.3 Hacer que `PullCommand` reciba el catálogo, el directorio y el descargador, y que `simply pull --all` indique cómo generar un derivado que falta sin fallar por ello; probar en `Simply.Cli.Tests` con un catálogo de prueba: `--all` con un derivado que falta (código `0`), `--all` con uno dañado (código `1`) y `pull` de un derivado que falta (código `1`); verificar `dotnet build Simply.slnx -warnaserror`, `dotnet test Simply.slnx` y `dotnet format Simply.slnx --verify-no-changes`

## 3. The F32 model

- [ ] 3.1 Crear `eng/llama.cpp/derive-models.sh` según la decisión 6, generar `qwen2.5-0.5b-instruct-f32.gguf` y añadirlo a `catalog.json` con su tamaño y su SHA-256, con el orden `f32`, `f16`, `q8_0`, `q4_0`; actualizar los tests del catálogo y verificar `dotnet build Simply.slnx -warnaserror` y `dotnet test Simply.slnx`
- [ ] 3.2 Verificar a mano:
  - generar de nuevo el F32, también con el `llama-quantize` de la variante `cuda`, da el mismo SHA-256;
  - repetir el script con el F32 válido no lo regenera ni compila nada;
  - con un byte alterado, `simply pull qwen2.5-0.5b-instruct:f32` falla indicando el script, y el script lo regenera;
  - sin el F16 en disco, el script lo descarga antes de generar el F32;
  - `simply list --verify` verifica el F32, y `simply pull --all` sin él termina con `0` e indica cómo generarlo;
  - `llama-eval-callback` funciona con el F32.
- [ ] 3.3 Documentar el modelo F32 y `derive-models.sh` en `README.md` (modelos y oráculo), en la hoja de ruta (la versión F32 y la tabla de descarga) y en `AGENTS.md` (modelos derivados); verificar `dotnet format Simply.slnx --verify-no-changes` y `openspec validate --all --strict`

## Workflow follow-up

- Hacer push y abrir el PR. El CI no compila llama.cpp ni genera el F32: se verificó a mano en las tareas 1.1, 1.2 y 3.2.
- Archivar el cambio tras la validación del usuario y crear issues de seguimiento para los *Non-Goals* con trabajo pendiente.
