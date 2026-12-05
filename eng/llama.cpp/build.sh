#!/usr/bin/env bash
# Builds llama.cpp, the reference oracle, at the version pinned in eng/llama.cpp/version.env, in two variants:
# artifacts/llama.cpp/cpu, with no GPU backend, and artifacts/llama.cpp/cuda, for the GPU of the machine.
# Only the tools the oracle uses are built, in <variant>/bin.
#
# Usage: eng/llama.cpp/build.sh [cpu] [cuda]
#        With no variant, it builds both.
#
# The compilers are gcc and g++ from the PATH, or CC and CXX, and must be of the major version that
# version.env pins; g++ is also the host compiler of nvcc, which must accept it. Each variant records in
# compilers.txt the compilers it was configured with, and is built from scratch when they change. Running it
# again with the same compilers neither downloads the sources nor rebuilds what is up to date.
#
# Exit codes: 0 when every variant is built, 1 when fetching or building fails, 2 when a prerequisite is
# missing or on a usage error.
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
# shellcheck source=eng/llama.cpp/version.env
source "$root/eng/llama.cpp/version.env"

repository="https://github.com/ggml-org/llama.cpp.git"
output="$root/artifacts/llama.cpp"
sources="$output/src"
tools=(llama-tokenize llama-eval-callback llama-completion llama-perplexity llama-bench llama-quantize)

fail() {
  echo "$2" >&2
  exit "$1"
}

variants=()
for argument in "$@"; do
  case "$argument" in
    cpu | cuda) variants+=("$argument") ;;
    *) fail 2 "Usage: $0 [cpu] [cuda]" ;;
  esac
