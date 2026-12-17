using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Horror;

/// <summary>Запись реакции расы на конкретный раздражитель.</summary>
public sealed class HorrorReactionEntry
{
    /// <summary>Создаёт запись реакции.</summary>
    /// <param name="stimulus">Раздражитель.</param>
    /// <param name="reaction">Тип реакции.</param>
    /// <param name="strengthPermille">Сила реакции 0..1000.</param>
    /// <param name="note">Короткое пояснение для лора и UI.</param>
    public HorrorReactionEntry(HorrorStimulus stimulus, HorrorReaction reaction, int strengthPermille, string note)
    {
        Stimulus = stimulus;
        Reaction = reaction;
        StrengthPermille = Math.Clamp(strengthPermille, 0, 1000);
        Note = note ?? string.Empty;
    }

    /// <summary>Раздражитель.</summary>
    public HorrorStimulus Stimulus { get; }

    /// <summary>Тип реакции.</summary>
    public HorrorReaction Reaction { get; }

    /// <summary>Сила реакции 0..1000.</summary>
    public int StrengthPermille { get; }

    /// <summary>Короткое пояснение для лора и UI.</summary>
    public string Note { get; }
}

/// <summary>
/// Описание жуткой расы или существа как чистых данных.
/// </summary>
/// <remarks>
/// <para>
/// Все поля — лор и числа для детерминированных формул; никакой зависимости от движка нет.
/// Экземпляры создаются только каталогом <see cref="HorrorCatalog"/> и считаются неизменяемыми.
/// </para>
/// <para>
/// По умолчанию раса агрессивна, жестока и враждебна ко всем, включая Сектантов:
/// <see cref="HostilityToAllScore"/> и <see cref="HostilityToSectantsScore"/> отрицательны,
/// <see cref="CanAlly"/> всегда <see langword="false"/>.
/// </para>
/// </remarks>
public sealed class HorrorRaceDefinition
{
    /// <summary>Максимальное число особей в стае.</summary>
    public const int MaxPackSize = 64;

    /// <summary>Число стадий эскалации, для которых раса обязана иметь предупреждение.</summary>
    public const int WarningCount = 5;

    /// <summary>Уникальный ASCII-слаг расы (например, <c>whisper_kin</c>).</summary>
    public required string Id { get; init; }

    /// <summary>Название расы для журнала и кодекса.</summary>
    public required string Name { get; init; }

    /// <summary>Эпитет или народное прозвище.</summary>
    public required string Epithet { get; init; }

    /// <summary>Вид существа.</summary>
    public required HorrorRaceKind Kind { get; init; }

    /// <summary>Внешность: как выглядит и почему на неё больно смотреть.</summary>
    public required string Appearance { get; init; }

    /// <summary>Поведение: как охотится и что делает с добычей.</summary>
    public required string Behavior { get; init; }

    /// <summary>Издаваемые звуки.</summary>
    public required string Sounds { get; init; }

    /// <summary>Запах, который остаётся после существа.</summary>
    public required string Smell { get; init; }

    /// <summary>Следы и прочие признаки присутствия.</summary>
    public required string Tracks { get; init; }

    /// <summary>Лорная справка для кодекса.</summary>
    public required string Lore { get; init; }

    /// <summary>Уровень угрозы.</summary>
    public HorrorThreat Threat { get; init; } = HorrorThreat.Severe;

    /// <summary>Флаги черт расы.</summary>
    public HorrorTraits Traits { get; init; } = HorrorTraits.None;

    /// <summary>Ужас, который внушает присутствие расы, 0..100.</summary>
    public int Dread { get; init; } = 80;

    /// <summary>Агрессия 0..100; у хоррорных рас по умолчанию очень высокая.</summary>
    public int Aggression { get; init; } = 90;

    /// <summary>Жестокость 0..100.</summary>
    public int Cruelty { get; init; } = 90;

    /// <summary>Хитрость 0..100.</summary>
    public int Cunning { get; init; } = 60;

    /// <summary>Базовый вес выбора расы 1..100.</summary>
    public int Weight { get; init; } = 50;

    /// <summary>Минимальный размер группы.</summary>
    public int PackMin { get; init; } = 1;

    /// <summary>Максимальный размер группы.</summary>
    public int PackMax { get; init; } = 1;

    /// <summary>Есть ли иерархия с вожаком.</summary>
    public bool AlphaLed { get; init; }

    /// <summary>Название вожака (пусто, если иерархии нет).</summary>
    public string AlphaTitle { get; init; } = string.Empty;

    /// <summary>Слабые места расы (для контрмер и геймплея).</summary>
    public required IReadOnlyList<string> Weaknesses { get; init; }

    /// <summary>Чего раса боится.</summary>
    public required IReadOnlyList<string> Fears { get; init; }

