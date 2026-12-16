using System;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Pets;

/// <summary>Изменяемое состояние питомца в мире (позиция, здоровье, кулдауны, потребности, режим).</summary>
/// <remarks>
/// Чистые данные без ссылок на движок и без скрытой случайности. Класс не является потокобезопасным;
/// шаг выполняется детерминированно через <see cref="PetAiModel.Step"/>. Значения клампятся
/// методом <see cref="Clamp"/> в начале и конце каждого шага.
/// </remarks>
public sealed class PetState
{
    /// <summary>Идентификатор экземпляра питомца (например, <c>pet-0000000000000001</c>).</summary>
    public string PetId { get; set; } = "pet";

    /// <summary>Отображаемое имя питомца.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Ключ вида в <see cref="PetCatalog"/>.</summary>
    public string DefinitionKey { get; set; } = string.Empty;

    /// <summary>Сид экземпляра (0 — служебный/тестовый питомец).</summary>
    public ulong InstanceSeed { get; set; }

    /// <summary>Суммарное число обработанных шагов.</summary>
    public long Tick { get; set; }

    /// <summary>Уровень питомца (1…<see cref="PetProgression.MaxLevel"/>).</summary>
    public int Level { get; set; } = 1;

    /// <summary>Позиция в мире (условные единицы Phase 0 — метры).</summary>
    public Vector3D Position { get; set; } = Vector3D.Zero;

    /// <summary>Текущая скорость, м/с.</summary>
    public Vector3D Velocity { get; set; } = Vector3D.Zero;

    /// <summary>Текущее здоровье (0 — питомец без сознания).</summary>
    public double Health { get; set; }

    /// <summary>Текущий режим поведения.</summary>
    public PetAiMode Mode { get; set; } = PetAiMode.Follow;

    /// <summary>Текущая цель-угроза (0 — нет).</summary>
    public int TargetId { get; set; }

    /// <summary>Остаток кулдауна базовой атаки, с.</summary>
    public double BasicCooldownRemaining { get; set; }

    /// <summary>Остаток кулдауна особой способности, с.</summary>
    public double SpecialCooldownRemaining { get; set; }

    /// <summary>Голод: 0 — сыт, 100 — голодает.</summary>
    public double Hunger { get; set; } = PetRules.DefaultHunger;

    /// <summary>Усталость: 0 — бодр, 100 — измотан.</summary>
    public double Fatigue { get; set; } = PetRules.DefaultFatigue;

    /// <summary>Настроение: 0 — подавлен, 100 — счастлив.</summary>
    public double Mood { get; set; } = PetRules.DefaultMood;

    /// <summary>Привязанность к хозяину: 0 — чужая, 100 — преданная.</summary>
    public double Affection { get; set; } = PetRules.DefaultAffection;

    /// <summary>Остаток активной приманки/отвлечения, с.</summary>
    public double DecoySecondsRemaining { get; set; }

    /// <summary>Остаток кулдауна повторного бегства, с.</summary>
    public double FleeCooldownRemaining { get; set; }

    /// <summary>Максимальное здоровье вида на текущем уровне.</summary>
    /// <param name="definition">Описание вида.</param>
    public double MaxHealth(PetDefinition definition) => PetProgression.MaxHealth(definition, Level);

    /// <summary>Доля текущего здоровья (0…1).</summary>
    /// <param name="definition">Описание вида.</param>
    public double HealthFraction(PetDefinition definition)
    {
        double max = MaxHealth(definition);
        return max > 0 ? Math.Clamp(Health / max, 0.0, 1.0) : 0.0;
    }

    /// <summary>Возвращает глубокую копию состояния.</summary>
    public PetState Clone() => new()
    {
        PetId = PetId,
        Name = Name,
        DefinitionKey = DefinitionKey,
        InstanceSeed = InstanceSeed,
        Tick = Tick,
        Level = Level,
        Position = Position,
        Velocity = Velocity,
        Health = Health,
        Mode = Mode,
        TargetId = TargetId,
        BasicCooldownRemaining = BasicCooldownRemaining,
        SpecialCooldownRemaining = SpecialCooldownRemaining,
        Hunger = Hunger,
        Fatigue = Fatigue,
        Mood = Mood,
        Affection = Affection,
        DecoySecondsRemaining = DecoySecondsRemaining,
        FleeCooldownRemaining = FleeCooldownRemaining,
    };

    /// <summary>
    /// Клампит все поля состояния в допустимые диапазоны: уровень, здоровье, потребности,
    /// кулдауны, конечность векторов и согласованность режима «без сознания».
    /// </summary>
    /// <param name="definition">Описание вида.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="definition"/> равен <see langword="null"/>.</exception>
    public void Clamp(PetDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        Level = Math.Clamp(Level, 1, PetProgression.MaxLevel);
        double maxHealth = PetProgression.MaxHealth(definition, Level);
        Health = ClampFinite(Health, 0.0, maxHealth, maxHealth);
        Hunger = ClampFinite(Hunger, 0.0, PetRules.MaxNeed, PetRules.DefaultHunger);
        Fatigue = ClampFinite(Fatigue, 0.0, PetRules.MaxNeed, PetRules.DefaultFatigue);
        Mood = ClampFinite(Mood, 0.0, PetRules.MaxNeed, PetRules.DefaultMood);
        Affection = ClampFinite(Affection, 0.0, PetRules.MaxNeed, PetRules.DefaultAffection);
        BasicCooldownRemaining = ClampFinite(BasicCooldownRemaining, 0.0, 3600.0, 0.0);
        SpecialCooldownRemaining = ClampFinite(SpecialCooldownRemaining, 0.0, 3600.0, 0.0);
        DecoySecondsRemaining = ClampFinite(DecoySecondsRemaining, 0.0, 600.0, 0.0);
        FleeCooldownRemaining = ClampFinite(FleeCooldownRemaining, 0.0, 600.0, 0.0);
        Tick = Math.Max(0, Tick);
        if (!IsFinite(Position))
        {
            Position = Vector3D.Zero;
        }

        if (!IsFinite(Velocity))
        {
            Velocity = Vector3D.Zero;
        }

        if (!Enum.IsDefined(Mode))
        {
            Mode = PetAiMode.Follow;
        }

        if (TargetId < 0)
        {
            TargetId = 0;
        }

        if (Health <= 0.0)
        {
            Health = 0.0;
            Mode = PetAiMode.Downed;
            TargetId = 0;
            Velocity = Vector3D.Zero;
            DecoySecondsRemaining = 0.0;
        }
        else if (Mode == PetAiMode.Downed)
        {
            // Здоровье положительное после лечения — питомец приходит в себя.
            Mode = PetAiMode.Follow;
        }
    }

    /// <summary>Проверяет конечность всех компонент вектора.</summary>
    /// <param name="value">Вектор.</param>
    public static bool IsFinite(Vector3D value)
        => double.IsFinite(value.X) && double.IsFinite(value.Y) && double.IsFinite(value.Z);

    private static double ClampFinite(double value, double min, double max, double fallback)
    {
        if (!double.IsFinite(value))
        {
            return fallback;
        }

        return Math.Clamp(value, min, max);
    }
}
