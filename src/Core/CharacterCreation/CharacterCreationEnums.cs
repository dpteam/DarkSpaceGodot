namespace DarkSpace.Core.CharacterCreation;

/// <summary>Режим новой игры, выбранный на экране создания персонажа.</summary>
public enum NewGameMode
{
    /// <summary>Обычная игра: прогресс, достижения и сейвы учитываются как раньше.</summary>
    Default = 0,

    /// <summary>Креатив-песочница: права песочницы, изоляция сейвов и прогресса.</summary>
    Creative = 1,
}

/// <summary>
/// Заготовка выбора сложности. Значения — только план на будущее: эффекты не реализованы,
/// а игра запускается с эталонным балансом (<c>GameDifficulty.Normal</c>).
/// </summary>
public enum PlannedDifficulty
{
    /// <summary>Сюжетная: максимум атмосферы, мягкие штрафы.</summary>
    Story = 0,

    /// <summary>Лёгкая: спокойный старт, баланс в пользу игрока.</summary>
    Easy = 1,

    /// <summary>Обычная: эталонный баланс (значение по умолчанию).</summary>
    Normal = 2,

    /// <summary>Сложная: ресурсы дороже, ошибки больнее.</summary>
    Hard = 3,

    /// <summary>Выживание: жёсткие опасности среды и ограниченные ресурсы.</summary>
    Survival = 4,
}

/// <summary>Сложность освоения профессии для подсказки на экране создания.</summary>
public enum ProfessionMastery
{
    /// <summary>Простая: понятные стартовые бонусы.</summary>
    Easy = 0,

    /// <summary>Средняя: требует внимания к ресурсам и ситуациям.</summary>
    Medium = 1,

    /// <summary>Сложная: сильные стороны раскрываются не сразу.</summary>
    Hard = 2,
}
