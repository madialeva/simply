#!/usr/bin/env bash
# Generates the derived models of the catalog (src/Simply.Core/Store/catalog.json) with llama.cpp, the reference
# oracle, and checks them against the catalog with simply pull. A derived model that is already valid is left
# alone, without building llama.cpp.
#
# Usage: eng/llama.cpp/derive-models.sh
#
# The models go to SIMPLY_MODELS_DIR or, when it is not set, to artifacts/models of this clone, as simply does.
# llama.cpp is built with eng/llama.cpp/build.sh cpu when needed, and the model each one derives from is
# downloaded with simply pull.
#
# Exit codes: 0 when every derived model matches the catalog, 1 when generating one fails or it does not match
# the catalog, 2 when a prerequisite is missing.
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
models="${SIMPLY_MODELS_DIR:-$root/artifacts/models}"
quantize="$root/artifacts/llama.cpp/cpu/bin/llama-quantize"

# The derived models: the model each one derives from, its file, the derived model, its file, and the type that
# llama-quantize converts to. The final check with simply pull catches any difference with the catalog.
derivations=(
  "qwen2.5-0.5b-instruct:f16 qwen2.5-0.5b-instruct-fp16.gguf qwen2.5-0.5b-instruct:f32 qwen2.5-0.5b-instruct-f32.gguf F32"
)

fail() {
  echo "$2" >&2
  exit "$1"
}

command -v dotnet > /dev/null || fail 2 "The .NET SDK is required to run simply."

echo "Building simply..."
dotnet build "$root/src/Simply.Cli" --configuration Release --nologo --verbosity quiet > /dev/null \
  || fail 1 "Building simply failed; run 'dotnet build src/Simply.Cli -c Release' to see why."
simply() {
  dotnet run --no-build --configuration Release --project "$root/src/Simply.Cli" -- "$@"
}

partial=""
trap '[[ -z "$partial" ]] || rm -f "$partial"' EXIT

for derivation in "${derivations[@]}"; do
  read -r source source_file target target_file type <<< "$derivation"

  if simply pull "$target" > /dev/null 2>&1; then
    echo "$target is up to date: $models/$target_file"
    continue
  fi

  "$root/eng/llama.cpp/build.sh" cpu
  simply pull "$source" || fail 1 "Cannot obtain $source, which $target derives from."

  echo "Generating $target from $source with llama-quantize..."
  partial="$models/$target_file.partial"
  log="$models/$target_file.log"
  if ! "$quantize" "$models/$source_file" "$partial" "$type" > "$log" 2>&1; then
    tail -n 20 "$log" >&2
    fail 1 "llama-quantize failed; its whole output is in $log."
  fi
  rm -f "$log"
  mv -f "$partial" "$models/$target_file"
  partial=""

  if ! simply pull "$target"; then
    size="$(stat -c %s "$models/$target_file")"
    sha256="$(sha256sum "$models/$target_file" | cut -d ' ' -f 1)"
    rm -f "$models/$target_file"
    fail 1 "The generated $target has $size bytes and the SHA-256 $sha256, which do not match the catalog,
so it was deleted. If the llama.cpp version changed on purpose, update its entry in src/Simply.Core/Store/catalog.json."
  fi
done
