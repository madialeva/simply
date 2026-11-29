# Design

## Context

Ver `proposal.md` (*Why*). Punto de partida:

- `simply` tiene un solo comando, `bench`. Cada comando vive en `src/Simply.Cli/Commands/` y se registra en `SimplyCommand`.
- `Simply.Core` no tiene dependencias y no conoce la interfaz. Su carpeta `Models/` está reservada a las arquitecturas Transformer, según `AGENTS.md`.
- `artifacts/` está fuera de git. Los tests que necesiten modelos llevarán `Category=RequiresModel`, y el CI los excluye.
- Decisiones ya tomadas contigo:
  - la descarga es un comando de la herramienta, `simply pull`, y no un script de `eng/`;
  - los modelos se guardan en `artifacts/models/` del clon.

Datos comprobados en la API pública de Hugging Face (29-11-2026):

| Repositorio | Revisión | Fichero | Bytes | SHA-256 |
|---|---|---|---|---|
| `Qwen/Qwen2.5-0.5B-Instruct-GGUF` (Apache 2.0, sin acceso restringido) | `9217f5db79a29953eb74d5343926648285ec7e67` | `qwen2.5-0.5b-instruct-fp16.gguf` | 1 266 425 696 | `8e0ae26000627ed62de0e78e41860af70094558b9d2913385c842a6aa06cf3fc` |
| | | `qwen2.5-0.5b-instruct-q8_0.gguf` | 675 710 816 | `ca59ca7f13d0e15a8cfa77bd17e65d24f6844b554a7b6c12e07a5f89ff76844e` |
| | | `qwen2.5-0.5b-instruct-q4_0.gguf` | 428 730 208 | `7671c0c304e6ce5a7fc577bcb12aba01e2c155cc2efd29b2213c95b18edaf6ed` |
| `ggml-org/test-model-stories260K` (sin acceso restringido) | `479896ec924af6d40fd419ab8f4d1eb2101de00d` | `stories260K-f32.gguf` | 1 185 376 | `270cba1bd5109f42d03350f60406024560464db173c0e387d91f0426d3bd256d` |

- `ggml-org/models`, el repositorio que cita la hoja de ruta para stories260K, redirige a `ggml-org/models-moved`. Su `tinyllamas/stories260K.gguf` tiene el mismo SHA-256 que el fichero del repositorio dedicado `ggml-org/test-model-stories260K`, que es el que se usa.
- Todo el catálogo inicial ocupa unos 2,37 GB.

## Goals / Non-Goals

**Goals:**

- Que un solo comando deje los modelos de referencia en disco, idénticos byte a byte en cualquier máquina, y que falle si no es así.
- Que la herramienta y los tests encuentren un modelo por su nombre (`qwen2.5-0.5b-instruct:f16`), sin rutas escritas a mano.
- Que una descarga de más de 1 GB interrumpida no tenga que empezar de cero.

**Non-Goals:**

