using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.Audio.Tts;

/// <summary>
/// Профиль голоса для формантного синтеза: высота, темп, «рот», «горло», вибрато,
/// шёпот/рычание и интонационные коэффициенты.
/// </summary>
/// <remarks>
/// Все числовые параметры нормализуются в безопасные диапазоны методом <see cref="Normalize"/>,
/// поэтому NaN/бесконечности и «битые» JSON-значения не ломают синтез. Профиль сериализуется
/// в JSON со схемой <see cref="CurrentSchemaVersion"/> (camelCase, инвариантная культура).
/// </remarks>
public sealed class VoiceProfile
{
    /// <summary>Текущая версия схемы JSON.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Идентификатор профиля (например, <c>ship_ai</c>).</summary>
    public string Id { get; set; } = "neutral";

    /// <summary>Человекочитаемое имя профиля.</summary>
    public string Name { get; set; } = "Нейтральный";

    /// <summary>Версия схемы JSON.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Базовая частота основного тона, Гц (60..500).</summary>
    public float BasePitchHz { get; set; } = 132f;

    /// <summary>Сдвиг высоты в полутонах (−24..24).</summary>
    public float PitchSemitones { get; set; }

    /// <summary>Масштаб формант (0.7..1.4; 1 — нейтрально).</summary>
    public float FormantScale { get; set; } = 1f;

    /// <summary>Темп речи (0.4..2.5; 1 — нейтрально).</summary>
    public float Speed { get; set; } = 1f;

    /// <summary>«Рот» (0..1): яркость F2/F3 и шумовых полос.</summary>
    public float Mouth { get; set; } = 0.5f;

    /// <summary>«Горло» (0..1): понижение F1/F2 и низкий резонанс.</summary>
    public float Throat { get; set; } = 0.5f;

    /// <summary>Певучесть (0..1): устойчивая высота и усиленное вибрато.</summary>
    public float Sing { get; set; }

    /// <summary>Глубина вибрато (0..1).</summary>
    public float Vibrato { get; set; }

    /// <summary>Частота вибрато, Гц (2..9).</summary>
    public float VibratoRateHz { get; set; } = 5.2f;

    /// <summary>Шёпот/придыхание (0..1): доля шумового источника вместо голосового.</summary>
    public float Breathiness { get; set; }

    /// <summary>Рычание (0..1): субгармоника и насыщение.</summary>
    public float Growl { get; set; }

    /// <summary>Шероховатость/джиттер (0..1).</summary>
    public float Roughness { get; set; }

    /// <summary>Назальность (0..1): дополнительный низкий резонанс.</summary>
    public float Nasality { get; set; }

    /// <summary>Яркость шипящих/свистящих (0..1).</summary>
    public float Sibilance { get; set; } = 0.5f;

    /// <summary>Масштаб пауз (0.2..4).</summary>
    public float PauseScale { get; set; } = 1f;

    /// <summary>Подъём ударного слога, полутонов (0..12).</summary>
    public float StressBoost { get; set; } = 3f;

    /// <summary>Подъём в конце вопроса, полутонов (0..12).</summary>
    public float QuestionRise { get; set; } = 5f;

    /// <summary>Спад в конце восклицания, полутонов (0..12).</summary>
    public float ExclamationFall { get; set; } = 4f;

    /// <summary>Усиление/ослабление выхода, дБ (−24..6).</summary>
    public float GainDb { get; set; }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    /// <summary>Создаёт нейтральный профиль.</summary>
    public static VoiceProfile CreateNeutral() => new();

    /// <summary>Возвращает независимую копию профиля.</summary>
    public VoiceProfile Clone()
        => new()
        {
            Id = Id,
            Name = Name,
            SchemaVersion = SchemaVersion,
            BasePitchHz = BasePitchHz,
            PitchSemitones = PitchSemitones,
            FormantScale = FormantScale,
            Speed = Speed,
            Mouth = Mouth,
            Throat = Throat,
            Sing = Sing,
            Vibrato = Vibrato,
            VibratoRateHz = VibratoRateHz,
            Breathiness = Breathiness,
            Growl = Growl,
            Roughness = Roughness,
            Nasality = Nasality,
            Sibilance = Sibilance,
            PauseScale = PauseScale,
            StressBoost = StressBoost,
            QuestionRise = QuestionRise,
            ExclamationFall = ExclamationFall,
            GainDb = GainDb,
        };

    /// <summary>Приводит все параметры к безопасным диапазонам (NaN/∞ заменяются значениями по умолчанию).</summary>
    public void Normalize()
    {
        Id = CleanId(Id);
        Name = string.IsNullOrWhiteSpace(Name) ? Id : Name.Trim();
        SchemaVersion = CurrentSchemaVersion;
        BasePitchHz = Finite(BasePitchHz, 132f, 60f, 500f);
        PitchSemitones = Finite(PitchSemitones, 0f, -24f, 24f);
        FormantScale = Finite(FormantScale, 1f, 0.7f, 1.4f);
        Speed = Finite(Speed, 1f, 0.4f, 2.5f);
        Mouth = Finite(Mouth, 0.5f, 0f, 1f);
        Throat = Finite(Throat, 0.5f, 0f, 1f);
        Sing = Finite(Sing, 0f, 0f, 1f);
        Vibrato = Finite(Vibrato, 0f, 0f, 1f);
        VibratoRateHz = Finite(VibratoRateHz, 5.2f, 2f, 9f);
        Breathiness = Finite(Breathiness, 0f, 0f, 1f);
        Growl = Finite(Growl, 0f, 0f, 1f);
        Roughness = Finite(Roughness, 0f, 0f, 1f);
        Nasality = Finite(Nasality, 0f, 0f, 1f);
        Sibilance = Finite(Sibilance, 0.5f, 0f, 1f);
        PauseScale = Finite(PauseScale, 1f, 0.2f, 4f);
        StressBoost = Finite(StressBoost, 3f, 0f, 12f);
        QuestionRise = Finite(QuestionRise, 5f, 0f, 12f);
        ExclamationFall = Finite(ExclamationFall, 4f, 0f, 12f);
        GainDb = Finite(GainDb, 0f, -24f, 6f);
    }

    /// <summary>Сериализует профиль в JSON.</summary>
    /// <param name="indented">Форматировать ли JSON с отступами.</param>
    public string ToJson(bool indented = true)
    {
        SchemaVersion = CurrentSchemaVersion;
        JsonSerializerOptions options = indented
            ? JsonOptions
            : new JsonSerializerOptions(JsonOptions) { WriteIndented = false };
        return JsonSerializer.Serialize(this, options);
    }

    /// <summary>Разбирает профиль из JSON со схемой 1.</summary>
    /// <param name="json">Текст JSON.</param>
    /// <param name="profile">Нормализованный профиль или <see langword="null"/> при ошибке.</param>
    /// <returns><see langword="true"/>, если JSON корректен и версия схемы поддерживается.</returns>
    public static bool TryFromJson(string? json, out VoiceProfile? profile)
    {
        profile = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            VoiceProfile? parsed = JsonSerializer.Deserialize<VoiceProfile>(json, JsonOptions);
            if (parsed is null || parsed.SchemaVersion != CurrentSchemaVersion)
            {
                return false;
            }

            parsed.Normalize();
            profile = parsed;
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
    }

    private static string CleanId(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return "neutral";
        }

        string trimmed = id.Trim();
        return trimmed.Length > 64 ? trimmed.Substring(0, 64) : trimmed;
    }

    private static float Finite(float value, float fallback, float min, float max)
        => float.IsFinite(value) ? Math.Clamp(value, min, max) : fallback;
}