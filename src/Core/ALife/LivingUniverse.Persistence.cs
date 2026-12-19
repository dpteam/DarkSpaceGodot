using System;
using System.Collections.Generic;
using System.IO;

namespace DarkSpace.Core.ALife;

public sealed partial class LivingUniverse
{
    /// <summary>Захватывает копию всего сохраняемого состояния A-Life Phase 0.</summary>
    public ALifeSaveState CaptureSave()
    {
        var save = new ALifeSaveState
        {
            SchemaVersion = ALifeSaveState.CurrentSchemaVersion,
            ContentVersion = ContentVersion,
            RulesetVersion = RulesetVersion,
            WorldSeed = WorldSeed,
            Enabled = Enabled,
            ClockSeconds = Clock.Seconds,
            ClockMode = Clock.Mode,
            ClockAnchorUtcTicks = Clock.AnchorUtcTicks,
            ClockHasAnchor = Clock.HasAnchor,
            LastFactionStepSecond = _lastFactionStepSecond,
        };

        for (int i = 0; i < FactionState.FactionCount; i++)
        {
            FactionState state = _factions[i];
            save.Factions.Add(new ALifeSaveState.FactionSaveData
            {
                Faction = state.Faction,
                Treasury = state.Treasury,
                MilitaryStrength = state.MilitaryStrength,
                StabilityPermille = state.StabilityPermille,
                AggressionPermille = state.AggressionPermille,
                WarWearinessPermille = state.WarWearinessPermille,
                Goal = state.Goal,
                Relations = (int[])state.Relations.Clone(),
                LastStepSecond = state.LastStepSecond,
            });
        }

        foreach (KeyValuePair<ulong, SystemCellState> pair in _cells)
        {
            SystemCellState cell = pair.Value;
            var cellData = new ALifeSaveState.CellSaveData
            {
                GalaxyIndex = cell.Key.GalaxyIndex,
                SystemIndex = cell.Key.SystemIndex,
                SystemName = cell.SystemName,
                HasStation = cell.HasStation,
                Economy = cell.Economy,
                ControllingFaction = cell.ControllingFaction,
                SecurityPermille = cell.SecurityPermille,
                PirateHeatPermille = cell.PirateHeatPermille,
                HappinessPermille = cell.HappinessPermille,
                ProsperityPermille = cell.ProsperityPermille,
                Population = cell.Population,
                Flags = cell.Flags,
                BaseSecurityPermille = cell.BaseSecurityPermille,
                BaseHappinessPermille = cell.BaseHappinessPermille,
                BaseProsperityPermille = cell.BaseProsperityPermille,
                LastEvaluatedSecond = cell.LastEvaluatedSecond,
                LastVisitedSecond = cell.LastVisitedSecond,
                Anchored = cell.Anchored,
                Active = cell.Active,
                SocialStepCounter = cell.SocialStepCounter,
                LocalDay = cell.LocalDay,
                NewsCount = cell.NewsCount,
            };
            if (cell.Station != null)
            {
                cellData.Station = new ALifeSaveState.StationSaveData
                {
                    EconomyLevel = cell.Station.EconomyLevel,
                    BaseTarget = (int[])cell.Station.BaseTarget.Clone(),
                    BaseFluctuation = (int[])cell.Station.BaseFluctuation.Clone(),
                    Stock = (int[])cell.Station.Stock.Clone(),
                    DemandPermille = (int[])cell.Station.DemandPermille.Clone(),
                    TradeBiasPermille = (int[])cell.Station.TradeBiasPermille.Clone(),
                    EventBiasPermille = (int[])cell.Station.EventBiasPermille.Clone(),
                };
            }

            save.Cells.Add(cellData);
        }

        if (WarsEnabled)
        {
            save.Wars = CaptureWarsSave();
        }

        var sortedNews = new List<WorldNewsItem>(_news);
        sortedNews.Sort(CompareNewsChronological);
        foreach (WorldNewsItem item in sortedNews)
        {
            save.News.Add(new ALifeSaveState.NewsSaveData
            {
                NewsId = item.NewsId,
                CreatedSecond = item.CreatedSecond,
                Category = item.Category,
                Code = item.Code,
                SourceGalaxyIndex = item.SourceSystem.GalaxyIndex,
                SourceSystemIndex = item.SourceSystem.SystemIndex,
                Text = item.Text,
                Importance = item.Importance,
                ExpireSecond = item.ExpireSecond,
            });
        }

        return save;
    }

    /// <summary>Сериализует состояние A-Life в JSON (детерминированно, инвариантная культура).</summary>
    public string WriteState() => ALifeSaveState.ToJson(CaptureSave());

