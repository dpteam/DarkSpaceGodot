#requires -Version 5.1
<#
.SYNOPSIS
    Разрешает входящие порты Dark Space в брандмауэре Windows (TCP 27500, 27501, 27502).

.DESCRIPTION
    Добавляет правило брандмауэра "Dark Space Multiplayer (TCP 27500-27502)" для всех профилей.
    При запуске без прав администратора перезапускает себя через UAC (Start-Process -Verb RunAs).
    Перед добавлением спрашивает подтверждение на русском: [Д/н].

    Порты:
      27500/TCP — мастер (HTTP REST)
      27501/TCP — релей (TCP-туннель)
      27502/TCP — прямой хост игры (directPort)

.PARAMETER DryRun
    Только показать команды netsh, ничего не менять в брандмауэре (права администратора не нужны).

.PARAMETER NoPrompt
    Не задавать вопросов и не ждать Enter в конце (для автоматизации/тестов).

.EXAMPLE
    allow-firewall-ports.cmd
    powershell -NoProfile -ExecutionPolicy Bypass -File servers\allow-firewall-ports.ps1
    powershell -NoProfile -ExecutionPolicy Bypass -File servers\allow-firewall-ports.ps1 -DryRun -NoPrompt
#>
[CmdletBinding()]
param(
    [switch]$DryRun,
    [switch]$NoPrompt
)

$ErrorActionPreference = 'Stop'
$ruleName = 'Dark Space Multiplayer (TCP 27500-27502)'
$portList = '27500,27501,27502'

function Test-IsAdministrator {
    $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
    $principal = New-Object Security.Principal.WindowsPrincipal($identity)
    return $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}

function Format-NetshLine {
    param([string]$Arguments)
    return ('netsh ' + $Arguments)
}

# Самоповышение прав через UAC (DryRun не требует администратора).
if (-not $DryRun -and -not (Test-IsAdministrator)) {
    Write-Host 'Для изменения правил брандмауэра нужны права администратора. Запрашиваю UAC (Да)...'
    $argLine = '-NoProfile -ExecutionPolicy Bypass -File "' + $PSCommandPath + '"'
    if ($NoPrompt) { $argLine += ' -NoPrompt' }
    try {
        Start-Process -FilePath 'powershell.exe' -Verb RunAs -ArgumentList $argLine | Out-Null
        exit 0
    } catch {
        Write-Host 'Не удалось получить права администратора (UAC отклонён или недоступен).'
        Write-Host 'Запустите allow-firewall-ports.cmd от имени администратора.'
        if (-not $NoPrompt) { Read-Host 'Нажмите Enter, чтобы закрыть окно' | Out-Null }
        exit 1
    }
}

# Подтверждение пользователя (по умолчанию — Да, пустой Enter = Да).
if (-not $NoPrompt) {
    $answer = Read-Host 'Разрешить входящие порты Dark Space (TCP 27500, 27501, 27502) в брандмауэре Windows? [Д/н]'
    if ($null -eq $answer) { $answer = '' }
    $normalized = $answer.Trim().ToLowerInvariant()
    $allowed = @('', 'д', 'да', 'd', 'da', 'y', 'yes')
    if ($allowed -notcontains $normalized) {
        Write-Host 'Отменено — правила брандмауэра не изменялись.'
        Read-Host 'Нажмите Enter, чтобы закрыть окно' | Out-Null
        exit 0
    }
}

$deleteArgs = @('advfirewall', 'firewall', 'delete', 'rule', ('name=' + $ruleName))
$addArgs = @(
    'advfirewall', 'firewall', 'add', 'rule',
    ('name=' + $ruleName),
    'dir=in', 'action=allow', 'protocol=TCP',
    ('localport=' + $portList),
    'profile=any', 'enable=yes'
)

$deleteLine = Format-NetshLine ('advfirewall firewall delete rule name="' + $ruleName + '"')
$addLine = Format-NetshLine ('advfirewall firewall add rule name="' + $ruleName + '" dir=in action=allow protocol=TCP localport=' + $portList + ' profile=any enable=yes')

Write-Host ('Правило: ' + $ruleName)

if ($DryRun) {
    Write-Host '[dry-run] Сначала удалить старое правило с тем же именем (если есть):'
    Write-Host ('[dry-run]   ' + $deleteLine)
    Write-Host '[dry-run] Затем добавить правило:'
    Write-Host ('[dry-run]   ' + $addLine)
    Write-Host '[dry-run] Брандмауэр Windows не изменялся.'
    exit 0
}

# Удаляем старое правило с тем же именем, чтобы не плодить дубликаты (ошибка "нет правила" ожидаема).
try { & netsh.exe @deleteArgs 2>&1 | Out-Null } catch { }

$output = & netsh.exe @addArgs 2>&1
if ($LASTEXITCODE -ne 0) {
    Write-Host 'Не удалось добавить правило брандмауэра:' -ForegroundColor Red
    $output | ForEach-Object { Write-Host ('  ' + $_) }
    Read-Host 'Нажмите Enter, чтобы закрыть окно' | Out-Null
    exit 1
}

Write-Host 'Готово: входящие порты Dark Space (TCP 27500, 27501, 27502) разрешены в брандмауэре Windows.' -ForegroundColor Green
Write-Host '  TCP 27500 — мастер (HTTP REST)'
Write-Host '  TCP 27501 — релей (TCP-туннель)'
Write-Host '  TCP 27502 — прямой хост игры (directPort)'
Write-Host ''
try {
    & netsh.exe advfirewall firewall show rule ('name=' + $ruleName) 2>&1 | Select-Object -First 12 | ForEach-Object { Write-Host ('  ' + $_) }
} catch { }

if (-not $NoPrompt) { Read-Host 'Нажмите Enter, чтобы закрыть окно' | Out-Null }
exit 0
