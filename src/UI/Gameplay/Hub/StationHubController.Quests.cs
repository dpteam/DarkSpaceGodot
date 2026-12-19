using System;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Data;
using DarkSpace.Core.Factions;
using DarkSpace.Core.Input;
using DarkSpace.Core.Npc;
using DarkSpace.Core.Quests;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Utils;
using DarkSpace.UI.Gameplay.Quests;
using DarkSpace.UI.Input;
using Godot;

namespace DarkSpace.UI.Gameplay.Hub;

/// <summary>
/// Проводка заданий в 3D-хабе станции: журнал, личное поручение NPC, HUD-плашка и горячая клавиша.
/// </summary>
/// <remarks>
/// <para>
/// Панели <c>QuestJournalPanel</c> и <c>PersonalQuestOfferPanel</c> остаются чистым представлением:
/// они поднимают события, а этот partial вызывает <see cref="QuestRuntime"/> (ядро + награды)
/// и обновляет панели. Ввод блокируется тем же способом, что у диалога/доски: хаб получает
/// <c>SetInputBlocked(true)</c>, стек контекста — <see cref="InputContext.StationModal"/>.
/// </para>
/// <para>
/// Личное поручение выдаётся из диалога NPC выбором «Есть поручение?»: профиль жителя
/// генерируется детерминированно от мирового сида и id NPC, слот — номер визита.
/// </para>
/// </remarks>
public sealed partial class StationHubController
{
    private QuestRuntime? _questRuntime;
    private QuestJournalPanel _questJournal = null!;
    private PersonalQuestOfferPanel _questOffer = null!;
    private QuestHudPrompt _questHud = null!;
    private QuestJournalHotkey _questHotkey = null!;
    private bool _switchingToQuestOffer;
    private bool _questOfferActive;

    /// <summary>Журнал заданий хаба открыт (для тестов/интеграторов).</summary>
    public bool IsQuestJournalOpen => _questJournal is not null && _questJournal.IsOpen;

    /// <summary>Панель личного поручения открыта.</summary>
    public bool IsQuestOfferOpen => _questOffer is not null && _questOffer.IsOpen;

    /// <summary>Рантайм заданий хаба или <see langword="null"/> до инициализации.</summary>
    public QuestRuntime? QuestRuntime => _questRuntime;

    /// <summary>Создаёт панели заданий, HUD-плашку и горячую клавишу; подписывается на события.</summary>
    private void SetupQuests()
    {
        _questRuntime = QuestRuntimeHost.Ensure(_worldSeed);

        _questJournal = new QuestJournalPanel { Name = "HubQuestJournal", Visible = false };
        _uiLayer.AddChild(_questJournal);
        _questJournal.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _questJournal.AcceptRequested += OnQuestAcceptRequested;
        _questJournal.TrackRequested += OnQuestTrackRequested;
        _questJournal.AbandonRequested += OnQuestAbandonRequested;
        _questJournal.ReturnToNpcRequested += OnQuestReturnRequested;
        _questJournal.Closed += OnQuestJournalClosed;

        _questOffer = new PersonalQuestOfferPanel { Name = "HubQuestOffer", Visible = false };
        _uiLayer.AddChild(_questOffer);
        _questOffer.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _questOffer.Accepted += OnQuestOfferAccepted;
        _questOffer.Declined += OnQuestOfferDeclined;
        _questOffer.Closed += OnQuestOfferClosed;

        _questHud = new QuestHudPrompt { Name = "HubQuestHud", Placement = QuestHudPlacement.Station };
        _questHud.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _uiLayer.AddChild(_questHud);
        _questHud.Attach(_questRuntime);
        _questHud.CanShow = CanShowQuestHud;
        _questHud.SimTimeProvider = CurrentHubSimTime;

        _questHotkey = new QuestJournalHotkey
        {
            Name = "HubQuestHotkey",
            CanToggle = CanToggleQuestJournal,
            IsOpen = () => _questJournal.IsOpen,
            Toggle = ToggleQuestJournal,
        };
        _uiLayer.AddChild(_questHotkey);

        _questRuntime.Changed += OnQuestRuntimeChanged;
    }

    /// <summary>Отписывается от событий заданий и закрывает панели перед удалением слоя UI.</summary>
    private void DisposeQuests()
    {
        if (_questRuntime is not null)
        {
            _questRuntime.Changed -= OnQuestRuntimeChanged;
        }

        if (_questJournal is not null && GodotObject.IsInstanceValid(_questJournal))
        {
            if (_questJournal.IsOpen)
            {
                _questJournal.Close();
            }

            _questJournal.AcceptRequested -= OnQuestAcceptRequested;
            _questJournal.TrackRequested -= OnQuestTrackRequested;
            _questJournal.AbandonRequested -= OnQuestAbandonRequested;
            _questJournal.ReturnToNpcRequested -= OnQuestReturnRequested;
            _questJournal.Closed -= OnQuestJournalClosed;
        }

        if (_questOffer is not null && GodotObject.IsInstanceValid(_questOffer))
        {
            _questOffer.Accepted -= OnQuestOfferAccepted;
            _questOffer.Declined -= OnQuestOfferDeclined;
            _questOffer.Closed -= OnQuestOfferClosed;
        }

        if (_questOfferActive)
        {
            _questOfferActive = false;
            Controls.Pop(InputContext.StationModal);
        }

        _questHud?.Attach(null);
        _questRuntime = null;
    }

