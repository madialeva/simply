# Tasks

## 1. Oracle built with GCC 16

- [x] 1.1 Fijar `LLAMA_CPP_GCC=16` en `eng/llama.cpp/version.env` y corregir su comentario y la cabecera de `eng/llama.cpp/build.sh` según la decisión 2. Verificar que, con el GCC 11.5 del sistema o con GCC 14 en `CC` y `CXX`, el script indica cómo activar `gcc-toolset-16` y termina con el código `2` sin compilar
- [x] 1.2 Añadir a `build.sh` la comprobación de la decisión 4: que `nvcc` admite el GCC fijado. Verificar:
  - con el `nvcc` de CUDA 13.3 delante en el `PATH`, `build.sh` termina con el código `2`, sin descargar ni compilar nada, y muestra la versión de CUDA, el mensaje de `nvcc` y cómo compilar solo la `cpu`;
  - con ese mismo `PATH`, `build.sh cpu` compila sin ejecutar la comprobación;
  - con el `nvcc` de CUDA 13.5, la comprobación pasa.
- [x] 1.3 Añadir a `build.sh` el registro de compiladores de la decisión 3. Verificar:
  - la primera ejecución sobre las variantes actuales, que no tienen registro, las compila desde cero con GCC 16; medir el tiempo y el disco de cada una;
  - `--version` de las seis herramientas de las dos variantes indica `1.1.0` y GCC 16.2.1, y se ejecutan sin `LD_LIBRARY_PATH`;
  - repetir el script no descarta nada ni recompila;
  - con la línea de `nvcc` del registro alterada a mano, solo la variante `cuda` se compila desde cero;
  - con la línea de `g++` alterada, la variante afectada se compila desde cero;
  - interrumpir una compilación después de configurar y repetir el script continúa donde se quedó, sin compilar desde cero.
- [x] 1.4 Documentar el compilador nuevo:
  - **`README.md`:** GCC 16 y `gcc-toolset-16` en los requisitos del oráculo; la viñeta del compilador, con el `nvcc` que tiene que admitirlo y la comprobación previa; la recompilación desde cero al cambiar de compilador; los tiempos medidos en 1.3.
  - **Hoja de ruta, sección «El oráculo: llama.cpp»:** el compilador, el ejemplo de cabecera de los fixtures con `gcc-16.2.1`, los tiempos y tamaños medidos, y la buena práctica de la versión fijada con la recompilación automática.

  Verificar que las órdenes documentadas funcionan tal como están escritas, y después `dotnet build Simply.slnx -warnaserror`, `dotnet test Simply.slnx`, `dotnet format Simply.slnx --verify-no-changes` y `openspec validate --all --strict`.

## 2. Oracle checked on CUDA 13.5

- [ ] 2.1 Regenerar el F32 según la decisión 5. Apartar `artifacts/models/qwen2.5-0.5b-instruct-f32.gguf` y ejecutar `eng/llama.cpp/derive-models.sh`. Verificar que termina con el código `0`, que el fichero tiene el tamaño y el SHA-256 del catálogo y que `catalog.json` no cambia; después, borrar la copia apartada.
- [ ] 2.2 Repetir con la variante `cpu` las órdenes comprobadas de la hoja de ruta y verificar que se cumple lo que anota:
  - «Hola mundo» da `[68012, 28352]`;
  - `llama-eval-callback` imprime 825 tensores;
  - `llama-completion --temp 0` repite el texto entre ejecuciones;
  - `llama-perplexity` termina sin error con `-c 128 --chunks 4`;
  - `--list-devices` no muestra ninguna GPU.

  Con la variante `cuda`, verificar que `llama-bench` muestra el backend `CUDA` para Qwen2.5-0.5B en F16 y Q4_0.
- [ ] 2.3 Documentar CUDA 13.5 y su driver según la decisión 1:
  - **`README.md`:** en los requisitos, CUDA Toolkit 13.5 o posterior y un driver de la rama 620 o posterior; en Oracle Linux 9, los módulos abiertos (`nvidia-driver:open-dkms`), y por qué el driver es un requisito (PTX de CUDA 13.5).
  - **Hoja de ruta, tabla del equipo de referencia:** CUDA 13.5, el driver 620.70.10 con módulos abiertos y GCC 16.2.1 (`gcc-toolset-16`).

  Verificar `dotnet build Simply.slnx -warnaserror`, `dotnet test Simply.slnx`, `dotnet format Simply.slnx --verify-no-changes` y `openspec validate --all --strict`.

## Workflow follow-up

- Hacer push y abrir el PR. El CI no compila llama.cpp ni usa CUDA: las verificaciones de los grupos 1 y 2 se hacen a mano en el equipo de desarrollo.
- Archivar el cambio tras la validación del usuario. Después:
  - actualizar el cambio is13 con `openspec-update-change` (GCC 16, CUDA 13.5 y el escenario que esperaba que GCC 16 fallara);
  - revisar los *Non-Goals* por si alguno necesita un issue de seguimiento. #26 y #34 ya existen.
