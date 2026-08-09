#Requires -RunAsAdministrator

[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$serviceName = "SentinelaMasterHealthServer"
$installDirectory = Join-Path $env:ProgramFiles "Sentinela Master Health\Server"
$dataDirectory = Join-Path $env:ProgramData "Sentinela Master Health\Server"
$firewallRuleName = "Sentinela Master Health Server"
$service = Get-Service -Name $serviceName -ErrorAction SilentlyContinue

if ($null -ne $service) {
    if ($service.Status -ne "Stopped") {
        Stop-Service -Name $serviceName -Force
        $service.WaitForStatus("Stopped", [TimeSpan]::FromSeconds(30))
    }

    & (Join-Path $env:SystemRoot "System32\sc.exe") delete $serviceName | Out-Host
    if ($LASTEXITCODE -ne 0) {
        throw "Nao foi possivel remover o Servico. Codigo: $LASTEXITCODE."
    }
}

Get-NetFirewallRule `
    -DisplayName $firewallRuleName `
    -ErrorAction SilentlyContinue |
    Remove-NetFirewallRule

Write-Host ""
Write-Host "Servico Sentinela Master Health Server removido."
Write-Host "Os arquivos e a configuracao foram preservados em: $installDirectory"
Write-Host "Os cadastros foram preservados em: $dataDirectory"
