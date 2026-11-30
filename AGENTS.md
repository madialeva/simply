# AGENTS.md — Simply

## Proyecto

Simply es un motor de inferencia local para modelos de lenguaje (LLM) al estilo
de `llama.cpp`, desarrollado **desde cero** con fines de aprendizaje y
profundización técnica en sistemas de inferencia de bajo nivel.

El proyecto se construye exclusivamente para **Linux (`linux-x64`)** con
**C# 14 / .NET 10** (`net10.0`) para la orquestación, el parseo de formatos, la
tokenización y la gestión de memoria sin pausas de recolector de basura
(*Zero-GC*), y con **CUDA 13.x** (CUDA Runtime `libcudart.so`, `cuBLAS`
`libcublas.so`, CUDA Driver API `libcuda.so` y kernels `.cu` propios compilados
con `nvcc` a `.ptx` / `.cubin`) para la aceleración por hardware en GPU. No
añadir rutas de código, condicionales ni *workarounds* para Windows, macOS u
otras versiones de .NET o CUDA. Simply se usa como llama.cpp: quien quiera
ejecutarlo clona el repositorio y lo compila en su máquina; no se generan
binarios distribuibles.

La hoja de ruta técnica, con los conceptos, los pasos y los hitos de
verificación de cada fase, está en `docs/engine-inferencia-roadmap.md`. Organiza
el desarrollo en una fase preparatoria y cuatro fases:

0. **Fase 0 — Banco de pruebas:** CI, llama.cpp como oráculo (herramienta
   externa compilada aparte, nunca dependencia), descarga verificada de los
   modelos de referencia y medición del ancho de banda de RAM y VRAM.
1. **Fase 1 — Del fichero a los tokens:** lectura de archivos `.gguf` mediante
   `MemoryMappedFile` (`TensorView` sobre punteros nativos sin copiar tensores
   al *Managed Heap*), inspector de modelos y tokenizador BPE a nivel de bytes
   con resultados idénticos a `llama-tokenize`.
2. **Fase 2 — Transformer en CPU (`FP32`):** asignador lineal sobre memoria
   nativa (`NativeArena` con `NativeMemory.AlignedAlloc` alineado a 64 bytes),
   operadores (Embedding Lookup, `RMSNorm`, `RoPE`, `GEMV`/`GEMM`, `GQA` +
   *KV Cache*, `SwiGLU`) con `TensorPrimitives` y `System.Runtime.Intrinsics`
   (`Vector256` con AVX2 y FMA; la máquina de desarrollo no tiene AVX-512), y
   bucle de generación con *sampling* (penalización por repetición, *Top-K*,
   *Top-P*, *Min-P* y *Temperature*) y chat.
3. **Fase 3 — GPU con cuBLAS (`FP16`):** abstracción `IComputeBackend`,
   interoperabilidad con el CUDA Driver API y `cuBLAS`, y kernels propios
   sencillos para el resto de operadores.
4. **Fase 4 — Cuantización y kernels CUDA propios:** formatos por bloques
   compatibles con GGML (`Q8_0` y `Q4_0`, con `BlockQ4` sobre `[InlineArray]`)
   y variantes propias, y kernels (`.cu` -> `.ptx` / `.cubin`) con
   des-cuantización al vuelo y reducción *warp-level* (`__shfl_xor_sync`),
   cargados y ejecutados mediante el CUDA Driver API.

Se pueden usar paquetes NuGet que aporten infraestructura genérica que no es
objeto de aprendizaje, como `System.Numerics.Tensors` (`TensorPrimitives`), que
no forma parte de la BCL. No se permiten en el código de producción paquetes
que implementen piezas del motor: librerías de inferencia o *machine learning*
(como `LLamaSharp`, `ONNX Runtime`, `TorchSharp` o `ML.NET`), lectores de GGUF,
tokenizadores, cuantizadores o kernels; el objetivo del proyecto es implementar
y comprender esas piezas desde cero. Cada dependencia de producción nueva
requiere un cambio de OpenSpec aprobado y fija su versión en
`Directory.Packages.props`.

## Principios arquitectónicos y convenciones de C# / .NET 10

1. **Zero-GC en el bucle de inferencia:** el Garbage Collector de .NET no debe
   intervenir durante la generación de tokens. Todos los tensores (pesos,
   activaciones y *KV Cache*) se alojan en memoria no administrada
   (`NativeMemory.AlignedAlloc`), archivos mapeados en memoria
   (`MemoryMappedFile`) o directamente en la VRAM de la GPU. La carga del
   modelo sí puede alojar objetos gestionados; el bucle de generación no, y los
   tests lo comprueban midiendo los bytes alojados por token.
