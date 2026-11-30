# model-store Specification

## Purpose

Define el catálogo de modelos de referencia de Simply, cómo se descargan y verifican con `simply pull`, dónde se guardan y cómo los encuentran la herramienta y los tests, para que todas las máquinas trabajen exactamente con los mismos ficheros.

## Requirements

### Requirement: Versioned model catalog
El repositorio SHALL contener un catálogo de modelos en el que cada entrada, identificada como `<nombre>:<etiqueta>`, fija su origen, el fichero, su tamaño en bytes y su SHA-256. El origen MUST ser uno solo: el repositorio de Hugging Face y la revisión (un commit concreto) de la que se descarga, o el modelo del catálogo del que se deriva con el oráculo de referencia.

#### Scenario: Initial catalog
- **WHEN** se ejecuta `simply list`
- **THEN** la salida incluye `qwen2.5-0.5b-instruct:f32`, `qwen2.5-0.5b-instruct:f16`, `qwen2.5-0.5b-instruct:q8_0`, `qwen2.5-0.5b-instruct:q4_0` y `stories260k:f32`, cada uno con su tamaño

#### Scenario: Well-formed entries
- **WHEN** se carga el catálogo
- **THEN** cada entrada tiene un SHA-256 de 64 caracteres hexadecimales, un tamaño positivo, un `<nombre>:<etiqueta>` único y un solo origen: una revisión de 40 caracteres hexadecimales, o un modelo del catálogo que se descarga

### Requirement: Verified download
`simply pull <nombre>:<etiqueta>` SHALL descargar el fichero de la revisión fijada de un modelo descargable y MUST comprobar su tamaño y su SHA-256 antes de darlo por bueno. Un fichero que no coincide MUST NOT quedar en su ubicación final, y el comando MUST terminar con un código de salida distinto de `0`.

#### Scenario: Successful download
- **WHEN** se ejecuta `simply pull stories260k:f32` sin el modelo en disco
- **THEN** el fichero queda en el directorio de modelos con el SHA-256 del catálogo, y el proceso termina con código de salida `0`

#### Scenario: Hash mismatch
- **WHEN** el contenido descargado no tiene el SHA-256 del catálogo
- **THEN** el comando informa del hash esperado y del obtenido, no deja el fichero en su ubicación final y termina con un código de salida distinto de `0`

#### Scenario: Unknown model
- **WHEN** se ejecuta `simply pull qwen2.5-0.5b-instruct:q2_k`, que no está en el catálogo
- **THEN** el comando indica que no existe, enumera las etiquetas disponibles de ese modelo y termina con un código de salida distinto de `0`

#### Scenario: Whole catalog
- **WHEN** se ejecuta `simply pull --all`
- **THEN** se descargan y verifican todos los modelos descargables del catálogo que no estén ya en disco

### Requirement: Idempotent and resumable downloads
`simply pull` SHALL comprobar un fichero ya presente y no volver a descargarlo si es válido. Para un modelo descargable, SHALL además sustituirlo si está dañado y SHALL reanudar una descarga interrumpida a partir de lo ya descargado.

#### Scenario: Model already present
- **WHEN** se ejecuta `simply pull qwen2.5-0.5b-instruct:q4_0` con ese modelo ya descargado y válido
- **THEN** el comando lo verifica, indica que está al día sin descargar nada y termina con código de salida `0`

#### Scenario: Damaged model
- **WHEN** el fichero presente de un modelo descargable no tiene el tamaño o el SHA-256 del catálogo
- **THEN** el comando lo descarga de nuevo y lo sustituye por el correcto

#### Scenario: Interrupted download
- **WHEN** una descarga se interrumpe y se vuelve a ejecutar `simply pull` para el mismo modelo
- **THEN** la descarga continúa desde los bytes ya recibidos y el resultado final se verifica completo

### Requirement: Listing with verification
`simply list --verify` SHALL calcular además el SHA-256 de cada modelo descargado y mostrar si coincide con el catálogo, sin descargar nada, y MUST terminar con un código de salida distinto de `0` si alguno no coincide. Los modelos que faltan o están incompletos se muestran como sin `--verify` y no cambian el código de salida.

