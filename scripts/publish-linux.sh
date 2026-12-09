#!/usr/bin/env bash
set -euo pipefail
project="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
output="${1:-$project/bin/linux-publish}"
dotnet publish "$project/ArexQuestionnaire.csproj" -c Release -o "$output"
printf 'Framework-dependent publish: %s\n' "$output"
