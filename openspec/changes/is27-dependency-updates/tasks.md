# Tasks

## 1. Pinned OpenSpec CLI

- [x] 1.1 Crear `eng/openspec/package.json` (privado, solo `@fission-ai/openspec` con la versión exacta `2.1.1`) y generar `eng/openspec/package-lock.json`, y añadir `node_modules/` a `.gitignore`; verificar que `npm ci --prefix eng/openspec` instala la versión fijada, que `eng/openspec/node_modules/.bin/openspec validate --all --strict` pasa y que git ignora `eng/openspec/node_modules/`
- [x] 1.2 Crear `eng/check-openspec-version.sh`; verificar que termina con `0` con la CLI local alineada, con `1` y el comando de instalación cuando la CLI local es de otra versión (con una CLI simulada en el `PATH`), con `2` cuando no hay CLI, y que `shellcheck` (en Docker) no encuentra problemas
- [x] 1.3 Cambiar el *job* `specs` de `.github/workflows/ci.yml` para que instale la CLI con `npm ci` desde `eng/openspec` (con caché de npm) y valide con ese binario; verificar con `actionlint` (en Docker, ignorando solo la etiqueta `ubuntu-26.04`) y ejecutando en local los comandos del *job*
- [x] 1.4 Documentar la versión fijada de OpenSpec y el script en `AGENTS.md` y `README.md`; verificar `dotnet build Simply.slnx -warnaserror`, `dotnet test Simply.slnx` y `openspec validate --all --strict`

## 2. Dependabot

- [x] 2.1 Crear `.github/dependabot.yml` con los cuatro ecosistemas (`github-actions`, `dotnet-sdk`, `nuget` y `npm` en `/eng/openspec`), intervalo semanal, un grupo por ecosistema y `cooldown.default-days: 7`; verificar que cada directorio contiene el fichero que el ecosistema espera y que el fichero cumple el esquema de Dependabot con `check-jsonschema --builtin-schema vendor.dependabot` (ejecutado con `uvx`, con permiso del usuario)
- [x] 2.2 Documentar los PR de Dependabot en `AGENTS.md` (sin issue, sin OpenSpec ni prefijo `[is<n>]`, *merge commit* con `CI result` en verde, y los pasos locales tras un PR del SDK o de OpenSpec) y en `README.md`; verificar `dotnet format Simply.slnx --verify-no-changes` y `openspec validate --all --strict`

## 3. CI without dependency caches

- [x] 3.1 Quitar del workflow la caché de NuGet (`actions/cache`) y la de npm (`setup-node`), y explicar el motivo en un comentario del workflow y en la decisión 8 del diseño; verificar con `actionlint` (en Docker, ignorando solo la etiqueta `ubuntu-26.04`) que el workflow sigue siendo válido

## Workflow follow-up

- Hacer push y abrir el PR: el CI valida el *job* `specs` con la CLI instalada desde el *lockfile*.
- Archivar el cambio tras la validación del usuario y crear issues de seguimiento para los *Non-Goals* con trabajo pendiente.
- Después de fusionar: comprobar en la pestaña de Dependabot que lee la configuración sin errores y que sus primeros PR pasan el CI, y proponer activar las alertas y las actualizaciones de seguridad de Dependabot, aplicándolas solo con la confirmación del usuario.
