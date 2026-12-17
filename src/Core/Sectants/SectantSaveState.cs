using System;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.Sectants;

/// <summary>
/// Сохраняемое состояние модуля «Сектанты, пираты, значки, артефакты и пряность».
/// </summary>
/// <remarks>
/// <para>
/// JSON сериализуется в camelCase с инвариантной культурой и строковыми enum; схема версионируется
/// отдельно от <c>SimulationSnapshot</c> и <c>SaveGame</c>. Загрузка нормализует вложенные
/// состояния и отвергает битые данные до частичного применения.
/// </para>
/// <para>
/// Тексты диалогов, реакции и лор не хранятся: при восстановлении они детерминированно
/// пересобираются из каталога.
/// </para>
/// </remarks>
public sealed class SectantSaveState
{
    /// <summary>Текущая версия схемы сохранения.</summary>
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Версия схемы состояния.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Версия контента каталога.</summary>
    public int ContentVersion { get; set; } = SectantSeeds.ContentVersion;

    /// <summary>Версия правил/формул.</summary>
    public int RulesetVersion { get; set; } = SectantSeeds.RulesetVersion;

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Состояние Империи Сектантов.</summary>
    public SectantState Sectant { get; set; } = new();

    /// <summary>Состояние пиратов.</summary>
    public PirateState Pirates { get; set; } = new();

    /// <summary>Состояние знаков отличия.</summary>
    public BadgeState Badges { get; set; } = new();

    /// <summary>Состояние артефактов.</summary>
    public ArtifactState Artifacts { get; set; } = new();

    /// <summary>Состояние пряности.</summary>
    public SpiceState Spice { get; set; } = new();

    /// <summary>Сериализует состояние в детерминированную JSON-строку.</summary>
    /// <param name="state">Состояние модуля.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static string ToJson(SectantSaveState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        state.Normalize();
        return JsonSerializer.Serialize(state, JsonOptions);
    }

    /// <summary>Десериализует и нормализует состояние из JSON.</summary>
    /// <param name="json">JSON, полученный из <see cref="ToJson"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён или версия схемы несовместима.</exception>
    public static SectantSaveState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустое сохранение Сектантов.");
        }

        try
        {
            SectantSaveState? state = JsonSerializer.Deserialize<SectantSaveState>(json, JsonOptions);
            if (state is null)
            {
                throw new InvalidDataException("Сохранение Сектантов не содержит состояния.");
            }

            if (state.SchemaVersion != CurrentSchemaVersion)
            {
                throw new InvalidDataException(string.Create(
                    CultureInfo.InvariantCulture,
                    $"Несовместимая версия схемы Сектантов: {state.SchemaVersion}."));
            }

            state.Normalize();
            return state;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Сохранение Сектантов повреждено.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException("Сохранение Сектантов имеет неподдерживаемый формат.", ex);
        }
    }

    /// <summary>Пытается разобрать JSON без исключения.</summary>
    /// <param name="json">JSON состояния.</param>
    /// <param name="state">Нормализованное состояние или <see langword="null"/>.</param>
    public static bool TryFromJson(string? json, out SectantSaveState? state)
    {
        state = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            state = FromJson(json);
            return true;
        }
        catch (InvalidDataException)
        {
            return false;
        }
        catch (ArgumentNullException)
        {
            return false;
        }
    }

    /// <summary>Возвращает нормализованную глубокую копию состояния.</summary>
    public SectantSaveState CloneNormalized()
    {
        var copy = new SectantSaveState
        {
            SchemaVersion = CurrentSchemaVersion,
            ContentVersion = ContentVersion,
            RulesetVersion = RulesetVersion,
            WorldSeed = WorldSeed,
            Sectant = Sectant is null ? new SectantState() : Sectant.Clone(),
            Pirates = Pirates is null ? new PirateState() : Pirates.Clone(),
            Badges = Badges is null ? new BadgeState() : Badges.Clone(),
            Artifacts = Artifacts is null ? new ArtifactState() : Artifacts.Clone(),
            Spice = Spice is null ? new SpiceState() : Spice.Clone(),
        };
        copy.Normalize();
        return copy;
    }

    /// <summary>Приводит состояние и все вложенные части к допустимому виду.</summary>
    public void Normalize()
    {
        SchemaVersion = CurrentSchemaVersion;
        ContentVersion = ContentVersion < 1 ? 1 : ContentVersion;
        RulesetVersion = RulesetVersion < 1 ? 1 : RulesetVersion;
        Sectant ??= new SectantState();
        Pirates ??= new PirateState();
        Badges ??= new BadgeState();
        Artifacts ??= new ArtifactState();
        Spice ??= new SpiceState();
        Sectant.Normalize();
        Pirates.Normalize();
        Badges.Normalize();
        Artifacts.Normalize();
        Spice.Normalize();
    }
}