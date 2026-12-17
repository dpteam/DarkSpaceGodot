using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.Onboarding;

/// <summary>
/// Сохраняемое состояние онбординга и помощи игроку (файл <c>user://onboarding.json</c>,
/// схема 1): выбранный профиль помощи, включены ли подсказки, свёрнута ли карточка,
/// увиденные/скрытые подсказки и счётчики показов для кулдаунов и повторов.
/// </summary>
/// <remarks>
/// Чистая модель без движка и без системных часов: время показов передаёт вызывающий код
/// (игровые/кадровые секунды), поэтому поведение детерминировано и тестируется без запуска движка.
/// Все коллекции нормализуются: пустые/слишком длинные идентификаторы отбрасываются, количество
/// записей и счётчики ограничиваются, порядок стабилизируется для воспроизводимого JSON.
/// </remarks>
public sealed class OnboardingState
{
    /// <summary>Текущая версия схемы JSON.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Максимальная длина идентификатора подсказки/шага.</summary>
    public const int MaxIdLength = 64;

    /// <summary>Максимальное число записей в каждом наборе/словаре после нормализации.</summary>
    public const int MaxEntries = 128;

    /// <summary>Максимальное значение счётчика показов подсказки.</summary>
    public const int MaxSeenCount = 100000;

    /// <summary>Максимальное значение времени показа, секунды.</summary>
    public const double MaxTimeSeconds = 1.0e9;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Версия схемы (всегда приводится к <see cref="CurrentSchemaVersion"/>).</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Выбранный профиль помощи (по умолчанию «Новичок» — первое знакомство с игрой).</summary>
    public AssistProfileKind Profile { get; set; } = AssistProfileKind.Beginner;

    /// <summary>Включены ли подсказки и карточка «Что дальше?».</summary>
    public bool HintsEnabled { get; set; } = true;

    /// <summary>Свёрнута ли компактная карточка в маленькую вкладку.</summary>
    public bool CardCollapsed { get; set; }

    /// <summary>Подсказки, скрытые игроком навсегда («не показывать снова»).</summary>
    public HashSet<string> DismissedHints { get; set; } = new(StringComparer.Ordinal);

    /// <summary>Шаги онбординга, отмеченные как пройденные/просмотренные.</summary>
    public HashSet<string> CompletedSteps { get; set; } = new(StringComparer.Ordinal);

    /// <summary>Сколько раз была показана каждая подсказка (для повторов и одноразовости).</summary>
    public Dictionary<string, int> HintSeenCounts { get; set; } = new(StringComparer.Ordinal);

    /// <summary>Время последнего показа подсказки, секунды (для кулдаунов).</summary>
    public Dictionary<string, double> HintLastShownAt { get; set; } = new(StringComparer.Ordinal);

    /// <summary>Возвращает глубокую копию состояния (с нормализацией копии).</summary>
    /// <returns>Независимая копия.</returns>
    public OnboardingState Clone()
    {
        var copy = new OnboardingState
        {
            SchemaVersion = SchemaVersion,
            Profile = Profile,
            HintsEnabled = HintsEnabled,
            CardCollapsed = CardCollapsed,
            DismissedHints = new HashSet<string>(DismissedHints ?? new HashSet<string>(), StringComparer.Ordinal),
            CompletedSteps = new HashSet<string>(CompletedSteps ?? new HashSet<string>(), StringComparer.Ordinal),
            HintSeenCounts = new Dictionary<string, int>(HintSeenCounts ?? new Dictionary<string, int>(), StringComparer.Ordinal),
            HintLastShownAt = new Dictionary<string, double>(HintLastShownAt ?? new Dictionary<string, double>(), StringComparer.Ordinal),
        };
        copy.Normalize();
        return copy;
    }

