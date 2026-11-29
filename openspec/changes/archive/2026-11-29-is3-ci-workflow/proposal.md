# Proposal

## Why

El flujo de `AGENTS.md` da por hecho que el CI valida cada PR, pero hasta ahora todos los PR se han fusionado sin esa validación (punto 1.7 de la revisión inicial). Es el primer criterio del Hito 0 («El CI valida cada PR»). Conviene tenerlo antes de la Fase 1, que traerá el lector GGUF, el tokenizador y sus primeros tests de verdad.

## What Changes

- Nuevo workflow de GitHub Actions, `.github/workflows/ci.yml`. Solo se ejecuta al abrir o actualizar un PR hacia `develop/**` o `release/**`, y bajo demanda (`workflow_dispatch`); nunca con un `push`.
- El workflow comprueba en un *runner* Linux x64 lo mismo que se comprueba en local:
  - que `<Version>` coincide con el sufijo de la rama destino;
  - `dotnet format --verify-no-changes`;
  - `dotnet build -warnaserror`;
  - `dotnet test`;
  - `openspec validate --all --strict`.
- Los tests que necesitan GPU o modelos se marcan con los *traits* `Category=RequiresGpu` y `Category=RequiresModel`, y el CI los excluye, porque los *runners* no tienen ni lo uno ni lo otro.
- Los tests se ejecutan dos veces: con las instrucciones SIMD del *runner* y con AVX2 desactivado. Así se garantiza que el motor sigue siendo correcto en cualquier CPU x64, tal como pide compilar desde el código en cualquier máquina.
- Un último *job* resume el resultado en un solo check, que una regla de la rama podrá exigir antes de fusionar.
- Un script en `eng/` hace la comprobación de versión, para poder ejecutarla también en local.

## Capabilities

### New Capabilities

- `continuous-integration`: cuándo se ejecuta el CI, qué comprueba, qué tests excluye y cómo informa del resultado.

### Modified Capabilities

Ninguna.

## Impact

- **Ficheros nuevos:** `.github/workflows/ci.yml` y `eng/check-version.sh`.
- **Documentación:**
  - `AGENTS.md`: convención de *traits* y descripción del CI.
  - `README.md`: el CI pasa de «planned» a real, y se describe cómo reproducirlo en local.
  - Hoja de ruta: Fase 0.
  - Revisión inicial: lista de acciones, punto 1.7.
- **Sin cambios en el código del motor** ni en sus dependencias. El workflow usa acciones oficiales de GitHub (`actions/checkout`, `actions/setup-dotnet`, `actions/setup-node`, `actions/cache`, `actions/upload-artifact`) y la CLI de OpenSpec con su versión fijada.
- **GitHub:** después del primer PR en verde, y con tu confirmación, una regla del repositorio puede exigir el check del CI para fusionar en `develop/**` y `release/**`.
