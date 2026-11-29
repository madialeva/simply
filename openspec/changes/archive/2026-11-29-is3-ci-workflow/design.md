# Design

## Context

Ver `proposal.md` (*Why*). Punto de partida:

- No existe `.github/`. Las comprobaciones se hacen a mano en local: `dotnet format`, `dotnet build -warnaserror`, `dotnet test` (sobre Microsoft.Testing.Platform, que `global.json` selecciona) y `openspec validate --all --strict`.
- `global.json` fija el SDK 10.0.404, y `Directory.Build.props`, `Version` 1.0.0, que debe coincidir con la rama `develop/v1.0.0`.
- Hay dos proyectos de tests, `Simply.Core.Tests` y `Simply.Cli.Tests`, con 19 tests. Ninguno necesita todavía GPU ni modelos.
- El repositorio es público, sin reglas de rama y con `develop/v1.0.0` como rama por defecto.

Datos comprobados en la máquina de desarrollo antes de diseñar:

- `dotnet msbuild src/Simply.Core -getProperty:Version` devuelve `1.0.0`.
- `dotnet test Simply.slnx --filter-not-trait "Category=RequiresGpu" --filter-not-trait "Category=RequiresModel" --report-xunit-trx --results-directory artifacts/test-results` pasa los 19 tests y deja un informe TRX por proyecto.
- Con `DOTNET_EnableAVX2=0`, los 19 tests también pasan.
- `ubuntu-latest` apunta hoy a Ubuntu 26.04 (README de `actions/runner-images`).
- Últimas versiones mayores de las acciones: `actions/checkout` v7, `actions/setup-dotnet` v6, `actions/setup-node` v7, `actions/cache` v6 y `actions/upload-artifact` v7.
- La CLI de OpenSpec instalada es la 2.1.1, y valida las tres specs. Necesita Node 22.20 o posterior, y su telemetría se desactiva con `OPENSPEC_TELEMETRY=0`.

## Goals / Non-Goals

**Goals:**

- Que cada PR pase exactamente las comprobaciones que se hacen en local, y que cualquiera de ellas pueda reproducirse con los mismos comandos.
- Dar una respuesta rápida, en pocos minutos, con *jobs* en paralelo.
- Ofrecer un único check que una regla de rama pueda exigir.

**Non-Goals:**

- **Ejecutar en el CI los tests `RequiresGpu` y `RequiresModel`.** Haría falta un *runner* propio con GPU y modelos. En un repositorio público, ese *runner* ejecutaría código de PR ajenos en la máquina de desarrollo. De momento se ejecutan en local.
- **Compilar kernels CUDA en el CI.** Aún no hay ficheros `.cu`. Cuando lleguen, en la Fase 3, podrán compilarse sin GPU en un contenedor con el toolkit de CUDA.
- **Ejecutar benchmarks en el CI.** Los *runners* compartidos dan cifras con demasiado ruido.
- **Publicar versiones o binarios.** Simply se compila desde el código.
- **Actualizar dependencias automáticamente** (Dependabot) ni fijar las acciones por SHA.
- **Crear la regla de rama.** Se hará a mano, con tu confirmación, después del primer PR en verde (ver la decisión 8).

## Decisions

### 1. Cuándo se ejecuta

- `on: pull_request` hacia `develop/**` y `release/**`, y `workflow_dispatch`. Sin `push`, como fija `AGENTS.md`: tras la fusión no vuelve a ejecutarse.
- `pull_request` ejecuta el workflow de la rama del PR. Por eso el PR de este cambio será la primera prueba real del CI.
- `permissions: contents: read`: el workflow no escribe en el repositorio ni usa secretos, así que los PR desde forks no pueden abusar de él.
- `concurrency` por PR con `cancel-in-progress`: un *push* nuevo cancela la ejecución anterior del mismo PR.

### 2. Entorno

