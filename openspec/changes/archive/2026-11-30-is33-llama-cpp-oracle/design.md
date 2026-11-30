# Design

## Context

Ver `proposal.md` (*Why*). Punto de partida:

- **No hay ningún llama.cpp compilado para Simply.** Hay uno antiguo (b10064) en otro proyecto de la máquina, pero no se usa.
- **El catálogo de modelos (#32)** está incrustado en `Simply.Core` (`Store/catalog.json`). Cada entrada fija un repositorio de Hugging Face y una revisión. `simply pull` descarga y verifica los modelos, y `ModelStore` los encuentra por su nombre.
- **`artifacts/` está fuera de git.**
- **El cambio no toca el motor:** ni su memoria nativa ni su CUDA. El CUDA de llama.cpp es suyo y se compila aparte. El único código C# que cambia es el del catálogo, que se carga una vez al arrancar, fuera del bucle de inferencia.

Herramientas de la máquina de desarrollo (comprobado el 29-11-2026):

- git 2.47.3, CMake 3.31.8 y Ninja 1.10.2.
- Compiladores:
  - `gcc-toolset-14` (GCC 14.2.1), el que está en el `PATH`, y `gcc-toolset-13`;
  - GCC 11.5, el del sistema;
  - GCC 16.2.0 de toolchain-cpp (`~/src/toolchain-cpp`), con el que el autor compila sus proyectos de C++;
  - `gcc-toolset-15` (GCC 15.2.1) está en el repositorio `ol9_appstream`, sin instalar.
- **CUDA Toolkit 13.3** en `/usr/local/cuda`. Su `nvcc` rechaza como compilador anfitrión cualquier GCC posterior a la 15, con un `#error` en `crt/host_config.h`. Probado: con GCC 16.2 falla, y con GCC 14.2 compila y ejecuta un kernel.
- RTX 3050 Laptop (capacidad de cómputo 8.6, 4 GB) y 12 hilos.
- Cabeceras de OpenSSL, sin las de libcurl.

Datos comprobados de llama.cpp, en la API de GitHub y en el código de `v1.1.0`:

- **Versiones.** Además de las compilaciones `bNNNN`, que salen varias veces al día, llama.cpp publica versiones semánticas. `v1.1.0` (26-11-2026) es la última estable.
- **Commit de `v1.1.0`.** La etiqueta anotada apunta a `171527522610996f5f0acf12334e185156ca8f44` («sync : ggml»). La API de releases da en `target_commitish` otro commit, `074f1f3…`, posterior, que solo toca la interfaz web. Manda la etiqueta, que es lo que obtiene quien clona `v1.1.0`.
- **Herramientas.** Todas las que cita la hoja de ruta existen con esos nombres: `llama-eval-callback` en `examples/` y el resto en `tools/`. Pero `llama-cli` es ahora un cliente de chat montado sobre el servidor (`llama-server-impl`), y solo se compila con `LLAMA_BUILD_SERVER=ON`, que además arrastra la interfaz web.
- **Versión.** `LLAMA_BUILD_IS_DEV`, activa por defecto, añade `-dev` a la versión; su comentario en `CMakeLists.txt` pide desactivarla al compilar una etiqueta de versión. El número de compilación es `git rev-list --count HEAD`, así que en un clon superficial vale 1.
- **Opciones de CMake:**
  - `LLAMA_CURL` está obsoleta; las descargas de modelos usan ahora OpenSSL (`LLAMA_OPENSSL`, activa por defecto);
  - hay opciones para no compilar el servidor, los tests ni el nuevo binario unificado (`LLAMA_BUILD_APP`);
  - llama.cpp exige CMake 3.14 o posterior.
- **CUDA.** Con `GGML_NATIVE`, activa por defecto, y CMake 3.24 o posterior, `ggml-cuda` compila solo para las GPU presentes (`native`).
- **`llama-quantize`:**
  - admite `F32` como tipo de salida (`LLAMA_FTYPE_ALL_F32`);
  - el aviso de recuantizar solo afecta a entradas cuantizadas, y F16 no lo es;
  - al escribir el GGUF copia los metadatos y solo fija `general.quantization_version` y `general.file_type`, sin marcas de tiempo.

Prueba previa de la variante `cpu` de `v1.1.0`, en una carpeta temporal fuera del repositorio:

- **Con GCC 14.2.1:**
  - compiló las seis herramientas en 65 s, sin ningún aviso, y ocupa 49 MB;
  - usan la `libstdc++` del sistema (`/lib64`), sin *run path* añadido;
  - con `LLAMA_BUILD_IS_DEV=OFF`, `llama-tokenize --version` indica «1.1.0 (build 1, commit 1715275) built with GNU 14.2.1»;
  - «Hola mundo» da `[68012, 28352]` con el modelo F16.
- **Con GCC 16.2.0 de toolchain-cpp:** también compiló sin avisos, en 89 s. Necesita un *run path* a su propia `libstdc++`, más nueva que la del sistema, y da los mismos tokens.
- **Las fuentes** ocupan 198 MB, de los que 40 MB son la historia superficial.

## Goals / Non-Goals

**Goals:**

- Un oráculo idéntico en cualquier máquina: el mismo commit y las mismas herramientas, con una sola orden.
- Que el modelo F32 sea tan reproducible y verificable como los descargados, y que los tests lo encuentren por su nombre.
- Que cada fixture diga de qué versión y de qué modelo salió.

**Non-Goals:**

- **Generar fixtures.** Llegarán con #4, #5 y la Fase 2, y el primero decidirá si conviene un ayudante que escriba la cabecera.
- **Las cifras de `llama-bench` y la tabla de techos,** que son del #34.
- **Compilar llama.cpp en el CI.** Los fixtures se versionan, así que el CI no lo necesita.
- **Actualizar llama.cpp automáticamente.** Dependabot no cubre este fichero, y cambiar de versión invalida los fixtures y los modelos derivados: es una decisión explícita, como cambiar de versión mayor de .NET.
- **Que `simply` ejecute llama.cpp.**
- **Otros modelos derivados.** stories260K ya está en F32, y los modelos de la Fase 4 se descargan (#36).

## Decisions

### 1. llama.cpp `v1.1.0`, fijado por etiqueta y commit

`eng/llama.cpp/version.env`:

```sh
LLAMA_CPP_TAG=v1.1.0
LLAMA_CPP_COMMIT=171527522610996f5f0acf12334e185156ca8f44
LLAMA_CPP_GCC=14
```

- **Por qué una versión estable** y no la última `bNNNN`: tiene notas de versión y es un punto de referencia que otra persona reconoce.
- **Por qué también el commit.** Lo que se compila es un commit. La etiqueta le da nombre y evita erratas al actualizar, y el script exige que coincidan.
- **También fija la versión mayor de GCC** (decisión 3), porque los fixtures numéricos dependen del compilador.
- **Formato `CLAVE=valor`,** para que los scripts lo lean con `source`. Hace el mismo papel que `eng/openspec/package.json` con la CLI de OpenSpec.
- **Alternativa descartada: un submódulo de git.** Fija el commit de forma nativa y Dependabot sabe actualizarlo, pero metería llama.cpp en el árbol del repositorio y propondría actualizaciones que invalidan los fixtures.

### 2. `eng/llama.cpp/build.sh`: dos variantes en `artifacts/llama.cpp/`

```text
artifacts/llama.cpp/
├── src/    clon superficial en el commit fijado
├── cpu/    variante sin GPU; herramientas en cpu/bin/
└── cuda/   variante con CUDA; herramientas en cuda/bin/
```

- **Uso:** `eng/llama.cpp/build.sh [cpu] [cuda]`. Sin argumentos compila las dos.
- **Fuentes.** `git init` y `git fetch --depth 1` de la etiqueta; si su commit no es el fijado, el script falla. Si `src/` ya está en el commit fijado, no usa la red.
- **Configuración común:**
  - compilación `Release`, con Ninja si está instalado;
  - fuera lo que el oráculo no usa: servidor, tests, binario unificado y HTTPS (`LLAMA_OPENSSL=OFF`), porque los modelos los descarga `simply pull`;
  - `LLAMA_BUILD_IS_DEV=OFF`, para que `--version` diga `1.1.0`, y sin `ccache` (`GGML_CCACHE=OFF`);
  - solo se compilan las seis herramientas (`cmake --build --target …`).
- **Variante `cpu`:** `GGML_CUDA=OFF`. `GGML_NATIVE` sigue activo, así que usa las instrucciones de la CPU que compila: AVX2 y FMA en este equipo. Es la variante de los fixtures numéricos.
- **Variante `cuda`:** `GGML_CUDA=ON`, compilada para la GPU presente (sm_86 aquí). Necesita el CUDA Toolkit 13, con `nvcc` en el `PATH` o en `/usr/local/cuda`.
- **Requisitos:** git, CMake 3.24 o posterior y GCC 14 (decisión 3); para `cuda`, además, `nvcc`.
- **Códigos de salida:** `2` si falta un requisito, como en `eng/check-openspec-version.sh`, y `1` si falla la compilación.
- **Repetirlo** no vuelve a descargar las fuentes, y CMake solo recompila lo que haya cambiado.
- **Alternativa descartada: un comando de `simply`.** llama.cpp sirve a quien desarrolla Simply, no a quien lo usa, y nunca es una dependencia. Un script de `eng/` lo deja fuera de la herramienta.

### 3. Un solo compilador: GCC 14 para las dos variantes

- **GCC 14,** el de `gcc-toolset-14` en esta máquina, compila C y C++ en las dos variantes y es el compilador anfitrión de `nvcc` en la `cuda`. Todo el oráculo sale de un solo compilador.
- **Por qué no uno más nuevo.** El `nvcc` de CUDA 13.3 rechaza cualquier GCC posterior a la 15, así que GCC 16.2 no puede ser su anfitrión. Con un solo compilador, el límite lo pone CUDA. GCC 15 también valdría, pero habría que instalarlo sin ganar nada hoy.
- **Qué se fija.** `version.env` fija la versión mayor (`LLAMA_CPP_GCC=14`):
  - el script usa `gcc` y `g++` del `PATH`, o los que indiquen `CC` y `CXX`;
  - si no son de esa versión mayor, termina con el código `2` y explica cómo activar `gcc-toolset-14` (`source /opt/rh/gcc-toolset-14/enable`);
  - la versión exacta, 14.2.1 hoy, queda en `--version` de las herramientas y en la cabecera de los fixtures. Una actualización de `gcc-toolset-14` puede cambiar la versión menor, pero no la mayor.
- **`nvcc` usa ese mismo `g++`** (`CMAKE_CUDA_HOST_COMPILER`), para que no elija otro por su cuenta.
- **Sin *run path*.** `gcc-toolset-14` enlaza con la `libstdc++` del sistema y añade en estático lo que le falta, así que las herramientas se ejecutan sin `LD_LIBRARY_PATH` (comprobado en la prueba previa).
- **Cuándo cambiarlo.** Si una versión de CUDA recomienda un GCC más reciente, se cambia la versión mayor en `version.env` con un cambio propio, porque afecta a los fixtures.
- **Alternativas descartadas:**
  - **GCC 16.2 de toolchain-cpp en `cpu` y GCC 14 en `cuda`.** La variante `cpu` compilaría con el compilador de los proyectos de C++ del autor (la prueba previa lo hizo sin avisos), pero el oráculo dependería de dos compiladores.
  - **Forzar GCC 16.2 en `nvcc` con `-allow-unsupported-compiler`.** NVIDIA advierte de fallos de compilación o de resultados incorrectos, algo inadmisible en una referencia.
- **Para la Fase 3:** los kernels propios de Simply también los compila `nvcc`, así que necesitarán igualmente un GCC que `nvcc` acepte; lo natural será este mismo GCC 14.

### 4. Las herramientas, comprobadas en esta máquina

Cada una se ejecuta sobre los modelos de referencia:

| Herramienta | Comprobación |
|---|---|
| `llama-tokenize` | IDs de «Hola mundo» con el modelo F16, con `--ids`, `--no-bos` y `--no-parse-special` |
| `llama-eval-callback` | Tensores intermedios para «Hola mundo» (nombres, formas y sumas) con el modelo F16 y, una vez generado, con el F32 |
| `llama-completion` | Generación *greedy* (temperatura 0) con Q4_0, sin interacción |
| `llama-perplexity` | Perplejidad de un texto corto con Q4_0 y un contexto pequeño |
| `llama-bench` | Una pasada corta con Q4_0 en `cpu` y en `cuda`; las cifras son del #34 |
| `llama-quantize` | El paso de F16 a F32 (decisión 6) |

- Se comprueba también que la variante `cpu` no ve ninguna GPU y que la `cuda` ejecuta el modelo en la GPU.
- **`llama-cli` queda fuera.** En `v1.1.0` necesita compilar el servidor y su interfaz web, y `llama-completion` cubre la generación sin interacción que necesita el oráculo.
- La hoja de ruta dice ahora que las herramientas «se han comprobado en el código fuente, pero ninguna se ha ejecutado». Pasará a recoger las órdenes y opciones que funcionaron.

### 5. Modelos derivados en el catálogo

```json
{
  "name": "qwen2.5-0.5b-instruct",
  "tag": "f32",
  "derivedFrom": "qwen2.5-0.5b-instruct:f16",
  "file": "qwen2.5-0.5b-instruct-f32.gguf",
  "size": 0,
  "sha256": "<se anota al generarlo>"
}
```

- **Por qué en el catálogo:**
  - su SHA-256 queda junto al de los demás modelos;
  - los tests lo piden por su nombre con `ModelStore`;
  - `simply list` lo muestra y `simply list --verify` lo verifica sin código nuevo.
- **Por qué `simply` no lo genera.** llama.cpp no es una dependencia de Simply, así que `simply pull` solo verifica un derivado:
  - si falta o no coincide, explica de qué modelo se deriva y qué script lo genera, y falla;
  - `simply pull --all` no falla por un derivado que falta, porque también lo usa quien no tiene llama.cpp; si está y no coincide, sí falla.
- **Validación al cargar el catálogo:**
  - cada entrada tiene un solo origen: `repository` y `revision`, o `derivedFrom`;
  - `derivedFrom` debe ser un modelo descargable del catálogo, sin cadenas de derivados.
- **En el código:**
  - `ModelEntry`: `Repository`, `Revision` y `DerivedFrom` pasan a ser opcionales, al final y con valor por defecto, para que el JSON de un derivado no lleve `repository` ni `revision`. `DownloadUri` es nulo en un derivado.
  - Un solo sitio decide cómo se obtiene un modelo: `simply pull <ref>` o `eng/llama.cpp/derive-models.sh`. Lo usan los mensajes de `simply pull`, de `simply list --verify` y de `ModelStore.GetDownloadedPath`.
  - `PullCommand` recibe el catálogo, el directorio y el descargador, como ya hace `ListCommand`, para probar `--all` con un catálogo de prueba.
- **Orden del catálogo:** de más a menos precisión, `f32`, `f16`, `q8_0` y `q4_0`. Es también el orden en que los mensajes enumeran las etiquetas.
- **En `simply list`, un derivado generado aparece como `downloaded`:** el estado dice si el fichero está, no cómo llegó.
- **Alternativa descartada: el SHA-256 del F32 en un fichero de `eng/llama.cpp/`,** comprobado con `sha256sum`. Es más sencillo, pero los tests no encontrarían el modelo por su nombre y habría dos sitios con hashes de modelos.

### 6. `eng/llama.cpp/derive-models.sh`

Pasos:

1. Comprueba el F32 con `simply pull qwen2.5-0.5b-instruct:f32`. Si es válido, termina sin necesitar llama.cpp.
2. Compila la variante `cpu` con `build.sh cpu`, que no hace nada si ya está al día.
3. Descarga o verifica el F16 con `simply pull qwen2.5-0.5b-instruct:f16`.
4. Genera el F32 en un fichero `.partial` con `llama-quantize <f16> <f32>.partial F32` y lo mueve a su nombre.
5. Lo verifica con `simply pull qwen2.5-0.5b-instruct:f32`. Si no coincide, muestra su tamaño y su SHA-256 y lo borra.

Detalles:

- **`simply` se ejecuta con `dotnet run -c Release --project src/Simply.Cli`,** así que el script usa siempre el `simply` del clon.
- **El directorio de modelos** es `SIMPLY_MODELS_DIR` o, si no está definida, `artifacts/models/` del clon: la misma regla que aplica `ModelStore` dentro de un clon.
- **La lista de derivaciones** (origen, destino y tipo) está en el script. Si no coincidiera con el catálogo, la verificación del paso 5 lo detectaría.
- **La primera vez, el catálogo aún no tiene el hash.** Se genera el F32 y se anotan su tamaño y su SHA-256. Después se comprueba que se reproduce generándolo otra vez, también con el `llama-quantize` de la variante `cuda`.

### 7. Cabecera de los fixtures

```text
# llama.cpp v1.1.0 171527522610996f5f0acf12334e185156ca8f44 cpu gcc-14.2.1
# model qwen2.5-0.5b-instruct:f16 8e0ae26000627ed62de0e78e41860af70094558b9d2913385c842a6aa06cf3fc
# command llama-tokenize -m qwen2.5-0.5b-instruct-fp16.gguf -p "Hola mundo" --ids
```

- **Una línea por dato,** con una clave fija al principio, para que un test pueda leerla. Por ejemplo, para comprobar que el SHA-256 del modelo sigue siendo el del catálogo.
- **La primera línea lleva también el compilador,** con su versión exacta, porque los resultados numéricos dependen de él.
- **La orden cita el modelo por el nombre de su fichero,** no por una ruta de la máquina.
- **Queda documentada** en la hoja de ruta y en `AGENTS.md`.

### 8. Documentación

- **`README.md`:** los requisitos del oráculo, incluido GCC 14, y una sección con `build.sh` y `derive-models.sh`.
- **Hoja de ruta:**
  - la versión y las rutas del oráculo, y las órdenes comprobadas;
  - la versión F32, ya generada;
  - el paso 3 de la Fase 0;
  - un criterio nuevo en el Hito 0: «llama.cpp está compilado en la versión fijada, en CPU y en CUDA, y sus herramientas funcionan». El paso 3 es el único de la Fase 0 sin criterio propio en el hito.
- **`AGENTS.md`:** `artifacts/llama.cpp/`, la cabecera de los fixtures y cómo se generan los modelos derivados.

## Risks / Trade-offs

- [La variante `cuda` tarda en compilar, por los kernels de `ggml-cuda`, y ocupa disco] → Solo se compila para la GPU presente y solo las seis herramientas. El tiempo y el espacio se medirán, y `build.sh cpu` permite prescindir de ella.
- [GCC 14 tiene otro nombre fuera de Oracle Linux] → El script acepta `CC` y `CXX` (por ejemplo `gcc-14` y `g++-14` en Debian o Ubuntu) y solo exige la versión mayor.
- [Una actualización de `gcc-toolset-14` cambia su versión menor] → La cabecera de los fixtures registra la versión exacta, y las comparaciones usan tolerancias, nunca igualdad exacta.
- [`llama-quantize` podría no ser determinista] → Su código no escribe marcas de tiempo, y la tarea genera el F32 dos veces y con las dos variantes. Si los hashes difirieran, se detiene la implementación y se revisa el diseño.
- [Los fixtures numéricos dependen de la CPU en la que se compila (`GGML_NATIVE`)] → Las comparaciones usan tolerancias, nunca igualdad exacta, y la cabecera registra la variante. Si hiciera falta, la variante `cpu` se compilaría sin instrucciones nativas.
- [La etiqueta `v1.1.0` podría moverse o desaparecer] → El script lo detecta y no compila. Actualizar la versión es una decisión explícita.
- [Unos 2,5 GB más de disco para el F32] → Solo lo genera quien lo necesita, para la Fase 2, y `simply pull --all` no lo exige.
- [Las opciones reales de las herramientas pueden no coincidir con las de la hoja de ruta] → Se ejecutan todas (decisión 4), y la hoja de ruta se corrige con lo que funcionó.
