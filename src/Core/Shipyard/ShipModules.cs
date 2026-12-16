using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Combat;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Shipyard;

/// <summary>Общая база детерминированного модуля корабля.</summary>
public abstract record ShipModule
{
    /// <summary>Стабильный ASCII-идентификатор модуля.</summary>
    public required string Id { get; init; }

    /// <summary>Название модуля в лоре Dark Space.</summary>
    public required string Name { get; init; }

    /// <summary>Короткое описание модуля.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>Стоимость модуля, кредиты.</summary>
    public required double Cost { get; init; }

    /// <summary>Сухая масса модуля, условные единицы.</summary>
    public required double DryMass { get; init; }

    /// <summary>
    /// Список совместимых корпусов. Пустой список для корпуса или для навесного модуля,
    /// совместимость которого определяется маской корпуса.
    /// </summary>
    public IReadOnlyList<string> CompatibleHullIds { get; init; } = Array.Empty<string>();

    /// <summary>Категория модуля.</summary>
    public abstract ShipModuleCategory Category { get; }

    /// <summary>Проверяет корректность определения модуля.</summary>
    /// <exception cref="InvalidOperationException">Если поля модуля недопустимы.</exception>
    public virtual void Validate()
    {
        if (string.IsNullOrWhiteSpace(Id) || !string.Equals(Id, Id.Trim(), StringComparison.Ordinal))
        {
            throw new InvalidOperationException("У модуля должен быть непустой Id без пробелов по краям.");
        }

        if (string.IsNullOrWhiteSpace(Name))
        {
            throw new InvalidOperationException($"У модуля «{Id}» должно быть название.");
        }

        if (!double.IsFinite(Cost) || Cost < 0.0)
        {
            throw new InvalidOperationException($"У модуля «{Id}» стоимость должна быть неотрицательной и конечной.");
        }

        if (!double.IsFinite(DryMass) || DryMass <= 0.0)
        {
            throw new InvalidOperationException($"У модуля «{Id}» сухая масса должна быть положительной и конечной.");
        }

        if (Category != ShipModuleCategory.Hull
            && Category != ShipModuleCategory.Utility
            && (CompatibleHullIds is null || CompatibleHullIds.Count == 0))
        {
            throw new InvalidOperationException($"У модуля «{Id}» должен быть список совместимых корпусов.");
        }

        if (CompatibleHullIds is not null)
        {
            for (int i = 0; i < CompatibleHullIds.Count; i++)
            {
                if (string.IsNullOrWhiteSpace(CompatibleHullIds[i]))
                {
                    throw new InvalidOperationException($"У модуля «{Id}» пустой идентификатор корпуса в совместимости.");
                }
            }
        }
    }

    /// <summary>Проверяет конечное неотрицательное число в определении модуля.</summary>
    /// <param name="value">Значение.</param>
    /// <param name="name">Имя поля.</param>
    /// <param name="allowZero">Допустим ли ноль.</param>
    protected void RequireFinite(double value, string name, bool allowZero = true)
    {
        bool valid = double.IsFinite(value) && (allowZero ? value >= 0.0 : value > 0.0);
        if (!valid)
        {
            throw new InvalidOperationException(string.Create(
                CultureInfo.InvariantCulture,
                $"У модуля «{Id}» поле {name} имеет недопустимое значение."));
        }
    }
}

/// <summary>Корпус/шасси: класс, слоты, бюджеты массы/стоимости и базовые ТТХ.</summary>
public sealed record HullModule : ShipModule
{
    /// <inheritdoc />
    public override ShipModuleCategory Category => ShipModuleCategory.Hull;

    /// <summary>Класс корабля из общей классификации.</summary>
    public required ShipType ShipClass { get; init; }

    /// <summary>Идентификатор базового боевого профиля из <see cref="ShipCombatCatalog"/>.</summary>
    public required string CombatProfileId { get; init; }

    /// <summary>Число универсальных слотов под навесное оборудование.</summary>
    public required int UtilitySlots { get; init; }

    /// <summary>Бюджет сухой массы корпуса (с модулями).</summary>
    public required double MaxDryMass { get; init; }

