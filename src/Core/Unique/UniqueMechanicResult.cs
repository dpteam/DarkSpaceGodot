using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace DarkSpace.Core.Unique;

/// <summary>
/// Итог прохождения среза необычной механики (JSON schema 1).
/// </summary>
/// <remarks>
/// Результат — только данные: счёт, теги, риски и гуки наград. <see cref="FromJson"/> отвергает
/// пустой/повреждённый JSON, чужую версию схемы и незавершённую сессию через
/// <see cref="InvalidDataException"/>. <see cref="Normalize"/> чинит null-коллекции, неизвестные
/// перечисления, неизвестные риски, дубли и превышения лимитов; мировое состояние не меняется.
/// </remarks>
public sealed class UniqueMechanicResult
{
    /// <summary>Текущая версия схемы результата.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Максимальный счёт.</summary>
    public const int MaxScore = 1000;

    /// <summary>Максимальное число шагов/пингов/вопросов, отражаемое в результате.</summary>
    public const int MaxSteps = 10_000;

    /// <summary>Максимальная длина свободного текста.</summary>
    public const int MaxTextLength = 160;

    /// <summary>Максимальная длина идентификатора.</summary>
    public const int MaxIdLength = 48;

    /// <summary>Максимальное число тегов.</summary>
    public const int MaxTags = 8;

    /// <summary>Максимальное число рисков.</summary>
    public const int MaxRisks = 8;

    /// <summary>Версия схемы (0 — не задана; актуальная — <see cref="CurrentSchemaVersion"/>).</summary>
    public int SchemaVersion { get; set; }

    /// <summary>Вид механики.</summary>
    public UniqueMechanicKind Kind { get; set; }

    /// <summary>Сид сессии.</summary>
    public ulong Seed { get; set; }

    /// <summary>Сложность (1..3).</summary>
    public int Difficulty { get; set; } = 1;

    /// <summary>Вариант среза (0..999).</summary>
    public int Variant { get; set; }

    /// <summary>Итог среза.</summary>
    public UniqueMechanicOutcome Outcome { get; set; }

    /// <summary>Итоговый счёт (0..1000).</summary>
    public int Score { get; set; }

    /// <summary>Число шагов (пинги, вопросы); для слингшота — 1.</summary>
    public int Steps { get; set; }

    /// <summary>Краткое описание результата.</summary>
    public string Summary { get; set; } = string.Empty;

    /// <summary>Короткие машинные теги (kebab-case).</summary>
    public List<string> Tags { get; set; } = new();

    /// <summary>Идентификаторы рисков (см. <see cref="UniqueRiskCatalog"/>).</summary>
    public List<string> Risks { get; set; } = new();

    /// <summary>Гуки наград (данные для хоста/мира).</summary>
    public List<UniqueRewardHook> Rewards { get; set; } = new();

    /// <summary>Сериализует результат в JSON схемы 1 (с нормализацией копии).</summary>
    public string ToJson() => UniqueJson.Serialize(Clamped());

