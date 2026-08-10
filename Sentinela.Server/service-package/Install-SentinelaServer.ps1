#Requires -RunAsAdministrator

[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$PublicUrl,

    [string]$DownloadCode,

    [ValidateRange(0, 86400)]
    [int]$UpdateRolloutSeconds = 3600,

    [switch]$PauseAgentUpdates,

    [switch]$AllowPublicNetwork
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$serviceName = "SentinelaMasterHealthServer"
$displayName = "Sentinela Master Health Server"
$installDirectory = Join-Path $env:ProgramFiles "Sentinela Master Health\Server"
$dataDirectory = Join-Path $env:ProgramData "Sentinela Master Health\Server"
$sourceExecutable = Join-Path $PSScriptRoot "Sentinela.Server.exe"
$targetExecutable = Join-Path $installDirectory "Sentinela.Server.exe"
$settingsPath = Join-Path $installDirectory "sentinela-server-settings.json"
$firewallRuleName = "Sentinela Master Health Server"
$scExecutable = Join-Path $env:SystemRoot "System32\sc.exe"

function Invoke-ServiceController {
    param([string[]]$Arguments)

    & $scExecutable @Arguments | Out-Host
    if ($LASTEXITCODE -ne 0) {
        throw "O comando sc.exe falhou com o codigo $LASTEXITCODE."
    }
}

function New-DownloadCode {
    $bytes = New-Object byte[] 4
    $generator = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    try {
        $generator.GetBytes($bytes)
    }
    finally {
        $generator.Dispose()
    }

    return -join ($bytes | ForEach-Object { $_.ToString("X2") })
}

function Wait-ForPanel {
    param([string]$Url)

    for ($attempt = 1; $attempt -le 15; $attempt++) {
        try {
            $response = Invoke-WebRequest `
                -UseBasicParsing `
                -Uri $Url `
                -TimeoutSec 5
            if ($response.StatusCode -eq 200) {
                return
            }
        }
        catch {
            if ($attempt -eq 15) {
                throw
            }
        }

        Start-Sleep -Seconds 2
    }

    throw "O Servico iniciou, mas o painel nao respondeu com HTTP 200."
}

if (-not (Test-Path -LiteralPath $sourceExecutable)) {
    throw "Sentinela.Server.exe nao foi encontrado ao lado do instalador."
}

$publicUri = $null
if (-not [Uri]::TryCreate($PublicUrl, [UriKind]::Absolute, [ref]$publicUri) -or
    $publicUri.Scheme -ne "http") {
    throw "PublicUrl deve ser um endereco HTTP valido, por exemplo http://192.168.0.10:5080."
}

if ([string]::IsNullOrWhiteSpace($DownloadCode) -and
    (Test-Path -LiteralPath $settingsPath)) {
    try {
        $existingSettings = Get-Content -LiteralPath $settingsPath -Raw |
            ConvertFrom-Json
        $DownloadCode = $existingSettings.SENTINELA_DOWNLOAD_CODE
    }
    catch {
        Write-Warning "A configuracao anterior nao pode ser lida; um novo codigo sera gerado."
    }
}

if ([string]::IsNullOrWhiteSpace($DownloadCode)) {
    $DownloadCode = New-DownloadCode
}

$service = Get-Service -Name $serviceName -ErrorAction SilentlyContinue
if ($null -ne $service -and $service.Status -ne "Stopped") {
    Stop-Service -Name $serviceName -Force
    $service.WaitForStatus("Stopped", [TimeSpan]::FromSeconds(30))
}

$otherServers = @(Get-Process -Name "Sentinela.Server" -ErrorAction SilentlyContinue)
if ($otherServers.Count -gt 0) {
    throw "Encerre o Sentinela Server aberto manualmente e execute o instalador novamente."
}

New-Item -ItemType Directory -Path $installDirectory -Force | Out-Null
New-Item -ItemType Directory -Path $dataDirectory -Force | Out-Null
Copy-Item -LiteralPath $sourceExecutable -Destination $targetExecutable -Force

Get-ChildItem -LiteralPath $PSScriptRoot -File -Filter "*.dll" |
    ForEach-Object {
        Copy-Item `
            -LiteralPath $_.FullName `
            -Destination (Join-Path $installDirectory $_.Name) `
            -Force
    }

foreach ($directoryName in @("wwwroot", "package-content", "downloads")) {
    $sourceDirectory = Join-Path $PSScriptRoot $directoryName
    if (-not (Test-Path -LiteralPath $sourceDirectory -PathType Container)) {
        throw "A pasta obrigatoria '$directoryName' nao foi encontrada no pacote."
    }

    Copy-Item `
        -LiteralPath $sourceDirectory `
        -Destination $installDirectory `
        -Recurse `
        -Force
}

$settings = [ordered]@{
    SENTINELA_LISTEN_URL = "http://0.0.0.0:$($publicUri.Port)"
    SENTINELA_PUBLIC_URL = $publicUri.AbsoluteUri.TrimEnd('/')
    SENTINELA_DOWNLOAD_CODE = $DownloadCode
    SENTINELA_UPDATE_ROLLOUT_SECONDS = $UpdateRolloutSeconds.ToString()
    SENTINELA_AGENT_UPDATES_ENABLED = (-not $PauseAgentUpdates.IsPresent).ToString().ToLowerInvariant()
    SENTINELA_DATA_DIRECTORY = $dataDirectory
}

$settings |
    ConvertTo-Json |
    Set-Content -LiteralPath $settingsPath -Encoding UTF8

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
    "Recebe heartbeats, disponibiliza o painel e distribui atualizacoes do Sentinela Agent.")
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

$existingRule = Get-NetFirewallRule `
    -DisplayName $firewallRuleName `
    -ErrorAction SilentlyContinue
if ($null -ne $existingRule) {
    $existingRule | Remove-NetFirewallRule
}

$firewallProfiles = if ($AllowPublicNetwork.IsPresent) {
    "Any"
}
else {
    "Domain,Private"
}

New-NetFirewallRule `
    -DisplayName $firewallRuleName `
    -Direction Inbound `
    -Action Allow `
    -Program $targetExecutable `
    -Protocol TCP `
    -LocalPort $publicUri.Port `
    -Profile $firewallProfiles | Out-Null

Start-Service -Name $serviceName
(Get-Service -Name $serviceName).WaitForStatus(
    "Running",
    [TimeSpan]::FromSeconds(30))

$localUrl = "http://127.0.0.1:$($publicUri.Port)/"
Wait-ForPanel -Url $localUrl

Write-Host ""
Write-Host "Sentinela Master Health Server instalado e iniciado com sucesso."
Write-Host "Servico: $serviceName"
Write-Host "Painel local: $localUrl"
Write-Host "Painel na rede: $($publicUri.AbsoluteUri.TrimEnd('/'))/"
Write-Host "Codigo temporario de download: $DownloadCode"
Write-Host "Perfis do Firewall: $firewallProfiles"
Write-Host "Arquivos e configuracao: $installDirectory"
Write-Host "Cadastros persistentes: $dataDirectory"
Write-Host "Logs do Servico: Visualizador de Eventos do Windows"
