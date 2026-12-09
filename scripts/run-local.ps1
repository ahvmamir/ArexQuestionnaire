[CmdletBinding()]
param([string]$Url = "http://127.0.0.1:5090")
$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    $env:ASPNETCORE_ENVIRONMENT = 'Development'
    if (-not $env:Accounts__Admin__Username) { $env:Accounts__Admin__Username = Read-Host 'Administrator username' }
    if (-not $env:Accounts__Admin__Password) { $env:Accounts__Admin__Password = Read-Host 'Administrator password (12+ characters)' -MaskInput }
    dotnet run --no-launch-profile --urls $Url
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}
finally { Pop-Location }