    /// <summary>Приводит состояние к допустимому виду: чинит битые/null-коллекции, клампит значения.</summary>
    public void Normalize()
    {
        SchemaVersion = CurrentSchemaVersion;
        Profile = AssistProfiles.NormalizeKind(Profile);

        List<string> dismissed = CleanIds(DismissedHints);
        DismissedHints = new HashSet<string>(dismissed, StringComparer.Ordinal);
        List<string> completed = CleanIds(CompletedSteps);
        CompletedSteps = new HashSet<string>(completed, StringComparer.Ordinal);

        var counts = new List<KeyValuePair<string, int>>();
        if (HintSeenCounts is not null)
        {
            foreach (KeyValuePair<string, int> pair in HintSeenCounts)
            {
                string? id = CleanId(pair.Key);
                if (id is null)
                {
                    continue;
                }

                counts.Add(new KeyValuePair<string, int>(id, Math.Clamp(pair.Value, 0, MaxSeenCount)));
            }
        }

        counts.Sort((left, right) => string.CompareOrdinal(left.Key, right.Key));
        var normalizedCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < counts.Count && normalizedCounts.Count < MaxEntries; i++)
        {
            normalizedCounts[counts[i].Key] = counts[i].Value;
        }

        HintSeenCounts = normalizedCounts;

        var times = new List<KeyValuePair<string, double>>();
        if (HintLastShownAt is not null)
        {
            foreach (KeyValuePair<string, double> pair in HintLastShownAt)
            {
                string? id = CleanId(pair.Key);
                if (id is null)
                {
                    continue;
                }

                double value = double.IsFinite(pair.Value) ? Math.Clamp(pair.Value, 0.0, MaxTimeSeconds) : 0.0;
                times.Add(new KeyValuePair<string, double>(id, value));
            }
        }

        times.Sort((left, right) => string.CompareOrdinal(left.Key, right.Key));
        var normalizedTimes = new Dictionary<string, double>(StringComparer.Ordinal);
        for (int i = 0; i < times.Count && normalizedTimes.Count < MaxEntries; i++)
        {
            normalizedTimes[times[i].Key] = times[i].Value;
        }

