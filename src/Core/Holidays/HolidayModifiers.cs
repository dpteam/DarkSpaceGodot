using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Holidays;

/// <summary>
/// Тематический вес одного тега/типа контента в относительных единицах (100 — базовый).
/// </summary>
public sealed record HolidayTagWeight
{
    /// <summary>Стабильный строковый тег контента (например, <c>"snow-ice"</c>).</summary>
    public string Tag { get; init; } = string.Empty;

    /// <summary>Относительный вес тега (положительный).</summary>
    public int WeightPermille { get; init; } = 100;
}

/// <summary>
/// Праздничные модификаторы контента и косметики — чистые функции от <c>(seed, holidayId)</c>.
/// </summary>
/// <remarks>
/// <para>
/// Phase 0-заглушка для будущих сезонных контрактов и оформления: модификаторы ничего не
/// записывают в мир и не влияют на базовый RNG. Для <see cref="HolidayIds.None"/> и неизвестного id
/// <see cref="For"/> возвращает <see cref="Neutral"/>, все поля которого совпадают с базовым
/// поведением (<c>ThemeId = "base"</c>, нулевые смещения, пустые списки, вес 100).
/// </para>
/// <para>
/// Для активного праздника значения выводятся через <see cref="DeterministicRandom"/> с сидом
/// из <see cref="HolidaySeeds.DeriveSeed"/>, поэтому одинаковые <c>(worldSeed, holidayId)</c>
/// всегда дают одинаковый результат независимо от культуры и платформы.
/// </para>
/// </remarks>
public sealed record HolidayModifiers
{
    /// <summary>Базовый идентификатор темы/палитры/скина без праздника.</summary>
    public const string BaseThemeId = "base";

    /// <summary>Базовый относительный вес контента.</summary>
    public const int BaseContentWeight = 100;

    /// <summary>Базовое затухание голоса в permille (1000 = 100 %).</summary>
    public const int BaseVoiceDecayPermille = 1000;

    /// <summary>Канонический id праздника или <see cref="HolidayIds.None"/>.</summary>
    public string HolidayId { get; init; } = HolidayIds.None;

    /// <summary>Сезонная метка праздника.</summary>
    public HolidaySeason Season { get; init; }

    /// <summary>Идентификатор косметической темы (для <see cref="HolidayIds.None"/> — <see cref="BaseThemeId"/>).</summary>
    public string ThemeId { get; init; } = BaseThemeId;

    /// <summary>Идентификатор палитры (для <see cref="HolidayIds.None"/> — <see cref="BaseThemeId"/>).</summary>
    public string PaletteId { get; init; } = BaseThemeId;

    /// <summary>Идентификатор скина/косметики (для <see cref="HolidayIds.None"/> — <see cref="BaseThemeId"/>).</summary>
    public string SkinId { get; init; } = BaseThemeId;

    /// <summary>Смещение предпочтения снежно-ледяных планет в permille (0 — без смещения).</summary>
    public int SnowIcePlanetBiasPermille { get; init; }

    /// <summary>Смещение веса подарочных коробок в permille (0 — без смещения).</summary>
    public int GiftBoxBiasPermille { get; init; }

    /// <summary>Относительный вес праздничного контента (100 — базовый).</summary>
    public int MissionContentWeight { get; init; } = BaseContentWeight;

    /// <summary>Веса тегов/типов миссий; пустой список для <see cref="HolidayIds.None"/>.</summary>
    public IReadOnlyList<HolidayTagWeight> MissionTagWeights { get; init; } = Array.Empty<HolidayTagWeight>();

    /// <summary>Тематические приветствия/строки уведомлений; пустой список для <see cref="HolidayIds.None"/>.</summary>
    public IReadOnlyList<string> GreetingLines { get; init; } = Array.Empty<string>();

    /// <summary>Транспозиция процедурного голоса в полутонах (0 — базовая).</summary>
    public int VoiceTranspose { get; init; }

    /// <summary>Затухание процедурного голоса в permille (<see cref="BaseVoiceDecayPermille"/> — базовое).</summary>
    public int VoiceDecayPermille { get; init; } = BaseVoiceDecayPermille;

    /// <summary>Модуляция процедурного голоса в permille (0 — базовая).</summary>
    public int VoiceWobblePermille { get; init; }

