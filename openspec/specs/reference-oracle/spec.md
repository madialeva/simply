# reference-oracle Specification

## Purpose

Define el oráculo de referencia de Simply: llama.cpp compilado en una versión fijada, sin GPU y con CUDA, los modelos que se derivan con él y cómo registran su procedencia los fixtures que genera, para que cualquier resultado de referencia se pueda reproducir en otra máquina.

## Requirements

### Requirement: Pinned llama.cpp version
El repositorio SHALL fijar en un fichero versionado la versión de llama.cpp que hace de oráculo, con su etiqueta y su commit. La compilación MUST usar exactamente ese commit y MUST fallar sin compilar nada si la etiqueta no apunta a él.

#### Scenario: Build at the pinned commit
- **WHEN** se ejecuta `eng/llama.cpp/build.sh`
- **THEN** las fuentes de llama.cpp quedan en el commit fijado, descargando solo ese commit y no la historia del repositorio, y `--version` de las herramientas muestra la versión `1.1.0` y ese commit

#### Scenario: Tag that no longer matches
- **WHEN** la etiqueta fijada apunta a un commit distinto del fijado
- **THEN** el script muestra los dos commits, no compila y termina con un código de salida distinto de `0`

### Requirement: CPU and CUDA builds
`eng/llama.cpp/build.sh` SHALL compilar llama.cpp en dos variantes dentro de `artifacts/llama.cpp/`, fuera de git: `cpu`, sin ningún backend de GPU, y `cuda`, para la GPU de la máquina. Cada variante SHALL contener las herramientas del oráculo: `llama-tokenize`, `llama-eval-callback`, `llama-completion`, `llama-perplexity`, `llama-bench` y `llama-quantize`.

#### Scenario: Both variants
- **WHEN** se ejecuta `eng/llama.cpp/build.sh` en una máquina con el CUDA Toolkit
- **THEN** `artifacts/llama.cpp/cpu/bin/` y `artifacts/llama.cpp/cuda/bin/` contienen las seis herramientas

#### Scenario: CPU build without a GPU
- **WHEN** una herramienta de la variante `cpu` se ejecuta en una máquina con GPU
- **THEN** ninguna operación se ejecuta en la GPU, porque la variante no incluye ningún backend de GPU

#### Scenario: CUDA build on the GPU
- **WHEN** `llama-bench` de la variante `cuda` se ejecuta con un modelo de referencia
- **THEN** el modelo se ejecuta en la GPU

#### Scenario: Only one variant
- **WHEN** se ejecuta `eng/llama.cpp/build.sh cpu`
- **THEN** solo se compila la variante `cpu`, sin necesitar el CUDA Toolkit

#### Scenario: Repeated build
- **WHEN** se vuelve a ejecutar el script sin cambiar la versión fijada
- **THEN** no descarga de nuevo las fuentes y solo recompila lo que haya cambiado

#### Scenario: Missing prerequisite
- **WHEN** falta git, CMake o, para la variante `cuda`, el CUDA Toolkit
- **THEN** el script indica qué falta y termina con un código de salida distinto de `0` sin compilar

### Requirement: Pinned compiler
Las dos variantes SHALL compilarse con el mismo GCC, de la versión mayor que se fija junto a la versión de llama.cpp (GCC 16), y ese GCC MUST ser también el compilador anfitrión de `nvcc`. El script MUST fallar sin compilar si el GCC disponible es de otra versión mayor o si `nvcc` no lo admite como compilador anfitrión, y las herramientas MUST ejecutarse sin `LD_LIBRARY_PATH`.

#### Scenario: Builds with the pinned GCC
- **WHEN** se compilan las dos variantes
- **THEN** `--version` de sus herramientas indica que se compilaron con GCC 16, y se ejecutan sin definir `LD_LIBRARY_PATH`

#### Scenario: Another GCC
- **WHEN** el GCC del `PATH`, o el que indican `CC` y `CXX`, es de otra versión mayor
- **THEN** el script indica cómo usar GCC 16 y termina con un código de salida distinto de `0` sin compilar

#### Scenario: Host compiler for CUDA
- **WHEN** se compila la variante `cuda`
- **THEN** `nvcc` usa como compilador anfitrión ese mismo GCC 16

