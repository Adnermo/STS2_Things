[CmdletBinding()]
param()

$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$projectPath = Join-Path $repoRoot "tools\MerchantBargainSessionVerify\MerchantBargainSessionVerify.csproj"

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    $fallback = "C:\Program Files\dotnet"
    if (Test-Path (Join-Path $fallback "dotnet.exe")) {
        $env:PATH = "$fallback;$env:PATH"
    }
    else {
        throw "dotnet SDK 9.x+ not found on PATH or at $fallback."
    }
}

$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"
$env:DOTNET_NOLOGO = "1"

Push-Location (Split-Path -Parent $projectPath)
try {
    & dotnet run --project $projectPath -c Release --nologo
    if ($LASTEXITCODE -ne 0) {
        exit $LASTEXITCODE
    }
}
finally {
    Pop-Location
}
