#!/usr/bin/env bash
# Exhaustive check of MerchantBargainSession. See
# .cursor/skills/verify-merchant-bargain-session/SKILL.md
set -euo pipefail
ROOT="$(cd "$(dirname "$0")" && pwd)"
cd "${ROOT}"
if ! command -v dotnet >/dev/null 2>&1; then
  if [[ -x "${HOME}/.dotnet/dotnet" ]]; then
    export DOTNET_ROOT="${HOME}/.dotnet"
    export PATH="${HOME}/.dotnet:${PATH}"
  elif [[ -x "/c/Program Files/dotnet/dotnet" ]]; then
    export DOTNET_ROOT="/c/Program Files/dotnet"
    export PATH="/c/Program Files/dotnet:${PATH}"
  else
    echo "Need .NET SDK 9.x or newer." >&2
    exit 127
  fi
fi
VER="$(dotnet --version)"
MAJOR="${VER%%.*}"
if ! [[ "${MAJOR}" =~ ^[0-9]+$ ]] || (( MAJOR < 9 )); then
  echo "Need .NET SDK 9.x or newer. Found ${VER}." >&2
  exit 127
fi
echo "dotnet ${VER}"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
export DOTNET_NOLOGO=1
exec dotnet run --project "${ROOT}/MerchantBargainSessionVerify.csproj" -c Release --nologo