#### Scenario: nvcc that rejects the pinned GCC
- **WHEN** se pide la variante `cuda` y el `nvcc` disponible no admite GCC 16 como compilador anfitrión, como el de CUDA 13.3
- **THEN** el script indica la versión de ese `nvcc`, que no admite el GCC fijado, y cómo compilar solo la variante `cpu`, y termina con un código de salida distinto de `0` sin compilar ninguna variante

### Requirement: Rebuild after a compiler change
Cuando el GCC o el `nvcc` con que se va a compilar una variante no son los mismos, en ruta o en versión, que los de su compilación anterior, `eng/llama.cpp/build.sh` SHALL descartar esa compilación y compilar la variante desde cero. Sin cambio de compilador, MUST conservarla y recompilar solo lo que haya cambiado.

#### Scenario: Another GCC version
- **WHEN** se ejecuta el script con un GCC de la versión mayor fijada, pero de otra versión exacta o en otra ruta que el que compiló la variante
- **THEN** la variante se configura y se compila desde cero, y `--version` de sus herramientas indica la versión del GCC nuevo

#### Scenario: Another nvcc behind the same path
- **WHEN** `nvcc` está en la misma ruta que cuando se compiló la variante `cuda`, pero es de otra versión de CUDA
- **THEN** la variante `cuda` se configura y se compila desde cero con el `nvcc` nuevo, y la variante `cpu` no se toca

#### Scenario: Build without a compiler record
- **WHEN** una variante ya compilada no tiene registrado con qué compiladores se compiló, como las compiladas antes de este requisito
- **THEN** el script la trata como compilada con otro compilador y la compila desde cero

#### Scenario: Same compilers
- **WHEN** se vuelve a ejecutar el script con los mismos compiladores
- **THEN** no descarta la compilación anterior y solo recompila lo que haya cambiado

### Requirement: Derived reference models
`eng/llama.cpp/derive-models.sh` SHALL generar los modelos derivados del catálogo con la variante `cpu` de la versión fijada, a partir del modelo del que derivan, y MUST dejarlos en el directorio de modelos solo si coinciden con el tamaño y el SHA-256 del catálogo. El primero es `qwen2.5-0.5b-instruct:f32`, que se genera con `llama-quantize` a partir de `qwen2.5-0.5b-instruct:f16`.

#### Scenario: Generate the F32 model
- **WHEN** se ejecuta `eng/llama.cpp/derive-models.sh` sin el modelo F32 en disco
- **THEN** el script compila la variante `cpu` si hace falta, descarga el modelo F16 si falta, genera el F32, lo verifica contra el catálogo y termina con código de salida `0`

#### Scenario: Reproducible output
- **WHEN** el modelo F32 se genera dos veces con la versión fijada
- **THEN** los dos ficheros tienen el mismo SHA-256, que es el del catálogo

#### Scenario: Model already generated
- **WHEN** se ejecuta el script con el modelo F32 ya en disco y válido
- **THEN** lo verifica y no lo genera de nuevo

#### Scenario: Output that does not match the catalog
- **WHEN** el modelo generado no tiene el tamaño o el SHA-256 del catálogo
- **THEN** el script muestra el tamaño y el SHA-256 obtenidos, no deja el fichero en el directorio de modelos y termina con un código de salida distinto de `0`

### Requirement: Fixture provenance
Cada fixture generado con el oráculo SHALL empezar con una cabecera de líneas que comienzan por `#` y que registra la versión y el commit de llama.cpp con la variante y el compilador usados, el modelo con su `<nombre>:<etiqueta>` y su SHA-256, y la orden que lo generó.

#### Scenario: Tokenizer fixture
- **WHEN** se guarda como fixture la salida de `llama-tokenize` sobre `qwen2.5-0.5b-instruct:f16`
- **THEN** el fichero empieza con la versión y el commit de llama.cpp, la variante `cpu` con la versión exacta de GCC, `qwen2.5-0.5b-instruct:f16` con su SHA-256 y la orden de `llama-tokenize` que se ejecutó

#### Scenario: Stale fixture
- **WHEN** cambia la versión fijada de llama.cpp, su compilador o el SHA-256 de un modelo del catálogo
- **THEN** la cabecera de cada fixture permite saber cuáles se generaron con la versión, el compilador o el modelo anteriores
