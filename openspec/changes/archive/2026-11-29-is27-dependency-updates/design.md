# Design

## Context

Ver `proposal.md` (*Why*). Punto de partida:

- `.github/workflows/ci.yml` referencia cinco acciones oficiales por versión mayor (`actions/checkout@v7`…).
- El *job* `specs` ejecuta `npx --yes @fission-ai/openspec@2.1.1`: la versión está escrita en el comando.
- `global.json` fija el SDK 10.0.404 con `rollForward: latestFeature`. `Directory.Packages.props` fija tres paquetes (`BenchmarkDotNet`, `System.CommandLine` y `xunit.v3`), y `dotnet-tools.json` está vacío.
- La regla «Require CI» exige `CI result` en `develop/**` y `release/**`, con excepción para el administrador.

Datos comprobados antes de diseñar:

- **Dependabot** admite los ecosistemas `github-actions`, `dotnet-sdk` (para `global.json`, desde .NET Core 3.1), `nuget` y `npm` (referencia de opciones de Dependabot, en el repositorio `github/docs`).
- **Opciones de Dependabot:**
  - `cooldown` retrasa las actualizaciones de versión, pero no las de seguridad. Si no se configura, aplica 3 días.
  - `groups` junta las actualizaciones de un ecosistema en un PR.
  - `commit-message.prefix` añade dos puntos detrás si el prefijo acaba en letra, número, paréntesis o corchete.
- **Las alertas de Dependabot no se crean para acciones fijadas por SHA**, solo para las que usan versiones semánticas (guía de uso seguro de GitHub Actions, en `github/docs`).
- **En el repositorio:** las alertas de vulnerabilidades y las actualizaciones de seguridad de Dependabot están desactivadas, y el escaneo de secretos con protección en el *push* está activado.
- **Auditoría de NuGet:** en este SDK, `NuGetAudit` está activo con `NuGetAuditMode=all` (también los paquetes transitivos) y `NuGetAuditLevel=low`. Con el `TreatWarningsAsErrors` de `Directory.Build.props`, restaurar un proyecto que referencia `System.Text.Json` 8.0.0 falla con `error NU1903` (dos avisos de gravedad alta). La protección ante paquetes vulnerables ya existe, en local y en el CI.

## Goals / Non-Goals

**Goals:**

- Recibir, sin esfuerzo, propuestas de actualización de todo lo que fija el repositorio, validadas por el CI antes de fusionar.
- Que la versión de la CLI de OpenSpec tenga un único sitio, visible para Dependabot, y una forma sencilla de alinear la CLI local.
- Dejar escrita la decisión sobre fijar las acciones por SHA.

**Non-Goals:**

- **Fusión automática de los PR de Dependabot.** Exigiría un workflow con permisos de escritura y quitaría la revisión. Con pocos PR a la semana, fusionarlos a mano cuesta poco.
- **Renovate u otras herramientas.** Dependabot viene integrado en GitHub, cubre los cuatro ecosistemas y no necesita instalar nada.
- **Regenerar en el CI los ficheros de las herramientas de IA** (`.agents/`…) al actualizar OpenSpec. Son configuración local que git ignora.
- **Actualizar `.NET` fuera de lo que fija `global.json`** (imágenes de contenedor, *runtimes* de los ejemplos de `docs/ejemplos`).

## Decisions

### 1. Dependabot con cuatro ecosistemas

`.github/dependabot.yml`, versión 2:

| Ecosistema | Directorio | Qué actualiza |
|---|---|---|
| `github-actions` | `/` | Las acciones de `.github/workflows/` |
| `dotnet-sdk` | `/` | `sdk.version` de `global.json` |
| `nuget` | `/` | `Directory.Packages.props` (con *Central Package Management*) y `dotnet-tools.json` |
| `npm` | `/eng/openspec` | La CLI de OpenSpec que usa el CI |

- Todas con `schedule.interval: weekly`. Los PR van a la rama por defecto, así que siguen a `develop/vX.Y.Z` cuando cambie la versión.
- Un grupo por ecosistema (`patterns: ["*"]`) para recibir un PR por ecosistema y semana.
- **Alternativa descartada:** un solo grupo para todos los ecosistemas (`multi-ecosystem-groups`). Daría un único PR semanal, pero un cambio que rompe algo bloquearía todo lo demás. Además, el SDK y OpenSpec piden un paso local distinto, y conviene verlos por separado.
- Se mantienen los mensajes por defecto («Bump the nuget group…»). Estos PR no siguen el formato `[is<n>]`, porque no pertenecen a un issue; `AGENTS.md` lo indicará.

### 2. Siete días de espera

`cooldown.default-days: 7` en todos los ecosistemas.

- **Por qué.** Una versión comprometida o defectuosa suele detectarse y retirarse en días. Esperar una semana reduce el riesgo de traer una versión maliciosa, y en un proyecto de aprendizaje no cuesta nada.
- **Lo que no cambia.** Las actualizaciones de seguridad no esperan.

### 3. La versión de OpenSpec, en `eng/openspec/`

- `eng/openspec/package.json` es privado y declara solo `@fission-ai/openspec` con la versión exacta (`2.1.1`). `package-lock.json` guarda la integridad del paquete y de sus dependencias. `eng/` ya está pensado para scripts y *lockfiles*, según `AGENTS.md`.
- **El *job* `specs` del CI:**
  - `actions/setup-node`, sin caché (ver la decisión 8);
  - `npm ci --prefix eng/openspec`, que falla si el *lockfile* no cuadra con `package.json`;
  - `eng/openspec/node_modules/.bin/openspec validate --all --strict`.