    /// <summary>Бюджет итоговой стоимости сборки, кредиты.</summary>
    public required double MaxCost { get; init; }

    /// <summary>Базовый трюм корпуса, единицы груза.</summary>
    public required int BaseCargoCapacity { get; init; }

    /// <summary>Базовый запас топлива корпуса, единицы массы.</summary>
    public required double BaseFuelCapacity { get; init; }

    /// <summary>Множитель предельной скорости корпуса.</summary>
    public required double SpeedMultiplier { get; init; }

    /// <summary>Множитель манёвренности корпуса.</summary>
    public required double ManeuverMultiplier { get; init; }

    /// <summary>Множитель устойчивости/демпфирования корпуса.</summary>
    public required double StabilityMultiplier { get; init; }

    /// <summary>Какие типы навесного оборудования разрешены на корпусе.</summary>
    public required UtilityKindMask AllowedUtilityKinds { get; init; }

    /// <inheritdoc />
    public override void Validate()
    {
        base.Validate();
        if (CompatibleHullIds.Count != 0)
        {
            throw new InvalidOperationException($"У корпуса «{Id}» не должно быть списка совместимых корпусов.");
        }

        if (!Enum.IsDefined(ShipClass))
        {
            throw new InvalidOperationException($"У корпуса «{Id}» неизвестный класс корабля.");
        }

        if (ShipCombatCatalog.Find(CombatProfileId) is null)
        {
            throw new InvalidOperationException($"У корпуса «{Id}» неизвестный боевой профиль «{CombatProfileId}».");
        }

        if (UtilitySlots < 1 || UtilitySlots > ShipyardRules.MaxUtilityModules)
        {
            throw new InvalidOperationException($"У корпуса «{Id}» недопустимое число слотов: {UtilitySlots}.");
        }

        RequireFinite(MaxDryMass, nameof(MaxDryMass), allowZero: false);
        RequireFinite(MaxCost, nameof(MaxCost), allowZero: false);
        if (MaxDryMass < DryMass)
        {
            throw new InvalidOperationException($"У корпуса «{Id}» бюджет сухой массы меньше массы самого корпуса.");
        }

        if (BaseCargoCapacity < 0)
        {
            throw new InvalidOperationException($"У корпуса «{Id}» трюм не может быть отрицательным.");
        }

        RequireFinite(BaseFuelCapacity, nameof(BaseFuelCapacity));
        RequireFinite(SpeedMultiplier, nameof(SpeedMultiplier), allowZero: false);
        RequireFinite(ManeuverMultiplier, nameof(ManeuverMultiplier), allowZero: false);
        RequireFinite(StabilityMultiplier, nameof(StabilityMultiplier), allowZero: false);
        if (AllowedUtilityKinds == UtilityKindMask.None)
        {
            throw new InvalidOperationException($"У корпуса «{Id}» не разрешено ни одного типа навесного оборудования.");
        }
    }
}

/// <summary>Кабина: масса, броня, обзор/уклонение и бонусы захвата.</summary>
public sealed record CabinModule : ShipModule
{
    /// <inheritdoc />
    public override ShipModuleCategory Category => ShipModuleCategory.Cabin;

    /// <summary>Добавка к броне корпуса (0..0.9).</summary>
    public double ArmorBonus { get; init; }

    /// <summary>Добавка к прочности корпуса.</summary>
    public double MaxHullBonus { get; init; }

    /// <summary>Добавка к базовому уклонению.</summary>
    public double EvasionBonus { get; init; }

    /// <summary>Добавка к максимальной дальности захвата.</summary>
    public double LockRangeBonus { get; init; }

    /// <summary>Добавка к скорости захвата, доля/с.</summary>
    public double LockRateBonus { get; init; }

    /// <inheritdoc />
    public override void Validate()
    {
        base.Validate();
        RequireFinite(ArmorBonus, nameof(ArmorBonus));
        RequireFinite(MaxHullBonus, nameof(MaxHullBonus));
        RequireFinite(EvasionBonus, nameof(EvasionBonus));
        RequireFinite(LockRangeBonus, nameof(LockRangeBonus));
        RequireFinite(LockRateBonus, nameof(LockRateBonus));
    }
}