    /// <summary>Разбирает и нормализует JSON результата схемы 1.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson()"/>.</param>
    /// <returns>Нормализованный результат.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">JSON пуст, повреждён, версия схемы несовместима
    /// или сессия не завершена.</exception>
    public static UniqueMechanicResult FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустой JSON результата необычной механики.");
        }

        try
        {
            UniqueMechanicResult? result = UniqueJson.Deserialize<UniqueMechanicResult>(json);
            if (result is null)
            {
                throw new InvalidDataException("JSON результата необычной механики не содержит объекта.");
            }

            if (result.SchemaVersion != CurrentSchemaVersion)
            {
                throw new InvalidDataException(
                    $"Несовместимая версия схемы результата необычной механики: {result.SchemaVersion}.");
            }

            if (result.Outcome == UniqueMechanicOutcome.InProgress)
            {
                throw new InvalidDataException("Результат необычной механики не может быть незавершённым.");
            }

            result.Normalize();
            return result;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("JSON результата необычной механики повреждён.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException(
                "JSON результата необычной механики имеет неподдерживаемый формат.",
                ex);
        }
    }

    /// <summary>Пытается разобрать JSON результата без исключения.</summary>
    /// <param name="json">JSON результата.</param>
    /// <param name="result">Результат или <see langword="null"/>.</param>
    public static bool TryFromJson(string? json, out UniqueMechanicResult? result)
    {
        result = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            result = FromJson(json);
            return true;
        }
        catch (InvalidDataException)
        {
            return false;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    /// <summary>Возвращает нормализованную копию результата.</summary>
    public UniqueMechanicResult Clamped()
    {
        UniqueMechanicResult copy = Clone();
        copy.Normalize();
        return copy;
    }

    /// <summary>Возвращает поверхностную копию результата без нормализации.</summary>
    public UniqueMechanicResult Clone()
    {
        var copy = new UniqueMechanicResult
        {
            SchemaVersion = SchemaVersion,
            Kind = Kind,
            Seed = Seed,
            Difficulty = Difficulty,
            Variant = Variant,
            Outcome = Outcome,
            Score = Score,
            Steps = Steps,
            Summary = Summary,
        };

        if (Tags is not null)
        {
            copy.Tags = new List<string>(Tags);
        }

        if (Risks is not null)
        {
            copy.Risks = new List<string>(Risks);
        }

        if (Rewards is not null)
        {
            foreach (UniqueRewardHook hook in Rewards)
            {
                if (hook is not null)
                {
                    copy.Rewards.Add(hook.Clone());
                }
            }
        }

        return copy;
    }

    /// <summary>Нормализует поля результата: версию, перечисления, числа, теги, риски и награды.</summary>
    public void Normalize()
    {
        SchemaVersion = CurrentSchemaVersion;
        Kind = UniqueMechanicsCatalog.Normalize(Kind);
        Difficulty = Math.Clamp(Difficulty, 1, 3);
        Variant = Math.Clamp(Variant, 0, 999);
        if (!Enum.IsDefined(Outcome) || Outcome == UniqueMechanicOutcome.InProgress)
        {
            Outcome = UniqueMechanicOutcome.Fail;
        }

        Score = Math.Clamp(Score, 0, MaxScore);
        Steps = Math.Clamp(Steps, 0, MaxSteps);
        Summary = UniqueFormat.Truncate(Summary, MaxTextLength);
        Tags = NormalizeTags(Tags);
        Risks = NormalizeRisks(Risks);
        Rewards = UniqueRewardRules.Normalize(Rewards);
    }

    private static List<string> NormalizeTags(IEnumerable<string>? tags)
    {
        var result = new List<string>();
        if (tags is null)
        {
            return result;
        }

        foreach (string? tag in tags)
        {
            if (result.Count >= MaxTags)
            {
                break;
            }

            string value = (tag ?? string.Empty).Trim();
            if (!IsValidTag(value))
            {
                continue;
            }

            bool duplicate = false;
            foreach (string existing in result)
            {
                if (string.Equals(existing, value, StringComparison.Ordinal))
                {
                    duplicate = true;
                    break;
                }
            }

            if (!duplicate)
            {
                result.Add(value);
            }
        }

        return result;
    }

    private static List<string> NormalizeRisks(IEnumerable<string>? risks)
    {
        var result = new List<string>();
        if (risks is null)
        {
            return result;
        }

        foreach (string? risk in risks)
        {
            if (result.Count >= MaxRisks)
            {
                break;
            }

            string value = (risk ?? string.Empty).Trim();
            if (!UniqueRiskCatalog.IsKnown(value))
            {
                continue;
            }

            bool duplicate = false;
            foreach (string existing in result)
            {
                if (string.Equals(existing, value, StringComparison.Ordinal))
                {
                    duplicate = true;
                    break;
                }
            }

            if (!duplicate)
            {
                result.Add(value);
            }
        }

        return result;
    }

    private static bool IsValidTag(string tag)
    {
        if (tag.Length == 0 || tag.Length > MaxIdLength)
        {
            return false;
        }

        foreach (char c in tag)
        {
            bool allowed = (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-';
            if (!allowed)
            {
                return false;
            }
        }

        return true;
    }
}
