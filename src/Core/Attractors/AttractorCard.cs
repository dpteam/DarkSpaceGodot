using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.MapUx;

namespace DarkSpace.Core.Attractors;

/// <summary>
/// Сборка карточки Аттрактора для правой колонки карты: индекс −N, тип гиперскопления,
/// опасность, аномалии, требования Архитектора, статус допуска, рекорды, награды и
/// предупреждение «ХАРДКОР · уровень Архитектора» (или хаос креатива).
/// </summary>
public static class AttractorCardBuilder
{
    /// <summary>Собирает карточку Аттрактора.</summary>
    /// <param name="node">Узел Аттрактора.</param>
    /// <param name="state">Состояние сохранения.</param>
    /// <param name="creativeMode">Креативный режим (снимает гейт, включает хаос).</param>
    /// <returns>Готовая карточка.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="node"/> или <paramref name="state"/> равны <see langword="null"/>.</exception>
    public static MapUxCard Build(AttractorNode node, AttractorSaveState state, bool creativeMode = false)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(state);
        return Build(node, state.GetArchitectProgress(), state, creativeMode);
    }

    /// <summary>Собирает карточку Аттрактора с явным прогрессом Архитектора.</summary>
    /// <param name="node">Узел Аттрактора.</param>
    /// <param name="progress">Прогресс Архитектора.</param>
    /// <param name="state">Состояние сохранения.</param>
    /// <param name="creativeMode">Креативный режим.</param>
    /// <returns>Готовая карточка.</returns>
    public static MapUxCard Build(
        AttractorNode node,
        ArchitectProgress progress,
        AttractorSaveState? state,
        bool creativeMode = false)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(progress);
        ArchitectGateResult gate = ArchitectGate.Evaluate(progress, node.SignedIndex, creativeMode);
        AttractorTravelEstimate travel = AttractorRouteEstimator.Estimate(node, progress, creativeMode);
        MapUxDangerLevel danger = MapDanger(node.DangerBand);

        var sections = new List<MapUxCardSection>
        {
            BuildObjectSection(node, state, gate, creativeMode),
            BuildAnomaliesSection(node),
            BuildGateSection(node, gate, travel, creativeMode),
        };

        if (creativeMode)
        {
            sections.Add(BuildCreativeSection(node, state));
        }

        sections.Add(BuildRecordsSection(node, state));
        sections.Add(BuildRewardsSection(node));

        string subtitle = "инвертированная галактика · индекс " + node.SignedIndex.ToString(CultureInfo.InvariantCulture)
            + " · " + node.KindTitle;
        string breadcrumb = "АТТРАКТОРЫ / сектор " + node.Sector + " / " + node.KindTitle;
        return new MapUxCard(node.Name, subtitle, breadcrumb, true, danger, sections);
    }

    /// <summary>Переводит полосу опасности Аттрактора в уровень опасности карточки.</summary>
    /// <param name="band">Полоса.</param>
    public static MapUxDangerLevel MapDanger(AttractorDangerBand band) => band switch
    {
        AttractorDangerBand.Unstable => MapUxDangerLevel.Low,
        AttractorDangerBand.Perilous => MapUxDangerLevel.Moderate,
        AttractorDangerBand.Lethal => MapUxDangerLevel.High,
        AttractorDangerBand.Abyssal => MapUxDangerLevel.Extreme,
        AttractorDangerBand.Singular => MapUxDangerLevel.Extreme,
        _ => MapUxDangerLevel.Unknown,
    };

    private static MapUxCardSection BuildObjectSection(
        AttractorNode node,
        AttractorSaveState? state,
        ArchitectGateResult gate,
        bool creativeMode)
    {
        var lines = new List<MapUxCardLine>
        {
            new("индекс", node.SignedIndex.ToString(CultureInfo.InvariantCulture), MapUxCardTone.Selection),
            new("тип", node.KindTitle + " · " + node.InvertedTraits, MapUxCardTone.Normal),
            new("опасность", node.DangerLevel.ToString(CultureInfo.InvariantCulture) + "/10 · "
                + AttractorAnomalyCatalog.BandTitle(node.DangerBand), MapUxCardTone.Danger),
            new("сектор", node.Sector + " · x " + Format(node.X) + " · z " + Format(node.Z), MapUxCardTone.Dim),
            new("статус", VisitStatus(node, state), VisitTone(node, state)),
            new("режим", creativeMode
                ? AttractorCreativePolicy.Banner
                : (gate.Allowed ? "ХАРДКОР · уровень Архитектора" : "ХАРДКОР · уровень Архитектора · ВХОД ЗАКРЫТ"),
                creativeMode ? MapUxCardTone.Warning : gate.Allowed ? MapUxCardTone.Good : MapUxCardTone.Danger),
        };
        return new MapUxCardSection("АТТРАКТОР", lines);
    }

    private static MapUxCardSection BuildAnomaliesSection(AttractorNode node)
    {
        var lines = new List<MapUxCardLine>
        {
            new("аномалий", node.Anomalies.Count.ToString(CultureInfo.InvariantCulture), MapUxCardTone.Normal),
        };
        int shown = Math.Min(3, node.Anomalies.Count);
        for (int i = 0; i < shown; i++)
        {
            AttractorAnomalyDefinition definition = AttractorAnomalyCatalog.Get(node.Anomalies[i]);
            lines.Add(new MapUxCardLine("·", definition.Title, MapUxCardTone.Warning));
        }

        if (node.Anomalies.Count > shown)
        {
            lines.Add(new MapUxCardLine("ещё", "+" + (node.Anomalies.Count - shown).ToString(CultureInfo.InvariantCulture), MapUxCardTone.Dim));
        }

        if (node.Anomalies.Count == 0)
        {
            // Узел без аномалий (битые/будущие данные) не должен ронять карточку на node.Anomalies[0].
            lines.Add(new MapUxCardLine("лут", "—", MapUxCardTone.Dim));
            return new MapUxCardSection("АНОМАЛИИ", lines);
        }

        lines.Add(new MapUxCardLine("лут", AttractorAnomalyCatalog.FormatRewardRange(AttractorAnomalyCatalog.Get(node.Anomalies[0]))
            + " · " + AttractorAnomalyCatalog.RarityTitle(AttractorAnomalyCatalog.Get(node.Anomalies[0]).Rarity), MapUxCardTone.Accent));
        return new MapUxCardSection("АНОМАЛИИ", lines);
    }

    private static MapUxCardSection BuildGateSection(
        AttractorNode node,
        ArchitectGateResult gate,
        AttractorTravelEstimate travel,
        bool creativeMode)
    {
        var lines = new List<MapUxCardLine>
        {
            new("допуск", gate.Allowed ? (creativeMode ? "разрешён (креатив)" : "разрешён") : "ОТКАЗ · " + DenialTitle(gate.Reason),
                gate.Allowed ? MapUxCardTone.Good : MapUxCardTone.Danger),
            new("требуется", "ур. " + gate.RequiredLevel.ToString(CultureInfo.InvariantCulture) + " · " + gate.RequiredTech, MapUxCardTone.Normal),
            new("вход", gate.EntryCostCredits.ToString(CultureInfo.InvariantCulture) + " оч. Архитектора · глубина до "
                + gate.MaxDepthSigned.ToString(CultureInfo.InvariantCulture), MapUxCardTone.Dim),
            new("риск", ((int)Math.Round(travel.Risk * 100)).ToString(CultureInfo.InvariantCulture) + "% · прыжков "
                + travel.Jumps.ToString(CultureInfo.InvariantCulture) + " · ~" + Format(travel.EtaSeconds) + " с", MapUxCardTone.Warning),
            new("маршрут", gate.Message, gate.Allowed ? MapUxCardTone.Accent : MapUxCardTone.Danger),
        };
        if (creativeMode)
        {
            lines.Add(new MapUxCardLine("хаос", travel.Warning, MapUxCardTone.Warning));
        }

        return new MapUxCardSection("ДОСТУП", lines);
    }

    private static MapUxCardSection BuildCreativeSection(AttractorNode node, AttractorSaveState? state)
    {
        int step = state?.CreativeStep ?? 0;
        ulong worldSeed = state?.WorldSeed ?? 0UL;
        CreativeChaosSample sample = AttractorCreativeChaos.Sample(worldSeed, node.SignedIndex, step);
        var lines = new List<MapUxCardLine>
        {
            new("глюк", sample.Title + " [" + sample.GlitchCode.ToString(CultureInfo.InvariantCulture) + "]", MapUxCardTone.Warning),
            new("что тут", sample.Description, MapUxCardTone.Warning),
            new("эффект", sample.Effect, MapUxCardTone.Dim),
            new("безопасность", "сейв в порядке · рекорды и ачивки отключены · хаос " + sample.Severity.ToString(CultureInfo.InvariantCulture) + "/3", MapUxCardTone.Good),
        };
        return new MapUxCardSection("КРЕАТИВ-ХАОС", lines);
    }

    private static MapUxCardSection BuildRecordsSection(AttractorNode node, AttractorSaveState? state)
    {
        AttractorRecordData? record = FindRecord(state, node.SignedIndex);
        if (record is null || record.Attempts <= 0)
        {
            return new MapUxCardSection("РЕКОРДЫ", new[]
            {
                new MapUxCardLine("рекорд", "нет · заходов 0", MapUxCardTone.Dim),
                new MapUxCardLine("без смертей", "нет", MapUxCardTone.Dim),
            });
        }

        string bestTime = record.BestTimeSeconds > 0.0 ? Format(record.BestTimeSeconds) + " с" : "—";
        string noDeath = record.BestNoDeathSeconds > 0.0 ? Format(record.BestNoDeathSeconds) + " с" : "нет";
        string bestDepth = record.BestDepth < 0 ? record.BestDepth.ToString(CultureInfo.InvariantCulture) : "—";
        return new MapUxCardSection("РЕКОРДЫ", new[]
        {
            new MapUxCardLine("лучшее время", bestTime + " · попыток " + record.Attempts.ToString(CultureInfo.InvariantCulture), MapUxCardTone.Normal),
            new MapUxCardLine("без смертей", noDeath, record.HasNoDeathRecord ? MapUxCardTone.Good : MapUxCardTone.Dim),
            new MapUxCardLine("глубина", bestDepth + " · смертей " + record.DeathsTotal.ToString(CultureInfo.InvariantCulture), MapUxCardTone.Warning),
            new MapUxCardLine("лут", record.LootCredits.ToString(CultureInfo.InvariantCulture) + " кр.", MapUxCardTone.Accent),
        });
    }

    private static MapUxCardSection BuildRewardsSection(AttractorNode node)
    {
        if (node.Anomalies.Count == 0)
        {
            return new MapUxCardSection("НАГРАДЫ", new[]
            {
                new MapUxCardLine("награда", "—", MapUxCardTone.Dim),
            });
        }

        AttractorAnomalyDefinition first = AttractorAnomalyCatalog.Get(node.Anomalies[0]);
        var lines = new List<MapUxCardLine>
        {
            new("награда", AttractorAnomalyCatalog.FormatRewardRange(first), MapUxCardTone.Accent),
            new("редкость", AttractorAnomalyCatalog.RarityTitle(first.Rarity), MapUxCardTone.Warning),
            new("твист", first.SpeedrunTwist, MapUxCardTone.Dim),
        };
        for (int i = 0; i < node.Anomalies.Count && lines.Count < 6; i++)
        {
            AttractorAnomalyDefinition definition = AttractorAnomalyCatalog.Get(node.Anomalies[i]);
            if (definition.Loot.Count > 0)
            {
                AttractorLootEntry loot = definition.Loot[0];
                lines.Add(new MapUxCardLine("лут", loot.Title + " · " + AttractorAnomalyCatalog.RarityTitle(loot.Rarity), MapUxCardTone.Normal));
            }
        }

        return new MapUxCardSection("НАГРАДЫ", lines);
    }

    private static AttractorRecordData? FindRecord(AttractorSaveState? state, int signedIndex)
    {
        if (state?.Records is null)
        {
            return null;
        }

        for (int i = 0; i < state.Records.Count; i++)
        {
            if (state.Records[i] is not null && state.Records[i].SignedIndex == signedIndex)
            {
                return state.Records[i];
            }
        }

        return null;
    }

    private static bool IsVisited(AttractorNode node, AttractorSaveState? state)
    {
        if (state?.VisitedIndices is null)
        {
            return false;
        }

        for (int i = 0; i < state.VisitedIndices.Count; i++)
        {
            int raw = state.VisitedIndices[i];
            if (raw == node.SignedIndex || raw == -node.SignedIndex)
            {
                return true;
            }
        }

        return false;
    }

    private static string VisitStatus(AttractorNode node, AttractorSaveState? state)
    {
        AttractorRecordData? record = FindRecord(state, node.SignedIndex);
        if (record is not null && record.Attempts > 0)
        {
            return "посещён · рекорд есть";
        }

        return IsVisited(node, state) ? "посещён" : "не исследовано";
    }

    private static MapUxCardTone VisitTone(AttractorNode node, AttractorSaveState? state)
    {
        AttractorRecordData? record = FindRecord(state, node.SignedIndex);
        if (record is not null && record.Attempts > 0)
        {
            return MapUxCardTone.Good;
        }

        return IsVisited(node, state) ? MapUxCardTone.Accent : MapUxCardTone.Warning;
    }

    private static string DenialTitle(AttractorGateDenialReason reason) => reason switch
    {
        AttractorGateDenialReason.ArchitectLevelTooLow => "низкий уровень Архитектора",
        AttractorGateDenialReason.ArchitectLicenseMissing => "нет ранга Архитектора",
        AttractorGateDenialReason.DepthLocked => "глубина закрыта",
        AttractorGateDenialReason.ResearchPointsInsufficient => "мало очков Архитектора",
        AttractorGateDenialReason.InvalidIndex => "некорректный индекс",
        _ => "вход закрыт",
    };

    private static string Format(double value)
        => value.ToString("0.##", CultureInfo.InvariantCulture);
}
