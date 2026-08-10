#Requires -RunAsAdministrator

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$installDirectory = Join-Path $env:ProgramFiles "Sentinela Master Health\Technician"
$startupShortcut = Join-Path ([Environment]::GetFolderPath("CommonStartup")) "Sentinela Tecnico.lnk"
$startMenuShortcut = Join-Path ([Environment]::GetFolderPath("CommonPrograms")) "Sentinela Master Health\Sentinela Tecnico.lnk"

Get-Process -Name "Sentinela.Technician" -ErrorAction SilentlyContinue |
    Stop-Process -Force

foreach ($shortcutPath in @($startupShortcut, $startMenuShortcut)) {
    if (Test-Path -LiteralPath $shortcutPath) {
        Remove-Item -LiteralPath $shortcutPath -Force
    }
}

if (Test-Path -LiteralPath $installDirectory) {
    Remove-Item -LiteralPath $installDirectory -Recurse -Force
}

Write-Host "Sentinela Tecnico removido com sucesso."
