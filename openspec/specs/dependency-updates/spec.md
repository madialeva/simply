# dependency-updates Specification

## Purpose

Define cómo se mantienen al día las dependencias del repositorio (las acciones de GitHub, el SDK de .NET, los paquetes NuGet y la CLI de OpenSpec) y qué ocurre cuando una tiene una vulnerabilidad conocida, para que el CI no se rompa por envejecimiento ni arrastre versiones inseguras.

## Requirements

### Requirement: Weekly update pull requests per ecosystem
El repositorio SHALL recibir cada semana, hacia su rama por defecto, propuestas de actualización para las acciones de GitHub de los workflows, el SDK de `global.json`, los paquetes NuGet de `Directory.Packages.props` y la CLI de OpenSpec que usa el CI. Las actualizaciones de cada ecosistema SHALL llegar agrupadas en un único pull request.

#### Scenario: Several NuGet updates in the same week
- **WHEN** en una semana aparecen versiones nuevas de dos paquetes NuGet de `Directory.Packages.props`
- **THEN** llega un único pull request hacia la rama por defecto que actualiza los dos

#### Scenario: Update validated by CI
- **WHEN** llega un pull request de actualización de dependencias
- **THEN** el CI lo valida como cualquier otro, y la regla de rama exige que pase antes de fusionarlo

### Requirement: No automatic .NET major version updates
Las actualizaciones automáticas MUST NOT proponer una versión mayor nueva de .NET, ni del SDK de `global.json` ni de los paquetes NuGet que siguen la numeración de .NET: ese salto lo decide explícitamente el proyecto. Las versiones nuevas dentro de la versión mayor fijada SHALL seguir proponiéndose.

#### Scenario: New .NET major SDK
- **WHEN** se publica el SDK 11.0.100 y `global.json` fija el 10.0.404
- **THEN** no llega ninguna propuesta para pasar a 11.0.100

#### Scenario: New SDK within .NET 10
- **WHEN** se publica un SDK 10.0.x posterior al que fija `global.json`
- **THEN** llega una propuesta para actualizarlo, tras la espera de 7 días

### Requirement: Cooldown before proposing a new version
Una versión nueva SHALL proponerse como actualización solo cuando lleve publicada al menos 7 días, salvo que corrija una vulnerabilidad.

#### Scenario: Freshly published version
- **WHEN** un paquete publica una versión nueva hace 2 días
- **THEN** todavía no se propone su actualización

### Requirement: Single pinned OpenSpec CLI version
La versión de la CLI de OpenSpec que usa el CI SHALL fijarse en un único fichero del repositorio, con integridad verificada, que las actualizaciones automáticas puedan leer y modificar. El repositorio SHALL ofrecer una comprobación local que compare la CLI instalada con la fijada.

#### Scenario: CI uses the pinned version
- **WHEN** el CI valida las specs
- **THEN** instala exactamente la versión fijada y comprueba la integridad del paquete descargado

#### Scenario: Local CLI out of step
- **WHEN** se ejecuta `eng/check-openspec-version.sh` con una CLI local distinta de la fijada
- **THEN** el script muestra las dos versiones y el comando para instalar la fijada, y termina con un código de salida distinto de `0`

#### Scenario: Local CLI in step
- **WHEN** se ejecuta `eng/check-openspec-version.sh` con la CLI local igual a la fijada
- **THEN** el script lo confirma y termina con código de salida `0`

### Requirement: Actions referenced by release tags
Los workflows SHALL referenciar las acciones por su etiqueta de versión mayor y MUST NOT fijarlas por SHA mientras no manejen secretos, para que las alertas de vulnerabilidades cubran esas acciones.

#### Scenario: Reading the workflow
- **WHEN** se inspeccionan los `uses:` de `.github/workflows/`
- **THEN** cada acción se referencia como `propietario/accion@vN`

### Requirement: Known-vulnerable NuGet packages break the build
La restauración de paquetes MUST fallar si un paquete NuGet, directo o transitivo, tiene una vulnerabilidad conocida de cualquier gravedad, tanto en local como en el CI.

#### Scenario: Vulnerable package added
- **WHEN** un proyecto referencia `System.Text.Json` 8.0.0, con vulnerabilidades de gravedad alta publicadas
- **THEN** `dotnet restore Simply.slnx` falla con el error `NU1903` y enlaza los avisos de seguridad
