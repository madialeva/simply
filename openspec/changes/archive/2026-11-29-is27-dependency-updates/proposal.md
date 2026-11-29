# Proposal

## Why

El CI depende de piezas que envejecen solas: las acciones de GitHub, el SDK de `global.json`, los paquetes NuGet y la CLI de OpenSpec que fija el workflow. Si nadie las actualiza, un día una acción deja de funcionar o una versión arrastra una vulnerabilidad. La CLI de OpenSpec, además, vive en una línea del workflow que ninguna herramienta vigila. Es lo último que falta para cerrar la infraestructura de CI de la Fase 0 (#27).

## What Changes

- Nuevo `.github/dependabot.yml` con actualizaciones de versión semanales para cuatro ecosistemas: las acciones de GitHub, el SDK de .NET de `global.json`, los paquetes NuGet de `Directory.Packages.props` y la CLI de OpenSpec. Cada ecosistema agrupa sus actualizaciones en un solo PR, y una versión nueva espera 7 días antes de proponerse.
- La versión de la CLI de OpenSpec pasa del comando del workflow a `eng/openspec/package.json`, con su `package-lock.json`. El CI la instala desde ahí con `npm ci`, así que Dependabot la ve.
- Nuevo `eng/check-openspec-version.sh`, que compara la CLI instalada en local con la fijada y, si no coinciden, indica cómo actualizarla.
- Decisión sobre las acciones: siguen referenciadas por versión mayor (`@v7`), sin fijar SHA. Las alertas de Dependabot no cubren las acciones fijadas por SHA, y el workflow no maneja secretos.
- `AGENTS.md` define cómo se tratan los PR de Dependabot. No llevan issue ni cambio de OpenSpec, se fusionan con *merge commit* cuando pasa el CI, y algunos piden un paso local: instalar el SDK nuevo o actualizar la CLI de OpenSpec.

## Capabilities

### New Capabilities

- `dependency-updates`: cómo se mantienen al día y se vigilan las dependencias del repositorio (acciones, SDK, paquetes NuGet y la CLI de OpenSpec), y qué pasa cuando una tiene una vulnerabilidad conocida.

### Modified Capabilities

Ninguna. El CI sigue comprobando lo mismo; solo cambia de dónde obtiene la versión de OpenSpec, que es un detalle de implementación.

## Impact

- **Ficheros nuevos:** `.github/dependabot.yml`, `eng/openspec/package.json`, `eng/openspec/package-lock.json` y `eng/check-openspec-version.sh`.
- **Ficheros modificados:** `.github/workflows/ci.yml` (*job* `specs`) y `.gitignore` (`node_modules/`).
- **Documentación:** `AGENTS.md` (PR de Dependabot y versión de OpenSpec) y `README.md`.
- **GitHub:** tras fusionar, y con tu confirmación, conviene activar las alertas y las actualizaciones de seguridad de Dependabot, que hoy están desactivadas. Dependabot solo lee la configuración de la rama por defecto, así que su primera ejecución se comprobará después de fusionar.
- **Sin cambios en el código del motor.**
