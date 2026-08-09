[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$ServiceName,

    [Parameter(Mandatory = $true)]
    [string]$CurrentExecutable,

    [Parameter(Mandatory = $true)]
    [string]$NewExecutable,

    [Parameter(Mandatory = $true)]
    [string]$TargetVersion,

    [Parameter(Mandatory = $true)]
    [int]$CurrentProcessId
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$logDirectory = Join-Path $env:ProgramData "Sentinela Master Health\Logs"
$logPath = Join-Path $logDirectory "sentinela-updater-$(Get-Date -Format 'yyyy-MM-dd').log"
$backupPath = "$CurrentExecutable.previous"

function Write-UpdateLog {
    param([string]$Message)

    New-Item -ItemType Directory -Path $logDirectory -Force | Out-Null
    $line = "[$(Get-Date -Format 'HH:mm:ss')] $Message"
    Add-Content -LiteralPath $logPath -Value $line -Encoding UTF8
}

function Wait-ForCurrentProcess {
    $process = Get-Process -Id $CurrentProcessId -ErrorAction SilentlyContinue
    if ($null -eq $process) {
        return
    }

    if (-not $process.WaitForExit(30000)) {
        throw "O processo atual nao encerrou dentro de 30 segundos."
    }
}

function Copy-WithRetry {
    param(
        [string]$Source,
        [string]$Destination
    )

    for ($attempt = 1; $attempt -le 10; $attempt++) {
        try {
            Copy-Item -LiteralPath $Source -Destination $Destination -Force
            return
        }
        catch {
            if ($attempt -eq 10) {
                throw
            }

            Start-Sleep -Seconds 2
        }
    }
}

try {
    Write-UpdateLog "Iniciando atualizacao para a versao $TargetVersion."

    if (-not (Test-Path -LiteralPath $CurrentExecutable)) {
        throw "O executavel atual nao foi encontrado."
    }

    if (-not (Test-Path -LiteralPath $NewExecutable)) {
        throw "O novo executavel nao foi encontrado."
    }

    Wait-ForCurrentProcess

    $service = Get-Service -Name $ServiceName
    if ($service.Status -ne "Stopped") {
        $service.WaitForStatus("Stopped", [TimeSpan]::FromSeconds(30))
    }

    Copy-WithRetry -Source $CurrentExecutable -Destination $backupPath
    Copy-WithRetry -Source $NewExecutable -Destination $CurrentExecutable

    Start-Service -Name $ServiceName
    (Get-Service -Name $ServiceName).WaitForStatus(
        "Running",
        [TimeSpan]::FromSeconds(30))

    Start-Sleep -Seconds 15
    $service = Get-Service -Name $ServiceName
    if ($service.Status -ne "Running") {
        throw "O Servico nao permaneceu em execucao apos a atualizacao."
    }

    Remove-Item -LiteralPath $NewExecutable -Force -ErrorAction SilentlyContinue
    Write-UpdateLog "Atualizacao para a versao $TargetVersion concluida."
    exit 0
}
catch {
    Write-UpdateLog "Falha na atualizacao: $($_.Exception.Message)"

    if (Test-Path -LiteralPath $backupPath) {
        try {
            $service = Get-Service -Name $ServiceName -ErrorAction SilentlyContinue
            if ($null -ne $service -and $service.Status -ne "Stopped") {
                Stop-Service -Name $ServiceName -Force
                $service.WaitForStatus("Stopped", [TimeSpan]::FromSeconds(20))
            }

            Copy-WithRetry -Source $backupPath -Destination $CurrentExecutable
            Start-Service -Name $ServiceName
            Write-UpdateLog "Versao anterior restaurada com sucesso."
        }
        catch {
            Write-UpdateLog "Falha ao restaurar a versao anterior: $($_.Exception.Message)"
        }
    }

    exit 1
}
