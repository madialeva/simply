#!/usr/bin/env bash
# Checks that <Version> in Directory.Build.props matches the suffix of a develop/vX.Y.Z or release/vX.Y.Z branch.
#
# Usage: eng/check-version.sh <branch>
#
# Exit codes: 0 when the versions match or the branch carries no version, 1 when they differ, 2 on a usage error.
set -euo pipefail

if [[ $# -ne 1 || -z "$1" ]]; then
  echo "Usage: $0 <branch>" >&2
  exit 2
fi

branch="$1"
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"

# Prefix messages so that GitHub Actions shows them as annotations; locally they are printed as they are.
error_prefix=""
notice_prefix=""
if [[ "${GITHUB_ACTIONS:-}" == "true" ]]; then
  error_prefix="::error title=Version check::"
  notice_prefix="::notice title=Version check::"
fi

if [[ ! "$branch" =~ ^(develop|release)/v([0-9]+\.[0-9]+\.[0-9]+)$ ]]; then
  echo "${notice_prefix}Skipping the version check: '$branch' is not a develop/vX.Y.Z or release/vX.Y.Z branch."
  exit 0
fi

expected="${BASH_REMATCH[2]}"
# Ask MSBuild instead of parsing the XML, so the check sees the version exactly as the build computes it.
actual="$(dotnet msbuild "$root/src/Simply.Core/Simply.Core.csproj" -getProperty:Version -nologo | tr -d '[:space:]')"

if [[ "$actual" != "$expected" ]]; then
  echo "${error_prefix}Version mismatch: branch '$branch' expects $expected, but Directory.Build.props sets ${actual:-no version}." >&2
  exit 1
fi

echo "Version $actual matches branch '$branch'."
