using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Population;

namespace DarkSpace.UI.Gameplay.Hub;

/// <summary>
/// Мост между детерминированным диалоговым деревом населения и существующей панелью
/// <see cref="StationDialoguePanel"/>: превращает <see cref="PopulationDialogueTree"/> в
/// <see cref="StationNpc"/> без новых сцен и без изменения формата диалоговых данных хаба.
/// </summary>
/// <remarks>
/// Здесь только представление: строки/выборы/реакция приходят из ядра, портрет собирается из
/// процедурного <see cref="PopulationAppearance"/>. Действия <see cref="PopulationDialogueAction"/>
/// проецируются на <see cref="StationNpcAction"/>, а решение о транзакциях остаётся у контроллера.
/// </remarks>
public static class PopulationDialogueAdapter
{
    private const uint DefaultAccent = 0x7DFF5Au;

    /// <summary>Строит NPC для панели диалога из жителя и его дерева.</summary>
    /// <param name="tree">Детерминированное дерево диалога.</param>
    /// <returns>NPC, совместимый с <see cref="StationDialoguePanel"/>.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="tree"/> равен <see langword="null"/>.</exception>
    public static StationNpc ToStationNpc(PopulationDialogueTree tree)
    {
        ArgumentNullException.ThrowIfNull(tree);
        NpcPopulationMember member = tree.Member;
        PopulationAppearance appearance = member.Appearance;
        uint accent = appearance.AccentRgb == 0u ? DefaultAccent : appearance.AccentRgb;
        var nodes = new List<StationDialogueNode>(tree.Nodes.Count);
        for (int i = 0; i < tree.Nodes.Count; i++)
        {
            PopulationDialogueNode source = tree.Nodes[i];
            var choices = new List<StationDialogueChoice>(source.Choices.Count);
            for (int c = 0; c < source.Choices.Count; c++)
            {
                PopulationDialogueChoice choice = source.Choices[c];
                choices.Add(new StationDialogueChoice(
                    choice.Id,
                    choice.Text,
                    choice.NextNodeId,
                    MapAction(choice.Action)));
            }

            nodes.Add(new StationDialogueNode(source.Id, source.Lines, choices.AsReadOnly()));
        }

        string roleLine = member.RoleTitle + " · " + member.RaceLabel;
        string shtuka = member.ServiceNote.Length > 0
            ? member.ServiceNote
            : member.DistrictName + " · " + member.LanguageName;
        var smallTalk = new List<string>(2);
        for (int i = 0; i < member.Lines.Count && smallTalk.Count < 2; i++)
        {
            smallTalk.Add(member.Lines[i]);
        }

        string greeting = tree.Root.Lines.Count > 0 ? tree.Root.Lines[0] : member.Greeting;
        return new StationNpc(
            "population:" + member.Slot.ToString(System.Globalization.CultureInfo.InvariantCulture),
            StationNpcRole.Passenger,
            member.Name,
            roleLine,
            MapSpecies(member.RaceArchetype),
            shtuka,
            accent,
            BuildPortrait(member, accent),
            greeting,
            smallTalk.AsReadOnly(),
            tree.RootNodeId,
            nodes.AsReadOnly());
    }

    /// <summary>Строка статуса диалога: отношение, множитель цен и розыск.</summary>
    /// <param name="tree">Дерево диалога.</param>
    public static string StatusLine(PopulationDialogueTree tree)
    {
        ArgumentNullException.ThrowIfNull(tree);
        int percent = (int)MathF.Round(tree.Trade.PriceMultiplierPermille / 10f, MidpointRounding.AwayFromZero);
        string trade = tree.Trade.RefusesTrade ? "торговля закрыта" : "цены " + percent + "%";
        return PopulationCatalog.AttitudeLabel(tree.Reaction.Attitude) + " · " + trade;
    }

    private static StationNpcAction MapAction(PopulationDialogueAction action) => action switch
    {
        PopulationDialogueAction.Close => StationNpcAction.Close,
        PopulationDialogueAction.MissionBoard => StationNpcAction.OpenMissionBoard,
        PopulationDialogueAction.PersonalQuest => StationNpcAction.PersonalQuest,
        PopulationDialogueAction.Trade => StationNpcAction.PopulationTrade,
        PopulationDialogueAction.Barter => StationNpcAction.PopulationBarter,
        _ => StationNpcAction.None,
    };

    private static StationNpcSpecies MapSpecies(RaceArchetype race) => race switch
    {
        RaceArchetype.Reptilian => StationNpcSpecies.Reptilian,
        RaceArchetype.Insectoid => StationNpcSpecies.Insectoid,
        RaceArchetype.EnergyBeing => StationNpcSpecies.EnergyBeing,
        RaceArchetype.Cyborg or RaceArchetype.Synthetic => StationNpcSpecies.Cyborg,
        _ => StationNpcSpecies.Human,
    };

    private static NpcPortrait BuildPortrait(NpcPopulationMember member, uint accent)
    {
        PopulationAppearance appearance = member.Appearance;
        ulong mouthSeed = PopulationSeeds.For(
            member.Plan.RootSeed,
            PopulationSeedPurpose.MemberDialogue,
            member.Seed,
            member.Slot,
            90);
        int mouth = (int)(mouthSeed % 4UL);
        int headgear = appearance.Headgear();
        return new NpcPortrait(
            MapSpecies(member.RaceArchetype),
            Math.Clamp(appearance.HeadShape, 0, 2),
            Math.Clamp(appearance.Eyes, 0, 3),
            mouth,
            headgear,
            appearance.SkinRgb,
            appearance.HairRgb,
            accent,
            appearance.EyeRgb);
    }
}

internal static class PopulationAppearanceHeadgearExtensions
{
    /// <summary>Код головного убора для пиксельного портрета панели диалога (0…5).</summary>
    public static int Headgear(this PopulationAppearance appearance)
    {
        if (appearance.Mask == PopulationMaskKind.RitualMask)
        {
            return 1;
        }

        return appearance.HeadOrnament switch
        {
            PopulationHeadOrnament.Crown => 4,
            PopulationHeadOrnament.Halo => 5,
            PopulationHeadOrnament.Antennae => 3,
            PopulationHeadOrnament.Plates or PopulationHeadOrnament.Crest => 2,
            _ => appearance.Outfit is PopulationOutfitKind.Robe or PopulationOutfitKind.PilgrimWrap ? 1 : 0,
        };
    }
}