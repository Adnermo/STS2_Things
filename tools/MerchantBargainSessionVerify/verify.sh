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
  else
    echo "Need the .NET SDK 9.x. This check was run with SDK 9.0.321." >&2
    exit 127
  fi
fi
VER="$(dotnet --version)"
case "${VER}" in
  9.*) ;;
  *)
    echo "Need the .NET SDK 9.x (this check was run with 9.0.321). Found ${VER}." >&2
    exit 127
    ;;
esac
echo "dotnet ${VER}"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
export DOTNET_NOLOGO=1
exec dotnet run --project "${ROOT}/MerchantBargainSessionVerify.csproj" -c Release --nologo
