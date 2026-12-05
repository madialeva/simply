# Proposal

## Why

El equipo de desarrollo ha pasado a Oracle Linux 9.9 con CUDA 13.5 y el driver 620, y `/usr/local/cuda` ya apunta a la 13.5. El oráculo, en cambio, sigue fijado en GCC 14, y su variante `cuda` está configurada con el `nvcc` 13.3. Se eligió GCC 14 porque el `nvcc` de CUDA 13.3 rechaza cualquier GCC posterior a la 15 (#33). El de CUDA 13.5 admite hasta GCC 16, así que ese límite ya no obliga a quedarse en GCC 14.

Conviene cambiar ahora: todavía no hay fixtures que regenerar, y el cambio en curso is13 aún no ha compilado ningún kernel.

## What Changes

- **CUDA 13.5 como versión de referencia** del proyecto, con un driver de la rama 620 o posterior.
  - **Por qué hace falta ese driver:** con el 610.57 (CUDA 13.3), el PTX que genera CUDA 13.5 (ISA 9.5) falla en `cuModuleLoad` con el error 222, `CUDA_ERROR_UNSUPPORTED_PTX_VERSION`. Con el 620.70.10 carga y se ejecuta (comprobado).
  - **En Oracle Linux:** el stream del módulo cerrado (`nvidia-driver:latest-dkms`) se queda en la rama 610, y las ramas 615 y 620 solo existen con los módulos abiertos (`nvidia-driver:open-dkms`).
- **GCC 16 fijado para el oráculo** (`LLAMA_CPP_GCC=16`, `gcc-toolset-16`, 16.2.1 hoy): compila las dos variantes y es el compilador anfitrión de `nvcc`.
- **`eng/llama.cpp/build.sh` recompila desde cero una variante cuyo compilador ha cambiado,** ya sea GCC o `nvcc`. Hoy reutilizaría una caché de CMake que tiene identificado el `nvcc` 13.3.73, aunque `/usr/local/cuda/bin/nvcc` ya es el 13.5.
- **`build.sh` comprueba antes de compilar la variante `cuda` que `nvcc` acepta el GCC fijado.** Si no lo acepta, como el `nvcc` 13.3 con GCC 16, lo explica y termina sin compilar.
- **Recompilación del oráculo y comprobación de que el resultado no cambia.** Las dos variantes se recompilan, y el F32 se regenera con la variante `cpu` nueva. En una prueba previa, GCC 16 y GCC 14 dieron resultados idénticos en todo lo que se comparó:
  - el F32 tiene el mismo tamaño y el mismo SHA-256 del catálogo, así que el catálogo no cambia;
  - `llama-tokenize` produce los mismos tokens;
  - `llama-eval-callback` da los mismos 825 tensores intermedios, con los mismos valores y sumas;
  - la generación *greedy* produce el mismo texto;
  - `llama-bench` da la misma velocidad, dentro del ruido de medida.
- **Documentación** con las versiones nuevas, los requisitos del driver y los de compilación.
- **Sin cambios en el código de Simply ni paquetes nuevos.**

## Capabilities

### New Capabilities

Ninguna.

### Modified Capabilities

- `reference-oracle`: cambian dos requisitos.
  - El compilador fijado pasa de GCC 14 a GCC 16.
  - La compilación de las variantes se rehace desde cero cuando cambia su compilador. Además, falla sin compilar si `nvcc` no acepta el GCC fijado.

## Impact

- **Código:** `eng/llama.cpp/version.env` y `eng/llama.cpp/build.sh`.
- **Documentación:**
  - `README.md`: requisitos, incluidos el driver y GCC 16, y el compilador del oráculo.
  - Hoja de ruta: la tabla del equipo de referencia, el compilador del oráculo, el ejemplo de cabecera de los fixtures, y los tiempos y tamaños de la compilación.
  - `docs/revision-inicial.md` no cambia: es la revisión fechada del 14-11-2026.
- **Requisitos de la máquina,** solo para el oráculo:
  - GCC 16 (`gcc-toolset-16` en Oracle Linux 9);
  - para la variante `cuda`, CUDA 13.5 o posterior;
  - para ejecutar PTX de CUDA 13.5, un driver de la rama 620 o posterior.
- **`artifacts/`:** se recompilan `artifacts/llama.cpp/cpu` y `cuda`. El modelo F32 de `artifacts/models` no cambia.
- **Cambio en curso is13:** su propuesta, su diseño y su especificación `gpu-kernels` dan por hecho GCC 14 y el `nvcc` 13.3. Uno de sus escenarios espera, además, que GCC 16 falle. Habrá que actualizarlos cuando se archive este cambio.
- **#26 (compilar los kernels en el CI):** cuando se aborde, usará CUDA 13.5 y GCC 16.
- **CI:** sin cambios. No compila llama.cpp ni usa CUDA.