    /// <summary>Реакции на раздражители; обязаны покрывать все значения <see cref="HorrorStimulus"/>.</summary>
    public required IReadOnlyList<HorrorReactionEntry> Reactions { get; init; }

    /// <summary>Типы мест, где раса может проявиться.</summary>
    public required IReadOnlyList<HorrorSiteKind> Sites { get; init; }

    /// <summary>Биомы, к которым раса привязана.</summary>
    public required IReadOnlyList<HorrorBiome> Biomes { get; init; }

    /// <summary>Предупреждения по стадиям: следы, шёпот, засада, погоня, плен.</summary>
    public required IReadOnlyList<string> Warnings { get; init; }

    /// <summary>Множитель шанса появления ночью, промилле (1000 — без изменений).</summary>
    public int NightAffinityPermille { get; init; } = 1000;

    /// <summary>Множитель шанса появления в бурю, промилле (1000 — без изменений).</summary>
    public int StormAffinityPermille { get; init; } = 1000;

    /// <summary>Скорость эскалации, промилле: больше 1000 — быстрее.</summary>
    public int EscalationPermille { get; init; } = 1000;

    /// <summary>Базовый шанс захвата при погоне, промилле.</summary>
    public int CaptureChancePermille { get; init; } = 400;

    /// <summary>Базовый шанс убийства при провале побега, промилле (ограничивается настройками).</summary>
    public int KillAppetitePermille { get; init; } = 500;

    /// <summary>Базовый шанс успешного побега из плена, промилле.</summary>
    public int EscapeBaseChancePermille { get; init; } = 300;

    /// <summary>Интерес к выкупу, промилле (0 — не берут выкуп).</summary>
    public int RansomInterestPermille { get; init; }

    /// <summary>Отношение ко всем фракциям и игроку (отрицательное — вражда).</summary>
    public int HostilityToAllScore { get; init; } = -1000;

    /// <summary>Отношение к Сектантам (даже им раса не союзник).</summary>
    public int HostilityToSectantsScore { get; init; } = -1000;

    /// <summary>Можно ли заключить союз; у хоррорных рас всегда <see langword="false"/>.</summary>
    public bool CanAlly => false;

    /// <summary>Готова ли раса к хоть какому-то обмену (выкуп, «игра»), не к союзу.</summary>
    public bool IsNegotiable { get; init; }

    /// <summary>Идентификатор трофея в каталоге наград.</summary>
    public string TrophyId { get; init; } = string.Empty;

    /// <summary>Возвращает реакцию на раздражитель; для отсутствующей записи — <see cref="HorrorReaction.Neutral"/>.</summary>
    /// <param name="stimulus">Раздражитель.</param>
    public HorrorReaction ReactionFor(HorrorStimulus stimulus)
    {
        for (int i = 0; i < Reactions.Count; i++)
        {
            if (Reactions[i].Stimulus == stimulus)
            {
                return Reactions[i].Reaction;
            }
        }

        return HorrorReaction.Neutral;
    }

    /// <summary>Возвращает силу реакции на раздражитель, 0..1000.</summary>
    /// <param name="stimulus">Раздражитель.</param>
    public int ReactionStrengthPermille(HorrorStimulus stimulus)
    {
        for (int i = 0; i < Reactions.Count; i++)
        {
            if (Reactions[i].Stimulus == stimulus)
            {
                return Reactions[i].StrengthPermille;
            }
        }

        return 0;
    }

    /// <summary>Может ли раса появиться в месте указанного типа.</summary>
    /// <param name="siteKind">Тип места.</param>
    public bool SupportsSite(HorrorSiteKind siteKind)
    {
        if (!Enum.IsDefined(typeof(HorrorSiteKind), siteKind))
        {
            return false;
        }

        for (int i = 0; i < Sites.Count; i++)
        {
            if (Sites[i] == siteKind)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Может ли раса появиться в указанном биоме.</summary>
    /// <param name="biome">Биом.</param>
    public bool SupportsBiome(HorrorBiome biome)
    {
        if (!Enum.IsDefined(typeof(HorrorBiome), biome))
        {
            return false;
        }

        for (int i = 0; i < Biomes.Count; i++)
        {
            if (Biomes[i] == biome)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Возвращает предупреждение для стадии; индекс вне диапазона приводится к границам.</summary>
    /// <param name="stage">Стадия эскалации.</param>
    public string WarningFor(HorrorEncounterStage stage)
    {
        if (Warnings.Count == 0)
        {
            return string.Empty;
        }

        int index = Math.Clamp((int)stage, 0, Warnings.Count - 1);
        return Warnings[index];
    }

    /// <summary>Проверяет, есть ли у расы указанная черта.</summary>
    /// <param name="trait">Проверяемая черта.</param>
    public bool HasTrait(HorrorTraits trait) => (Traits & trait) == trait;
}