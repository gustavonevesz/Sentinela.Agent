#Requires -RunAsAdministrator

[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$serviceName = "SentinelaMasterHealthAgent"
$installDirectory = Join-Path $env:ProgramFiles "Sentinela Master Health\Agent"
$logDirectory = Join-Path $env:ProgramData "Sentinela Master Health\Logs"
$service = Get-Service -Name $serviceName -ErrorAction SilentlyContinue

if ($null -eq $service) {
    Write-Host "O servico Sentinela Master Health Agent nao esta instalado."
    exit 0
}

if ($service.Status -ne "Stopped") {
    Stop-Service -Name $serviceName -Force
    $service.WaitForStatus("Stopped", [TimeSpan]::FromSeconds(20))
}

& (Join-Path $env:SystemRoot "System32\sc.exe") delete $serviceName | Out-Host
if ($LASTEXITCODE -ne 0) {
    throw "Nao foi possivel remover o servico. Codigo: $LASTEXITCODE."
}

Write-Host ""
Write-Host "Servico Sentinela Master Health Agent removido."
Write-Host "Os arquivos foram preservados em: $installDirectory"
Write-Host "Os logs foram preservados em: $logDirectory"
