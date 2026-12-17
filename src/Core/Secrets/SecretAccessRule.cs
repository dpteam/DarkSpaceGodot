using System;

namespace DarkSpace.Core.Secrets;

/// <summary>
/// Правило входа в секретную систему: какие условия нужно выполнить, можно ли обойти их
/// читерским флагом, одноразовый ли вход и есть ли кулдаун.
/// </summary>
/// <remarks>
/// Правило — чистые данные и не знает о состоянии игрока. Проверку выполняет
/// <see cref="SecretAccessEvaluator"/>; причины отказа перечислены в
/// <see cref="SecretAccessRefusal"/>.
/// </remarks>
public sealed record SecretAccessRule
{
    /// <summary>Максимальное число слухов, которое может требоваться для входа.</summary>
    public const int MaxRequiredRumors = 9;

    /// <summary>Максимальный требуемый ранг.</summary>
    public const int MaxRequiredRank = 10;

    /// <summary>Максимальный кулдаун повторного входа, игровые секунды (30 суток).</summary>
    public const long MaxCooldownSeconds = 2_592_000L;

    private const SecretAccessGateKind KnownGates =
        SecretAccessGateKind.Rumors
        | SecretAccessGateKind.Coordinates
        | SecretAccessGateKind.Quest
        | SecretAccessGateKind.Item
        | SecretAccessGateKind.Rank
        | SecretAccessGateKind.CheatFlag;

    /// <summary>Условия, которые должны выполниться одновременно.</summary>
    public SecretAccessGateKind RequiredGates { get; init; }

    /// <summary>Минимальный ранг для условия <see cref="SecretAccessGateKind.Rank"/>.</summary>
    public int RequiredRank { get; init; }

    /// <summary>Предмет для условия <see cref="SecretAccessGateKind.Item"/>.</summary>
    public string RequiredItemId { get; init; } = string.Empty;

    /// <summary>Квест для условия <see cref="SecretAccessGateKind.Quest"/>.</summary>
    public string RequiredQuestId { get; init; } = string.Empty;

    /// <summary>Сколько слухов нужно для условия <see cref="SecretAccessGateKind.Rumors"/>.</summary>
    public int RequiredRumors { get; init; }

    /// <summary>Разрешён ли обход условий читерским флагом (песочница).</summary>
    public bool AllowCheatFlag { get; init; }

    /// <summary>Вход одноразовый: после первого визита система закрывается.</summary>
    public bool OneShot { get; init; }

    /// <summary>Кулдаун повторного входа, игровые секунды (0 — без кулдауна).</summary>
    public long CooldownSeconds { get; init; }

    /// <summary>Требуется ли конкретное условие входа.</summary>
    /// <param name="gate">Проверяемое условие.</param>
    public bool Requires(SecretAccessGateKind gate) => (RequiredGates & gate) == gate && gate != SecretAccessGateKind.None;

    /// <summary>Есть ли у правила хотя бы одно условие, кроме читерского флага.</summary>
    public bool HasOrdinaryGates => (RequiredGates & ~SecretAccessGateKind.CheatFlag) != 0;

    /// <summary>Проверяет согласованность правила; бросает исключение при нарушении.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Если ранг, слухи или кулдаун вне диапазона.</exception>
    /// <exception cref="ArgumentException">Если условию не хватает данных или флаг неизвестен.</exception>
    public void Validate()
    {
        if ((RequiredGates & ~KnownGates) != 0)
        {
            throw new ArgumentException("Неизвестные условия входа в секретную систему.", nameof(RequiredGates));
        }

        if (Requires(SecretAccessGateKind.Rumors)
            && RequiredRumors is < 1 or > MaxRequiredRumors)
        {
            throw new ArgumentOutOfRangeException(
                nameof(RequiredRumors),
                RequiredRumors,
                $"Слухов для входа должно быть 1..{MaxRequiredRumors}.");
        }

        if (Requires(SecretAccessGateKind.Quest) && string.IsNullOrWhiteSpace(RequiredQuestId))
        {
            throw new ArgumentException("Условию-квесту нужен идентификатор квеста.", nameof(RequiredQuestId));
        }

        if (Requires(SecretAccessGateKind.Item) && string.IsNullOrWhiteSpace(RequiredItemId))
        {
            throw new ArgumentException("Условию-предмету нужен идентификатор предмета.", nameof(RequiredItemId));
        }

        if (Requires(SecretAccessGateKind.Rank) && RequiredRank is < 1 or > MaxRequiredRank)
        {
            throw new ArgumentOutOfRangeException(
                nameof(RequiredRank),
                RequiredRank,
                $"Требуемый ранг должен быть 1..{MaxRequiredRank}.");
        }

        if (RequiredRank is < 0 or > MaxRequiredRank)
        {
            throw new ArgumentOutOfRangeException(
                nameof(RequiredRank),
                RequiredRank,
                $"Ранг должен быть 0..{MaxRequiredRank}.");
        }

        if (RequiredRumors is < 0 or > MaxRequiredRumors)
        {
            throw new ArgumentOutOfRangeException(
                nameof(RequiredRumors),
                RequiredRumors,
                $"Слухов должно быть 0..{MaxRequiredRumors}.");
        }

        if (CooldownSeconds is < 0 or > MaxCooldownSeconds)
        {
            throw new ArgumentOutOfRangeException(
                nameof(CooldownSeconds),
                CooldownSeconds,
                $"Кулдаун должен быть 0..{MaxCooldownSeconds} секунд.");
        }

        if (Requires(SecretAccessGateKind.CheatFlag) && !AllowCheatFlag)
        {
            throw new ArgumentException(
                "Условие читерского флага требует AllowCheatFlag = true.",
                nameof(AllowCheatFlag));
        }

        if (RequiredItemId.Length > 64 || RequiredQuestId.Length > 64)
        {
            throw new ArgumentException("Идентификаторы предмета и квеста не длиннее 64 символов.", nameof(RequiredItemId));
        }
    }
}
