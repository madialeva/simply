# Proposal

## Why

Cada hito se comprueba contra llama.cpp, pero hoy no hay ningún llama.cpp compilado ni una versión fijada. Sin una versión fija, los fixtures de las Fases 1 y 2 no se podrían reproducir ni se sabría de qué versión salieron.

Además:

- la Fase 2 necesita la versión F32 de Qwen2.5-0.5B-Instruct, que no se publica y hay que generar con `llama-quantize`;
- las herramientas del oráculo solo se han comprobado en su código fuente, nunca ejecutado (#33).

## What Changes

- **llama.cpp fijado en `v1.1.0`,** la última versión estable (26-11-2026). La etiqueta y su commit se guardan en `eng/llama.cpp/version.env`.
- **`eng/llama.cpp/build.sh`** descarga solo ese commit y compila dos variantes en `artifacts/llama.cpp/`, fuera de git:
  - `cpu`, sin GPU, que generará los fixtures numéricos;
  - `cuda`, para la GPU de la máquina, que será la referencia de rendimiento.

  Solo compila las seis herramientas que usa el oráculo: `llama-tokenize`, `llama-eval-callback`, `llama-completion`, `llama-perplexity`, `llama-bench` y `llama-quantize`. `llama-cli` queda fuera: en `v1.1.0` es un cliente de chat que necesita compilar el servidor, y `llama-completion` ya genera texto sin interacción.
- **Un solo compilador, GCC 14** (`gcc-toolset-14`, ya instalado), para las dos variantes y como compilador anfitrión de `nvcc`. El `nvcc` de CUDA 13.3 rechaza cualquier GCC posterior a la 15. Su versión mayor queda fijada en `version.env`, y se cambiará si CUDA recomienda una más reciente.
- **Herramientas comprobadas.** Cada una se ejecuta sobre los modelos de referencia, y la hoja de ruta pasa a recoger las órdenes probadas.
- **Modelos derivados en el catálogo:**
  - una entrada puede derivarse de otro modelo del catálogo en lugar de descargarse;
  - `qwen2.5-0.5b-instruct:f32` se añade así, con su tamaño y su SHA-256;
  - `simply` no ejecuta llama.cpp: `simply pull` verifica un modelo derivado si está en disco y, si falta o no coincide, explica cómo generarlo.
- **`eng/llama.cpp/derive-models.sh`** genera el F32 a partir del F16 con el `llama-quantize` de la versión fijada y lo verifica contra el catálogo.
- **Procedencia de los fixtures.** Cada fixture que salga del oráculo empezará con una cabecera que registra:
  - la versión y el commit de llama.cpp, la variante y el compilador;
  - el modelo, con su SHA-256;
  - la orden que lo generó.
- **Sin paquetes nuevos en Simply.** llama.cpp sigue siendo una herramienta externa.

## Capabilities

### New Capabilities

- `reference-oracle`: la versión fijada de llama.cpp, sus dos compilaciones, los modelos que se derivan con él y la procedencia de los fixtures que genera.

### Modified Capabilities

- `model-store`: el catálogo admite modelos derivados de otro de sus modelos. `simply pull`, `simply pull --all` y la búsqueda por nombre los tratan sin descargarlos.

## Impact

- **Código nuevo o modificado:**
  - `eng/llama.cpp/`: `version.env`, `build.sh` y `derive-models.sh`.
  - `src/Simply.Core/Store/`: el origen de cada entrada del catálogo (`ModelEntry` y `ModelCatalog`), `ModelDownloader` y `ModelStore`. `catalog.json` gana `qwen2.5-0.5b-instruct:f32`.
  - `src/Simply.Cli/Commands/PullCommand.cs`.
  - Tests en `Simply.Core.Tests` y `Simply.Cli.Tests`.
- **Documentación:**
  - `README.md`: requisitos y uso del oráculo.
  - Hoja de ruta: el oráculo, la versión F32, y el paso 3 y el Hito 0 de la Fase 0.
  - `AGENTS.md`: dónde están las herramientas y la cabecera de los fixtures.
- **Requisitos de la máquina,** solo para el oráculo, no para Simply:
  - git, CMake 3.24 o posterior y GCC 14 (`gcc-toolset-14` en Oracle Linux 9);
  - para la variante `cuda`, además, el CUDA Toolkit 13.
- **Disco:** unos 2,5 GB más para el modelo F32, además de las compilaciones, que se medirán.
- **CI:** sin cambios. No compila llama.cpp, porque los fixtures se versionan.