2. **Representación plana de datos:** uso intensivo de `Span<T>`,
   `ReadOnlySpan<T>`, `ref struct`, punteros crudos (`unsafe`), `[InlineArray]`
   y `[StructLayout(LayoutKind.Sequential, Pack = 1)]` para mapear bloques
   binarios sin serialización ni copias intermedias. En las rutas calientes y en
   el tokenizador, evitar alojar instancias de `string` o arrays temporales en
   el *heap* (apoyarse en `Span<char>`, UTF-8 directo y `AlternateLookup` en
   diccionarios).
3. **Interop de coste cero:** usar siempre `[LibraryImport]` (generadores de
   código en tiempo de compilación, nunca `[DllImport]`) para las APIs nativas
   de CUDA en Linux (`libcuda.so`, `libcublas.so` y, si llega a usarse,
   `libcudart.so`). Cuando `cuda.h` redefine una función a un símbolo
   versionado (`cuMemAlloc` -> `cuMemAlloc_v2`), el `EntryPoint` debe nombrar
   el símbolo real. Reservar `[SuppressGCTransition]` para funciones nativas
   triviales (menos de 1 µs, sin bloqueos) en las que una medición demuestre
   beneficio; no usarlo en llamadas de CUDA.
4. **Configuración de compilación:** el SDK de .NET 10 se fija en `global.json`,
   que también selecciona Microsoft.Testing.Platform como corredor de
   `dotnet test`, y el manifiesto de herramientas locales en
   `dotnet-tools.json`. Todos los
   proyectos C# heredan de `Directory.Build.props` `net10.0` con `LangVersion`
   en C# 14, `<Nullable>enable</Nullable>`,
   `<ImplicitUsings>enable</ImplicitUsings>`,
   `<AllowUnsafeBlocks>true</AllowUnsafeBlocks>`,
   `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`,
   `<EnforceCodeStyleInBuild>true</EnforceCodeStyleInBuild>`,
   `<AnalysisLevel>latest-recommended</AnalysisLevel>`,
   `<GenerateDocumentationFile>true</GenerateDocumentationFile>` y
   `<UseArtifactsOutput>true</UseArtifactsOutput>` (toda la salida de
   compilación va a `artifacts/`), con las reglas de estilo en `.editorconfig`.
   El código debe pasar `dotnet format --verify-no-changes` y compilar sin
   advertencias (`dotnet build -warnaserror`). La compilación hace cumplir:
   - **Nombres (IDE1006):** tipos, métodos, propiedades, constantes y campos
     públicos en PascalCase; interfaces con prefijo `I` y parámetros de tipo
     con `T`; campos privados e internos en `_camelCase`; parámetros y
     variables locales en camelCase. Los enlaces `[LibraryImport]` conservan
     el nombre de la función nativa (`cuMemAlloc`).
   - **Comentarios XML (CS1591)** en los miembros públicos del código de
     producción; los tests están exentos.
   - **Llaves** en todas las sentencias de control (IDE0011) y ninguna
     directiva `using` sin usar (IDE0005).
