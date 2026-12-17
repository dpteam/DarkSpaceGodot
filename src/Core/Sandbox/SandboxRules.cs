using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.Sandbox;

/// <summary>Границы отладочных запросов песочницы.</summary>
public static class SandboxLimits
{
    /// <summary>Максимальный индекс галактики (0–255).</summary>
    public const int MaxGalaxyIndex = 255;

    /// <summary>Максимальный индекс звёздной системы в галактике.</summary>
    public const int MaxSystemIndex = 255;

    /// <summary>Максимальный индекс планеты в системе (совпадает с генератором систем).</summary>
    public const int MaxPlanetIndex = 11;

    /// <summary>Максимальный индекс предложения контракта для выбора миссии.</summary>
    public const int MaxMissionOfferIndex = 255;

    /// <summary>Максимальная сумма кредитов на одну выдачу.</summary>
    public const double MaxCreditsPerGrant = 1_000_000_000_000.0;

    /// <summary>Максимальное количество предметов на одну выдачу.</summary>
    public const int MaxGrantQuantity = 100_000;

    /// <summary>Максимальное количество объектов за один спавн.</summary>
    public const int MaxSpawnCount = 256;

    /// <summary>Максимальное ускорение времени.</summary>
    public const double MaxTimeScale = 64.0;
}

/// <summary>
/// Правила песочницы: набор разрешённых подфлагов и числовые лимиты отладочных операций.
/// </summary>
/// <remarks>
/// <para>
/// Класс — чистые данные, без зависимости от симуляции, сети и UI. Флаг
/// <see cref="SandboxFeature.FreePurchases"/> означает цену 0 во всех каталогах,
/// <see cref="SandboxFeature.FreeCrafting"/> — крафт без ресурсов,
/// <see cref="SandboxFeature.AllRecipes"/> и <see cref="SandboxFeature.AllBlueprints"/> —
/// открытый контент с начала сессии.
/// </para>
/// <para>
/// Числовые поля клампятся в <see cref="Sanitized"/>/<see cref="Normalize"/>; <see cref="Validate"/>
/// возвращает список проблем для диагностики и не бросает исключений.
/// </para>
/// </remarks>
public sealed class SandboxRules
{
    /// <summary>Набор разрешённых подфлагов.</summary>
    public SandboxFeature Features { get; set; } = SandboxFeature.None;

    /// <summary>Максимальная сумма кредитов на одну выдачу.</summary>
    public double MaxCreditsPerGrant { get; set; } = 100_000.0;

    /// <summary>Максимальное количество предметов на одну выдачу.</summary>
    public int MaxGrantQuantity { get; set; } = 1_000;

    /// <summary>Максимальное количество объектов за один спавн.</summary>
    public int MaxSpawnCount { get; set; } = 32;

    /// <summary>Максимальное ускорение времени (1 — обычное время).</summary>
    public double MaxTimeScale { get; set; } = 4.0;

    /// <summary>Пустой набор правил: ничего не разрешено.</summary>
    public static SandboxRules None => new();

    /// <summary>Пресет «разрешить всё»: все подфлаги и максимальные лимиты.</summary>
    public static SandboxRules Everything => CreateEverything();

    /// <summary>Разумный пресет песочницы по умолчанию (без отладочных оверлеев).</summary>
    public static SandboxRules CreateDefault() => new()
    {
        Features = SandboxFeature.All & ~SandboxFeature.DebugOverlays,
        MaxCreditsPerGrant = 1_000_000.0,
        MaxGrantQuantity = 10_000,
        MaxSpawnCount = 64,
        MaxTimeScale = 8.0,
    };

    /// <summary>Создаёт пресет «разрешить всё» с максимальными лимитами.</summary>
    public static SandboxRules CreateEverything() => new()
    {
        Features = SandboxFeature.All,
        MaxCreditsPerGrant = SandboxLimits.MaxCreditsPerGrant,
        MaxGrantQuantity = SandboxLimits.MaxGrantQuantity,
        MaxSpawnCount = SandboxLimits.MaxSpawnCount,
        MaxTimeScale = SandboxLimits.MaxTimeScale,
    };

    /// <summary>Проверяет, что все переданные флаги разрешены.</summary>
    /// <param name="feature">Один флаг или маска флагов.</param>
    /// <returns><see langword="true"/>, если маска непустая и полностью входит в <see cref="Features"/>.</returns>
    public bool Allows(SandboxFeature feature)
        => feature != SandboxFeature.None && (Features & feature) == feature;

    /// <summary>Проверяет, что разрешён хотя бы один из переданных флагов.</summary>
    /// <param name="feature">Один флаг или маска флагов.</param>
    public bool AllowsAny(SandboxFeature feature)
        => feature != SandboxFeature.None && (Features & feature) != SandboxFeature.None;

    /// <summary>Создаёт глубокую копию правил.</summary>
    public SandboxRules Clone() => new()
    {
        Features = Features,
        MaxCreditsPerGrant = MaxCreditsPerGrant,
        MaxGrantQuantity = MaxGrantQuantity,
        MaxSpawnCount = MaxSpawnCount,
        MaxTimeScale = MaxTimeScale,
    };

    /// <summary>Кламп чисел и маски флагов без изменения исходного объекта.</summary>
    public SandboxRules Sanitized()
    {
        SandboxRules copy = Clone();
        copy.Normalize();
        return copy;
    }

