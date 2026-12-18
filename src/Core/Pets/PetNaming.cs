using System;

namespace DarkSpace.Core.Pets;

/// <summary>
/// Детерминированные имена и короткие подписи состояния питомца (настроение, режим, потребности).
/// </summary>
/// <remarks>
/// Не использует системные часы, платформенные генераторы и хеши: имя выводится из
/// <see cref="PetSeeds"/> и <see cref="PetCatalog.PetNames"/>, подписи — чистые функции чисел/перечислений.
/// </remarks>
public static class PetNaming
{
    /// <summary>Максимальная длина отображаемого имени питомца.</summary>
    public const int MaxNameLength = 48;

    /// <summary>
    /// Возвращает детерминированное имя для экземпляра вида: пустое/пробельное имя заменяется
    /// названием вида (при нулевом сиде) или записью из <see cref="PetCatalog.PetNames"/> по сиду.
    /// </summary>
    /// <param name="definition">Описание вида.</param>
    /// <param name="instanceSeed">Сид экземпляра (0 — служебный питомец).</param>
    /// <param name="preferredName">Желаемое имя (может быть <see langword="null"/> или пустым).</param>
    /// <returns>Имя длиной не более <see cref="MaxNameLength"/> символов.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="definition"/> равен <see langword="null"/>.</exception>
    public static string ResolveName(PetDefinition definition, ulong instanceSeed, string? preferredName)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (!string.IsNullOrWhiteSpace(preferredName))
        {
            return Truncate(preferredName.Trim());
        }

        return DeriveName(definition, instanceSeed);
    }

    /// <summary>
    /// Детерминированно выводит имя из сида экземпляра (без учёта предпочтительного имени).
    /// Одинаковый сид и вид всегда дают одинаковое имя; нулевой сид даёт название вида.
    /// </summary>
    /// <param name="definition">Описание вида.</param>
    /// <param name="instanceSeed">Сид экземпляра.</param>
    /// <returns>Имя длиной не более <see cref="MaxNameLength"/> символов.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="definition"/> равен <see langword="null"/>.</exception>
    public static string DeriveName(PetDefinition definition, ulong instanceSeed)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (instanceSeed == 0UL || PetCatalog.PetNames.Count == 0)
        {
            return Truncate(definition.Title);
        }

        ulong root = PetSeeds.Root(0UL);
        ulong hash = PetSeeds.For(root, PetSeedPurpose.NamePick, instanceSeed, 0L, 0);
        int index = PetSeeds.Range(hash, 0, PetCatalog.PetNames.Count);
        return Truncate(PetCatalog.PetNames[index]);
    }

    /// <summary>
    /// Подпись настроения по шкале 0…100: «счастлив», «доволен», «спокоен», «уныл», «подавлен».
    /// Неконечные значения трактуются как нейтральные (60).
    /// </summary>
    /// <param name="mood">Настроение 0…100.</param>
    public static string MoodLabel(double mood)
    {
        double value = double.IsFinite(mood) ? Math.Clamp(mood, 0.0, PetRules.MaxNeed) : PetRules.DefaultMood;
        if (value >= 80.0)
        {
            return "счастлив";
        }

        if (value >= 60.0)
        {
            return "доволен";
        }

        if (value >= 40.0)
        {
            return "спокоен";
        }

        if (value >= 20.0)
        {
            return "уныл";
        }

        return "подавлен";
    }

    /// <summary>Подпись режима поведения для HUD и панели.</summary>
    /// <param name="mode">Режим поведения.</param>
    public static string ModeLabel(PetAiMode mode) => mode switch
    {
        PetAiMode.Follow => "следует",
        PetAiMode.Stay => "ждёт на месте",
        PetAiMode.Attack => "атакует",
        PetAiMode.Defend => "защищает",
        PetAiMode.Return => "возвращается",
        PetAiMode.Flee => "убегает к хозяину",
        PetAiMode.Downed => "без сознания",
        _ => "неизвестно",
    };

    /// <summary>Подпись команды для подсказок и журнала.</summary>
    /// <param name="command">Команда питомцу.</param>
    public static string CommandLabel(PetCommand command) => command switch
    {
        PetCommand.Follow => "следовать",
        PetCommand.Stay => "стоять",
        PetCommand.Attack => "атаковать",
        PetCommand.Defend => "защищать",
        PetCommand.Return => "вернуться",
        PetCommand.Play => "играть",
        PetCommand.Feed => "кормить",
        PetCommand.Special => "способность",
        _ => "неизвестная",
    };

    /// <summary>Подпись редкости вида.</summary>
    /// <param name="rarity">Редкость.</param>
    public static string RarityLabel(PetRarity rarity) => rarity switch
    {
        PetRarity.Common => "обычный",
        PetRarity.Uncommon => "необычный",
        PetRarity.Rare => "редкий",
        PetRarity.Legendary => "легендарный",
        _ => "обычный",
    };

    /// <summary>Подпись архетипа (боевой роли) вида.</summary>
    /// <param name="archetype">Архетип.</param>
    public static string ArchetypeLabel(PetArchetype archetype) => archetype switch
    {
        PetArchetype.Brawler => "боец",
        PetArchetype.Guardian => "защитник",
        PetArchetype.Support => "поддержка",
        PetArchetype.Scout => "разведчик",
        PetArchetype.Decoy => "отвлекающий",
        PetArchetype.Trickster => "трюкач",
        PetArchetype.Tank => "танк",
        PetArchetype.Healer => "целитель",
        _ => "неизвестно",
    };

    /// <summary>Подпись размера питомца.</summary>
    /// <param name="size">Размер.</param>
    public static string SizeLabel(PetSize size) => size switch
    {
        PetSize.Tiny => "крошечный",
        PetSize.Small => "маленький",
        PetSize.Medium => "средний",
        PetSize.Large => "крупный",
        _ => "средний",
    };

    /// <summary>Подпись черты характера.</summary>
    /// <param name="trait">Черта.</param>
    public static string TraitLabel(PetTrait trait) => trait switch
    {
        PetTrait.Lazy => "ленивый",
        PetTrait.Skittish => "пугливый",
        PetTrait.Aggressive => "агрессивный",
        PetTrait.Grumpy => "ворчливый",
        PetTrait.Playful => "игривый",
        PetTrait.Gluttonous => "прожорливый",
        PetTrait.Jealous => "ревнивый",
        _ => "неизвестно",
    };

    /// <summary>Подпись вида эффекта особой способности.</summary>
    /// <param name="kind">Вид эффекта.</param>
    public static string EffectLabel(PetEffectKind kind) => kind switch
    {
        PetEffectKind.Damage => "урон",
        PetEffectKind.Shield => "щит",
        PetEffectKind.Heal => "лечение",
        PetEffectKind.Slow => "замедление",
        PetEffectKind.Fear => "страх",
        PetEffectKind.Mark => "метка",
        PetEffectKind.Taunt => "отвлечение",
        _ => "эффект",
    };

    private static string Truncate(string value)
        => value.Length <= MaxNameLength ? value : value[..MaxNameLength];
}