5. **Testing y benchmarking:** los tests unitarios y de verificación matemática
   se escriben con **xUnit** (`xunit.v3`) en `tests/` (`Simply.Core.Tests`
   para el núcleo y `Simply.Cli.Tests` para la herramienta `simply`) y se
   ejecutan sobre **Microsoft.Testing.Platform**, sin VSTest ni sus paquetes
   (`Microsoft.NET.Test.Sdk`, `xunit.runner.visualstudio`). El proyecto de
   tests es un ejecutable: se lanza con `dotnet test`, con
   `dotnet run --project tests/Simply.Core.Tests` o directamente, y en los tres
   casos acepta las mismas opciones (`--filter-trait`, `--list-tests`…). Los
   benchmarks son un comando de la propia herramienta, no un ejecutable aparte:
   viven en `src/Simply.Benchmarks` y se lanzan como suites de
   `simply bench <suite>` (`memory`, más adelante `model` y `ops`), con
   **BenchmarkDotNet** ejecutado dentro del proceso de `simply` para que
   también funcione con la herramienta publicada. Solo miden compilaciones
   Release (`dotnet run -c Release --project src/Simply.Cli -- bench memory`).
   Para operadores, tokenizador y kernels se usa `[MemoryDiagnoser]` para
   auditar `0 B` alojados en el *Managed Heap* y `[DisassemblyDiagnoser]` para
   inspeccionar el ensamblador SIMD emitido por el JIT; el *throughput* del
   motor (*prefill* y *decode* en tokens/s y ancho de banda efectivo en GB/s)
   se medirá con `Stopwatch.GetTimestamp()` en la suite `model`. Los tests que
   necesitan una GPU de NVIDIA se marcan con `[Trait("Category", "RequiresGpu")]`
   y los que necesitan un modelo descargado, con
   `[Trait("Category", "RequiresModel")]`: el CI los excluye porque sus
   *runners* no tienen ni lo uno ni lo otro, así que se ejecutan en local antes
   de fusionar cualquier cambio que los toque. Los modelos se descargan con
   `simply pull` (el catálogo está en `src/Simply.Core/Store/catalog.json`) y
   los tests los obtienen por su nombre con
   `ModelStore.Locate().GetDownloadedPath("qwen2.5-0.5b-instruct:f16")`, que
   indica cómo obtenerlo si no está. El modelo F32
   (`qwen2.5-0.5b-instruct:f32`) no se descarga: es un modelo derivado del
   catálogo que genera `eng/llama.cpp/derive-models.sh` con el oráculo.
   Los fixtures del oráculo se generan con la variante `cpu` de llama.cpp, que
   compila `eng/llama.cpp/build.sh` en `artifacts/llama.cpp/cpu/bin/` con la
   versión y el compilador fijados en `eng/llama.cpp/version.env`. Cada fixture
   empieza con una cabecera que registra la versión, el commit, la variante y
   el compilador de llama.cpp, el modelo con su SHA-256 y la orden que lo
   generó (formato en la hoja de ruta, sección «El oráculo: llama.cpp»).

## Organización del código

El repositorio se estructura con los directorios estándar de ingeniería .NET:

```text
eng/                         scripts de ingeniería, targets MSBuild (.targets) y lockfiles
artifacts/                   salidas de build/herramientas, binarios descargados,
                             modelos de referencia en models/ y el oráculo
                             llama.cpp en llama.cpp/ (ignorado en git)
src/
├── Simply.Core/             núcleo del motor: GGUF, memoria nativa, tensores,
│                            tokenizador, sampling, operadores CPU y backends
│   ├── Gguf/                parser de cabeceras, metadatos y mmap (TensorView)
│   ├── Memory/              NativeArena y gestión de memoria no administrada
│   ├── Tokenization/        tokenizador BPE/SentencePiece y pipeline de sampling
│   ├── Tensors/             primitivas matemáticas, tipos cuantizados (BlockQ4, BlockQ8)
│   ├── Compute/             IComputeBackend, backend CPU (SIMD) y backend CUDA
│   ├── Interop/             enlaces [LibraryImport] para libcudart, libcublas y libcuda
│   ├── Models/              arquitecturas Transformer, capas, GQA y KV Cache
│   └── Store/               catálogo de modelos de referencia (catalog.json),
│                            directorio de modelos y descarga verificada
├── Simply.Kernels/          archivos fuente CUDA (.cu) compilados a .ptx/.cubin
├── Simply.Benchmarks/       suites de BenchmarkDotNet que lanza `simply bench`
└── Simply.Cli/              herramienta `simply`: un comando por función del motor
                             (System.CommandLine), cada uno en Commands/
tests/
├── Simply.Cli.Tests/        tests del árbol de comandos de `simply`
└── Simply.Core.Tests/       tests unitarios (xUnit) y de verificación matemática por fase/hito
```

Las dependencias fluyen `Simply.Cli -> Simply.Benchmarks -> Simply.Core` (y
`Simply.Cli -> Simply.Core`). `Simply.Cli` genera un único
ejecutable, `simply`, con subcomandos al estilo de `docker` (`simply bench`,
`simply pull`, `simply list`, más adelante `simply run`…); cada comando se
añade cuando funciona, sin esqueletos en la ayuda. `Simply.Core` no depende de
la interfaz de consola para que toda la lógica de parseo, tokenización,
memoria y operadores matemáticos pueda probarse de forma aislada desde
`Simply.Core.Tests`.

## OpenSpec

OpenSpec es el flujo de trabajo por defecto para los cambios. Para cada cambio:
crear `proposal.md` y `design.md` (más `tasks.md` y los deltas necesarios en
`specs/`), y **DETENERSE** hasta que el usuario apruebe la propuesta y el
diseño. No empezar a implementar las tareas hasta entonces. Dejar una
compilación funcional y con los tests pasando para su verificación, y archivar
únicamente tras la confirmación del usuario.