#### Scenario: Intact models
- **WHEN** se ejecuta `simply list --verify` con los modelos descargados intactos
- **THEN** cada uno aparece como verificado y el proceso termina con código de salida `0`

#### Scenario: Damaged model
- **WHEN** un modelo descargado tiene el tamaño del catálogo pero no su SHA-256
- **THEN** `simply list --verify` lo marca como dañado, indica cómo obtenerlo de nuevo (el comando `simply pull` que lo descarga o, si es un modelo derivado, el script que lo genera) y termina con un código de salida distinto de `0`

### Requirement: Models directory
Los modelos SHALL guardarse en `artifacts/models/` del clon del repositorio. El clon es el que contiene el ejecutable o, si no lo hay, la carpeta actual; en ambos casos se reconoce por su `Simply.slnx`. La variable de entorno `SIMPLY_MODELS_DIR` MUST tener prioridad. Si no hay clon ni variable, la herramienta SHALL explicar cómo indicarlo y terminar con un código de salida distinto de `0`.

#### Scenario: Tool built in the clone
- **WHEN** se ejecuta `dotnet run --project src/Simply.Cli -- pull stories260k:f32` desde cualquier carpeta
- **THEN** el modelo se guarda en `artifacts/models/` de ese clon

#### Scenario: Explicit directory
- **WHEN** `SIMPLY_MODELS_DIR` apunta a una carpeta
- **THEN** los modelos se guardan y se buscan en esa carpeta

#### Scenario: No clone and no variable
- **WHEN** se ejecuta una copia publicada de `simply` fuera de cualquier clon y sin `SIMPLY_MODELS_DIR`
- **THEN** la herramienta indica que no encuentra el directorio de modelos y cómo indicarlo, y termina con un código de salida distinto de `0`

### Requirement: Models found by name
La herramienta y los tests SHALL poder obtener la ruta de un modelo por su `<nombre>:<etiqueta>` sin conocer el nombre del fichero, y saber si está descargado.

#### Scenario: Test that needs a model
- **WHEN** un test marcado con `Category=RequiresModel` pide `qwen2.5-0.5b-instruct:f16` y el modelo está descargado
- **THEN** obtiene la ruta del fichero en el directorio de modelos

#### Scenario: Model not downloaded
- **WHEN** un test pide un modelo que no está descargado
- **THEN** recibe un mensaje que indica cómo obtenerlo: el comando `simply pull` que lo descarga o, si es un modelo derivado, el script que lo genera

### Requirement: Derived models
Un modelo derivado SHALL figurar en el catálogo con el modelo del que se deriva en lugar de un repositorio. `simply pull` MUST NOT descargarlo ni generarlo: lo verifica si está en disco y, si falta o no coincide con el catálogo, indica de qué modelo se deriva y el script que lo genera, y termina con un código de salida distinto de `0`.

#### Scenario: Derived model on disk
- **WHEN** se ejecuta `simply pull qwen2.5-0.5b-instruct:f32` con ese modelo ya generado y válido
- **THEN** el comando lo verifica, indica que está al día y termina con código de salida `0`

#### Scenario: Derived model missing
- **WHEN** se ejecuta `simply pull qwen2.5-0.5b-instruct:f32` sin ese modelo en disco
- **THEN** el comando indica que se deriva de `qwen2.5-0.5b-instruct:f16` y que lo genera `eng/llama.cpp/derive-models.sh`, no descarga nada y termina con un código de salida distinto de `0`

#### Scenario: Damaged derived model
- **WHEN** el modelo derivado en disco no tiene el tamaño o el SHA-256 del catálogo
- **THEN** `simply pull` lo indica junto con el script que lo genera de nuevo, no lo sustituye y termina con un código de salida distinto de `0`

#### Scenario: Whole catalog without the derived model
- **WHEN** se ejecuta `simply pull --all` sin el modelo derivado en disco
- **THEN** se descargan y verifican los demás modelos, se indica cómo generar el derivado y el comando termina con código de salida `0` si todo lo demás es correcto