    /// <summary>Нормализует правила на месте: неизвестные флаги отбрасываются, числа клампятся.</summary>
    public void Normalize()
    {
        Features &= SandboxFeature.All;
        MaxCreditsPerGrant = SandboxJson.Clamp(
            MaxCreditsPerGrant,
            0.0,
            SandboxLimits.MaxCreditsPerGrant);
        MaxGrantQuantity = SandboxJson.Clamp(MaxGrantQuantity, 1, SandboxLimits.MaxGrantQuantity);
        MaxSpawnCount = SandboxJson.Clamp(MaxSpawnCount, 1, SandboxLimits.MaxSpawnCount);
        MaxTimeScale = SandboxJson.Clamp(MaxTimeScale, 1.0, SandboxLimits.MaxTimeScale);
    }

    /// <summary>Возвращает список проблем правил; пустой список означает корректную конфигурацию.</summary>
    public IReadOnlyList<string> Validate()
    {
        var issues = new List<string>();

        if ((Features & ~SandboxFeature.All) != SandboxFeature.None)
        {
            issues.Add("Набор флагов песочницы содержит неизвестные биты.");
        }

        if (!double.IsFinite(MaxCreditsPerGrant) || MaxCreditsPerGrant < 0.0)
        {
            issues.Add("Лимит кредитов на выдачу должен быть конечным и неотрицательным.");
        }
        else if (MaxCreditsPerGrant > SandboxLimits.MaxCreditsPerGrant)
        {
            issues.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"Лимит кредитов на выдачу больше допустимого ({SandboxLimits.MaxCreditsPerGrant})."));
        }

        if (MaxGrantQuantity < 1 || MaxGrantQuantity > SandboxLimits.MaxGrantQuantity)
        {
            issues.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"Лимит выдачи предметов вне диапазона 1–{SandboxLimits.MaxGrantQuantity}."));
        }

        if (MaxSpawnCount < 1 || MaxSpawnCount > SandboxLimits.MaxSpawnCount)
        {
            issues.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"Лимит спавна вне диапазона 1–{SandboxLimits.MaxSpawnCount}."));
        }

        if (!double.IsFinite(MaxTimeScale) || MaxTimeScale < 1.0 || MaxTimeScale > SandboxLimits.MaxTimeScale)
        {
            issues.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"Ускорение времени должно быть в диапазоне 1–{SandboxLimits.MaxTimeScale}."));
        }

        return issues;
    }

    /// <summary>Истина, если правила проходят <see cref="Validate"/> без замечаний.</summary>
    [JsonIgnore]
    public bool IsValid => Validate().Count == 0;
}

/// <summary>
/// Конфигурация песочницы для сессии/сейва: режим, правила, мировой сид и причина включения.
/// </summary>
/// <param name="Mode">Режим песочницы.</param>
/// <param name="Rules">Правила и лимиты.</param>
/// <param name="WorldSeed">Мировой сид, к которому относится конфигурация.</param>
/// <param name="Reason">Причина включения/выключения (для журнала и UI).</param>
public sealed record SandboxConfig(
    SandboxMode Mode,
    SandboxRules Rules,
    ulong WorldSeed,
    string Reason)
{
    /// <summary>Включена ли песочница.</summary>
    [JsonIgnore]
    public bool IsEnabled => Mode == SandboxMode.On;

    /// <summary>Создаёт выключенную конфигурацию для мира.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    public static SandboxConfig CreateDisabled(ulong worldSeed)
        => new(SandboxMode.Off, SandboxRules.None, worldSeed, string.Empty);

    /// <summary>Создаёт включённую конфигурацию с нормализованными правилами.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="rules">Правила; <see langword="null"/> — пресет по умолчанию.</param>
    /// <param name="reason">Причина включения.</param>
    public static SandboxConfig CreateEnabled(ulong worldSeed, SandboxRules? rules = null, string reason = "")
        => new(SandboxMode.On, (rules ?? SandboxRules.CreateDefault()).Sanitized(), worldSeed, reason);

    /// <summary>Возвращает нормализованную копию конфигурации.</summary>
    public SandboxConfig Sanitized()
    {
        SandboxMode mode = SandboxJson.IsValidMode(Mode) ? Mode : SandboxMode.Off;
        SandboxRules rules = (Rules ?? SandboxRules.None).Sanitized();
        string reason = SandboxJson.NormalizeText(Reason, SandboxJson.MaxReasonLength);
        return this with { Mode = mode, Rules = rules, Reason = reason };
    }

    /// <summary>Возвращает список проблем конфигурации; пустой список означает корректность.</summary>
    public IReadOnlyList<string> Validate()
    {
        var issues = new List<string>();
        if (!SandboxJson.IsValidMode(Mode))
        {
            issues.Add("Неизвестный режим песочницы.");
        }

        if (Rules is null)
        {
            issues.Add("Правила песочницы отсутствуют.");
        }
        else
        {
            issues.AddRange(Rules.Validate());
        }

        if (Mode == SandboxMode.On && !SandboxJson.HasReason(Reason))
        {
            issues.Add("Для включённой песочницы нужна причина длиной не менее трёх символов.");
        }

        return issues;
    }
}