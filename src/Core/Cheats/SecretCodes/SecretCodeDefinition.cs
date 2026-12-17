using System.Collections.Generic;

namespace DarkSpace.Core.Cheats.SecretCodes;

/// <summary>
/// Описание эффекта секретного кода как декларативного контракта.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Key"/> — стабильный ключ-контракт (например, ключ каталога косметики, ключ темы
/// интерфейса, ключ флага песочницы). Ядро секретных кодов не применяет эффект само и не меняет
/// состояние мира: контроллер лишь возвращает <see cref="SecretEffectIntent"/> вызывающему слою.
/// </para>
/// <para>
/// <see cref="DisablesAchievements"/> — флаг «без достижений/без влияния на прогресс»: если код
/// с таким эффектом когда-либо сработал, состояние помечает <see cref="SecretCodesState.AchievementsDisabled"/>.
/// </para>
/// <para>
/// Эффекты с <see cref="SecretEffectKind.DebugOverlayToggle"/> переключаются: повторный ввод
/// меняет активность ключа в <see cref="SecretCodesState.ActiveToggles"/>.
/// </para>
/// </remarks>
/// <param name="Kind">Тип эффекта (не <see cref="SecretEffectKind.None"/>).</param>
/// <param name="Key">Стабильный ключ-контракт эффекта.</param>
/// <param name="Summary">Человекочитаемое описание эффекта для подсказок и тостов.</param>
/// <param name="DisablesAchievements">Помечает ли эффект прогресс/достижения как затронутые читом.</param>
public sealed record SecretEffectDefinition(
    SecretEffectKind Kind,
    string Key,
    string Summary,
    bool DisablesAchievements = false)
{
    /// <summary>Переключаемый ли эффект (вкл/выкл по повторному вводу кода).</summary>
    public bool IsToggle => Kind == SecretEffectKind.DebugOverlayToggle;
}

/// <summary>
/// Определение одного секретного кода/комбинации из каталога.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Steps"/> — последовательность токенов: для <see cref="SecretCodeKind.Sequence"/> и
/// <see cref="SecretCodeKind.TypedWord"/> это порядок нажатий, для <see cref="SecretCodeKind.Hold"/> —
/// единственная удерживаемая кнопка, для <see cref="SecretCodeKind.Combo"/> — набор одновременно
/// зажатых кнопок (порядок не важен, но должен быть без повторов).
/// </para>
/// <para>
/// Тайминги: <see cref="MaxStepGapSeconds"/> — максимальная пауза между соседними шагами,
/// <see cref="OverallWindowSeconds"/> — максимальная длительность всей последовательности,
/// <see cref="CooldownSeconds"/> — перезарядка после срабатывания,
/// <see cref="HoldSeconds"/> — сколько держать кнопку для Hold,
/// <see cref="ComboWindowSeconds"/> — окно одновременности для Combo.
/// </para>
/// <para>
/// Определения неизменяемы; каталог копирует массив шагов при создании.
/// </para>
/// </remarks>
public sealed record SecretCodeDefinition
{
    /// <summary>Стабильный идентификатор кода (латиница в нижнем регистре, цифры, «-» и «_»).</summary>
    public required string Id { get; init; }

    /// <summary>Название кода для интерфейса и списка найденного.</summary>
    public required string Title { get; init; }

    /// <summary>Короткое описание/шутка для карточки найденного кода.</summary>
    public required string Description { get; init; }

    /// <summary>Способ ввода.</summary>
    public required SecretCodeKind Kind { get; init; }

    /// <summary>Последовательность/набор устройство-независимых токенов.</summary>
    public required IReadOnlyList<SecretInputToken> Steps { get; init; }

    /// <summary>Контракт эффекта при срабатывании.</summary>
    public required SecretEffectDefinition Effect { get; init; }

    /// <summary>Подсказка-загадка для ещё не найденного кода.</summary>
    public string Hint { get; init; } = string.Empty;

    /// <summary>Максимальная пауза между соседними шагами Sequence/TypedWord, с.</summary>
    public double MaxStepGapSeconds { get; init; } = 1.0;

    /// <summary>Максимальная общая длительность Sequence/TypedWord от первого до последнего шага, с.</summary>
    public double OverallWindowSeconds { get; init; } = 8.0;

    /// <summary>Перезарядка после срабатывания, с (0 — без перезарядки).</summary>
    public double CooldownSeconds { get; init; } = 2.0;

    /// <summary>Требуемое время удержания для Hold, с (для остальных типов не используется).</summary>
    public double HoldSeconds { get; init; } = 0.0;

    /// <summary>Окно одновременности нажатия для Combo, с (для остальных типов не используется).</summary>
    public double ComboWindowSeconds { get; init; } = 0.0;
}
