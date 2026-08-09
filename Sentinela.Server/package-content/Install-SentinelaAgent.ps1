#Requires -RunAsAdministrator

[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$serviceName = "SentinelaMasterHealthAgent"
$displayName = "Sentinela Master Health Agent"
$installDirectory = Join-Path $env:ProgramFiles "Sentinela Master Health\Agent"
$sourceExecutable = Join-Path $PSScriptRoot "Sentinela.Agent.exe"
$sourceSettings = Join-Path $PSScriptRoot "sentinela-server.txt"
$sourceUpdater = Join-Path $PSScriptRoot "Update-SentinelaAgent.ps1"
$targetExecutable = Join-Path $installDirectory "Sentinela.Agent.exe"
$targetSettings = Join-Path $installDirectory "sentinela-server.txt"
$targetUpdater = Join-Path $installDirectory "Update-SentinelaAgent.ps1"
$scExecutable = Join-Path $env:SystemRoot "System32\sc.exe"

function Invoke-ServiceController {
    param([string[]]$Arguments)

    & $scExecutable @Arguments | Out-Host
    if ($LASTEXITCODE -ne 0) {
        throw "O comando sc.exe falhou com o codigo $LASTEXITCODE."
    }
}

if (-not (Test-Path -LiteralPath $sourceExecutable)) {
    throw "Sentinela.Agent.exe nao foi encontrado ao lado do instalador."
}

if (-not (Test-Path -LiteralPath $sourceSettings)) {
    throw "sentinela-server.txt nao foi encontrado ao lado do instalador."
}

if (-not (Test-Path -LiteralPath $sourceUpdater)) {
    throw "Update-SentinelaAgent.ps1 nao foi encontrado ao lado do instalador."
}

$service = Get-Service -Name $serviceName -ErrorAction SilentlyContinue
if ($null -ne $service -and $service.Status -ne "Stopped") {
    Stop-Service -Name $serviceName -Force
    $service.WaitForStatus("Stopped", [TimeSpan]::FromSeconds(20))
}

$otherAgents = @(Get-Process -Name "Sentinela.Agent" -ErrorAction SilentlyContinue)
if ($otherAgents.Count -gt 0) {
    throw "Feche o Sentinela Agent aberto no terminal e execute o instalador novamente."
}

New-Item -ItemType Directory -Path $installDirectory -Force | Out-Null
Copy-Item -LiteralPath $sourceExecutable -Destination $targetExecutable -Force
Copy-Item -LiteralPath $sourceSettings -Destination $targetSettings -Force
Copy-Item -LiteralPath $sourceUpdater -Destination $targetUpdater -Force

$quotedBinaryPath = '"' + $targetExecutable + '"'

if ($null -eq $service) {
    New-Service `
        -Name $serviceName `
        -BinaryPathName $quotedBinaryPath `
        -DisplayName $displayName `
        -StartupType Automatic | Out-Null
}
else {
    Invoke-ServiceController -Arguments @(
        "config",
        $serviceName,
        "binPath=",
        $quotedBinaryPath,
        "DisplayName=",
        $displayName)
}

Invoke-ServiceController -Arguments @(
    "config",
    $serviceName,
    "start=",
    "delayed-auto")
Invoke-ServiceController -Arguments @(
    "description",
    $serviceName,
    "Monitora a saude deste computador e envia heartbeats ao Sentinela Master Health Server.")
Invoke-ServiceController -Arguments @(
    "failure",
    $serviceName,
    "reset=",
    "86400",
    "actions=",
    "restart/5000/restart/15000/restart/60000")
Invoke-ServiceController -Arguments @(
    "failureflag",
    $serviceName,
    "1")

Start-Service -Name $serviceName
(Get-Service -Name $serviceName).WaitForStatus(
    "Running",
    [TimeSpan]::FromSeconds(20))

Write-Host ""
Write-Host "Sentinela Master Health Agent instalado e iniciado com sucesso."
Write-Host "Servico: $serviceName"
Write-Host "Arquivos: $installDirectory"
Write-Host "Logs: $env:ProgramData\Sentinela Master Health\Logs"
