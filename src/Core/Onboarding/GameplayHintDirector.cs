using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Onboarding;

/// <summary>Вид игровой подсказки — влияет на оформление и фильтрацию профилем помощи.</summary>
public enum GameplayHintKind
{
    /// <summary>Постоянная карточка «Что дальше?».</summary>
    NextStep = 0,

    /// <summary>Совет по передвижению (бег, тяга, прыжок).</summary>
    Movement = 1,

    /// <summary>Подсказка сближения/стыковки.</summary>
    Docking = 2,

    /// <summary>Подсказка захода на посадку.</summary>
    Landing = 3,

    /// <summary>Подсказка прогулки по поверхности.</summary>
    Surface = 4,

    /// <summary>Предупреждение (мало топлива, опасная среда, разрушенный корабль).</summary>
    Warning = 5,
}

/// <summary>Кандидат подсказки для <see cref="GameplayHintDirector"/>.</summary>
public sealed record GameplayHint
{
    /// <summary>Стабильный идентификатор (для JSON, одноразовости и кулдаунов).</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Вид подсказки.</summary>
    public GameplayHintKind Kind { get; init; } = GameplayHintKind.NextStep;

    /// <summary>Короткий заголовок.</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>Пояснение простым языком (может быть пустым).</summary>
    public string Body { get; init; } = string.Empty;

    /// <summary>Короткая подсказка действия с глифами под устройство.</summary>
    public string ActionHint { get; init; } = string.Empty;

    /// <summary>Приоритет: больше — важнее.</summary>
    public int Priority { get; init; }

    /// <summary>Показывать ли только один раз за всё время (до сброса прогресса).</summary>
    public bool OneShot { get; init; }

    /// <summary>Кулдаун повторного показа для неодноразовых советов, секунды.</summary>
    public double CooldownSeconds { get; init; }

    /// <summary>Сколько секунд держать совет на экране; 0 — постоянно, пока актуален.</summary>
    public double DurationSeconds { get; init; }

    /// <summary>Можно ли скрыть подсказку навсегда («не показывать снова»).</summary>
    public bool Dismissible { get; init; } = true;

    /// <summary>Id статьи путеводителя или пустая строка.</summary>
    public string GuideArticleId { get; init; } = string.Empty;
}

/// <summary>Выбранная к показу подсказка с данными о повторе и времени показа.</summary>
/// <param name="Hint">Подсказка.</param>
/// <param name="IsRepeat">Показывалась ли она уже раньше.</param>
/// <param name="SeenCount">Сколько раз показана с учётом текущего показа.</param>
/// <param name="ShownAtSeconds">Время показа, секунды.</param>
/// <param name="ExpiresAtSeconds">Когда совет автоматически скрыть (∞ — постоянно).</param>
public readonly record struct HintPresentation(
    GameplayHint Hint,
    bool IsRepeat,
    int SeenCount,
    double ShownAtSeconds,
    double ExpiresAtSeconds)
{
    /// <summary>Постоянная ли это подсказка (не исчезает по таймеру).</summary>
    public bool IsPersistent => Hint.DurationSeconds <= 0.0 || double.IsPositiveInfinity(ExpiresAtSeconds);
}

/// <summary>
/// Чистый режиссёр подсказок: выбирает одну подсказку по приоритету, соблюдает профиль помощи,
/// включённость подсказок, скрытые навсегда, одноразовость, кулдауны и время показа на экране.
/// </summary>
/// <remarks>
/// Время передаёт вызывающий код (секунды), поэтому режиссёр детерминирован и не зависит от
/// системных часов. Счётчики/время показов записываются в <see cref="OnboardingState"/>.
/// </remarks>
public sealed class GameplayHintDirector
{
    private GameplayHint? _active;
    private HintPresentation? _activePresentation;
    private double _activeUntil = double.PositiveInfinity;

    /// <summary>Текущая показываемая подсказка или <see langword="null"/>.</summary>
    public GameplayHint? ActiveHint => _active;

    /// <summary>Данные текущего показа или <see langword="null"/>.</summary>
    public HintPresentation? ActivePresentation => _activePresentation;

    /// <summary>Был ли текущий показ повтором.</summary>
    public bool WasRepeat => _activePresentation is { IsRepeat: true };

