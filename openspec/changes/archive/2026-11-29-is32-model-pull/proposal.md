# Proposal

## Why

Todo lo que viene después necesita los modelos de referencia en disco, exactamente los mismos en cada máquina:

- el oráculo de llama.cpp (#33);
- las cifras de `llama-bench` (#34);
- el lector GGUF (#4) y el tokenizador (#5) de la Fase 1.

Hoy no hay forma de obtenerlos, y el Hito 0 pide que «un solo comando descargue y verifique los modelos» (#32). Además, la ubicación de stories260K que da la hoja de ruta ha cambiado: `ggml-org/models` redirige ahora a `ggml-org/models-moved`.

## What Changes

- **Nuevo comando `simply pull <nombre>:<etiqueta>`**, al estilo de `docker pull`. Descarga un modelo del catálogo a `artifacts/models/` y comprueba su tamaño y su SHA-256. `simply pull --all` descarga todo el catálogo.
- **Comportamiento de la descarga:**
  - se reanuda si se interrumpió;
  - no vuelve a descargar un fichero que ya es válido;
  - sustituye uno que esté dañado;
  - falla con un código distinto de `0` si lo descargado no coincide con el catálogo.
- **Nuevo comando `simply list`**, que muestra los modelos del catálogo, su tamaño y si ya están descargados. Con `--verify` calcula además el SHA-256 de los descargados y señala los que no coinciden con el catálogo, sin descargar nada.
- **Catálogo versionado en el repositorio,** dentro de `Simply.Core`. Cada modelo fija el repositorio de Hugging Face, la revisión (el commit), el fichero, el tamaño y el SHA-256. Contenido inicial:
  - `qwen2.5-0.5b-instruct:f16`, `:q8_0` y `:q4_0`, de `Qwen/Qwen2.5-0.5B-Instruct-GGUF`;
  - `stories260k:f32`, de `ggml-org/test-model-stories260K`.
- **`Simply.Core` sabe dónde están los modelos.** Los busca en `artifacts/models/` del clon al que pertenece el ejecutable, o en el de la carpeta actual, o donde indique `SIMPLY_MODELS_DIR`. Así `simply` y los tests `Category=RequiresModel` encuentran los modelos por su nombre.
- **Sin paquetes nuevos:** la descarga usa `HttpClient`, el hash `IncrementalHash` y el catálogo `System.Text.Json`, todos del propio .NET.

## Capabilities

### New Capabilities

- `model-store`: el catálogo de modelos de referencia, su descarga verificada, dónde se guardan y cómo los encuentran la herramienta y los tests.

### Modified Capabilities

Ninguna. Los comandos nuevos siguen las reglas generales de `command-line-interface` (ayuda, errores y códigos de salida) sin cambiarlas.

## Impact

- **Código nuevo:**
  - `src/Simply.Core/Store/`: catálogo, ubicación y descarga.
  - `src/Simply.Cli/Commands/`: `PullCommand` y `ListCommand`.
  - Tests en `Simply.Core.Tests` y `Simply.Cli.Tests`. Ninguno usa la red: la descarga se prueba con un servidor HTTP simulado.
- **Documentación:**
  - `AGENTS.md`: organización del código y comandos.
  - `README.md`.
  - Hoja de ruta: Fase 0 (paso 2 e Hito 0), modelos de referencia y ubicación de stories260K.
- **Red:** solo `simply pull` accede a la red, siempre a `huggingface.co` y a sus redirecciones de descarga.