        HintLastShownAt = normalizedTimes;
    }

    /// <summary>Скрыта ли подсказка навсегда.</summary>
    /// <param name="hintId">Идентификатор подсказки.</param>
    /// <returns><see langword="true"/>, если игрок больше не хочет её видеть.</returns>
    public bool IsHintDismissed(string? hintId) => !string.IsNullOrEmpty(hintId) && (DismissedHints?.Contains(hintId) ?? false);

    /// <summary>Отмечает подсказку скрытой навсегда.</summary>
    /// <param name="hintId">Идентификатор подсказки.</param>
    public void DismissHint(string? hintId)
    {
        string? id = CleanId(hintId);
        if (id is null)
        {
            return;
        }

        DismissedHints ??= new HashSet<string>(StringComparer.Ordinal);
        if (DismissedHints.Count >= MaxEntries && !DismissedHints.Contains(id))
        {
            return;
        }

        DismissedHints.Add(id);
    }

    /// <summary>Возвращает подсказку из списка скрытых (например, при сбросе).</summary>
    /// <param name="hintId">Идентификатор подсказки.</param>
    /// <returns><see langword="true"/>, если подсказка была скрыта.</returns>
    public bool UndismissHint(string? hintId) => !string.IsNullOrEmpty(hintId) && (DismissedHints?.Remove(hintId) ?? false);

    /// <summary>Сколько раз подсказка уже показывалась.</summary>
    /// <param name="hintId">Идентификатор подсказки.</param>
    /// <returns>Счётчик показов (0, если не показывалась).</returns>
    public int HintSeenCount(string? hintId) =>
        !string.IsNullOrEmpty(hintId) && HintSeenCounts is not null && HintSeenCounts.TryGetValue(hintId, out int count)
            ? Math.Max(0, count)
            : 0;

    /// <summary>Время последнего показа подсказки.</summary>
    /// <param name="hintId">Идентификатор подсказки.</param>
    /// <returns>Секунды или 0, если подсказка ещё не показывалась.</returns>
    public double HintLastShown(string? hintId) =>
        !string.IsNullOrEmpty(hintId) && HintLastShownAt is not null && HintLastShownAt.TryGetValue(hintId, out double value)
            ? value
            : 0.0;

    /// <summary>Отмечает показ подсказки: увеличивает счётчик и записывает время.</summary>
    /// <param name="hintId">Идентификатор подсказки.</param>
    /// <param name="nowSeconds">Текущее время вызывающего кода, секунды.</param>
    public void RecordHintShown(string? hintId, double nowSeconds)
    {
        string? id = CleanId(hintId);
        if (id is null)
        {
            return;
        }

        HintSeenCounts ??= new Dictionary<string, int>(StringComparer.Ordinal);
        HintLastShownAt ??= new Dictionary<string, double>(StringComparer.Ordinal);
        int current = HintSeenCounts.TryGetValue(id, out int count) ? count : 0;
        if (HintSeenCounts.Count < MaxEntries || HintSeenCounts.ContainsKey(id))
        {
            HintSeenCounts[id] = (int)Math.Min(MaxSeenCount, (long)Math.Max(0, current) + 1);
        }

        double time = double.IsFinite(nowSeconds) ? Math.Clamp(nowSeconds, 0.0, MaxTimeSeconds) : 0.0;
        if (HintLastShownAt.Count < MaxEntries || HintLastShownAt.ContainsKey(id))
        {
            HintLastShownAt[id] = time;
        }
    }

    /// <summary>Помечает шаг онбординга пройденным.</summary>
    /// <param name="stepId">Идентификатор шага.</param>
    public void MarkStepCompleted(string? stepId)
    {
        string? id = CleanId(stepId);
        if (id is null)
        {
            return;
        }

        CompletedSteps ??= new HashSet<string>(StringComparer.Ordinal);
        if (CompletedSteps.Count < MaxEntries || CompletedSteps.Contains(id))
        {
            CompletedSteps.Add(id);
        }
    }

    /// <summary>Пройден ли шаг онбординга.</summary>
    /// <param name="stepId">Идентификатор шага.</param>
    /// <returns><see langword="true"/>, если шаг отмечен пройденным.</returns>
    public bool IsStepCompleted(string? stepId) => !string.IsNullOrEmpty(stepId) && (CompletedSteps?.Contains(stepId) ?? false);

    /// <summary>Сбрасывает прогресс подсказок/шагов (скрытые, счётчики, время, пройденные шаги).</summary>
    public void ResetProgress()
    {
        DismissedHints = new HashSet<string>(StringComparer.Ordinal);
        CompletedSteps = new HashSet<string>(StringComparer.Ordinal);
        HintSeenCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        HintLastShownAt = new Dictionary<string, double>(StringComparer.Ordinal);
    }

    /// <summary>Полный сброс к значениям по умолчанию (профиль «Новичок», подсказки включены).</summary>
    public void ResetToDefaults()
    {
        SchemaVersion = CurrentSchemaVersion;
        Profile = AssistProfileKind.Beginner;
        HintsEnabled = true;
        CardCollapsed = false;
        ResetProgress();
    }

    /// <summary>Сериализует состояние в отформатированный JSON (camelCase, схема 1).</summary>
    /// <returns>JSON-строка.</returns>
    public string ToJson()
    {
        Normalize();
        return JsonSerializer.Serialize(this, JsonOptions);
    }

    /// <summary>Разбирает JSON состояния; при ошибке, будущей схеме или пустом вводе возвращает false и дефолты.</summary>
    /// <param name="json">Текст JSON.</param>
    /// <param name="state">Результат (нормализованный) или новые дефолты при ошибке.</param>
    /// <returns><see langword="true"/>, если JSON успешно разобран.</returns>
    public static bool TryFromJson(string? json, out OnboardingState state)
    {
        state = new OnboardingState();
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            OnboardingState? parsed = JsonSerializer.Deserialize<OnboardingState>(json, JsonOptions);
            if (parsed is null)
            {
                return false;
            }

            if (parsed.SchemaVersion > CurrentSchemaVersion)
            {
                // Файл от более новой версии не перезаписываем молча несовместимыми данными.
                return false;
            }

            parsed.Normalize();
            state = parsed;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
        catch (NotSupportedException)
        {
            return false;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static List<string> CleanIds(IEnumerable<string>? source)
    {
        var result = new List<string>();
        if (source is null)
        {
            return result;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (string raw in source)
        {
            string? id = CleanId(raw);
            if (id is not null && seen.Add(id))
            {
                result.Add(id);
            }
        }

        result.Sort(StringComparer.Ordinal);
        if (result.Count > MaxEntries)
        {
            result.RemoveRange(MaxEntries, result.Count - MaxEntries);
        }

        return result;
    }

    private static string? CleanId(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        string trimmed = raw.Trim();
        if (trimmed.Length > MaxIdLength)
        {
            trimmed = trimmed.Substring(0, MaxIdLength);
        }

        return trimmed;
    }
}
