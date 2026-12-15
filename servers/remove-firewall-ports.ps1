#requires -Version 5.1
<#
.SYNOPSIS
    Удаляет правило брандмауэра Windows "Dark Space Multiplayer (TCP 27500-27502)".

.DESCRIPTION
    Удаляет ранее добавленное входящее правило для портов Dark Space (TCP 27500, 27501, 27502).
    При запуске без прав администратора перезапускает себя через UAC (Start-Process -Verb RunAs).
    Перед удалением спрашивает подтверждение на русском: [Д/н].

.PARAMETER DryRun
    Только показать команду netsh, ничего не менять в брандмауэре (права администратора не нужны).

.PARAMETER NoPrompt
    Не задавать вопросов и не ждать Enter в конце (для автоматизации/тестов).
#>
[CmdletBinding()]
param(
    [switch]$DryRun,
    [switch]$NoPrompt
)

$ErrorActionPreference = 'Stop'
$ruleName = 'Dark Space Multiplayer (TCP 27500-27502)'

function Test-IsAdministrator {
    $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
    $principal = New-Object Security.Principal.WindowsPrincipal($identity)
    return $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}

# Самоповышение прав через UAC (DryRun не требует администратора).
if (-not $DryRun -and -not (Test-IsAdministrator)) {
    Write-Host 'Для удаления правила брандмауэра нужны права администратора. Запрашиваю UAC (Да)...'
    $argLine = '-NoProfile -ExecutionPolicy Bypass -File "' + $PSCommandPath + '"'
    if ($NoPrompt) { $argLine += ' -NoPrompt' }
    try {
        Start-Process -FilePath 'powershell.exe' -Verb RunAs -ArgumentList $argLine | Out-Null
        exit 0
    } catch {
        Write-Host 'Не удалось получить права администратора (UAC отклонён или недоступен).'
        Write-Host 'Запустите remove-firewall-ports.cmd от имени администратора.'
        if (-not $NoPrompt) { Read-Host 'Нажмите Enter, чтобы закрыть окно' | Out-Null }
        exit 1
    }
}

if (-not $NoPrompt) {
    $answer = Read-Host 'Удалить правило брандмауэра Dark Space (TCP 27500, 27501, 27502)? [Д/н]'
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
$deleteLine = 'netsh advfirewall firewall delete rule name="' + $ruleName + '"'
Write-Host ('Правило: ' + $ruleName)

if ($DryRun) {
    Write-Host '[dry-run] Будет выполнено:'
    Write-Host ('[dry-run]   ' + $deleteLine)
    Write-Host '[dry-run] Брандмауэр Windows не изменялся.'
    exit 0
}

$output = & netsh.exe @deleteArgs 2>&1
if ($LASTEXITCODE -ne 0) {
    Write-Host 'Правило не найдено или не удалось удалить (возможно, оно уже удалено).' -ForegroundColor Yellow
    $output | ForEach-Object { Write-Host ('  ' + $_) }
} else {
    Write-Host 'Готово: правило брандмауэра Dark Space удалено.' -ForegroundColor Green
}

if (-not $NoPrompt) { Read-Host 'Нажмите Enter, чтобы закрыть окно' | Out-Null }
exit 0
