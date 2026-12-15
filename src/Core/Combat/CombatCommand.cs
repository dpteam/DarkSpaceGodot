using System;

namespace DarkSpace.Core.Combat;

/// <summary>Команда боевой подсистеме корабля (интент пилота/экипажа).</summary>
/// <remarks>
/// В Phase 0 команда передаётся напрямую в <see cref="CombatSystem.Step"/>; при будущей интеграции
/// она станет частью <c>IGameCommand</c>/<c>CommandCodec</c> без изменения семантики полей.
/// </remarks>
public sealed record CombatCommand
{
    /// <summary>Тип команды.</summary>
    public required CombatCommandKind Kind { get; init; }

    /// <summary>Пипсы ENG (для <see cref="CombatCommandKind.SetPowerDistribution"/>).</summary>
    public int EngPips { get; init; }

    /// <summary>Пипсы SYS (для <see cref="CombatCommandKind.SetPowerDistribution"/>).</summary>
    public int SysPips { get; init; }

    /// <summary>Пипсы WEP (для <see cref="CombatCommandKind.SetPowerDistribution"/>).</summary>
    public int WepPips { get; init; }

    /// <summary>Индекс оружия/пусковой установки (−1 — автовыбор для пуска ракет).</summary>
    public int WeaponIndex { get; init; } = -1;

    /// <summary>Идентификатор цели (0 — снять цель; для <see cref="CombatCommandKind.Aim"/>).</summary>
    public int TargetId { get; init; }

    /// <summary>Создаёт команду распределения энергии по шинам ENG/SYS/WEP.</summary>
    /// <param name="eng">Пипсы ENG.</param>
    /// <param name="sys">Пипсы SYS.</param>
    /// <param name="wep">Пипсы WEP.</param>
    public static CombatCommand SetPowerDistribution(int eng, int sys, int wep)
        => new() { Kind = CombatCommandKind.SetPowerDistribution, EngPips = eng, SysPips = sys, WepPips = wep };

    /// <summary>Создаёт команду выстрела/переключения оружия.</summary>
    /// <param name="weaponIndex">Индекс оружейного слота.</param>
    public static CombatCommand FireWeapon(int weaponIndex)
        => new() { Kind = CombatCommandKind.FireWeapon, WeaponIndex = weaponIndex };

    /// <summary>Создаёт команду пуска ракеты.</summary>
    /// <param name="launcherIndex">Индекс пусковой установки или −1 для выбора первой подходящей.</param>
    public static CombatCommand LaunchMissile(int launcherIndex = -1)
        => new() { Kind = CombatCommandKind.LaunchMissile, WeaponIndex = launcherIndex };

    /// <summary>Создаёт команду переключения ECM/контрмер.</summary>
    public static CombatCommand ToggleEcm()
        => new() { Kind = CombatCommandKind.ToggleEcm };

    /// <summary>Создаёт команду выбора цели (0 — снять цель).</summary>
    /// <param name="targetId">Идентификатор цели.</param>
    public static CombatCommand Aim(int targetId)
        => new() { Kind = CombatCommandKind.Aim, TargetId = targetId };
}

/// <summary>Результат применения команды в боевом шаге.</summary>
/// <param name="Accepted">Команда принята и выполнена.</param>
/// <param name="Reason">Причина отказа (<see cref="CombatRejectReason.None"/> при успехе).</param>
/// <param name="Message">Текст для HUD/журнала (пустой при успехе).</param>
public readonly record struct CombatCommandResult(bool Accepted, CombatRejectReason Reason, string Message)
{
    /// <summary>Успешный результат команды.</summary>
    public static CombatCommandResult Ok() => new(true, CombatRejectReason.None, string.Empty);

    /// <summary>Отказ команды с причиной и русским сообщением.</summary>
    /// <param name="reason">Причина отказа.</param>
    /// <param name="message">Текст отказа.</param>
    public static CombatCommandResult Reject(CombatRejectReason reason, string message)
        => new(false, reason, message);
}

/// <summary>Русские сообщения отказов и событий боевой подсистемы.</summary>
internal static class CombatMessages
{
    public static string ArcName(ShieldArc arc) => arc switch
    {
        ShieldArc.Fore => "нос",
        ShieldArc.Aft => "корма",
        ShieldArc.Port => "левый борт",
        ShieldArc.Starboard => "правый борт",
        _ => "сектор",
    };

    public static string Reject(CombatRejectReason reason, string? detail = null) => reason switch
    {
        CombatRejectReason.InvalidCommand => "Некорректная боевая команда.",
        CombatRejectReason.InvalidPowerDistribution => "Распределение энергии недопустимо: сумма пипсов должна равняться лимиту реактора.",
        CombatRejectReason.InvalidWeaponIndex => "Такого оружейного гнезда нет.",
        CombatRejectReason.WrongWeaponType => "Это гнездо не подходит для данной команды.",
        CombatRejectReason.NoTarget => "Цель не выбрана: сначала наведитесь на корабль.",
        CombatRejectReason.InvalidTarget => "Недопустимый идентификатор цели.",
        CombatRejectReason.ShipDestroyed => "Корабль уничтожен — системы молчат.",
        CombatRejectReason.Overheated => "Перегрев: оружие заблокировано до остывания реактора.",
        CombatRejectReason.Cooldown => "Оружие ещё не готово к следующему выстрелу.",
        CombatRejectReason.NoEnergy => "Недостаточно энергии на шине WEP.",
        CombatRejectReason.NoAmmo => "Боезапас этого гнезда исчерпан.",
        CombatRejectReason.OutsideFiringArc => "Цель вне сектора обстрела.",
        CombatRejectReason.TooClose => "Цель слишком близко для этого оружия.",
        CombatRejectReason.OutOfRange => "Цель вне дальности оружия.",
        CombatRejectReason.NoLock => "Нет захвата цели для ракетного пуска.",
        CombatRejectReason.TargetJammed => "Цель глушит захват: активен ECM.",
        CombatRejectReason.NoEcmCharges => "Заряды ECM/контрмер исчерпаны.",
        CombatRejectReason.EcmCooldown => "ECM/контрмеры ещё перезаряжаются.",
        _ => detail ?? "Команда отклонена.",
    };
}
