# continuous-integration Specification

## Purpose

Define la integración continua del repositorio: cuándo se ejecuta, qué comprueba en cada pull request y cómo informa del resultado, para que nada llegue a una rama de desarrollo o de versión sin pasar las mismas comprobaciones que en local.

## Requirements

### Requirement: Runs on pull requests and on demand only
El CI SHALL ejecutarse al abrir o actualizar un pull request hacia una rama `develop/**` o `release/**`, y bajo demanda. MUST NOT ejecutarse por un `push`, incluido el que produce la fusión de un pull request.

#### Scenario: Pull request towards a development branch
- **WHEN** se abre o se actualiza un pull request hacia `develop/v1.0.0`
- **THEN** el CI se ejecuta sobre el código del pull request

#### Scenario: Merge into a development branch
- **WHEN** se fusiona un pull request en `develop/v1.0.0`
- **THEN** el CI no vuelve a ejecutarse

#### Scenario: Manual run
- **WHEN** se lanza el CI a mano sobre una rama
- **THEN** el CI se ejecuta sobre esa rama

### Requirement: Version matches the target branch
El CI SHALL fallar si `Version` en `Directory.Build.props` no coincide con el sufijo `vX.Y.Z` de la rama destino (`develop/vX.Y.Z` o `release/vX.Y.Z`). En una ejecución manual sobre una rama sin ese formato, la comprobación SHALL omitirse e indicarlo.

#### Scenario: Matching version
- **WHEN** un pull request hacia `develop/v1.0.0` tiene `Version` igual a `1.0.0`
- **THEN** la comprobación de versión pasa

#### Scenario: Mismatched version
- **WHEN** un pull request hacia `develop/v1.1.0` tiene `Version` igual a `1.0.0`
- **THEN** el CI falla e indica la versión esperada y la encontrada

#### Scenario: Same check locally
- **WHEN** se ejecuta `eng/check-version.sh develop/v1.0.0` en la raíz del repositorio
- **THEN** el script aplica la misma comprobación que el CI y termina con código de salida `0` si coincide y distinto de `0` si no

### Requirement: Same checks as a local build
El CI SHALL comprobar, en Linux x64 y con el SDK que fija `global.json`, el formato (`dotnet format --verify-no-changes`), la compilación sin avisos (`dotnet build -warnaserror`), los tests (`dotnet test`) y las specs (`openspec validate --all --strict`). Si cualquiera de esas comprobaciones falla, el CI MUST fallar.

#### Scenario: Formatting error
- **WHEN** un pull request incluye código que `dotnet format` reformatearía
- **THEN** el CI falla en la comprobación de formato

#### Scenario: Compiler warning
- **WHEN** un pull request introduce un aviso de compilación
- **THEN** el CI falla en la compilación

#### Scenario: Failing test
- **WHEN** un pull request rompe un test
- **THEN** el CI falla en los tests

#### Scenario: Invalid spec
- **WHEN** un pull request deja una spec o un cambio de OpenSpec que no supera la validación estricta
- **THEN** el CI falla en la validación de specs

### Requirement: Tests that need a GPU or a model are excluded
Los tests que necesitan una GPU de NVIDIA SHALL marcarse con el *trait* `Category=RequiresGpu`, y los que necesitan un modelo descargado, con `Category=RequiresModel`. El CI MUST excluir ambos, porque sus *runners* no tienen GPU ni modelos.

#### Scenario: GPU test in a pull request
- **WHEN** un test marcado con `Category=RequiresGpu` forma parte de un pull request
- **THEN** el CI no lo ejecuta y el resto de tests se ejecuta con normalidad

### Requirement: Tests also run without AVX2
El CI SHALL ejecutar los tests dos veces: con las instrucciones SIMD del *runner* y con AVX2 desactivado (`DOTNET_EnableAVX2=0`). Así comprueba que el código sigue siendo correcto en una CPU x64 sin AVX2.

#### Scenario: Intrinsic used without a fallback
- **WHEN** un pull request usa una instrucción de AVX2 sin comprobar antes que la CPU la admite
- **THEN** la ejecución con AVX2 desactivado falla

### Requirement: Single result and test reports
El CI SHALL resumir su resultado en un único check que solo pasa si pasan todas las comprobaciones, y SHALL conservar los informes de los tests de cada ejecución como artefactos descargables.

#### Scenario: One check fails
- **WHEN** falla cualquiera de las comprobaciones del CI
- **THEN** el check de resumen falla

#### Scenario: Reading the test reports
- **WHEN** termina la ejecución de los tests, haya fallado o no
- **THEN** los informes de los tests de cada configuración SIMD pueden descargarse desde la ejecución del CI