    /// <summary><see langword="true"/>, если модификаторы нейтральны (праздник отсутствует).</summary>
    public bool IsNeutral => string.Equals(HolidayId, HolidayIds.None, StringComparison.Ordinal);

    /// <summary>Нейтральные модификаторы, совпадающие с базовым поведением без праздника.</summary>
    public static HolidayModifiers Neutral { get; } = new();

    /// <summary>
    /// Вычисляет детерминированные модификаторы для праздника и мирового сида.
    /// </summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="holidayId">Идентификатор праздника или <see langword="null"/>.</param>
    /// <returns>
    /// <see cref="Neutral"/> для <see cref="HolidayIds.None"/> и неизвестного id;
    /// иначе — детерминированный профиль модификаторов праздника.
    /// </returns>
    public static HolidayModifiers For(ulong worldSeed, string? holidayId)
    {
        string normalized = HolidayCalendar.NormalizeOrNone(holidayId);
        if (string.Equals(normalized, HolidayIds.None, StringComparison.Ordinal))
        {
            return Neutral;
        }

        HolidayDefinition? definition = HolidayCalendar.Find(normalized);
        if (definition is null)
        {
            return Neutral;
        }

        var random = HolidaySeeds.CreateRandom(worldSeed, HolidaySeeds.ModifiersSeedTag, 0, normalized);
        int snowIceBias;
        int giftBoxBias;
        HolidayTagWeight[] tags;

        switch (normalized)
        {
            case HolidayIds.NewYear:
                snowIceBias = 120 + random.NextInt(0, 41);
                giftBoxBias = 100 + random.NextInt(0, 31);
                tags = new[]
                {
                    new HolidayTagWeight { Tag = "snow-ice", WeightPermille = 150 + random.NextInt(0, 31) },
                    new HolidayTagWeight { Tag = "holiday-cargo", WeightPermille = 130 + random.NextInt(0, 21) },
                    new HolidayTagWeight { Tag = "gift-box", WeightPermille = 120 + random.NextInt(0, 21) },
                };
                break;

            case HolidayIds.Autumn:
                snowIceBias = 0;
                giftBoxBias = 40 + random.NextInt(0, 21);
                tags = new[]
                {
                    new HolidayTagWeight { Tag = "harvest", WeightPermille = 140 + random.NextInt(0, 31) },
                    new HolidayTagWeight { Tag = "supply-run", WeightPermille = 120 + random.NextInt(0, 21) },
                };
                break;

            case HolidayIds.Horror:
                snowIceBias = 0;
                giftBoxBias = 60 + random.NextInt(0, 21);
                tags = new[]
                {
                    new HolidayTagWeight { Tag = "derelict-signal", WeightPermille = 150 + random.NextInt(0, 31) },
                    new HolidayTagWeight { Tag = "ghost-ship", WeightPermille = 130 + random.NextInt(0, 21) },
                };
                break;

            default:
                return Neutral;
        }

        string[] greetings = PickGreetingLines(normalized, random);
        return new HolidayModifiers
        {
            HolidayId = normalized,
            Season = definition.Season,
            ThemeId = definition.ThemeId,
            PaletteId = definition.PaletteHint,
            SkinId = definition.SkinHint,
            SnowIcePlanetBiasPermille = snowIceBias,
            GiftBoxBiasPermille = giftBoxBias,
            MissionContentWeight = definition.ContentWeight,
            MissionTagWeights = Array.AsReadOnly(tags),
            GreetingLines = Array.AsReadOnly(greetings),
            VoiceTranspose = definition.VoiceTranspose,
            VoiceDecayPermille = definition.VoiceDecayPermille,
            VoiceWobblePermille = definition.VoiceWobblePermille,
        };
    }

    private static string[] PickGreetingLines(string holidayId, DeterministicRandom random)
    {
        IReadOnlyList<string> phrases = HolidayPhrases.Get(holidayId);
        if (phrases.Count == 0)
        {
            return Array.Empty<string>();
        }

        int first = random.NextInt(phrases.Count);
        if (phrases.Count == 1)
        {
            return new[] { phrases[first] };
        }

        int offset = 1 + random.NextInt(phrases.Count - 1);
        int second = (first + offset) % phrases.Count;
        return new[] { phrases[first], phrases[second] };
    }
}
