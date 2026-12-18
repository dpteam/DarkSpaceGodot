using System;
using System.Collections.Generic;
using System.Text;

namespace DarkSpace.Core.UI;

/// <summary>
/// Границы времени жизни кратких подсказок HUD: показ 4–6 секунд, затем подсказка убирается
/// сама. Повтор возможен только в новой ситуации (изменилась подпись контекста) и не чаще,
/// чем раз в <see cref="DefaultContextChangeCooldownSeconds"/> секунд.
/// </summary>
/// <remarks>
/// <para>
/// Правила чистые и детерминированные: время передаёт вызывающий код, системные часы не
/// используются. Полные списки клавиш и объяснения живут в «Путеводителе» (H/F1), поэтому
/// HUD не держит постоянных строк помощи — он лишь коротко подсказывает действие.
/// </para>
/// <para>
/// Здесь же нормализуются длительности советов онбординга
/// (<see cref="DarkSpace.Core.Onboarding.AssistProfile.QuickTipDurationSeconds"/>): даже
/// «щедрый» профиль не оставляет совет на экране дольше <see cref="MaxVisibleSeconds"/>.
/// </para>
/// </remarks>
public static class HudHintLifetime
{
    /// <summary>Минимальное время показа краткой подсказки, секунды.</summary>
    public const double MinVisibleSeconds = 4.0;

    /// <summary>Максимальное время показа краткой подсказки, секунды.</summary>
    public const double MaxVisibleSeconds = 6.0;

    /// <summary>Время показа по умолчанию, секунды.</summary>
    public const double DefaultVisibleSeconds = 5.0;

    /// <summary>Пауза перед повтором подсказки в новой ситуации, секунды.</summary>
    public const double DefaultContextChangeCooldownSeconds = 2.0;

    /// <summary>Верхняя граница паузы перед повтором в новой ситуации, секунды.</summary>
    public const double MaxContextChangeCooldownSeconds = 30.0;

    /// <summary>Кулдаун повторяемых советов онбординга по умолчанию, секунды.</summary>
    public const double DefaultRepeatCooldownSeconds = 45.0;

    /// <summary>Минимальный кулдаун повторяемых советов онбординга, секунды.</summary>
    public const double MinRepeatCooldownSeconds = 20.0;

    /// <summary>Максимальный кулдаун повторяемых советов онбординга, секунды.</summary>
    public const double MaxRepeatCooldownSeconds = 600.0;

    /// <summary>
    /// Приводит запрошенное время показа к диапазону 4–6 секунд.
    /// </summary>
    /// <param name="requestedSeconds">Запрошенное значение; 0, отрицательное или нечисло — «по умолчанию».</param>
    /// <returns>Время показа в пределах <see cref="MinVisibleSeconds"/>..<see cref="MaxVisibleSeconds"/>.</returns>
    public static double ResolveVisibleSeconds(double requestedSeconds)
    {
        if (!double.IsFinite(requestedSeconds) || requestedSeconds <= 0.0)
        {
            return DefaultVisibleSeconds;
        }

        return Math.Clamp(requestedSeconds, MinVisibleSeconds, MaxVisibleSeconds);
    }

    /// <summary>
    /// Приводит кулдаун повторяемого совета к безопасному диапазону (не чаще, чем раз в 20 с).
    /// </summary>
    /// <param name="requestedSeconds">Запрошенный кулдаун; 0 или нечисло — «по умолчанию».</param>
    /// <returns>Кулдаун в пределах <see cref="MinRepeatCooldownSeconds"/>..<see cref="MaxRepeatCooldownSeconds"/>.</returns>
    public static double ResolveRepeatCooldownSeconds(double requestedSeconds)
    {
        if (!double.IsFinite(requestedSeconds) || requestedSeconds <= 0.0)
        {
            return DefaultRepeatCooldownSeconds;
        }

        return Math.Clamp(requestedSeconds, MinRepeatCooldownSeconds, MaxRepeatCooldownSeconds);
    }

    /// <summary>
    /// Приводит паузу перед повтором в новой ситуации к диапазону 0–30 секунд.
    /// </summary>
    /// <param name="requestedSeconds">Запрошенное значение; нечисло — «по умолчанию».</param>
    /// <returns>Пауза в пределах 0..<see cref="MaxContextChangeCooldownSeconds"/>.</returns>
    public static double ResolveContextChangeCooldownSeconds(double requestedSeconds)
    {
        if (!double.IsFinite(requestedSeconds))
        {
            return DefaultContextChangeCooldownSeconds;
        }

        return Math.Clamp(requestedSeconds, 0.0, MaxContextChangeCooldownSeconds);
    }