- **Modelos derivados**, como la versión F32 que genera `llama-quantize`. Pertenecen al oráculo (#33), que decidirá cómo registrarlos.
- **Modelos de la Fase 4** (Qwen2.5-1.5B y 3B). Se añadirán al catálogo cuando hagan falta.
- **Modelos con acceso restringido**, *tokens* de Hugging Face y espejos.
- **`simply rm`, descargas en paralelo y un catálogo remoto** que se actualice sin recompilar.

## Decisions

### 1. Nombres al estilo de Docker: `<nombre>:<etiqueta>`

- **El nombre es el del modelo** (`qwen2.5-0.5b-instruct`, `stories260k`) y la etiqueta, el tipo de los pesos con su nombre en GGML: `f32`, `f16`, `q8_0`, `q4_0`. `simply run`, en la Fase 2, abrirá los modelos con el mismo nombre.
- **La etiqueta es obligatoria.** No hay `latest`: elegir la precisión es parte de lo que se estudia, y un valor por defecto la ocultaría. Si falta la etiqueta, o no existe, el error enumera las disponibles.
- **Comandos:**
  - `simply pull <nombre>:<etiqueta>`.
  - `simply pull --all`. Es incompatible con un nombre; System.CommandLine valida la combinación.
  - `simply list`, con nombre, tamaño y estado: descargado, falta o incompleto.
  - `simply list --verify`, que además calcula el SHA-256 de los modelos descargados y los marca como verificados o dañados.

### 2. Catálogo como recurso incrustado en `Simply.Core`

`src/Simply.Core/Store/catalog.json`, incrustado en el ensamblado (`EmbeddedResource`):

```json
{
  "models": [
    {
      "name": "qwen2.5-0.5b-instruct",
      "tag": "q4_0",
      "repository": "Qwen/Qwen2.5-0.5B-Instruct-GGUF",
      "revision": "9217f5db79a29953eb74d5343926648285ec7e67",
      "file": "qwen2.5-0.5b-instruct-q4_0.gguf",
      "size": 428730208,
      "sha256": "7671c0c304e6ce5a7fc577bcb12aba01e2c155cc2efd29b2213c95b18edaf6ed"
    }
  ]
}
```

- **Por qué incrustado.** El ejecutable lleva su propio catálogo, y los tests leen exactamente el mismo. Ampliarlo es editar un fichero versionado y recompilar.
- **Cómo se lee.** Con `System.Text.Json` y un `JsonSerializerContext` generado en compilación, sin reflexión, y una validación de formato al cargar (decisión del escenario «Well-formed entries»).
- **El nombre del fichero en disco es el original** (`qwen2.5-0.5b-instruct-fp16.gguf`), el mismo que usan los ejemplos de la hoja de ruta y llama.cpp.

### 3. El código, en `Simply.Core/Store/`

| Tipo | Responsabilidad |
|---|---|
| `ModelReference` | Analiza y valida `<nombre>:<etiqueta>` |
| `ModelCatalog` | Carga el catálogo incrustado y busca entradas |
| `ModelStore` | Resuelve el directorio de modelos y da la ruta y el estado de un modelo |
| `ModelDownloader` | Descarga, reanuda y verifica |

- **Por qué en `Simply.Core`.** Los tests de `Simply.Core.Tests` necesitan encontrar los modelos, y `Simply.Core` no puede depender de la interfaz.
- **Por qué una carpeta nueva.** `Models/` queda para las arquitecturas, como dice `AGENTS.md`.
- **Solo la red vive aquí;** la presentación (progreso, tablas) queda en `Simply.Cli`.

### 4. Dónde están los modelos

Orden de búsqueda:

1. **`SIMPLY_MODELS_DIR`,** si está definida.
2. **El clon que contiene el ejecutable:** se sube desde `AppContext.BaseDirectory` hasta encontrar `Simply.slnx`, y se usa `artifacts/models/` de esa carpeta. Cubre `dotnet run`, los binarios de `artifacts/bin/` y los tests, sea cual sea la carpeta actual.
3. **El clon que contiene la carpeta actual,** con el mismo criterio. Cubre una copia publicada que se ejecuta dentro de un clon.
4. **Si no hay ninguno,** un error que explica que hay que ejecutar `simply` desde un clon o definir `SIMPLY_MODELS_DIR`.

El directorio se crea al descargar el primer modelo.

### 5. Descarga verificada y reanudable

- **URL:** `https://huggingface.co/{repositorio}/resolve/{revisión}/{fichero}`. `HttpClient` sigue la redirección a la CDN de descarga.
- **User-Agent:** `simply/<versión>`, sin datos personales.
- **Fichero temporal.** Se escribe en `<fichero>.partial`, en el mismo directorio, mientras se calcula el SHA-256 con `IncrementalHash` sobre un búfer de 1 MiB alquilado a `ArrayPool`.
- **Al terminar:** se comprueban el tamaño y el hash, y `File.Move(..., overwrite: true)` lo deja en su sitio. Al estar en el mismo directorio, el cambio es atómico. Si no coincide, se borra `.partial` y se informa del hash esperado y del obtenido.
- **Reanudación.** Si ya existe un `.partial`:
  - primero se calcula el hash de lo que ya tiene;
  - después se pide el resto con `Range: bytes=N-`;
  - si el servidor responde `200` en lugar de `206`, se empieza de cero;
  - si el `.partial` es más grande que el tamaño del catálogo, se descarta.
- **Fichero ya presente.** Se verifica su tamaño y su hash. Si es válido, «al día»; si no, se descarga de nuevo y se sustituye.
- **Ctrl+C.** System.CommandLine pasa un `CancellationToken` a la acción asíncrona. Al cancelar se conserva el `.partial` para reanudar después.
- **Conexión.** `SocketsHttpHandler` con 30 s de espera para conectar y sin límite para el cuerpo. Los proxies de las variables `HTTPS_PROXY`/`NO_PROXY` los respeta .NET por defecto.
- **Pruebas sin red.** `ModelDownloader` recibe un `HttpMessageHandler`, así que los tests usan uno simulado que sirve bytes en memoria y responde a `Range`.

### 6. Salida de los comandos

- **`simply pull`** muestra el progreso en la salida de errores: porcentaje, MB recibidos y MB/s, actualizados cada medio segundo. Si esa salida está redirigida, solo escribe una línea al empezar y otra al terminar. El resultado final va a la salida estándar.
- **`simply list`** decide el estado solo por el tamaño, sin calcular hashes, para que listar sea inmediato.
- **`simply list --verify`** calcula además el SHA-256 de cada modelo descargado, con el mismo progreso que `simply pull`, y lo marca como `verified` o `damaged`. Así se comprueban los modelos sin descargar nada; `simply pull` es quien repara.
  - **Termina con código `1` si algún modelo está dañado,** e indica el `simply pull` que lo descarga de nuevo. Un modelo que falta o está incompleto no es un error: `list` muestra el catálogo, no exige tenerlo entero.
  - **El cálculo del hash se comparte con `simply pull`:** `ModelStore.VerifyAsync` comprueba el tamaño y el SHA-256 de un modelo, y `ModelDownloader` lo usa para decidir si un fichero presente está al día.

### 7. Tests

- **`Simply.Core.Tests`:**
  - el catálogo incrustado (formato y entradas únicas);
  - `ModelReference` (válidos, sin etiqueta, con caracteres no permitidos);
  - la resolución del directorio (variable, clon simulado en una carpeta temporal y ausencia de clon);
  - `ModelDownloader` con el servidor simulado: descarga correcta, hash erróneo, tamaño erróneo, reanudación con `206`, servidor que ignora `Range`, fichero ya válido, fichero dañado y error HTTP.
- **`Simply.Cli.Tests`:** análisis de `pull` (con nombre, con `--all`, ambos a la vez, ninguno) y de `list`.
- **La descarga real,** de los cuatro modelos, se verifica a mano en las tareas. Así el CI no depende de Hugging Face.

## Risks / Trade-offs

- [Un repositorio de Hugging Face puede borrar o mover ficheros, como ya pasó con `ggml-org/models`] → La revisión fijada y el SHA-256 detectan cualquier cambio. Si un fichero desaparece, se busca en otra fuente con el mismo hash y se actualiza el catálogo.
- [2,37 GB de disco y de descarga para el catálogo completo] → Cada modelo se descarga por separado, y `--all` es opcional.
- [Calcular el SHA-256 de un fichero ya presente lleva tiempo] → Solo lo hacen `simply pull` y `simply list --verify`, no `simply list`. Medido en la implementación: 0,7 s para el F16 (1,27 GB), limitado por el SHA-256 a unos 1,8 GB/s.
- [Un clon nuevo descarga de nuevo los modelos] → Es la consecuencia de guardarlos en el clon. `SIMPLY_MODELS_DIR` permite compartir una carpeta entre clones.
- [La red y la CDN de Hugging Face pueden fallar a mitad de descarga] → La reanudación evita volver a empezar, y el error indica que basta con repetir el comando.
