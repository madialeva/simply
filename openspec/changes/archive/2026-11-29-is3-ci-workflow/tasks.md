# Tasks

## 1. Version check script

- [x] 1.1 Crear `eng/check-version.sh` (bash, ejecutable), que lee `Version` con `dotnet msbuild src/Simply.Core -getProperty:Version` y la compara con el sufijo de la rama recibida, y quitar `eng/.gitkeep`; verificar que termina con `0` para `develop/v1.0.0` y `release/v1.0.0`, con un código distinto de `0` y las dos versiones en el mensaje para `develop/v1.1.0`, y con `0` y un aviso de omisión para `change/is3-ci-workflow`
- [x] 1.2 Documentar el script en `AGENTS.md` (regla de versión y rama) y en `README.md` (comprobaciones locales); verificar `dotnet build Simply.slnx -warnaserror` y `dotnet test Simply.slnx`

## 2. CI workflow

- [x] 2.1 Crear `.github/workflows/ci.yml` según el diseño (disparadores, permisos, concurrencia, entorno, caché de NuGet y los *jobs* `checks`, `test` con la matriz `native`/`no-avx2`, `specs` y `result`); verificar que `actionlint`, ejecutado con Docker, no encuentra problemas
- [x] 2.2 Ejecutar en local los comandos de cada *job* tal como los escribe el workflow (versión, formato, compilación, tests con filtros e informe TRX en las dos configuraciones SIMD, y `npx --yes @fission-ai/openspec@2.1.1 validate --all --strict`); verificar que todos terminan con `0`
- [x] 2.3 Documentar el CI: `AGENTS.md` (convención de *traits* `Category=RequiresGpu`/`Category=RequiresModel`, ejecutarlos en local antes de fusionar, y la versión de OpenSpec del workflow, que se actualiza a la vez que la local), `README.md` (GitHub Actions en el stack y cómo se valida un PR) y la hoja de ruta (Fase 0, punto 1); verificar `dotnet format Simply.slnx --verify-no-changes` y `openspec validate --all --strict`

## 3. Initial review bookkeeping

- [x] 3.1 Marcar como hecho el punto 1.7 (CI) en la lista de acciones de `docs/revision-inicial.md`, con el commit del grupo 2, y añadir la nota de seguimiento en la cabecera; verificar que los enlaces del documento resuelven

## Workflow follow-up

- Hacer push y abrir el PR: su ejecución es la primera prueba real del CI. Revisar los cuatro *jobs* y el check `CI result`.
- Con el PR en verde, proponer la regla de rama que exige `CI result` en `develop/**` y `release/**`, y aplicarla solo con la confirmación del usuario.
- Archivar el cambio tras la validación del usuario y crear issues de seguimiento para los *Non-Goals* con trabajo pendiente: tests de GPU y modelos fuera de los *runners* compartidos, y compilación de los kernels CUDA en el CI (Fase 3).