    /// <summary>
    /// Собирает каноническую подпись ситуации для <see cref="HudHintSchedule"/>: части
    /// обрезаются, пустые пропускаются, разделитель — вертикальная черта.
    /// </summary>
    /// <param name="parts">Части подписи (состояние, цель, режим); могут быть <see langword="null"/>.</param>
    /// <returns>Подпись вида «flight|dock|station-3» или пустая строка.</returns>
    public static string ComposeContext(params string?[]? parts)
    {
        if (parts is null || parts.Length == 0)
        {
            return string.Empty;
        }

        StringBuilder builder = new();
        for (int i = 0; i < parts.Length; i++)
        {
            string part = parts[i]?.Trim() ?? string.Empty;
            if (part.Length == 0)
            {
                continue;
            }

            if (builder.Length > 0)
            {
                builder.Append('|');
            }

            builder.Append(part);
        }

        return builder.ToString();
    }
}

/// <summary>Настройки времени жизни подсказок HUD, уже приведённые к безопасным границам.</summary>
public readonly struct HudHintLifetimeOptions
{
    /// <summary>Создаёт настройки, нормализуя значения через <see cref="HudHintLifetime"/>.</summary>
    /// <param name="visibleSeconds">Время показа, секунды (4–6).</param>
    /// <param name="contextChangeCooldownSeconds">Пауза перед повтором в новой ситуации, секунды (0–30).</param>
    public HudHintLifetimeOptions(
        double visibleSeconds = HudHintLifetime.DefaultVisibleSeconds,
        double contextChangeCooldownSeconds = HudHintLifetime.DefaultContextChangeCooldownSeconds)
    {
        VisibleSeconds = HudHintLifetime.ResolveVisibleSeconds(visibleSeconds);
        ContextChangeCooldownSeconds =
            HudHintLifetime.ResolveContextChangeCooldownSeconds(contextChangeCooldownSeconds);
    }

    /// <summary>Сколько секунд подсказка остаётся на экране после показа.</summary>
    public double VisibleSeconds { get; }

    /// <summary>Минимальный интервал между показами при смене ситуации, секунды.</summary>
    public double ContextChangeCooldownSeconds { get; }

    /// <summary>Настройки по умолчанию: 5 секунд показа и 2 секунды паузы на смену ситуации.</summary>
    public static HudHintLifetimeOptions Default => new(
        HudHintLifetime.DefaultVisibleSeconds,
        HudHintLifetime.DefaultContextChangeCooldownSeconds);
}

/// <summary>
/// Учёт показа кратких подсказок HUD: каждая подсказка живёт ограниченное время, в одной и
/// той же ситуации повторно не появляется, а в новой ситуации — не чаще заданной паузы.
/// </summary>
/// <remarks>
/// <para>
/// Класс не зависит от Godot и не использует системные часы: <c>nowSeconds</c> передаёт
/// вызывающий вид. Это позволяет тестировать «залипание» подсказок без запуска движка.
/// </para>
/// <para>
/// Правила:
/// <list type="bullet">
/// <item>первый показ подсказки разрешён всегда;</item>
/// <item>та же подпись ситуации — показ продолжается до конца окна и больше не повторяется;</item>
/// <item>другая подпись ситуации — новый показ, но не раньше, чем через
/// <see cref="HudHintLifetimeOptions.ContextChangeCooldownSeconds"/>);</item>
/// <item>подсказки с разными идентификаторами учитываются независимо.</item>
/// </list>
/// </para>
/// </remarks>
public sealed class HudHintSchedule
{
    private sealed class Entry
    {
        public string Signature = string.Empty;
        public double ShownAtSeconds;
        public double ExpiresAtSeconds;
    }

    private readonly Dictionary<string, Entry> _entries = new(StringComparer.Ordinal);
    private readonly HudHintLifetimeOptions _options;

    /// <summary>Создаёт расписание с настройками по умолчанию.</summary>
    public HudHintSchedule()
        : this(HudHintLifetimeOptions.Default)
    {
    }

    /// <summary>Создаёт расписание с явными настройками времени жизни.</summary>
    /// <param name="options">Нормализованные настройки.</param>
    public HudHintSchedule(HudHintLifetimeOptions options)
    {
        _options = options;
    }

