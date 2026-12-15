using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Combat;

/// <summary>Событие боевого шага или попадания (для журнала, звука и HUD).</summary>
/// <param name="Type">Тип события.</param>
/// <param name="Message">Русское описание для ленты/HUD.</param>
/// <param name="WeaponIndex">Индекс оружия/пусковой установки или −1.</param>
/// <param name="TargetId">Идентификатор цели или 0.</param>
/// <param name="Arc">Сектор щита, если событие относится к щиту.</param>
/// <param name="Amount">Урон/поглощение/восстановление/тепло в зависимости от типа.</param>
/// <param name="HitChance">Расчётная вероятность попадания для событий выстрела/ракеты.</param>
/// <param name="Remaining">Остаток щита/корпуса/энергии или время в зависимости от типа.</param>
public sealed record CombatEvent(
    CombatEventType Type,
    string Message,
    int WeaponIndex = -1,
    int TargetId = 0,
    ShieldArc Arc = ShieldArc.Fore,
    double Amount = 0.0,
    double HitChance = 0.0,
    double Remaining = 0.0);

/// <summary>Пакет урона, сформированный атакующим и применяемый к защищающемуся.</summary>
/// <param name="TargetId">Идентификатор цели (для сопоставления в бою нескольких кораблей).</param>
/// <param name="Arc">Сектор щита, в который пришёлся удар.</param>
/// <param name="Amount">Полный урон до поглощения щитом и бронёй.</param>
/// <param name="Kind">Тип урона.</param>
/// <param name="ShieldBleedFraction">Доля урона, проходящая сквозь щит (0..1).</param>
/// <param name="WeaponIndex">Индекс оружия-источника или −1.</param>
/// <param name="SourceId">Идентификатор корабля-источника (необязательно).</param>
public sealed record DamagePacket(
    int TargetId,
    ShieldArc Arc,
    double Amount,
    DamageKind Kind,
    double ShieldBleedFraction,
    int WeaponIndex = -1,
    string? SourceId = null);

/// <summary>Результат применения пакета урона к состоянию корабля.</summary>
/// <param name="Arc">Нормированный сектор щита, в который пришёлся удар.</param>
/// <param name="ShieldAbsorbed">Поглощено щитом сектора.</param>
/// <param name="ShieldOverflow">Переполнение щита, ушедшее в корпус.</param>
/// <param name="ShieldBleedthrough">Прошедшая сквозь щит доля (пробой).</param>
/// <param name="HullDamage">Фактический урон корпусу после брони.</param>
/// <param name="ShieldRemaining">Остаток щита сектора после удара.</param>
/// <param name="HullRemaining">Остаток корпуса после удара.</param>
/// <param name="ShieldDepleted">Щит сектора был пробит этим ударом.</param>
/// <param name="Destroyed">Корабль уничтожен этим ударом (или был уничтожен ранее).</param>
/// <param name="Events">События попадания.</param>
public sealed record DamageResult(
    ShieldArc Arc,
    double ShieldAbsorbed,
    double ShieldOverflow,
    double ShieldBleedthrough,
    double HullDamage,
    double ShieldRemaining,
    double HullRemaining,
    bool ShieldDepleted,
    bool Destroyed,
    IReadOnlyList<CombatEvent> Events);

/// <summary>Итог одного детерминированного боевого шага.</summary>
public sealed class CombatStepResult
{
    /// <summary>Номер обработанного шага (значение <see cref="CombatState.Tick"/> до инкремента).</summary>
    public required long Tick { get; init; }

    /// <summary>Результат команды или <see langword="null"/>, если на шаге команды не было.</summary>
    public CombatCommandResult? CommandResult { get; init; }

    /// <summary>События шага в порядке возникновения.</summary>
    public IReadOnlyList<CombatEvent> Events { get; init; } = Array.Empty<CombatEvent>();

    /// <summary>Пакеты урона, которые нужно применить к целям через <see cref="CombatSystem.ApplyDamage"/>.</summary>
    public IReadOnlyList<DamagePacket> DamagePackets { get; init; } = Array.Empty<DamagePacket>();
}