done
if [[ ${#variants[@]} -eq 0 ]]; then
  variants=(cpu cuda)
fi

# Prerequisites, all checked before anything is downloaded or built.
command -v git > /dev/null || fail 2 "git is required to download llama.cpp."
command -v cmake > /dev/null || fail 2 "CMake 3.24 or later is required to build llama.cpp."
cmake_version="$(cmake --version | head -n 1 | awk '{print $3}')"
if [[ "$(printf '%s\n' 3.24 "$cmake_version" | sort -V | head -n 1)" != "3.24" ]]; then
  fail 2 "CMake 3.24 or later is required to build llama.cpp, and this one is $cmake_version."
fi

c_compiler="$(command -v "${CC:-gcc}")" || fail 2 "GCC $LLAMA_CPP_GCC is required, and '${CC:-gcc}' is not found."
cxx_compiler="$(command -v "${CXX:-g++}")" || fail 2 "GCC $LLAMA_CPP_GCC is required, and '${CXX:-g++}' is not found."
for compiler in "$c_compiler" "$cxx_compiler"; do
  version="$("$compiler" -dumpfullversion 2> /dev/null || echo unknown)"
  if [[ "${version%%.*}" != "$LLAMA_CPP_GCC" ]]; then
    fail 2 "llama.cpp is built with GCC $LLAMA_CPP_GCC, but $compiler is version $version.
Enable GCC $LLAMA_CPP_GCC, for example with 'source /opt/rh/gcc-toolset-$LLAMA_CPP_GCC/enable' on Oracle Linux 9,
or point CC and CXX to it."
  fi
done
gcc_version="$("$cxx_compiler" -dumpfullversion)"

nvcc=""
if [[ " ${variants[*]} " == *" cuda "* ]]; then
  nvcc="$(command -v nvcc || true)"
  if [[ -z "$nvcc" && -x /usr/local/cuda/bin/nvcc ]]; then
    nvcc=/usr/local/cuda/bin/nvcc
  fi
  [[ -n "$nvcc" ]] || fail 2 "The cuda variant needs the CUDA Toolkit 13: nvcc is neither in the PATH nor in /usr/local/cuda/bin.
Build only the CPU variant with: $0 cpu"

  # nvcc rejects the host compilers it does not support in crt/host_config.h, which preprocessing an empty
  # CUDA file already reaches.
  if ! nvcc_output="$("$nvcc" -ccbin "$cxx_compiler" -E -x cu /dev/null -o /dev/null 2>&1)"; then
    cuda_version="$("$nvcc" --version | sed -n 's/.*release \([0-9.]*\),.*/\1/p')"
    reason="$(grep -o -m 1 'unsupported GNU version![^!]*!' <<< "$nvcc_output" \
      || grep -m 1 'error' <<< "$nvcc_output" || echo "${nvcc_output%%$'\n'*}")"
    fail 2 "The nvcc of CUDA $cuda_version ($nvcc) does not accept GCC $gcc_version as its host compiler:
  $reason
Install a CUDA Toolkit whose nvcc accepts GCC $LLAMA_CPP_GCC, or build only the CPU variant with: $0 cpu"
  fi
fi

# compiler_record <variant>: the compilers the variant is configured with, one per line, with the line of
# their --version that names the exact build: the first one for GCC and the last one for nvcc.
compiler_record() {
  local c_version cxx_version nvcc_version
  c_version="$("$c_compiler" --version)"
  cxx_version="$("$cxx_compiler" --version)"
  echo "gcc $c_compiler ${c_version%%$'\n'*}"
  echo "g++ $cxx_compiler ${cxx_version%%$'\n'*}"
  if [[ "$1" == cuda ]]; then
    nvcc_version="$("$nvcc" --version)"
    echo "nvcc $nvcc ${nvcc_version##*$'\n'}"
  fi
}

generator=()
if command -v ninja > /dev/null; then
  generator=(-G Ninja)
fi

# Sources: only the pinned commit, fetched through its tag, which must point to it.
if [[ "$(git -C "$sources" rev-parse HEAD 2> /dev/null || true)" == "$LLAMA_CPP_COMMIT" ]]; then
  echo "llama.cpp $LLAMA_CPP_TAG is already in $sources."
else
  echo "Downloading llama.cpp $LLAMA_CPP_TAG to $sources..."
  mkdir -p "$sources"
  [[ -d "$sources/.git" ]] || git -C "$sources" init --quiet || fail 1 "Cannot create a git repository in $sources."
  git -C "$sources" fetch --quiet --depth 1 --no-tags "$repository" "+refs/tags/$LLAMA_CPP_TAG:refs/tags/$LLAMA_CPP_TAG" \
    || fail 1 "Cannot download the tag $LLAMA_CPP_TAG of $repository."
  tagged="$(git -C "$sources" rev-parse "$LLAMA_CPP_TAG^{commit}")"
  if [[ "$tagged" != "$LLAMA_CPP_COMMIT" ]]; then
    fail 1 "The tag $LLAMA_CPP_TAG of llama.cpp points to $tagged,
but eng/llama.cpp/version.env pins $LLAMA_CPP_COMMIT. Nothing was built."
  fi
  git -C "$sources" -c advice.detachedHead=false checkout --quiet --force --detach "$LLAMA_CPP_COMMIT" \
    || fail 1 "Cannot check out $LLAMA_CPP_COMMIT in $sources."
fi

for variant in "${variants[@]}"; do
  build="$output/$variant"

  # A build configured with other compilers, or with no record of them, starts again from scratch: CMake does
  # not notice another nvcc behind the same path, and the tools of a variant must come from a single compiler.
  record="$(compiler_record "$variant")"
  if [[ -d "$build" && "$(cat "$build/compilers.txt" 2> /dev/null || true)" != "$record" ]]; then
    echo "The $variant variant in $build was configured with other compilers: building it from scratch."
    rm -rf "$build"
  fi

  options=(
    -DCMAKE_BUILD_TYPE=Release
    -DCMAKE_C_COMPILER="$c_compiler"
    -DCMAKE_CXX_COMPILER="$cxx_compiler"
    -DGGML_CCACHE=OFF
    -DLLAMA_BUILD_IS_DEV=OFF
    -DLLAMA_BUILD_TESTS=OFF
    -DLLAMA_BUILD_SERVER=OFF
    -DLLAMA_BUILD_APP=OFF
    -DLLAMA_OPENSSL=OFF
  )
  if [[ "$variant" == cpu ]]; then
    options+=(-DGGML_CUDA=OFF)
  else
    options+=(-DGGML_CUDA=ON -DCMAKE_CUDA_COMPILER="$nvcc" -DCMAKE_CUDA_HOST_COMPILER="$cxx_compiler")
  fi

  # The generator is chosen when the build directory is created, and cannot change afterwards.
  selected_generator=()
  if [[ ! -f "$build/CMakeCache.txt" ]]; then
    selected_generator=("${generator[@]}")
  fi

  echo "Building the $variant variant with GCC $gcc_version in $build..."
  started=$SECONDS
  mkdir -p "$build"
  if ! cmake -S "$sources" -B "$build" "${selected_generator[@]}" "${options[@]}" > "$build/configure.log" 2>&1; then
    tail -n 20 "$build/configure.log" >&2
    fail 1 "Configuring the $variant variant failed; the whole output is in $build/configure.log."
  fi
  # Recorded once configured, so that an interrupted build goes on with the same compilers.
  echo "$record" > "$build/compilers.txt"
  cmake --build "$build" --parallel --target "${tools[@]}" || fail 1 "Building the $variant variant failed."
  echo "The $variant variant of llama.cpp $LLAMA_CPP_TAG is in $build/bin ($((SECONDS - started)) s)."
done
