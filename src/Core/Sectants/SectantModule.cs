using System;
using System.IO;

namespace DarkSpace.Core.Sectants;

/// <summary>
/// Фасад модуля «Сектанты, пираты, значки, артефакты и пряность».
/// </summary>
/// <remarks>
/// Собирает пять независимых детерминированных систем и общий JSON-сейв схемы 1.
/// Не интегрирован в <c>WorldSimulation</c>, снимок, golden, сеть и UI: только новые данные и API.
/// </remarks>
public sealed class SectantModule
{
    private readonly SectantConfig _config;
    private readonly ulong _worldSeed;

    private SectantModule(
        ulong worldSeed,
        SectantConfig config,
        SectantEmpireSystem empire,
        PirateSystem pirates,
        BadgeSystem badges,
        ArtifactSystem artifacts,
        SpiceSystem spice)
    {
        _worldSeed = worldSeed;
        _config = config;
        Empire = empire;
        Pirates = pirates;
        Badges = badges;
        Artifacts = artifacts;
        Spice = spice;
    }

    /// <summary>Система отношений с Империей Сектантов.</summary>
    public SectantEmpireSystem Empire { get; }

    /// <summary>Система пиратских остатков.</summary>
    public PirateSystem Pirates { get; }

    /// <summary>Система знаков отличия и рангов.</summary>
    public BadgeSystem Badges { get; }

    /// <summary>Система артефактов и «жёлтых радиоволн».</summary>
    public ArtifactSystem Artifacts { get; }

    /// <summary>Система пряности как ресурса-валюты.</summary>
    public SpiceSystem Spice { get; }

    /// <summary>Мировой сид модуля.</summary>
    public ulong WorldSeed => _worldSeed;

    /// <summary>Нормализованные настройки модуля.</summary>
    public SectantConfig Config => _config;

    /// <summary>Создаёт модуль с начальными состояниями.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="config">Настройки или <see langword="null"/>.</param>
    public static SectantModule Create(ulong worldSeed, SectantConfig? config = null)
    {
        SectantConfig safe = (config ?? new SectantConfig()).Normalize();
        return new SectantModule(
            worldSeed,
            safe,
            SectantEmpireSystem.Create(worldSeed, safe),
            PirateSystem.Create(worldSeed, safe),
            BadgeSystem.Create(),
            ArtifactSystem.Create(worldSeed, safe),
            SpiceSystem.Create(worldSeed, safe));
    }

    /// <summary>Снимает единое состояние модуля для сейва.</summary>
    public SectantSaveState CaptureSave() => new()
    {
        SchemaVersion = SectantSaveState.CurrentSchemaVersion,
        ContentVersion = _config.ContentVersion,
        RulesetVersion = _config.RulesetVersion,
        WorldSeed = _worldSeed,
        Sectant = Empire.CaptureState(),
        Pirates = Pirates.CaptureState(),
        Badges = Badges.CaptureState(),
        Artifacts = Artifacts.CaptureState(),
        Spice = Spice.CaptureState(),
    };

    /// <summary>Сериализует состояние модуля в JSON.</summary>
    public string ToJson() => SectantSaveState.ToJson(CaptureSave());

    /// <summary>Восстанавливает модуль из состояния сейва.</summary>
    /// <param name="state">Состояние модуля.</param>
    /// <param name="config">Настройки или <see langword="null"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если версии контента/правил не совпадают с настройками.</exception>
    public static SectantModule Restore(SectantSaveState state, SectantConfig? config = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        SectantConfig safe = (config ?? new SectantConfig()).Normalize();
        SectantSaveState normalized = state.CloneNormalized();
        if (normalized.ContentVersion != safe.ContentVersion
            || normalized.RulesetVersion != safe.RulesetVersion)
        {
            throw new InvalidDataException(
                $"Версии сохранения Сектантов ({normalized.ContentVersion}/{normalized.RulesetVersion}) "
                + $"не совпадают с настройками ({safe.ContentVersion}/{safe.RulesetVersion}).");
        }

        return new SectantModule(
            normalized.WorldSeed,
            safe,
            SectantEmpireSystem.FromState(normalized.WorldSeed, normalized.Sectant, safe),
            PirateSystem.FromState(normalized.WorldSeed, normalized.Pirates, safe),
            BadgeSystem.FromState(normalized.Badges),
            ArtifactSystem.FromState(normalized.WorldSeed, normalized.Artifacts, safe),
            SpiceSystem.FromState(normalized.WorldSeed, normalized.Spice, safe));
    }

    /// <summary>Восстанавливает модуль из JSON.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson"/>.</param>
    /// <param name="config">Настройки или <see langword="null"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON битый или версии несовместимы.</exception>
    public static SectantModule ReadJson(string json, SectantConfig? config = null)
    {
        SectantSaveState state = SectantSaveState.FromJson(json);
        return Restore(state, config);
    }

    /// <summary>Пытается восстановить модуль из JSON без исключения.</summary>
    /// <param name="json">JSON состояния.</param>
    /// <param name="module">Восстановленный модуль или <see langword="null"/>.</param>
    /// <param name="config">Настройки или <see langword="null"/>.</param>
    public static bool TryReadJson(
        string? json,
        out SectantModule? module,
        SectantConfig? config = null)
    {
        module = null;
        if (!SectantSaveState.TryFromJson(json, out SectantSaveState? state) || state is null)
        {
            return false;
        }

        try
        {
            module = Restore(state, config);
            return true;
        }
        catch (InvalidDataException)
        {
            return false;
        }
    }
}