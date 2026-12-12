# Starts the site. It launches the assistant, voice, indoor guide and photo analysis services by itself.
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$settings = Join-Path $root "local-settings.ps1"
if (-not (Test-Path $settings)) { throw "Run Setup.ps1 first." }
. $settings
$env:ASPNETCORE_ENVIRONMENT = "Development"
Set-Location (Join-Path $root "Wusool.Migration")
dotnet run --project src/Wusool.Web --launch-profile https