    /// <summary>Дополняет диалог NPC выбором личного поручения.</summary>
    private StationNpc ApplyQuestDialogue(StationNpc npc)
    {
        if (_questRuntime is null)
        {
            return npc;
        }

        string text = _questRuntime.Log.Entries.Count == 0 ? "Есть поручение?" : "Есть ещё поручение?";
        return StationNpcCatalog.WithPersonalQuestChoice(npc, text);
    }

    private bool CanShowQuestHud()
        => !_disposed
            && GodotObject.IsInstanceValid(_hub)
            && _hub.IsPlaying
            && !_hub.IsInputBlocked
            && !_hub.IsDialogueOpen
            && !_hub.IsGuideOpen
            && !_hub.EmoteWheelOpen
            && !_hub.IsLaunching
            && !IsQuestOfferOpen;

    private bool CanToggleQuestJournal()
    {
        if (_disposed || !GodotObject.IsInstanceValid(_hub) || !_hub.IsPlaying || _hub.IsLaunching)
        {
            return false;
        }

        if (_questJournal.IsOpen)
        {
            return true;
        }

        if (IsQuestOfferOpen)
        {
            return false;
        }

        if (_hub.IsInputBlocked)
        {
            return false;
        }

        return !_dialogue.IsOpen && !_board.IsOpen && !_buffetPanel.IsOpen && !_arcade.IsOpen
            && !_arcadeMatch.IsOpen && !_karaoke.IsOpen && !_shipyard.IsOpen && !_saveSlots.IsOpen
            && !_megaMap.IsOpen;
    }

    /// <summary>Открывает журнал заданий (то же, что F3).</summary>
    /// <returns><see langword="true"/>, если журнал открыт.</returns>
    public bool OpenQuestJournal()
    {
        if (!CanToggleQuestJournal())
        {
            return false;
        }

        QuestRuntime runtime = EnsureQuestRuntime();
        runtime.AdvanceTime(CurrentHubSimTime());
        _hub.SetInputBlocked(true);
        Controls.Push(InputContext.StationModal);
        _lifeOverlay.HideOverlay();
        _info.Visible = false;
        runtime.OpenJournal();
        _questJournal.Open(runtime.Log, runtime.SimTime);
        return _questJournal.IsOpen;
    }

    /// <summary>Закрывает журнал заданий, если он открыт.</summary>
    public void CloseQuestJournal()
    {
        if (_questJournal is not null && _questJournal.IsOpen)
        {
            _questJournal.Close();
        }
    }

    private void ToggleQuestJournal()
    {
        if (_questJournal.IsOpen)
        {
            CloseQuestJournal();
            return;
        }

        OpenQuestJournal();
    }

    private void OnQuestJournalClosed()
    {
        if (_disposed)
        {
            return;
        }

        _questRuntime?.CloseJournal();
        Controls.Pop(InputContext.StationModal);
        if (_hub.IsPlaying)
        {
            _hub.SetInputBlocked(false);
        }

        _info.Visible = true;
        Refresh(force: true);
    }

    private void OnQuestRuntimeChanged()
    {
        if (_questRuntime is null)
        {
            return;
        }

        if (_questJournal is not null && _questJournal.IsOpen)
        {
            _questJournal.Refresh(_questRuntime.Log, _questRuntime.SimTime);
        }
    }

    private void OnQuestAcceptRequested(QuestEntry entry)
    {
        QuestRuntime runtime = EnsureQuestRuntime();
        QuestResult result = runtime.Accept(entry.InstanceId);
        _questJournal.SetNotice(result.Message, warning: !result.Success);
        Refresh(force: false);
    }

    private void OnQuestTrackRequested(QuestEntry entry)
    {
        QuestRuntime runtime = EnsureQuestRuntime();
        QuestResult result = runtime.Track(entry.InstanceId);
        _questJournal.SetNotice(result.Message, warning: !result.Success);
        Refresh(force: false);
    }

    private void OnQuestAbandonRequested(QuestEntry entry)
    {
        QuestRuntime runtime = EnsureQuestRuntime();
        QuestResult result = runtime.Abandon(entry.InstanceId);
        _questJournal.SetNotice(result.Message, warning: !result.Success);
        Refresh(force: false);
    }

    private void OnQuestReturnRequested(QuestEntry entry, string choiceId)
    {
        QuestRuntime runtime = EnsureQuestRuntime();
        QuestResult result = runtime.ReturnToNpc(entry.InstanceId, choiceId);
        string notice = string.IsNullOrEmpty(result.NpcReply) ? result.Message : result.NpcReply;
        _questJournal.SetNotice(notice, warning: !result.Success);
        Refresh(force: false);
    }

