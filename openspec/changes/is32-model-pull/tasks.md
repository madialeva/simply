# Tasks

## 1. Model catalog and models directory

- [x] 1.1 Crear `src/Simply.Core/Store/catalog.json` con las cuatro entradas del diseño, incrustarlo en el ensamblado y cargarlo con `ModelCatalog` mediante un `JsonSerializerContext` generado; probar en `Simply.Core.Tests` que el catálogo carga, que cada entrada tiene una revisión de 40 caracteres hexadecimales, un SHA-256 de 64 y un tamaño positivo, y que no hay `<nombre>:<etiqueta>` repetidos
- [x] 1.2 Implementar `ModelReference` (análisis de `<nombre>:<etiqueta>`) y la búsqueda en el catálogo con las etiquetas disponibles de un modelo; probar referencias válidas, sin etiqueta, con caracteres no permitidos y desconocidas
- [x] 1.3 Implementar `ModelStore`: resolución del directorio (`SIMPLY_MODELS_DIR`, clon del ejecutable, clon de la carpeta actual o error explicativo), ruta de un modelo por su nombre y estado por tamaño (descargado, falta, incompleto); probar los tres orígenes y la ausencia de clon con carpetas temporales
- [x] 1.4 Añadir `Store/` a la organización del código de `AGENTS.md`; verificar `dotnet build Simply.slnx -warnaserror`, `dotnet test Simply.slnx` y `dotnet format Simply.slnx --verify-no-changes`

## 2. Verified, resumable download

- [x] 2.1 Implementar `ModelDownloader` con un `HttpMessageHandler` inyectable: descarga a `.partial` con SHA-256 incremental, verificación de tamaño y hash, sustitución atómica, reanudación con `Range`, reinicio si el servidor responde `200`, comprobación de un fichero ya presente y conservación de `.partial` al cancelar
- [x] 2.2 Probar `ModelDownloader` con un servidor simulado: descarga correcta, hash erróneo (no queda fichero final), tamaño erróneo, reanudación con `206`, servidor que ignora `Range`, fichero ya válido (no descarga), fichero dañado (se sustituye), cancelación (queda `.partial`) y error HTTP; verificar `dotnet build Simply.slnx -warnaserror` y `dotnet test Simply.slnx`

## 3. simply pull and simply list

- [x] 3.1 Añadir `simply pull <nombre>:<etiqueta>` y `simply pull --all`, con progreso en la salida de errores (o solo líneas de inicio y fin si está redirigida), cancelación con Ctrl+C y códigos de salida según la spec; probar en `Simply.Cli.Tests` el análisis con nombre, con `--all`, con ambos y sin ninguno
- [x] 3.2 Añadir `simply list` con nombre, tamaño y estado de cada modelo; probar su análisis en `Simply.Cli.Tests`
- [x] 3.3 Verificar a mano contra Hugging Face:
  - `simply pull --all` deja los cuatro modelos en `artifacts/models/` con el SHA-256 del catálogo, y medir cuánto tarda en verificar el modelo F16 ya presente;
  - repetirlo no descarga nada;
  - un byte alterado provoca una descarga nueva;
  - una descarga interrumpida con Ctrl+C se reanuda;
  - `simply pull qwen2.5-0.5b-instruct:q2_k` falla enumerando las etiquetas;
  - `SIMPLY_MODELS_DIR` cambia el destino;
  - `simply list` refleja cada estado.
- [x] 3.4 Documentar `simply pull` y `simply list` en `README.md` y `AGENTS.md`, y actualizar la hoja de ruta: paso 2 de la Fase 0, los modelos de referencia (cómo se descargan y la nueva ubicación de stories260K) y el criterio del Hito 0 «Un solo comando descarga y verifica los modelos»; verificar `dotnet format Simply.slnx --verify-no-changes` y `openspec validate --all --strict`

## 4. simply list --verify

- [x] 4.1 Mover el cálculo del SHA-256 de un fichero a un ayudante compartido y añadir `ModelStore.VerifyAsync` (tamaño y SHA-256 de un modelo, con progreso y cancelación); hacer que `ModelDownloader` lo use para un fichero ya presente; probar en `Simply.Core.Tests` un modelo que falta, uno con otro tamaño, uno con el tamaño correcto y otro hash, y uno válido
- [x] 4.2 Añadir `--verify` a `simply list`: estados `verified` y `damaged` para los modelos descargados, progreso en la salida de errores, el `simply pull` que repara cada modelo dañado y código de salida `1` si hay alguno; probar en `Simply.Cli.Tests` el análisis y la salida con un catálogo de prueba (verificado, dañado y que falta, con y sin `--verify`); verificar a mano `simply list --verify` sobre los modelos descargados y con un byte alterado
- [x] 4.3 Documentar `simply list --verify` en `README.md` y en la hoja de ruta; verificar `dotnet build Simply.slnx -warnaserror`, `dotnet test Simply.slnx`, `dotnet format Simply.slnx --verify-no-changes` y `openspec validate --all --strict`

## Workflow follow-up

- Hacer push y abrir el PR. El CI no descarga modelos: la descarga real se verificó en la tarea 3.3.
- Archivar el cambio tras la validación del usuario y crear issues de seguimiento para los *Non-Goals* con trabajo pendiente.