    /// <summary>Действующие настройки времени жизни.</summary>
    public HudHintLifetimeOptions Options => _options;

    /// <summary>Сколько подсказок уже учитывается (для диагностики и тестов).</summary>
    public int Count => _entries.Count;

    /// <summary>
    /// Решает, показывать ли подсказку сейчас, и при новом показе запускает её окно.
    /// </summary>
    /// <param name="hintId">Стабильный идентификатор подсказки; пустой — показывать нельзя.</param>
    /// <param name="contextSignature">Подпись ситуации (см. <see cref="HudHintLifetime.ComposeContext"/>).</param>
    /// <param name="nowSeconds">Текущее время в секундах (монотонное, передаёт вызывающий код).</param>
    /// <returns><see langword="true"/>, если подсказку нужно нарисовать в этом кадре.</returns>
    public bool Present(string hintId, string? contextSignature, double nowSeconds)
    {
        if (string.IsNullOrWhiteSpace(hintId))
        {
            return false;
        }

        string id = hintId.Trim();
        string signature = contextSignature?.Trim() ?? string.Empty;
        double now = NormalizeClock(nowSeconds);

        if (!_entries.TryGetValue(id, out Entry? entry))
        {
            Record(id, signature, now);
            return true;
        }

        if (string.Equals(entry.Signature, signature, StringComparison.Ordinal))
        {
            // Ситуация не изменилась: продолжаем уже начатый показ, но новый не запускаем.
            return now < entry.ExpiresAtSeconds;
        }

        if (now - entry.ShownAtSeconds < _options.ContextChangeCooldownSeconds)
        {
            return false;
        }

        Record(id, signature, now);
        return true;
    }

    /// <summary>Видима ли подсказка прямо сейчас (без запуска нового показа).</summary>
    /// <param name="hintId">Идентификатор подсказки.</param>
    /// <param name="contextSignature">Подпись ситуации.</param>
    /// <param name="nowSeconds">Текущее время в секундах.</param>
    /// <returns><see langword="true"/>, если окно показа ещё не истекло и ситуация та же.</returns>
    public bool IsVisible(string hintId, string? contextSignature, double nowSeconds)
        => RemainingSeconds(hintId, contextSignature, nowSeconds) > 0.0;

    /// <summary>Сколько секунд подсказка ещё провисит при текущей ситуации.</summary>
    /// <param name="hintId">Идентификатор подсказки.</param>
    /// <param name="contextSignature">Подпись ситуации.</param>
    /// <param name="nowSeconds">Текущее время в секундах.</param>
    /// <returns>Остаток окна показа; 0, если подсказка скрыта или ситуация сменилась.</returns>
    public double RemainingSeconds(string hintId, string? contextSignature, double nowSeconds)
    {
        if (string.IsNullOrWhiteSpace(hintId)
            || !_entries.TryGetValue(hintId.Trim(), out Entry? entry))
        {
            return 0.0;
        }

        string signature = contextSignature?.Trim() ?? string.Empty;
        if (!string.Equals(entry.Signature, signature, StringComparison.Ordinal))
        {
            return 0.0;
        }

        return Math.Max(0.0, entry.ExpiresAtSeconds - NormalizeClock(nowSeconds));
    }

    /// <summary>
    /// Скрывает подсказку до смены ситуации (например, игрок закрыл её вручную): окно показа
    /// обрывается, и в той же ситуации подсказка больше не возвращается.
    /// </summary>
    /// <param name="hintId">Идентификатор подсказки.</param>
    /// <returns><see langword="true"/>, если подсказка была на учёте.</returns>
    public bool Hide(string hintId)
    {
        if (string.IsNullOrWhiteSpace(hintId) || !_entries.TryGetValue(hintId.Trim(), out Entry? entry))
        {
            return false;
        }

        entry.ExpiresAtSeconds = entry.ShownAtSeconds;
        return true;
    }

    /// <summary>Забывает все подсказки (новая смена, выход в меню, сброс прогресса помощи).</summary>
    public void Clear() => _entries.Clear();

    private void Record(string hintId, string signature, double now)
    {
        _entries[hintId] = new Entry
        {
            Signature = signature,
            ShownAtSeconds = now,
            ExpiresAtSeconds = now + _options.VisibleSeconds,
        };
    }

    private static double NormalizeClock(double nowSeconds)
        => double.IsFinite(nowSeconds) ? Math.Max(0.0, nowSeconds) : 0.0;
}