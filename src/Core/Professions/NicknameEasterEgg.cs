using System;
using System.Collections.Generic;
using DarkSpace.Core.Inventory;

namespace DarkSpace.Core.Professions;

/// <summary>Предложение профессии по нику игрока.</summary>
/// <param name="NormalizedNickname">Ник после нормализации.</param>
/// <param name="Professions">Рекомендуемые профессии в порядке показа.</param>
/// <param name="Greeting">Особая реплика на экране выбора.</param>
/// <param name="Lines">Дополнительные реплики (по одной на профессию или настроение).</param>
/// <param name="BonusEquipment">Особый стартовый набор, если игрок примет рекомендацию.</param>
public sealed record NicknameSuggestion(
    string NormalizedNickname,
    IReadOnlyList<ProfessionKind> Professions,
    string Greeting,
    IReadOnlyList<string> Lines,
    IReadOnlyList<ProfessionItem> BonusEquipment);

/// <summary>
/// Политика особого предложения профессий по нику.
/// </summary>
/// <remarks>
/// <para>
/// Сравнение ника: обрезаются только пробелы по краям, регистр не важен (ordinal ignore case).
/// Внутренние пробелы, дефисы и прочие символы значимы, поэтому <c>«Dart Power»</c> не совпадает
/// с <c>«DartPower»</c>. Пустой ник, <see langword="null"/> и ник с мусором по краям обрабатываются
/// безопасно.
/// </para>
/// <para>
/// Предложение никогда не выбирает профессию автоматически и не блокирует обычный выбор: это
/// данные для экрана старта. Бонусный набор применяется только по явному согласию игрока.
/// </para>
/// </remarks>
public static class NicknameEasterEgg
{
    /// <summary>Ник, для которого показывается особое предложение.</summary>
    public const string TargetNickname = "DartPower";

    private static readonly ProfessionKind[] SuggestedProfessions =
    [
        ProfessionKind.Mechanic,
        ProfessionKind.Cook,
    ];

    private static readonly string[] SuggestionLines =
    [
        "«Архи-16» уже мигает индикаторами. Похоже, он вас узнал. Или просто хочет перезагрузку.",
        "На камбузе что-то шкворчит. Если это не ужин — значит, снова эксперимент.",
    ];

    /// <summary>Нормализует ник: обрезает пробелы по краям и не меняет регистр.</summary>
    /// <param name="nickname">Исходный ник (может быть <see langword="null"/>).</param>
    /// <returns>Ник без пробелов по краям; пустая строка для пустого входа.</returns>
    public static string Normalize(string? nickname)
        => string.IsNullOrWhiteSpace(nickname) ? string.Empty : nickname.Trim();

    /// <summary>Проверяет, совпадает ли ник с целевым (без учёта регистра и пробелов по краям).</summary>
    /// <param name="nickname">Ник игрока.</param>
    public static bool IsMatch(string? nickname)
        => string.Equals(Normalize(nickname), TargetNickname, StringComparison.OrdinalIgnoreCase);

    /// <summary>Возвращает предложение профессий для ника или <see langword="null"/>.</summary>
    /// <param name="nickname">Ник игрока.</param>
    public static NicknameSuggestion? Suggest(string? nickname)
    {
        if (!IsMatch(nickname))
        {
            return null;
        }

        return new NicknameSuggestion(
            Normalize(nickname),
            SuggestedProfessions,
            "С возвращением, командир. У нас два пути: починить или приготовить. Иногда одновременно.",
            SuggestionLines,
            BuildBonusEquipment());
    }

    /// <summary>Возвращает особый стартовый бонус для рекомендованной профессии.</summary>
    /// <param name="kind">Профессия.</param>
    /// <returns>Список предметов; пустой, если профессия не входит в предложение.</returns>
    public static IReadOnlyList<ProfessionItem> BonusEquipmentFor(ProfessionKind kind) => kind switch
    {
        ProfessionKind.Mechanic =>
        [
            new ProfessionItem(ItemDefs.MultitoolMkIIId, 1),
            new ProfessionItem(ItemDefs.SuitBatteryId, 2),
        ],
        ProfessionKind.Cook =>
        [
            new ProfessionItem(ItemDefs.SaltId, 3),
            new ProfessionItem(ItemDefs.WaterId, 2),
            new ProfessionItem(ItemDefs.IceId, 2),
        ],
        _ => Array.Empty<ProfessionItem>(),
    };

    private static IReadOnlyList<ProfessionItem> BuildBonusEquipment()
    {
        var result = new List<ProfessionItem>();
        for (int i = 0; i < SuggestedProfessions.Length; i++)
        {
            result.AddRange(BonusEquipmentFor(SuggestedProfessions[i]));
        }

        return result;
    }
}