    /// <summary>Восстанавливает вселенную A-Life из DTO состояния.</summary>
    /// <exception cref="ArgumentNullException">Если конфигурация или состояние равны null.</exception>
    /// <exception cref="InvalidDataException">Если состояние несовместимо или повреждено.</exception>
    public static LivingUniverse Restore(
        ALifeConfig config,
        ALifeSaveState saved,
        Func<DateTime>? utcNowProvider = null)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(saved);
        return new LivingUniverse(config, saved.WorldSeed, saved, utcNowProvider);
    }

    /// <summary>Читает вселенную A-Life из JSON, созданного <see cref="WriteState"/>.</summary>
    /// <exception cref="ArgumentNullException">Если JSON или конфигурация равны null.</exception>
    /// <exception cref="InvalidDataException">Если JSON повреждён или состояние несовместимо.</exception>
    public static LivingUniverse ReadState(
        string json,
        ALifeConfig config,
        Func<DateTime>? utcNowProvider = null)
    {
        ALifeSaveState saved = ALifeSaveState.FromJson(json);
        return Restore(config, saved, utcNowProvider);
    }

    private void ValidateRestoredSave(ALifeSaveState saved, ulong worldSeed)
    {
        if (saved.SchemaVersion != ALifeSaveState.CurrentSchemaVersion)
        {
            throw new InvalidDataException(
                $"Неподдерживаемая версия схемы A-Life: {saved.SchemaVersion}.");
        }

        if (saved.ContentVersion != ContentVersion || saved.RulesetVersion != RulesetVersion)
        {
            throw new InvalidDataException(
                "Версии контента/правил сохранения A-Life не совпадают с конфигурацией.");
        }

        if (saved.WorldSeed != worldSeed)
        {
            throw new InvalidDataException("Мировой сид сохранения A-Life не совпадает.");
        }

        if (saved.ClockSeconds < 0)
        {
            throw new InvalidDataException("Отрицательное время часов A-Life в сохранении.");
        }
    }

    private void RestoreFactionState(List<ALifeSaveState.FactionSaveData> factions)
    {
        if (factions == null || factions.Count != FactionState.FactionCount)
        {
            throw new InvalidDataException("Сохранение A-Life содержит неполный список фракций.");
        }

        var restored = new FactionState?[FactionState.FactionCount];
        foreach (ALifeSaveState.FactionSaveData data in factions)
        {
            if (data == null)
            {
                throw new InvalidDataException("Пустая запись фракции в сохранении A-Life.");
            }

            int index = (int)data.Faction;
            if (index < 0 || index >= FactionState.FactionCount)
            {
                throw new InvalidDataException("Неизвестная фракция в сохранении A-Life.");
            }

            if (restored[index] != null)
            {
                throw new InvalidDataException("Дубликат фракции в сохранении A-Life.");
            }

            if (data.Relations == null || data.Relations.Length != FactionState.FactionCount)
            {
                throw new InvalidDataException("Некорректная матрица отношений фракции в сохранении A-Life.");
            }

            var state = new FactionState
            {
                Faction = data.Faction,
                Treasury = data.Treasury,
                MilitaryStrength = EconomyModel.Clamp(data.MilitaryStrength, 0, FactionState.MaxScalar),
                StabilityPermille = EconomyModel.Clamp(data.StabilityPermille, 0, FactionState.MaxScalar),
                AggressionPermille = EconomyModel.Clamp(data.AggressionPermille, 0, FactionState.MaxScalar),
                WarWearinessPermille = EconomyModel.Clamp(data.WarWearinessPermille, 0, FactionState.MaxScalar),
                Goal = data.Goal,
                Relations = new int[FactionState.FactionCount],
                LastStepSecond = data.LastStepSecond,
            };
            for (int i = 0; i < FactionState.FactionCount; i++)
            {
                state.Relations[i] = EconomyModel.Clamp(
                    data.Relations[i], FactionState.MinRelation, FactionState.MaxRelation);
            }

            restored[index] = state;
        }

        for (int i = 0; i < FactionState.FactionCount; i++)
        {
            if (restored[i] == null)
            {
                throw new InvalidDataException("В сохранении A-Life отсутствует фракция.");
            }

            _factions[i] = restored[i]!;
        }
    }

    private void RestoreCellState(List<ALifeSaveState.CellSaveData> cells)
    {
        if (cells == null)
        {
            throw new InvalidDataException("Сохранение A-Life не содержит списка клеток.");
        }

        int commodityCount = StationState.CommodityCount;
        foreach (ALifeSaveState.CellSaveData data in cells)
        {
            if (data == null)
            {
                throw new InvalidDataException("Пустая запись клетки в сохранении A-Life.");
            }

            if (data.GalaxyIndex < 0 || data.SystemIndex < 0)
            {
                throw new InvalidDataException("Некорректный ключ клетки в сохранении A-Life.");
            }

            var key = new SystemKey(data.GalaxyIndex, data.SystemIndex);
            if (_cells.ContainsKey(key.Pack()))
            {
                throw new InvalidDataException("Дубликат клетки в сохранении A-Life.");
            }

            var cell = new SystemCellState
            {
                Key = key,
                SystemName = data.SystemName ?? string.Empty,
                HasStation = data.HasStation,
                Economy = data.Economy,
                ControllingFaction = data.ControllingFaction,
                SecurityPermille = EconomyModel.Clamp(data.SecurityPermille, 0, 1000),
                PirateHeatPermille = EconomyModel.Clamp(data.PirateHeatPermille, 0, 1000),
                HappinessPermille = EconomyModel.Clamp(data.HappinessPermille, 0, 1000),
                ProsperityPermille = EconomyModel.Clamp(data.ProsperityPermille, 0, 1000),
                Population = data.Population < Config.MinPopulation
                    ? Config.MinPopulation
                    : (data.Population > Config.MaxPopulation ? Config.MaxPopulation : data.Population),
                Flags = data.Flags,
                BaseSecurityPermille = EconomyModel.Clamp(data.BaseSecurityPermille, 0, 1000),
                BaseHappinessPermille = EconomyModel.Clamp(data.BaseHappinessPermille, 0, 1000),
                BaseProsperityPermille = EconomyModel.Clamp(data.BaseProsperityPermille, 0, 1000),
                LastEvaluatedSecond = data.LastEvaluatedSecond,
                LastVisitedSecond = data.LastVisitedSecond,
                Anchored = data.Anchored,
                Active = data.Active,
                SocialStepCounter = Math.Max(0, data.SocialStepCounter),
                LocalDay = Math.Max(0, data.LocalDay),
                NewsCount = Math.Max(0, data.NewsCount),
            };
            if (data.Station != null)
            {
                ALifeSaveState.StationSaveData savedStation = data.Station;
                ValidateArray(savedStation.BaseTarget, commodityCount, "BaseTarget");
                ValidateArray(savedStation.BaseFluctuation, commodityCount, "BaseFluctuation");
                ValidateArray(savedStation.Stock, commodityCount, "Stock");
                ValidateArray(savedStation.DemandPermille, commodityCount, "DemandPermille");
                ValidateArray(savedStation.TradeBiasPermille, commodityCount, "TradeBiasPermille");
                ValidateArray(savedStation.EventBiasPermille, commodityCount, "EventBiasPermille");
                cell.Station = new StationState
                {
                    EconomyLevel = savedStation.EconomyLevel,
                    BaseTarget = (int[])savedStation.BaseTarget.Clone(),
                    BaseFluctuation = (int[])savedStation.BaseFluctuation.Clone(),
                    Stock = (int[])savedStation.Stock.Clone(),
                    DemandPermille = (int[])savedStation.DemandPermille.Clone(),
                    TradeBiasPermille = (int[])savedStation.TradeBiasPermille.Clone(),
                    EventBiasPermille = (int[])savedStation.EventBiasPermille.Clone(),
                };
            }
            else if (data.HasStation)
            {
                throw new InvalidDataException("У клетки со станцией отсутствует экономика станции.");
            }

            _cells.Add(key.Pack(), cell);
        }
    }

    private void RestoreNewsState(List<ALifeSaveState.NewsSaveData> news)
    {
        if (news == null)
        {
            throw new InvalidDataException("Сохранение A-Life не содержит списка новостей.");
        }

        foreach (ALifeSaveState.NewsSaveData data in news)
        {
            if (data == null)
            {
                throw new InvalidDataException("Пустая запись новости в сохранении A-Life.");
            }

            var item = new WorldNewsItem(
                data.NewsId,
                data.CreatedSecond,
                data.Category,
                data.Code ?? string.Empty,
                new SystemKey(data.SourceGalaxyIndex, data.SourceSystemIndex),
                data.Text ?? string.Empty,
                data.Importance,
                data.ExpireSecond);
            _news.Add(item);
        }

        TrimNews();
    }

    private static void ValidateArray(int[]? values, int expectedLength, string name)
    {
        if (values == null || values.Length != expectedLength)
        {
            throw new InvalidDataException($"Некорректный массив {name} в сохранении A-Life.");
        }
    }
}