Esto no es obligatorio. Si el programador indica explícitamente en una petición
de cambio que no se debe usar OpenSpec (o que el cambio debe realizarse
directamente), omitir el flujo de OpenSpec e implementar el cambio directamente.

Idioma de los artefactos: la prosa en `proposal.md`, `design.md`, `tasks.md` y
`specs/*.md` (motivación, decisiones, descripciones de requisitos y escenarios,
etc.) se escribe en **español**, excepto las etiquetas fijas impuestas por las
skills de OpenSpec, que se mantienen en inglés tal cual (`Why`, `What Changes`,
`Capabilities`, `Impact`, `Context`, `Goals`/`Non-Goals`, `Decisions`,
`Risks / Trade-offs`, `Migration Plan`, `Open Questions`, `Purpose`,
`ADDED`/`MODIFIED`/`REMOVED`/`RENAMED Requirements`, `Requirement:`,
`Scenario:`, `WHEN`/`THEN`/`AND`, `SHALL`/`MUST`). Los identificadores de código
(clases, structs, métodos, propiedades, paquetes) también se mantienen en inglés
dentro del texto en español. Esto es independiente del idioma de los issues de
GitHub (siempre en inglés, ver más abajo).

## Idioma y ficheros

Usar **inglés** para el código fuente (C# y CUDA), identificadores, comentarios
en código, archivos de solución/proyecto (`.slnx`, `.csproj`,
`Directory.Build.props`), scripts, mensajes de commit y pull requests. Títulos y
descripciones de issues y milestones en GitHub: siempre en inglés. Los
artefactos de OpenSpec, la documentación de diseño y apuntes matemáticos en
`docs/` y la conversación con el usuario se mantienen en **español**.

Los archivos de texto usan finales de línea LF (`\n`); nunca normalizar finales
de línea en archivos binarios como modelos `.gguf`, binarios CUDA (`.cubin`) o
fixtures de prueba binarios. No versionar archivos `.gguf` pesados en el
repositorio; para los tests unitarios se usarán cabeceras sintéticas en memoria
o micro-fixtures binarios generados por código.

## Preferencias de trabajo

- Conversación con el usuario en español.
- Priorizar el contexto duradero en ficheros del repositorio (este `AGENTS.md`,
  `docs/` y `openspec/`) frente a la memoria interna del agente, para que
  sobreviva a clonados o traslados del repositorio.
- Este fichero (`AGENTS.md`), `docs/` y `openspec/` se versionan en el
  repositorio como contexto duradero. Las carpetas de herramientas e IAs
  (`.agents/`, `.opencode/`, `.claude/`, `.vscode/`, etc.) se mantienen como
  configuración local: se ignoran en git (`.gitignore`) y **no** se publican.

## Flujo de trabajo en GitHub (issues, ramas, PRs)

No existe `main`/`master`. La rama por defecto y de larga vida es
`develop/vX.Y.Z` (comenzando en `develop/v1.0.0`), que contiene la versión
actualmente en desarrollo. Al publicar una versión se corta `release/vX.Y.Z`
desde ella y se etiqueta `vX.Y.Z`; los *hotfixes* incrementan el dígito de
parche. Cuando comienza un nuevo ciclo, se crea `develop/vX.Y.Z` a partir del
tag publicado y pasa a ser la rama por defecto. La versión del programa vive
como única fuente de verdad en `Directory.Build.props` (`<Version>`) y debe
coincidir con el sufijo de la rama; `eng/check-version.sh <rama>` lo comprueba,
en local y en el CI. El workflow de CI en GitHub Actions se
ejecuta únicamente al abrir o actualizar un Pull Request (`pull_request`) o bajo
demanda (`workflow_dispatch`), **nunca** en el `push` posterior al hacer merge
sobre `develop/vX.Y.Z`. El workflow (`.github/workflows/ci.yml`) comprueba la
versión, el formato, la compilación sin avisos, los tests (con las
instrucciones SIMD del *runner* y con AVX2 desactivado) y las specs de
OpenSpec, y resume el resultado en el check `CI result`. La versión de la CLI
de OpenSpec que usa el CI se fija en `eng/openspec/package.json`, con su
*lockfile*, y `eng/check-openspec-version.sh` comprueba que la CLI local
coincide con ella y explica cómo alinearlas.

Las dependencias se actualizan con PR de Dependabot (`.github/dependabot.yml`):
uno por ecosistema y semana (acciones de GitHub, SDK de `global.json`,
paquetes NuGet y la CLI de OpenSpec de `eng/openspec/`), con 7 días de espera
desde que se publica cada versión. Esos PR no siguen el ciclo de abajo: no
llevan issue, cambio de OpenSpec ni prefijo `[is<n>]`, y se fusionan con
*merge commit* cuando `CI result` pasa. Después de fusionar uno del SDK hay
que instalar el SDK nuevo, porque `global.json` exige como mínimo esa versión;
después de uno de OpenSpec, ejecutar `eng/check-openspec-version.sh`, alinear
la CLI global y ejecutar `openspec update`. Las acciones se referencian por su
versión mayor (`@v7`), sin fijar SHA, para que las alertas de Dependabot las
cubran. Dependabot nunca propone una versión mayor nueva de .NET: ignora los
saltos de versión mayor del SDK, y los paquetes NuGet que siguen la numeración
de .NET (como `System.Numerics.Tensors`, cuando se añada) necesitan la misma
regla. Pasar a otra versión mayor de .NET es una decisión explícita del autor,
que se plantea como cambio de OpenSpec.

Cada cambio de OpenSpec se sigue en GitHub con este ciclo:

1. Propuesta de OpenSpec aprobada por el usuario.
2. Issue en GitHub para el cambio, enlazando su carpeta
   `openspec/changes/<name>/` (más su milestone cuando existan milestones; el
   tablero de Projects se mantiene ligero: *Todo* / *In progress* / *Done*).
   Mientras está activo, la carpeta del cambio se nombra `is<n>-<slug>` según su
   issue; el prefijo de fecha se añade únicamente al archivar el cambio.
3. Rama creada a partir del issue (panel *Development* → *"Create a branch"*;
   nombre como `change/is<n>-<slug>`) partiendo de `develop/v1.0.0` (o la rama
   `develop/vX.Y.Z` activa).
4. Implementación en la rama + push (los pushes los realiza el usuario; el
   agente no tiene acceso SSH a `origin` desde su shell). Los commits son
   parciales, uno por cada grupo de tareas de `tasks.md`, para que ningún commit
   sea gigante y el historial de la rama siga las tareas:
   - El agente hace commit de un grupo tan pronto como todas sus tareas están
     terminadas y `dotnet test` pasa; el commit incluye el código, los tests,
     la documentación del grupo y la actualización correspondiente en
     `openspec/` (`tasks.md` y artefactos del cambio).
   - El título comienza con el issue como `[is<n>]`, para que los commits de un
     issue sean fáciles de seguir después, seguido de un resumen en inglés del
     grupo y su número, por ejemplo:
     `[is12] Implement GGUF header parser and mmap TensorView (group 1)`.
     El cuerpo termina con `Refs #<n>` para que GitHub enlace el commit al
     issue.
   - No se hace commit de nada fuera de los grupos de tareas sin confirmación
     del usuario, y el cambio no se archiva ni se envía a un PR hasta que el
     usuario lo valide.
   - Los commits y PRs no llevan coautoría ni atribución de IA: sin trailers
     `Co-Authored-By` ni líneas *"Generated with"*.
5. Una vez que el usuario valida el cambio, y antes de abrir cualquier PR, el
   agente lo archiva en la misma rama: sincroniza sus *delta specs* en
   `openspec/specs/` y lo mueve a
   `openspec/changes/archive/YYYY-MM-DD-is<n>-<slug>/`, registrando el archivado
   en el último commit de la rama (`[is<n>] Archive the <slug> change`). A
   continuación, revisa los *Non-Goals* del cambio: por cada punto que deje
   trabajo pendiente útil, crea un issue de seguimiento explicando el alcance
   pendiente, enlazando el cambio archivado y manteniendo la relación con el
   *Non-Goal* original.
6. El usuario hace push y abre el PR hacia `develop/vX.Y.Z` con `Closes #<n>` en
   la descripción → el CI valida el PR (sin volver a ejecutarse tras el merge) →
   el usuario revisa el diff.
7. *Merge commit* como norma (sin *squash*): los commits por grupo aterrizan en
   la rama de desarrollo tal cual, de modo que su historial sigue reflejando las
   tareas de cada cambio, y el *merge commit* marca dónde termina el cambio. PR
   fusionado = issue cerrado (automáticamente vía `Closes`) = cambio archivado.