/// <summary>Двигатель: тяга, скорость истечения и предельная скорость.</summary>
public sealed record EngineModule : ShipModule
{
    /// <inheritdoc />
    public override ShipModuleCategory Category => ShipModuleCategory.Engine;

    /// <summary>Максимальная тяга, масса·AU/с².</summary>
    public required double Thrust { get; init; }

    /// <summary>Эффективная скорость истечения v_e, AU/с.</summary>
    public required double ExhaustVelocity { get; init; }

    /// <summary>Базовая предельная скорость, AU/с.</summary>
    public required double MaxSpeed { get; init; }

    /// <inheritdoc />
    public override void Validate()
    {
        base.Validate();
        RequireFinite(Thrust, nameof(Thrust), allowZero: false);
        RequireFinite(ExhaustVelocity, nameof(ExhaustVelocity), allowZero: false);
        RequireFinite(MaxSpeed, nameof(MaxSpeed), allowZero: false);
    }
}

/// <summary>Крылья: манёвренность, скорость и устойчивость.</summary>
public sealed record WingsModule : ShipModule
{
    /// <inheritdoc />
    public override ShipModuleCategory Category => ShipModuleCategory.Wings;

    /// <summary>Множитель угловой скорости/ускорения и отзывчивости.</summary>
    public required double TurnMultiplier { get; init; }

    /// <summary>Множитель предельной скорости.</summary>
    public required double SpeedMultiplier { get; init; }

    /// <summary>Множитель углового демпфирования.</summary>
    public required double StabilityMultiplier { get; init; }

    /// <inheritdoc />
    public override void Validate()
    {
        base.Validate();
        RequireFinite(TurnMultiplier, nameof(TurnMultiplier), allowZero: false);
        RequireFinite(SpeedMultiplier, nameof(SpeedMultiplier), allowZero: false);
        RequireFinite(StabilityMultiplier, nameof(StabilityMultiplier), allowZero: false);
    }
}

/// <summary>Навесной модуль в универсальном слоте.</summary>
public sealed record UtilityModule : ShipModule
{
    /// <inheritdoc />
    public override ShipModuleCategory Category => ShipModuleCategory.Utility;

    /// <summary>Тип навесного оборудования.</summary>
    public required UtilityKind Kind { get; init; }

    /// <summary>Бонус к трюму, единицы груза.</summary>
    public int CargoBonus { get; init; }

    /// <summary>Бонус к запасу топлива, единицы массы.</summary>
    public double FuelBonus { get; init; }

    /// <summary>Бонус к ёмкости щита на сектор.</summary>
    public double ShieldCapacityBonus { get; init; }

    /// <summary>Бонус к регенерации щита в секунду.</summary>
    public double ShieldRegenBonus { get; init; }

    /// <summary>Бонус к дальности захвата.</summary>
    public double LockRangeBonus { get; init; }

    /// <summary>Бонус к скорости захвата, доля/с.</summary>
    public double LockRateBonus { get; init; }

    /// <summary>Смещение компоновки: положительное — нос, отрицательное — корма.</summary>
    public int BalanceOffset { get; init; }

    /// <summary>Оружейный чертёж для модуля <see cref="UtilityKind.Weapon"/>.</summary>
    public WeaponBlueprint? Weapon { get; init; }

    /// <inheritdoc />
    public override void Validate()
    {
        base.Validate();
        if (!Enum.IsDefined(Kind))
        {
            throw new InvalidOperationException($"У модуля «{Id}» неизвестный тип навесного оборудования.");
        }

        if (CargoBonus < 0)
        {
            throw new InvalidOperationException($"У модуля «{Id}» бонус трюма не может быть отрицательным.");
        }

        RequireFinite(FuelBonus, nameof(FuelBonus));
        RequireFinite(ShieldCapacityBonus, nameof(ShieldCapacityBonus));
        RequireFinite(ShieldRegenBonus, nameof(ShieldRegenBonus));
        RequireFinite(LockRangeBonus, nameof(LockRangeBonus));
        RequireFinite(LockRateBonus, nameof(LockRateBonus));

        if (Kind == UtilityKind.Weapon)
        {
            if (Weapon is null)
            {
                throw new InvalidOperationException($"У оружейного модуля «{Id}» отсутствует чертёж оружия.");
            }

            Weapon.Validate();
        }
        else if (Weapon is not null)
        {
            throw new InvalidOperationException($"У неоружейного модуля «{Id}» не должно быть чертежа оружия.");
        }
    }
}

