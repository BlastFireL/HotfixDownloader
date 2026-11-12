param([string]$OutputDirectory = 'artifacts/release')
$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    & dotnet publish HotfixStudio.csproj -c Release -p:Platform=x64 -o $OutputDirectory
    if ($LASTEXITCODE -ne 0) { throw "Publish failed: $LASTEXITCODE" }
    Write-Output "Application published to: $([IO.Path]::GetFullPath($OutputDirectory))"
} finally {
    Pop-Location
}
