using System;
using System.Globalization;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Attractors;

/// <summary>Один детерминированный «глючный» сэмпл креативного хаоса Аттрактора.</summary>
/// <param name="Title">Искажённый заголовок.</param>
/// <param name="Description">Бессмысленное, но безопасное описание.</param>
/// <param name="Effect">Эффект-глюк (текстом, не влияет на симуляцию).</param>
/// <param name="Warning">Хаотичное предупреждение.</param>
/// <param name="Severity">Степень хаоса 0…3.</param>
/// <param name="GlitchCode">Детерминированный код глитча.</param>
/// <param name="IsSafeForSaves">Всегда <see langword="true"/>: глюк не портит сейв.</param>
public readonly record struct CreativeChaosSample(
    string Title,
    string Description,
    string Effect,
    string Warning,
    int Severity,
    int GlitchCode,
    bool IsSafeForSaves);

/// <summary>Политика креативного/песочного режима Аттракторов.</summary>
public static class AttractorCreativePolicy
{
    /// <summary>Безопасен ли креатив для сохранений (всегда <see langword="true"/>).</summary>
    public const bool SaveSafe = true;

    /// <summary>Начисляются ли рекорды в креативе (всегда <see langword="false"/>).</summary>
    public const bool CountsForRecords = false;

    /// <summary>Начисляются ли ачивки в креативе (всегда <see langword="false"/>).</summary>
    public const bool CountsForAchievements = false;

    /// <summary>Снимается ли гейт Архитектора в креативе (всегда <see langword="true"/>).</summary>
    public const bool BypassesArchitectGate = true;

    /// <summary>Баннер креативного режима.</summary>
    public const string Banner = "КРЕАТИВ · АТТРАКТОРЫ: непонятно, что за жесть происходит";

    /// <summary>Активен ли хаос для режима.</summary>
    /// <param name="mode">Режим.</param>
    public static bool IsActive(AttractorMode mode) => mode == AttractorMode.Creative;
}

/// <summary>
/// Детерминированный генератор креативного хаоса: в креативе/песочнице Аттракторы
/// намеренно выглядят и описываются нестабильно («непонятно, что за жесть происходит»),
/// но эффекты остаются текстовыми и безопасными для сейвов.
/// </summary>
public static class AttractorCreativeChaos
{
    private static readonly string[] Titles =
    {
        "??НЕВЕДОМАЯ ВОРОНКА??", "ГЛИТЧ-СПИРАЛЬ", "ОШИБКА ГРАВИТАЦИИ", "ЗДЕСЬ БЫЛА ГАЛАКТИКА",
        "СИНГУЛЯРНОСТЬ*2", "ЭХО-ЭХО-ЭХО", "МИНУС-МИНУС-МИНУС", "ПРОСТРАНСТВО СЛОМАЛОСЬ",
    };

    private static readonly string[] Fragments =
    {
        "гравитация идёт влево, хотя должна вправо",
        "звёзды перечисляют твой инвентарь",
        "воронка пытается открыть настройки графики",
        "разлом показывает прошлый кадр",
        "сингулярность просит ещё один слой карты",
        "тёмное течение утекло в буфер обмена",
        "жернова мелют координаты в римские цифры",
        "компас показывает на ближайший чайник",
        "зеркальная физика отражает текст вверх ногами",
        "узел времени перемотал подсказку на два шага назад",
    };

    private static readonly string[] Effects =
    {
        "эффект: всё мигает, но данные целы",
        "эффект: +0 к гравитации, +100 к недоумению",
        "эффект: аномалия забыла, как называться",
        "эффект: физика временно на каникулах",
        "эффект: карта врёт, но сохраняется",
        "эффект: глюк локализован в тексте и улыбается",
    };

    private static readonly string[] Warnings =
    {
        "ВНИМАНИЕ: непонятно, что за жесть происходит",
        "ВНИМАНИЕ: креатив — рекорды и ачивки отключены, сейвы в порядке",
        "ВНИМАНИЕ: поведение Аттрактора нестабильно и не подчиняется правилам",
        "ВНИМАНИЕ: это не хардкор, это симуляция сломанного телевизора",
    };

    /// <summary>Генерирует детерминированный сэмпл хаоса для Аттрактора и шага.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="signedIndex">Знаковый индекс −1…−256.</param>
    /// <param name="step">Номер шага/кадра (может быть любым; отрицательные прижимаются).</param>
    /// <returns>Сэмпл хаоса.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если индекс вне диапазона −1…−256.</exception>
    public static CreativeChaosSample Sample(ulong worldSeed, int signedIndex, int step = 0)
    {
        AttractorIndex index = AttractorIndex.FromSigned(signedIndex);
        int safeStep = Math.Max(0, step);
        var random = new DeterministicRandom(AttractorSeeds.Creative(worldSeed, signedIndex, safeStep));
        int severity = random.NextInt(0, 4);
        string title = Titles[random.NextInt(0, Titles.Length)];
        string fragment = Fragments[random.NextInt(0, Fragments.Length)];
        string effect = Effects[random.NextInt(0, Effects.Length)];
        string warning = Warnings[random.NextInt(0, Warnings.Length)];
        string description = "Аттрактор −" + index.Ordinal.ToString(CultureInfo.InvariantCulture)
            + " в креативе: " + fragment + ".";
        return new CreativeChaosSample(
            title,
            description,
            effect,
            warning,
            severity,
            random.NextInt(0, 100000),
            IsSafeForSaves: true);
    }

    /// <summary>Короткая хаотичная строка-предупреждение для карточки/футера.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="node">Узел Аттрактора.</param>
    /// <param name="step">Номер шага.</param>
    public static string WarningLine(ulong worldSeed, AttractorNode node, int step = 0)
    {
        ArgumentNullException.ThrowIfNull(node);
        CreativeChaosSample sample = Sample(worldSeed, node.SignedIndex, step);
        return sample.Title + ": " + sample.Effect + " · " + sample.Warning;
    }
}