    /// <summary>
    /// Проверяет, разрешена ли подсказка сейчас (без изменения состояния).
    /// </summary>
    /// <param name="hint">Кандидат.</param>
    /// <param name="state">Состояние онбординга.</param>
    /// <param name="profile">Профиль помощи.</param>
    /// <param name="nowSeconds">Текущее время, секунды.</param>
    /// <returns><see langword="true"/>, если подсказку можно показать.</returns>
    public static bool IsAllowed(GameplayHint? hint, OnboardingState state, AssistProfile profile, double nowSeconds)
    {
        if (hint is null || state is null || profile is null)
        {
            return false;
        }

        string id = hint.Id.Trim();
        if (id.Length == 0 || !state.HintsEnabled || state.IsHintDismissed(id))
        {
            return false;
        }

        if (!IsKindAllowed(hint.Kind, profile))
        {
            return false;
        }

        int seen = state.HintSeenCount(id);
        if (hint.OneShot && seen > 0)
        {
            return false;
        }

        if (!hint.OneShot && seen > 0 && hint.CooldownSeconds > 0.0)
        {
            double now = double.IsFinite(nowSeconds) ? Math.Max(0.0, nowSeconds) : 0.0;
            double last = state.HintLastShown(id);
            double cooldown = hint.CooldownSeconds * Math.Max(0.0, profile.CooldownScale);
            if (now >= last && now - last < cooldown)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Разрешён ли вид подсказки выбранным профилем.</summary>
    /// <param name="kind">Вид подсказки.</param>
    /// <param name="profile">Профиль помощи.</param>
    /// <returns><see langword="true"/>, если профиль не запрещает этот вид.</returns>
    public static bool IsKindAllowed(GameplayHintKind kind, AssistProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return kind switch
        {
            GameplayHintKind.NextStep => profile.ShowContextCard,
            GameplayHintKind.Movement => profile.ShowQuickTips && profile.ShowMovementTips,
            GameplayHintKind.Docking => profile.ShowQuickTips && profile.ShowDockingHints,
            GameplayHintKind.Landing => profile.ShowQuickTips && profile.ShowLandingHints,
            GameplayHintKind.Surface => profile.ShowQuickTips,
            GameplayHintKind.Warning => profile.ShowWarnings,
            _ => false,
        };
    }

    /// <summary>
    /// Выбирает подсказку для показа на текущем кадре. Текущая активная подсказка остаётся,
    /// пока она ещё есть среди кандидатов и не истекла; новая выбирается по приоритету (затем по id).
    /// Факт нового показа записывается в <paramref name="state"/>.
    /// </summary>
    /// <param name="candidates">Кандидаты этого кадра.</param>
    /// <param name="state">Состояние онбординга (обновляется при новом показе).</param>
    /// <param name="profile">Профиль помощи.</param>
    /// <param name="nowSeconds">Текущее время, секунды.</param>
    /// <returns>Выбранная подсказка или <see langword="null"/>.</returns>
    public HintPresentation? Evaluate(
        IReadOnlyList<GameplayHint>? candidates,
        OnboardingState state,
        AssistProfile profile,
        double nowSeconds)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(profile);
        double now = double.IsFinite(nowSeconds) ? Math.Max(0.0, nowSeconds) : 0.0;
        if (candidates is null || candidates.Count == 0 || !state.HintsEnabled)
        {
            Clear();
            return null;
        }

        if (_active is not null && _activePresentation is { } activePresentation)
        {
            GameplayHint? matching = null;
            for (int i = 0; i < candidates.Count; i++)
            {
                if (string.Equals(candidates[i].Id.Trim(), _active.Id, StringComparison.Ordinal))
                {
                    matching = candidates[i];
                    break;
                }
            }

            bool expired = _active.DurationSeconds > 0.0 && now >= _activeUntil;
            if (matching is not null && !expired && !state.IsHintDismissed(_active.Id) && IsKindAllowed(matching.Kind, profile))
            {
                // Контент шага с тем же id мог измениться (например, игрок подошёл к терминалу):
                // обновляем текст и действие, не записывая повторный показ и не сбрасывая таймер.
                GameplayHint normalized = matching with { Id = _active.Id };
                if (!Equals(normalized, _active))
                {
                    if (normalized.DurationSeconds != _active.DurationSeconds)
                    {
                        _activeUntil = normalized.DurationSeconds > 0.0
                            ? activePresentation.ShownAtSeconds + normalized.DurationSeconds
                            : double.PositiveInfinity;
                    }

                    _active = normalized;
                    _activePresentation = activePresentation with { Hint = normalized, ExpiresAtSeconds = _activeUntil };
                }

                return _activePresentation;
            }

            Clear();
        }

        GameplayHint? best = null;
        for (int i = 0; i < candidates.Count; i++)
        {
            GameplayHint candidate = candidates[i];
            if (!IsAllowed(candidate, state, profile, now))
            {
                continue;
            }

            if (best is null || candidate.Priority > best.Priority
                || (candidate.Priority == best.Priority && string.CompareOrdinal(candidate.Id, best.Id) < 0))
            {
                best = candidate;
            }
        }

        if (best is null)
        {
            return null;
        }

        string bestId = best.Id.Trim();
        int seenBefore = state.HintSeenCount(bestId);
        state.RecordHintShown(bestId, now);
        _active = best with { Id = bestId };
        _activeUntil = best.DurationSeconds > 0.0 ? now + best.DurationSeconds : double.PositiveInfinity;
        _activePresentation = new HintPresentation(
            _active,
            seenBefore > 0,
            seenBefore + 1,
            now,
            _activeUntil);
        return _activePresentation;
    }

    /// <summary>Скрывает текущую активную подсказку навсегда («не показывать снова»).</summary>
    /// <param name="state">Состояние онбординга.</param>
    /// <returns><see langword="true"/>, если что-то было скрыто.</returns>
    public bool DismissActive(OnboardingState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (_active is null)
        {
            return false;
        }

        state.DismissHint(_active.Id);
        Clear();
        return true;
    }

    /// <summary>Сбрасывает активную подсказку без сохранения запрета (например, при смене этапа).</summary>
    public void Clear()
    {
        _active = null;
        _activePresentation = null;
        _activeUntil = double.PositiveInfinity;
    }
}
