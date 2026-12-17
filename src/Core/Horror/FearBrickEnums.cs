using System;

namespace DarkSpace.Core.Horror;

/// <summary>Стадия страха игрока в модуле «Страх и кирпичи».</summary>
public enum FearLevel
{
    /// <summary>Спокойствие.</summary>
    Calm = 0,

    /// <summary>Смутное беспокойство.</summary>
    Uneasy = 1,

    /// <summary>Испуг: руки уже заметно трясутся.</summary>
    Scared = 2,

    /// <summary>Сильный испуг: порог запуска «кирпичного» эпизода.</summary>
    Terrified = 3,

    /// <summary>Паника: серия «кирпичных» всплесков с кулдауном.</summary>
    Panic = 4,
}

/// <summary>Флаги драйверов, повышающих страх в текущем тике.</summary>
[Flags]
public enum FearDriverKind
{
    /// <summary>Драйверов нет.</summary>
    None = 0,

    /// <summary>Активная хоррорная встреча (стадия из <see cref="HorrorEncounterStage"/>).</summary>
    EncounterStage = 1 << 0,

    /// <summary>Темнота вокруг.</summary>
    Darkness = 1 << 1,

    /// <summary>Гроза.</summary>
    Storm = 1 << 2,

    /// <summary>Вспышка молнии.</summary>
    LightningFlash = 1 << 3,

    /// <summary>Скрип или резкий звук.</summary>
    SharpSound = 1 << 4,

    /// <summary>Игрок видит чудовище.</summary>
    MonsterSight = 1 << 5,

    /// <summary>Погоня.</summary>
    Chase = 1 << 6,

    /// <summary>Низкий рассудок.</summary>
    LowSanity = 1 << 7,

    /// <summary>Одиночество: рядом нет напарников.</summary>
    Isolation = 1 << 8,
}

/// <summary>Флаги модификаторов, снижающих страх или меняющих его рост.</summary>
[Flags]
public enum FearModifierKind
{
    /// <summary>Модификаторов нет.</summary>
    None = 0,

    /// <summary>Игрок в безопасной зоне.</summary>
    SafeZone = 1 << 0,

    /// <summary>Есть источник света.</summary>
    Light = 1 << 1,

    /// <summary>Игрок не смотрит в глаза угрозе.</summary>
    EyeContactAvoided = 1 << 2,

    /// <summary>Действует успокоительное.</summary>
    Sedative = 1 << 3,

    /// <summary>Напарник поддерживает игрока.</summary>
    CoopSupport = 1 << 4,

    /// <summary>Игрок в укрытии.</summary>
    Cover = 1 << 5,

    /// <summary>Рядом есть хотя бы один напарник.</summary>
    AllyPresence = 1 << 6,
}

/// <summary>Тип кирпича, который выпадает при сильном испуге.</summary>
public enum BrickKind
{
    /// <summary>Обычный полнотелый кирпич.</summary>
    Standard = 0,

    /// <summary>Пустотелый кирпич: легче, чуть более упругий.</summary>
    Hollow = 1,

    /// <summary>Глиняный кирпич немного меньшего размера.</summary>
    Clay = 2,

    /// <summary>Армированный тяжёлый кирпич.</summary>
    Reinforced = 3,
}

/// <summary>Причина всплеска спавна кирпичей.</summary>
public enum BrickSpawnCause
{
    /// <summary>Пересечение порога сильного испуга (<see cref="FearLevel.Terrified"/>).</summary>
    TerrifiedThreshold = 0,

    /// <summary>Пересечение порога паники (<see cref="FearLevel.Panic"/>).</summary>
    PanicBurst = 1,

    /// <summary>Продолжение серии всплесков, пока держится паника.</summary>
    PanicSeries = 2,
}

/// <summary>Вид реплики/данных для презентации «кирпичного» события.</summary>
public enum FearBrickLineKind
{
    /// <summary>Субтитр.</summary>
    Subtitle = 0,

    /// <summary>Текст для озвучки TTS.</summary>
    Tts = 1,

    /// <summary>Тост в HUD.</summary>
    Toast = 2,

    /// <summary>Запись в бортовой дневник.</summary>
    Diary = 3,

    /// <summary>Заголовок жёлтой прессы/СМИ.</summary>
    Media = 4,

    /// <summary>Реакция питомца.</summary>
    PetReaction = 5,

    /// <summary>Реплика кооп-напарника.</summary>
    CoopReaction = 6,

    /// <summary>Текст достижения.</summary>
    Achievement = 7,

    /// <summary>Идентификатор звукового эффекта.</summary>
    SoundCue = 8,

    /// <summary>Идентификатор визуального эффекта.</summary>
    VisualCue = 9,
}

/// <summary>Способ использования подобранного кирпича (данные без инвентаря).</summary>
public enum BrickUseKind
{
    /// <summary>Бросить кирпич.</summary>
    Throw = 0,

    /// <summary>Использовать как строительный материал.</summary>
    Material = 1,

    /// <summary>Оставить как декоративный трофей.</summary>
    Decoration = 2,
}