- **Runner `ubuntu-26.04`, fijado.** Es el mismo que `ubuntu-latest` hoy, pero fijarlo evita que un cambio de imagen altere el CI sin un commit que lo explique.
- **SDK de `global.json`,** con `actions/setup-dotnet` y `global-json-file: global.json`. Una sola fuente de verdad para el SDK, en local y en el CI.
- **Variables de entorno:**
  - `DOTNET_NOLOGO=1`.
  - Telemetría desactivada: `DOTNET_CLI_TELEMETRY_OPTOUT=1`, `TESTINGPLATFORM_TELEMETRY_OPTOUT=1` y `OPENSPEC_TELEMETRY=0`.
- **Caché de NuGet con `actions/cache`** sobre `~/.nuget/packages`, con una clave que depende de `global.json`, `Directory.Packages.props` y los `.csproj`. La caché integrada de `setup-dotnet` exige `packages.lock.json`, y adoptar *lock files* sería otra decisión. En la primera ejecución (PR #24), los tres *jobs* compartían clave y solo uno guardó la caché, de 104 MB. Los otros avisaron de que no podían reservarla, sin fallar (comprobado).

### 3. Jobs

| Job | Qué hace |
|---|---|
| `checks` | Versión (`eng/check-version.sh`), formato y compilación con `-warnaserror` |
| `test` | Tests con filtros de *traits* e informe TRX, en una matriz de dos configuraciones SIMD |
| `specs` | Node 24 y `npx --yes @fission-ai/openspec@2.1.1 validate --all --strict` |
| `result` (nombre del check: `CI result`) | Depende de los tres anteriores, se ejecuta siempre (`if: always()`) y falla si alguno no terminó en `success` |

- Los tres primeros corren en paralelo. Cada uno restaura por su cuenta, a cambio de dar antes el primer resultado.
- `test` compila de nuevo (en Debug, como en local). Así cada *job* puede leerse por separado.
- **Por qué un *job* de resumen.** Los nombres de los *jobs* de una matriz cambian si cambia la matriz (`test (native)`, `test (no-avx2)`). Una regla de rama que exija un único check estable no tiene que tocarse cuando cambien los *jobs*.

### 4. Comprobación de versión en `eng/check-version.sh`

- Recibe la rama destino. El workflow le pasa `github.base_ref` en un PR y `github.ref_name` en una ejecución manual.
- Lee la versión con `dotnet msbuild src/Simply.Core -getProperty:Version`, en lugar de analizar el XML a mano. Así respeta cualquier forma en que MSBuild llegue a calcularla.
- Con una rama `develop/vX.Y.Z` o `release/vX.Y.Z`, exige igualdad y, si falla, muestra la versión esperada y la encontrada. Con cualquier otra rama, solo posible en una ejecución manual, informa de que omite la comprobación y termina con 0.
- Al ser un script, la comprobación se puede ejecutar en local y probarse con varias ramas antes de confiar en el CI.

### 5. *Traits* para los tests que necesitan GPU o modelos

- **Convención:** `[Trait("Category", "RequiresGpu")]` y `[Trait("Category", "RequiresModel")]`, que el CI excluye con `--filter-not-trait` (comprobado en #10 con *traits* de prueba).
- **Alternativa descartada por ahora:** atributos propios (`[RequiresGpu]`) que implementen `ITraitAttribute` de xUnit v3. Dejan el código más limpio, pero exigen un proyecto de utilidades compartido por los dos proyectos de tests. Puede hacerse cuando haya tests que los usen.
- **Código de salida 8.** Si un proyecto se queda sin tests tras el filtro, Microsoft.Testing.Platform termina con 8 y `dotnet test` falla (comprobado en #10).
  - Hoy no pasa: los dos proyectos tienen tests que no necesitan nada.
  - No se añade `--ignore-exit-code 8` porque ocultaría un proyecto vacío por error. Se añadirá cuando exista un proyecto con solo tests de GPU, como ya advierte la hoja de ruta.

### 6. Tests con y sin AVX2

Matriz `simd: [native, no-avx2]` con `DOTNET_EnableAVX2` en `1` o `0`. El valor `1` es el que ya usa el *runtime* por defecto, así que el *job* `native` se comporta como sin la variable.

- **Por qué.** Las APIs `Vector256` siguen funcionando sin AVX2, emuladas por software. Pero una llamada directa a `Avx2.*` o `Fma.*` sin comprobar antes `IsSupported` lanza `PlatformNotSupportedException` (*sin verificar*: es el contrato documentado de los intrínsecos). La ejecución sin AVX2 detecta ese error antes de que llegue a una máquina que no tenga AVX2. Encaja con el principio de compilar desde el código en cualquier máquina (#20).
- **La CPU del *runner*.** Tiene AVX-512, que la máquina de desarrollo no tiene. En el PR #24 fue un Intel Xeon Platinum 8573C con 4 procesadores lógicos y `avx2 avx512f f16c fma` (comprobado). Con AVX-512, `TensorPrimitives` podría elegir otra ruta y sumar en otro orden. Por eso cada *job* de tests imprime las capacidades SIMD de la CPU (`avx2`, `fma`, `avx512f` en `/proc/cpuinfo`) antes de ejecutar. Además, los tests numéricos usan tolerancias, como manda la estrategia de pruebas de la hoja de ruta.

### 7. Informes de tests

- `--report-xunit-trx --results-directory artifacts/test-results` (comprobado en local).
- `actions/upload-artifact` sube los informes con `if: always()`, un artefacto por configuración SIMD, y los conserva 14 días.

### 8. Regla de rama, después del primer PR en verde

Una regla del repositorio (*ruleset*) sobre `develop/**` y `release/**` que exija el check `CI result` antes de fusionar. No forma parte de las tareas: es una configuración de GitHub que cambia cómo fusionas. Se propondrá con el comando exacto cuando el PR de este cambio haya pasado, para que el check ya exista.

### 9. Acciones fijadas por versión mayor

Se usan las etiquetas `@v7`, `@v6`… de las acciones oficiales de GitHub, sin fijar SHA.

- **Por qué basta.** El workflow no maneja secretos y solo tiene permiso de lectura, así que el riesgo de una etiqueta manipulada es bajo.
- **Ventaja.** Las versiones menores llegan solas.
- **Cuándo revisarlo.** Si un día el workflow usa secretos, conviene fijar SHA.

## Risks / Trade-offs

- [No se puede ejecutar el workflow en local antes de subirlo] → Mitigaciones:
  - `actionlint` (en Docker) revisa la sintaxis y las expresiones, y pasa `shellcheck` a los pasos `run`. La versión 1.7.12 aún no conoce la etiqueta `ubuntu-26.04`, así que ese aviso se ignora: `docker run --rm -v "$PWD:/repo:ro" --workdir /repo docker.io/rhysd/actionlint:latest -ignore 'label "ubuntu-26\.04" is unknown'` (comprobado sin más avisos).
  - Cada paso se ejecuta antes en local con los mismos comandos.
  - El PR de este cambio ejecuta el workflow de verdad.
- [La imagen `ubuntu-26.04` se retirará algún día y las acciones cambiarán de versión mayor] → GitHub avisa en los registros de ejecución. Se actualiza la etiqueta en un commit.
- [La versión de OpenSpec del CI (2.1.1) puede quedarse atrás respecto a la local] → `AGENTS.md` indicará que se actualizan juntas.
- [Dos ejecuciones de tests y tres restauraciones alargan el CI] → Con 19 tests, el coste lo marcan la restauración y la compilación, que la caché reduce. Se revisará si los tests crecen mucho.
- [La configuración de la máquina de desarrollo, AVX2 sin AVX-512, no se reproduce en el CI: el *runner* tiene AVX-512, y `no-avx2` desactiva las dos] → Se cubre al ejecutar los tests en local. Si alguna vez los resultados difieren entre las dos máquinas, se puede añadir una tercera configuración que solo desactive AVX-512.
- [Los tests `RequiresGpu` y `RequiresModel` solo se ejecutan en local] → `AGENTS.md` recordará ejecutarlos en local antes de fusionar cambios que los toquen.