- `.gitignore` añade `node_modules/`.
- **`eng/check-openspec-version.sh`** compara `openspec --version` (la CLI global que usan tú y las herramientas de IA) con la versión de `package.json`, que lee con `node`.
  - Si no coinciden, muestra las dos y el comando para alinearlas: `npm install -g @fission-ai/openspec@<versión>` seguido de `openspec update`. Termina con 1.
  - Si falta la CLI, termina con 2.
- **Alternativa descartada:** dejar la versión en el comando del workflow. Dependabot no la vería, y la regla de actualizarla a la vez que la local dependería de acordarse.

### 4. Acciones por etiqueta de versión mayor, sin SHA

Se mantiene `@vN`.

- **Por qué no fijar por SHA.** El SHA protege si alguien mueve una etiqueta a código malicioso. Pero las alertas de Dependabot no cubren las acciones fijadas por SHA (comprobado en la documentación). El workflow tiene permiso solo de lectura y no usa secretos, y solo usa acciones del propietario `actions`.
- **Qué hará Dependabot.** Propondrá las versiones mayores nuevas (`@v8`). Las menores ya llegan solas con la etiqueta.
- **Cuándo reconsiderarlo.** Si el workflow llega a usar secretos o acciones de terceros.

### 5. PR de Dependabot en el flujo del proyecto

`AGENTS.md` describirá estos PR:

- **Formato:** no llevan issue, cambio de OpenSpec ni el prefijo `[is<n>]`.
- **Fusión:** se fusionan con *merge commit* cuando `CI result` pasa.
- **Pasos locales según el ecosistema:**
  - Un PR del SDK obliga a instalar el SDK nuevo antes de seguir trabajando, porque `global.json` exige como mínimo esa versión.
  - Un PR de OpenSpec obliga a ejecutar `eng/check-openspec-version.sh`, actualizar la CLI global y ejecutar `openspec update`.

### 6. Alertas y actualizaciones de seguridad, con tu confirmación

Las alertas de vulnerabilidades y las actualizaciones de seguridad de Dependabot son ajustes del repositorio, no del fichero. Hoy están desactivadas. Se propondrá activarlas con:

```bash
gh api -X PUT repos/madialeva/simply/vulnerability-alerts
gh api -X PUT repos/madialeva/simply/automated-security-fixes
```

Se aplicarán solo si confirmas, igual que se hizo con la regla de rama. Complementan a `NuGetAudit`. La auditoría rompe la compilación cuando aparece una vulnerabilidad, y las actualizaciones de seguridad proponen el arreglo.

### 7. Cómo se valida

- **Antes de fusionar:**
  - `actionlint` revisa el workflow modificado.
  - `npm ci` y la validación se ejecutan en local con el *lockfile*.
  - El script se prueba con la CLI alineada y con una versión distinta.
  - `dependabot.yml` se valida contra su esquema de SchemaStore con `check-jsonschema` (ejecutado con `uvx`, con tu permiso). El esquema es estricto y está al día: acepta `dotnet-sdk` y `cooldown`, y rechaza un ecosistema inventado y una opción mal escrita (comprobado).
- **Después de fusionar:** Dependabot solo lee la configuración de la rama por defecto, así que su primera ejecución y sus primeros PR se comprueban tras la fusión, en la pestaña de Dependabot del grafo de dependencias.

### 8. Sin cachés de dependencias en el CI

- **Lo que mostró el PR #28 (comprobado).** El PR #24 había guardado una caché de NuGet con la misma clave, pero el PR #28 no la encontró. GitHub solo deja restaurar las cachés de la rama del PR y de su rama destino. Como el CI nunca se ejecuta en `develop/**`, ninguna caché se comparte entre PR: solo sirven cuando se suben más commits al mismo PR.
- **Lo que costaban.** Sin caché, la restauración de NuGet tarda 5 s y `npm ci`, 1 s. Guardarlas costaba unos 2 s por *job* y 104 MB por PR.
- **Decisión.** Se quitan las dos: la de NuGet (`actions/cache`) y la de npm (`setup-node`). El CI queda más simple y Dependabot vigila una acción menos. Un comentario en el workflow explica el motivo.
- **Alternativa descartada.** Un workflow programado en `develop` que solo llenara la caché. Añadiría otro disparador para ahorrar segundos.

## Risks / Trade-offs

- [La configuración de Dependabot no se puede ejecutar antes de fusionar] → Se valida contra el esquema, y tras la fusión se revisa el registro de Dependabot. Si hay un error, se corrige en un PR pequeño.
- [La documentación de Dependabot no dice si el ecosistema `nuget` reconoce las soluciones `.slnx` al buscar los proyectos (*sin verificar*)] → Se comprueba en su primera ejecución. Si no encuentra los proyectos, se listan sus directorios con `directories`.
- [Un PR del SDK obliga a instalar el SDK nuevo en local, por `rollForward: latestFeature`] → Es el precio de fijar el SDK. `AGENTS.md` lo indicará, y el PR deja claro qué versión instalar.
- [La CLI global de OpenSpec puede quedarse atrás del CI sin que nadie lo note] → `eng/check-openspec-version.sh` lo detecta, y `AGENTS.md` pide ejecutarlo tras fusionar un PR de OpenSpec.
- [`BenchmarkDotNet` está en la serie 0.x, donde Dependabot trata un salto de 0.15 a 0.16 como menor aunque pueda romper la API] → Va en el PR agrupado de NuGet, y el CI lo valida. Si rompe, se aplaza con `ignore` o se adapta el código en un cambio aparte.
- [Hasta cuatro PR por semana] → Suelen ser menos, porque solo llegan si hay versiones nuevas con 7 días. Si resultan demasiados, se pasa a `interval: monthly`.
