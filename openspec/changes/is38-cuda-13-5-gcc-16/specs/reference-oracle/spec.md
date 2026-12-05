## MODIFIED Requirements

### Requirement: Pinned compiler
Las dos variantes SHALL compilarse con el mismo GCC, de la versión mayor que se fija junto a la versión de llama.cpp (GCC 16), y ese GCC MUST ser también el compilador anfitrión de `nvcc`. El script MUST fallar sin compilar si el GCC disponible es de otra versión mayor o si `nvcc` no lo admite como compilador anfitrión, y las herramientas MUST ejecutarse sin `LD_LIBRARY_PATH`.

#### Scenario: Builds with the pinned GCC
- **WHEN** se compilan las dos variantes
- **THEN** `--version` de sus herramientas indica que se compilaron con GCC 16, y se ejecutan sin definir `LD_LIBRARY_PATH`

#### Scenario: Another GCC
- **WHEN** el GCC del `PATH`, o el que indican `CC` y `CXX`, es de otra versión mayor
- **THEN** el script indica cómo usar GCC 16 y termina con un código de salida distinto de `0` sin compilar

#### Scenario: Host compiler for CUDA
- **WHEN** se compila la variante `cuda`
- **THEN** `nvcc` usa como compilador anfitrión ese mismo GCC 16

#### Scenario: nvcc that rejects the pinned GCC
- **WHEN** se pide la variante `cuda` y el `nvcc` disponible no admite GCC 16 como compilador anfitrión, como el de CUDA 13.3
- **THEN** el script indica la versión de ese `nvcc`, que no admite el GCC fijado, y cómo compilar solo la variante `cpu`, y termina con un código de salida distinto de `0` sin compilar ninguna variante

## ADDED Requirements

### Requirement: Rebuild after a compiler change
Cuando el GCC o el `nvcc` con que se va a compilar una variante no son los mismos, en ruta o en versión, que los de su compilación anterior, `eng/llama.cpp/build.sh` SHALL descartar esa compilación y compilar la variante desde cero. Sin cambio de compilador, MUST conservarla y recompilar solo lo que haya cambiado.

#### Scenario: Another GCC version
- **WHEN** se ejecuta el script con un GCC de la versión mayor fijada, pero de otra versión exacta o en otra ruta que el que compiló la variante
- **THEN** la variante se configura y se compila desde cero, y `--version` de sus herramientas indica la versión del GCC nuevo

#### Scenario: Another nvcc behind the same path
- **WHEN** `nvcc` está en la misma ruta que cuando se compiló la variante `cuda`, pero es de otra versión de CUDA
- **THEN** la variante `cuda` se configura y se compila desde cero con el `nvcc` nuevo, y la variante `cpu` no se toca

#### Scenario: Build without a compiler record
- **WHEN** una variante ya compilada no tiene registrado con qué compiladores se compiló, como las compiladas antes de este requisito
- **THEN** el script la trata como compilada con otro compilador y la compila desde cero

#### Scenario: Same compilers
- **WHEN** se vuelve a ejecutar el script con los mismos compiladores
- **THEN** no descarta la compilación anterior y solo recompila lo que haya cambiado
