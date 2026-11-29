#!/usr/bin/env bash
# Checks that the OpenSpec CLI on the PATH matches the version that CI pins in eng/openspec/package.json.
#
# Usage: eng/check-openspec-version.sh
#
# Exit codes: 0 when both versions match, 1 when they differ, 2 when Node.js or the openspec CLI is missing.
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
manifest="$root/eng/openspec/package.json"

if ! command -v node > /dev/null; then
  echo "Node.js is required to read the pinned version from $manifest." >&2
  exit 2
fi

pinned="$(node -p "require(process.argv[1]).devDependencies['@fission-ai/openspec']" "$manifest")"

if ! command -v openspec > /dev/null; then
  echo "The openspec CLI is not installed. Install the pinned version with:" >&2
  echo "  npm install -g @fission-ai/openspec@$pinned" >&2
  exit 2
fi

local_version="$(openspec --version | tr -d '[:space:]')"

if [[ "$local_version" != "$pinned" ]]; then
  echo "The local openspec CLI is $local_version, but CI pins $pinned in eng/openspec/package.json." >&2
  echo "Align the local CLI with CI:" >&2
  echo "  npm install -g @fission-ai/openspec@$pinned && openspec update" >&2
  echo "Or move CI to the local version:" >&2
  echo "  npm install --prefix eng/openspec --save-exact @fission-ai/openspec@$local_version" >&2
  exit 1
fi

echo "The local openspec CLI matches the version pinned for CI, $pinned."
