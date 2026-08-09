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
    Write-Host "O serviço Sentinela Master Health Agent não está instalado."
    exit 0
}

if ($service.Status -ne "Stopped") {
    Stop-Service -Name $serviceName -Force
    $service.WaitForStatus("Stopped", [TimeSpan]::FromSeconds(20))
}

& (Join-Path $env:SystemRoot "System32\sc.exe") delete $serviceName | Out-Host
if ($LASTEXITCODE -ne 0) {
    throw "Não foi possível remover o serviço. Código: $LASTEXITCODE."
}

Write-Host ""
Write-Host "Serviço Sentinela Master Health Agent removido."
Write-Host "Os arquivos foram preservados em: $installDirectory"
Write-Host "Os logs foram preservados em: $logDirectory"