    /// <summary>Открывает панель личного поручения для NPC, уже показанного в диалоге.</summary>
    private void OpenPersonalQuestOffer(StationNpc npc)
    {
        if (_disposed || _questOffer.IsOpen)
        {
            return;
        }

        QuestRuntime runtime = EnsureQuestRuntime();
        double simTime = CurrentHubSimTime();
        runtime.AdvanceTime(simTime);
        int visits = _npcVisits.TryGetValue(npc.Id, out int known) ? Math.Max(1, known) : 1;
        int relationship = Math.Clamp(300 + ((visits - 1) * 40), 0, 900);
        SimulationSnapshot? snapshot = _dockedMode ? _dockedSnapshot?.Invoke() : null;
        int reputation = ResolveFactionReputation(snapshot);
        NpcProfile profile = NpcProfileGenerator.Generate(new NpcGenerationRequest
        {
            WorldSeed = _worldSeed,
            Faction = ResolveQuestFaction(snapshot),
            NpcSeed = SeedHelper.Combine(_worldSeed, _stationName + ":" + npc.Id),
            Archetype = ResolveQuestArchetype(npc.Role),
            Settlement = SettlementKind.OrbitalStation,
            RaceIndex = 0,
            RaceName = npc.SpeciesLabel,
        });

        QuestOffer offer = runtime.Dialog.GenerateOfferFromProfile(
            profile,
            _worldSeed,
            level: 1,
            reputation: reputation,
            relationship: relationship,
            slot: visits,
            simTime: simTime,
            locationName: _stationName);
        runtime.Offer(offer);

        _questOfferActive = true;
        _info.Visible = false;
        _lifeOverlay.HideOverlay();
        _questOffer.Open(offer, QuestDialogAdapter.RelationTierLabel(relationship), QuestDialogAdapter.DescribeReward(offer));
    }

    private void OnQuestOfferAccepted(QuestOffer offer)
    {
        QuestRuntime runtime = EnsureQuestRuntime();
        QuestResult result = runtime.AcceptOffer(offer);
        FinishQuestOffer(result.Message, warning: !result.Success);
        AudioDirector.PlayUi(result.Success ? UiCue.Confirm : UiCue.Denied);
    }

    private void OnQuestOfferDeclined(QuestOffer offer)
    {
        QuestRuntime runtime = EnsureQuestRuntime();
        QuestResult result = runtime.DeclineOffer(offer);
        FinishQuestOffer(result.Message, warning: false);
    }

    private void OnQuestOfferClosed()
    {
        if (!_questOfferActive)
        {
            return;
        }

        FinishQuestOffer("Поручение отложено.", warning: false);
    }

    private void FinishQuestOffer(string notice, bool warning)
    {
        if (!_questOfferActive)
        {
            return;
        }

        _questOfferActive = false;
        Controls.Pop(InputContext.StationModal);
        if (!_disposed && _hub.IsPlaying)
        {
            _hub.SetInputBlocked(false);
            _info.Visible = true;
            Refresh(force: true);
            if (!string.IsNullOrEmpty(notice))
            {
                _hub.ShowBanner(notice);
            }
        }

        if (warning)
        {
            AudioDirector.PlayUi(UiCue.Denied, -4f);
        }
    }

    private QuestRuntime EnsureQuestRuntime()
        => _questRuntime ??= QuestRuntimeHost.Ensure(_worldSeed);

    private double CurrentHubSimTime()
        => _dockedMode ? _dockedSnapshot?.Invoke()?.SimTime ?? 0.0 : 0.0;

    private int ResolveFactionReputation(SimulationSnapshot? snapshot)
    {
        if (snapshot is null || _model is null)
        {
            return 0;
        }

        return snapshot.Reputation.TryGetValue(_model.System.ControllingFaction, out int value) ? value : 0;
    }

    private FactionId ResolveQuestFaction(SimulationSnapshot? snapshot)
    {
        FactionType faction = snapshot?.Faction ?? _model?.System.ControllingFaction ?? FactionType.FreeClans;
        return faction switch
        {
            FactionType.EmpireOfDawn => FactionId.EmpireOfDawn,
            FactionType.VoidSyndicate => FactionId.VoidSyndicate,
            FactionType.OrderOfKeepers => FactionId.OrderOfKeepers,
            FactionType.FreeClans => FactionId.FreeTradersGuild,
            _ => FactionId.FreeTradersGuild,
        };
    }

    private static NpcArchetype ResolveQuestArchetype(StationNpcRole role) => role switch
    {
        StationNpcRole.Clerk => NpcArchetype.Trader,
        StationNpcRole.Monk => NpcArchetype.Priest,
        StationNpcRole.Bartender => NpcArchetype.Barkeep,
        StationNpcRole.Engineer => NpcArchetype.Engineer,
        StationNpcRole.Passenger => NpcArchetype.Colonist,
        StationNpcRole.Preacher => NpcArchetype.Priest,
        StationNpcRole.StationAi => NpcArchetype.Scientist,
        _ => NpcArchetype.Dockworker,
    };
}