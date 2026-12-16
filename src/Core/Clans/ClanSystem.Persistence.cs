using System;
using System.Globalization;
using System.IO;

namespace DarkSpace.Core.Clans;

public sealed partial class ClanSystem
{
    /// <summary>Создаёт отсоединённый DTO сохраняемого состояния кланового модуля.</summary>
    public ClanSaveState CaptureSave()
    {
        var state = new ClanSaveState
        {
            SchemaVersion = ClanSaveState.CurrentSchemaVersion,
            WorldSeed = _registry.WorldSeed,
            NextClanId = _registry.NextClanId,
            NextWarId = _registry.NextWarId,
            LastTick = CurrentTick,
        };

        for (int i = 0; i < _registry.Clans.Count; i++)
        {
            state.Clans.Add(_registry.Clans[i].Clone());
        }

        for (int i = 0; i < _registry.Wars.Count; i++)
        {
            state.Wars.Add(_registry.Wars[i].Clone());
        }

        state.Normalize();
        return state;
    }

    /// <summary>Сериализует состояние системы кланов в JSON (camelCase, инвариантная культура).</summary>
    public string ToJson() => ClanSaveState.ToJson(CaptureSave());

    /// <summary>
    /// Восстанавливает систему кланов из DTO с глубокой копией и нормализацией.
    /// </summary>
    /// <param name="save">Состояние кланового модуля.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="save"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если версия схемы несовместима.</exception>
    public static ClanSystem FromSave(ClanSaveState save)
    {
        ArgumentNullException.ThrowIfNull(save);
        if (save.SchemaVersion != ClanSaveState.CurrentSchemaVersion)
        {
            throw new InvalidDataException(string.Create(
                CultureInfo.InvariantCulture,
                $"Несовместимая версия схемы кланов: {save.SchemaVersion}."));
        }

        ClanSaveState normalized = save.Clone();
        var registry = new ClanRegistry(
            normalized.WorldSeed,
            normalized.LastTick,
            normalized.NextClanId,
            normalized.NextWarId,
            normalized.Clans,
            normalized.Wars);
        return new ClanSystem(registry);
    }

    /// <summary>Разбирает JSON и восстанавливает систему кланов с нормализацией.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON повреждён или версия схемы несовместима.</exception>
    public static ClanSystem ReadJson(string json)
    {
        ClanSaveState save = ClanSaveState.FromJson(json);
        return FromSave(save);
    }

    /// <summary>Пытается разобрать JSON и восстановить систему кланов без исключения.</summary>
    /// <param name="json">JSON состояния.</param>
    /// <param name="system">Восстановленная система или <see langword="null"/> при ошибке.</param>
    /// <returns><see langword="true"/>, если JSON успешно разобран и восстановлен.</returns>
    public static bool TryReadJson(string? json, out ClanSystem? system)
    {
        system = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            system = ReadJson(json);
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
}
