#Requires -RunAsAdministrator

[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$ServerUrl,

    [ValidateRange(2, 60)]
    [int]$PollIntervalSeconds = 2
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$installDirectory = Join-Path $env:ProgramFiles "Sentinela Master Health\Technician"
$sourceExecutable = Join-Path $PSScriptRoot "Sentinela.Technician.exe"
$targetExecutable = Join-Path $installDirectory "Sentinela.Technician.exe"
$settingsPath = Join-Path $installDirectory "sentinela-technician-settings.json"
$startupShortcut = Join-Path ([Environment]::GetFolderPath("CommonStartup")) "Sentinela Tecnico.lnk"
$startMenuDirectory = Join-Path ([Environment]::GetFolderPath("CommonPrograms")) "Sentinela Master Health"
$startMenuShortcut = Join-Path $startMenuDirectory "Sentinela Tecnico.lnk"

if (-not (Test-Path -LiteralPath $sourceExecutable)) {
    throw "Sentinela.Technician.exe nao foi encontrado ao lado do instalador."
}

$serverUri = $null
if (-not [Uri]::TryCreate($ServerUrl, [UriKind]::Absolute, [ref]$serverUri) -or
    $serverUri.Scheme -notin @("http", "https")) {
    throw "ServerUrl deve ser um endereco HTTP ou HTTPS valido."
}

Get-Process -Name "Sentinela.Technician" -ErrorAction SilentlyContinue |
    Stop-Process -Force

New-Item -ItemType Directory -Path $installDirectory -Force | Out-Null
New-Item -ItemType Directory -Path $startMenuDirectory -Force | Out-Null
Copy-Item -LiteralPath $sourceExecutable -Destination $targetExecutable -Force

$settings = [ordered]@{
    ServerUrl = $serverUri.AbsoluteUri.TrimEnd('/')
    PollIntervalSeconds = $PollIntervalSeconds
}
$settings | ConvertTo-Json | Set-Content -LiteralPath $settingsPath -Encoding UTF8

$shell = New-Object -ComObject WScript.Shell
foreach ($shortcutPath in @($startupShortcut, $startMenuShortcut)) {
    $shortcut = $shell.CreateShortcut($shortcutPath)
    $shortcut.TargetPath = $targetExecutable
    $shortcut.WorkingDirectory = $installDirectory
    $shortcut.Description = "Alertas do Sentinela para a equipe de TI"
    $shortcut.Save()
}

Start-Process -FilePath $targetExecutable -WorkingDirectory $installDirectory
Start-Sleep -Seconds 2

$running = Get-Process -Name "Sentinela.Technician" -ErrorAction SilentlyContinue
if ($null -eq $running) {
    throw "O Sentinela Tecnico foi instalado, mas nao permaneceu em execucao."
}

Write-Host ""
Write-Host "Sentinela Tecnico instalado e iniciado com sucesso."
Write-Host "Servidor: $($serverUri.AbsoluteUri.TrimEnd('/'))"
Write-Host "Arquivos: $installDirectory"
Write-Host "Inicializacao: automatica ao entrar no Windows"
Write-Host "Icone: area proxima ao relogio do Windows"
