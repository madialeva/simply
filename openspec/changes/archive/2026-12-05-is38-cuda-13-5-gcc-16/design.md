# Design

## Context

La motivación está en `proposal.md`. Este es el punto de partida:

- **El equipo de desarrollo** (comprobado el 05-12-2026):
  - Oracle Linux 9.9 con el kernel UEK 6.12.0-208.
  - Driver 620.70.10 con módulos abiertos (`nvidia-driver:open-dkms`); `nvidia-smi` indica `CUDA UMD Version: 13.5`.
  - CUDA 13.5.37 en `/usr/local/cuda`. CUDA 13.3 sigue instalado en `/usr/local/cuda-13.3`.
  - `gcc-toolset-14`, `-15` y `-16` instalados; el `PATH` del autor carga el 16 (GCC 16.2.1).
- **Qué GCC admite cada `nvcc`.** El límite está en `crt/host_config.h`:
  - en CUDA 13.3 es `#if __GNUC__ > 15`;
  - en CUDA 13.5 es `#if __GNUC__ > 16`.
- **El oráculo** (#33) está fijado en llama.cpp `v1.1.0` con `LLAMA_CPP_GCC=14`.
  - `eng/llama.cpp/build.sh` reutiliza el directorio de cada variante si ya tiene `CMakeCache.txt`.
  - La caché de `artifacts/llama.cpp/cuda` identifica `nvcc` 13.3.73, pero `/usr/local/cuda/bin/nvcc` ya es el 13.5. CMake no lo vuelve a identificar porque la ruta no cambia.
  - Al cambiar la ruta del compilador de C o C++, CMake borra la caché y vuelve a configurar. En la prueba, ese camino terminó con errores del generador Ninja.
- **Prueba previa con GCC 16.2.1 y `nvcc` 13.5,** en directorios temporales y sobre las mismas fuentes:
  - **variante `cpu`:** compila en 94 s sin avisos;
  - **variante `cuda`:** compila sin avisos, para `86-real`;
  - **frente a la compilación con GCC 14.2.1,** coinciden byte a byte:
    - el F32 que genera `llama-quantize` (2 526 617 440 bytes, SHA-256 `5580787a…f6f5c`, el del catálogo);
    - los tokens de `llama-tokenize`;
    - los 825 tensores de `llama-eval-callback` para «Hola mundo», con sus valores y sumas;
    - la generación *greedy* de `llama-completion`.
  - **`llama-bench` en la GPU:** igual dentro del ruido. F16 da ~10 000 t/s en *prefill* y ~113 t/s en decodificación; Q4_0, ~11 300 y ~285 t/s.
- **Fixtures:** todavía no hay ninguno en `tests/`.
- **Código de Simply:** este cambio no lo toca, así que no afecta a las garantías Zero-GC, al SIMD ni a la frontera con CUDA.

## Goals / Non-Goals

**Goals:**

- Que CUDA 13.5 con un driver de la rama 620, y GCC 16 como único compilador del oráculo y anfitrión de `nvcc`, sean la configuración documentada y comprobada.
- Que `build.sh` no reutilice nunca una compilación hecha con otro compilador, ni empiece a compilar con un `nvcc` que no admite el GCC fijado.
- Comprobar en este equipo que el oráculo recompilado se comporta igual que el anterior.

**Non-Goals:**

- **Cambiar la versión de llama.cpp:** sigue en `v1.1.0`.
- **Fijar en el repositorio la versión menor de CUDA.** Se documenta la versión de referencia. `build.sh` solo exige que `nvcc` admita el GCC fijado.
- **Mantener a la vez la configuración anterior,** con CUDA 13.3 o el driver 610.
- **Compilar llama.cpp o kernels en el CI** (#26).
- **Actualizar el cambio en curso is13.** Se hará con `openspec-update-change` después de archivar este.
- **Documentar la administración del sistema operativo** más allá de los requisitos: el cambio de stream del driver o cómo compila DKMS sus módulos.
- **Desinstalar CUDA 13.3 del equipo.**
- **Registrar las cifras de `llama-bench`** (#34).
- **Tocar `docs/revision-inicial.md`,** que es una revisión fechada.

## Decisions

### 1. CUDA 13.5 con un driver de la rama 620

- **Versión de referencia: CUDA 13.5.** Se documenta en el README y en la hoja de ruta, junto con el driver que necesita: la rama 620 o posterior.
- **En Oracle Linux 9 eso significa los módulos abiertos** (`nvidia-driver:open-dkms`). El stream del módulo cerrado (`latest-dkms`) termina en la rama 610, que se queda en CUDA 13.3. La RTX 3050 (Ampere) admite los módulos abiertos, igual que cualquier GPU desde Turing, que es el mínimo que ya exige el README.
- **Por qué el driver es un requisito y no una recomendación.** Con el 610.57 ocurrió esto (comprobado):
  - el código máquina para `sm_86` que genera CUDA 13.5 se ejecuta, gracias a la compatibilidad entre versiones menores;
  - la variante `cuda` de llama.cpp funcionó, porque compila solo código máquina (`86-real`);
  - el PTX 9.5 falla en `cuModuleLoad` con el error 222, porque esa compatibilidad no cubre compilar PTX en el driver. Los kernels de Simply se cargan con el Driver API, así que necesitan el driver de su versión de CUDA.
- **Alternativas descartadas:**
  - **Quedarse en CUDA 13.3 con el driver 610.** Es un callejón sin salida: el módulo cerrado no pasa de la rama 610, y GCC 16 no se podría usar.
  - **`cuda-compat-13-5`,** la compatibilidad hacia delante. Solo funciona con GPU de centro de datos, no con GeForce.
  - **Generar solo código máquina para no depender del driver.** Renuncia al PTX, y fija la decisión de is13 antes de que is13 la tome.

### 2. GCC 16 de `gcc-toolset-16` para todo el oráculo

- **Qué cambia en `version.env`:** `LLAMA_CPP_GCC=16`. Se sigue fijando solo la versión mayor; la exacta (16.2.1 hoy) queda en `--version` de las herramientas y en la cabecera de los fixtures. También se corrige su comentario: el límite ya no es el de CUDA 13.3, sino que `nvcc` admita el GCC fijado.
- **Sigue habiendo un solo compilador,** como en #33, para las dos variantes y como anfitrión de `nvcc`.
- **Sin *run path*.** `gcc-toolset-16` enlaza con la `libstdc++` del sistema y añade en estático lo que le falta, igual que el 14. Las herramientas se ejecutan sin `LD_LIBRARY_PATH` (comprobado con `ldd` en la prueba previa).
- **Alternativas descartadas:**
  - **GCC 15 (`gcc-toolset-15`).** Lo admiten `nvcc` 13.3 y 13.5, así que valdría en equipos con CUDA 13.3. Pero no es lo más reciente que admite CUDA 13.5, y no hay ningún equipo que mantener con CUDA 13.3.
  - **GCC 16.2.0 de `toolchain-cpp`,** el de los proyectos de C++ del autor. Necesita un *run path* a su propia `libstdc++`, y Simply, que se clona y se compila como llama.cpp, debe compilar con paquetes de la distribución.
  - **`-allow-unsupported-compiler`:** se descarta por la misma razón que en #33.

### 3. Registro de compiladores por variante

- **Dónde:** `build.sh` guarda en `artifacts/llama.cpp/<variante>/compilers.txt` con qué se configuró la variante.
- **Qué guarda:** una línea por compilador.
  - **`gcc` y `g++`:** su ruta (`command -v`, o `CC` y `CXX`) y la primera línea de `--version`. Esa línea incluye la versión, la fecha y la revisión del paquete, por ejemplo `(Red Hat 16.2.1-1)`.
  - **`nvcc`,** solo en la variante `cuda`: su ruta y la última línea de `--version`, por ejemplo `Build cuda_13.5.r13.5/compiler.39125733_0`.
- **Cómo se usa,** para cada variante, antes de configurar:
  - si el registro no existe o no coincide con los compiladores actuales, borra el directorio de la variante y la configura desde cero, eligiendo de nuevo el generador;
  - si coincide, la reutiliza como hasta ahora.
- **Cuándo se escribe:** justo después de configurar con éxito, no al terminar de compilar. Así, una compilación interrumpida continúa donde se quedó con los mismos compiladores.
- **Migración:** las variantes compiladas antes de este cambio no tienen registro, así que la primera ejecución las compila desde cero con GCC 16. No hace falta ningún paso manual.
- **Alternativas descartadas:**
  - **Confiar en CMake.** No detecta un `nvcc` distinto detrás de la misma ruta, y al cambiar la ruta de GCC la reconfiguración falló.
  - **Compilar siempre desde cero.** Costaría unos diez minutos en cada ejecución y rompería el escenario *Repeated build*.
  - **Comparar solo la versión mayor.** Una actualización de `gcc-toolset-16` cambiaría el compilador sin recompilar, y las herramientas quedarían mezcladas.

### 4. Comprobar que `nvcc` admite el GCC fijado antes de compilar

- **Cuándo:** entre las comprobaciones de requisitos, antes de descargar o compilar nada, y solo si se pide la variante `cuda`.
- **Cómo:** `build.sh` preprocesa un `.cu` vacío con `"$nvcc" -ccbin "$cxx_compiler" -E -x cu /dev/null -o /dev/null`. Preprocesar ya incluye `crt/host_config.h`, que es donde `nvcc` rechaza el GCC. La comprobación es instantánea: rechaza GCC 16 con CUDA 13.3 y lo acepta con CUDA 13.5 (comprobado).
- **Si falla,** el script termina con el código `2`, el de requisito ausente. El mensaje incluye:
  - la versión de CUDA de ese `nvcc`;
  - el mensaje del propio `nvcc` («gcc versions later than 15 are not supported!»);
  - que hay que instalar un CUDA Toolkit cuyo `nvcc` admita GCC 16, o compilar solo la variante `cpu` con `eng/llama.cpp/build.sh cpu`.
- **Sin tabla de versiones en el script.** Es el propio `nvcc` el que dice qué admite, así que el script no hay que tocarlo cuando salga otra versión de CUDA.
- **Alternativa descartada:** dejar que falle la configuración de CMake. Hoy ya falla, pero con el código `1`, después de haber empezado a compilar la variante `cpu`, y con el mensaje de `nvcc` perdido entre las últimas 20 líneas del registro de configuración.

### 5. Cómo se comprueba que el oráculo no cambia

- **Recompilar** las dos variantes con `build.sh`, que por la decisión 3 las compila desde cero.
- **Regenerar el F32:** apartar el que hay y ejecutar `eng/llama.cpp/derive-models.sh`. Tiene que terminar con `0`, es decir, coincidir con el catálogo. El catálogo no cambia.
- **Repetir las órdenes comprobadas de la hoja de ruta** con la variante `cpu`. «Hola mundo» tiene que seguir dando `[68012, 28352]`, y la generación *greedy* tiene que repetir texto entre ejecuciones.
- **`llama-bench` de la variante `cuda`** tiene que mostrar el backend `CUDA`.
- **Medir de nuevo** los tiempos y tamaños que cita la hoja de ruta.
- **La comparación tensor a tensor con GCC 14** ya está hecha en la prueba previa (ver *Context*). No se repite, porque la recompilación sustituye a la compilación con GCC 14.

## Risks / Trade-offs

- [Una actualización de `gcc-toolset-16` o de CUDA cambia el registro] → La variante se recompila entera sola, unos diez minutos la `cuda`. Es lo que se busca: las herramientas siempre salen de un único compilador, que es el que registra la cabecera de los fixtures.
- [GCC 16 tiene otro nombre fuera de Oracle Linux] → El script sigue aceptando `CC` y `CXX`, por ejemplo `gcc-16` y `g++-16` en Debian o Ubuntu.
- [Un equipo con CUDA 13.3] → La comprobación de la decisión 4 lo explica sin compilar, y la variante `cpu`, que genera los fixtures, sigue sin necesitar CUDA.
- [Un equipo con un driver anterior a la rama 620] → La variante `cuda` de llama.cpp funciona igual, porque compila solo código máquina. Lo que falla es cargar PTX de CUDA 13.5, y por eso el driver figura en los requisitos.
- [En otra CPU, GCC 16 podría dar resultados numéricos ligeramente distintos que GCC 14] → En este equipo coinciden byte a byte. En cualquier caso, la cabecera de los fixtures registra el compilador exacto, y las comparaciones de Simply usan tolerancias, nunca igualdad exacta.
- [El registro difiere solo porque cambia la ruta, por ejemplo `g++` frente a `/opt/rh/.../g++`] → Solo cuesta tiempo de recompilación, nunca un resultado incorrecto. Con el mismo `PATH`, la ruta es estable.

## Migration Plan

1. **En el equipo:** CUDA 13.5, el driver de la rama 620 y `gcc-toolset-16`. En el de desarrollo ya están.
2. **Con el cambio implementado,** `eng/llama.cpp/build.sh` encuentra las variantes sin registro y las compila desde cero con GCC 16.
3. **`eng/llama.cpp/derive-models.sh`** verifica el F32, que no cambia.
4. **Vuelta atrás:** revertir los commits. Con el registro, `build.sh` recompila con GCC 14, que el `nvcc` 13.5 también admite.