/// <summary>Палитра окраски без внешних ассетов: набор цветов 0xRRGGBB.</summary>
public sealed record PaintPalette
{
    /// <summary>Стабильный идентификатор палитры.</summary>
    public required string Id { get; init; }

    /// <summary>Название палитры.</summary>
    public required string Name { get; init; }

    /// <summary>Короткое описание.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>Цвета палитры в формате 0xRRGGBB (не менее трёх).</summary>
    public required IReadOnlyList<uint> Colors { get; init; }

    /// <summary>Проверяет корректность палитры.</summary>
    /// <exception cref="InvalidOperationException">Если поля палитры недопустимы.</exception>
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Id))
        {
            throw new InvalidOperationException("У палитры должен быть непустой Id.");
        }

        if (string.IsNullOrWhiteSpace(Name))
        {
            throw new InvalidOperationException($"У палитры «{Id}» должно быть название.");
        }

        if (Colors is null || Colors.Count < 3 || Colors.Count > ShipyardRules.MaxPaletteColors)
        {
            throw new InvalidOperationException($"У палитры «{Id}» должно быть от 3 до {ShipyardRules.MaxPaletteColors} цветов.");
        }

        for (int i = 0; i < Colors.Count; i++)
        {
            if (Colors[i] > 0xFFFFFFu)
            {
                throw new InvalidOperationException($"У палитры «{Id}» цвет #{i} вне диапазона 0x000000..0xFFFFFF.");
            }
        }
    }
}

/// <summary>Эмблема-глиф без ассетов: символ и текстовое имя.</summary>
public sealed record EmblemGlyph
{
    /// <summary>Стабильный идентификатор эмблемы.</summary>
    public required string Id { get; init; }

    /// <summary>Название эмблемы.</summary>
    public required string Name { get; init; }

    /// <summary>Символ-глиф для отрисовки шрифтом/процедурно.</summary>
    public required string Glyph { get; init; }

    /// <summary>Короткое описание.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>Проверяет корректность эмблемы.</summary>
    /// <exception cref="InvalidOperationException">Если поля эмблемы недопустимы.</exception>
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Id))
        {
            throw new InvalidOperationException("У эмблемы должен быть непустой Id.");
        }

        if (string.IsNullOrWhiteSpace(Name))
        {
            throw new InvalidOperationException($"У эмблемы «{Id}» должно быть название.");
        }

        if (string.IsNullOrWhiteSpace(Glyph))
        {
            throw new InvalidOperationException($"У эмблемы «{Id}» должен быть глиф.");
        }
    }
}

/// <summary>Схема окраски: палитра, три индекса цветов и эмблема-глиф.</summary>
public sealed record PaintScheme
{
    /// <summary>Идентификатор палитры.</summary>
    public required string PaletteId { get; init; }

    /// <summary>Индекс основного цвета в палитре.</summary>
    public int PrimaryColorIndex { get; init; }

    /// <summary>Индекс вторичного цвета в палитре.</summary>
    public int SecondaryColorIndex { get; init; } = 1;

    /// <summary>Индекс акцентного цвета в палитре.</summary>
    public int AccentColorIndex { get; init; } = 2;

    /// <summary>Идентификатор эмблемы-глифа.</summary>
    public required string EmblemId { get; init; }

    /// <summary>Эталонная окраска по умолчанию: палитра «Пепел», эмблема Архитектора.</summary>
    public static PaintScheme Default => new()
    {
        PaletteId = ShipyardCatalog.DefaultPaletteId,
        PrimaryColorIndex = 0,
        SecondaryColorIndex = 1,
        AccentColorIndex = 2,
        EmblemId = ShipyardCatalog.DefaultEmblemId,
    };
}
