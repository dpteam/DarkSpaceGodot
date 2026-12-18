using System;
using DarkSpace.Core.Input;
using DarkSpace.Core.Ranks;
using DarkSpace.Core.Rewards;
using DarkSpace.UI.Gameplay;
using DarkSpace.UI.Gameplay.Ranks;
using DarkSpace.UI.Input;
using Godot;

namespace DarkSpace.Gameplay.Ship;

// Интеграция знаков отличия и рангов Phase 1 в полёт: счётчики растут из дельт дискретных
// снимков (торговля, прыжки, посадки, стыковки) и точечных хуков (диковинки, достижения).
// Снимок симуляции, digest и golden не затрагиваются: прогресс живёт в user://ranks.json.
public partial class SystemFlightView
{
    private bool _rankAchievementSubscribed;

    /// <summary>
    /// Подключает прогресс знаков отличия к полёту: мировой сид для новой записи, сид паузы и
    /// подписку на открытые достижения (события, которых нет в дельтах снимка).
    /// </summary>
    private void SetupRanksUi()
    {
        if (_worldSeed != 0UL)
        {
            Ranks.EnsureLoaded(_worldSeed);
        }

        if (_pauseMenu is not null && _worldSeed != 0UL)
        {
            _pauseMenu.WorldSeed = _worldSeed;
        }

        if (_rankAchievementSubscribed)
        {
            return;
        }

        Achievements.Unlocked += OnRankAchievementUnlocked;
        _rankAchievementSubscribed = true;
    }

    /// <summary>Отписывает прогресс знаков от достижений и сохраняет несохранённое при выходе из сцены.</summary>
    private void TeardownRanks()
    {
        if (_rankAchievementSubscribed)
        {
            Achievements.Unlocked -= OnRankAchievementUnlocked;
            _rankAchievementSubscribed = false;
        }

        Ranks.SaveNowIfDirty();
    }

    /// <summary>Передаёт в сервис знаков одно событие мира; нулевые приращения пропускаются.</summary>
    /// <param name="evt">Событие рангов.</param>
    private static void RecordRankEvent(RankEvent evt)
    {
        if (evt.Amount <= 0)
        {
            return;
        }

        Ranks.ApplyEvent(evt);
    }

    private static void RecordRankTradeDeal(long second) => RecordRankEvent(RankEventMapper.TradeDealClosed(second));

    private static void RecordRankTradeProfit(double credits, long second)
        => RecordRankEvent(RankEventMapper.TradeProfit(credits, second));

    private static void RecordRankSystemVisited(long second) => RecordRankEvent(RankEventMapper.SystemVisited(second));

    private static void RecordRankPlanetLanded(long second) => RecordRankEvent(RankEventMapper.PlanetLanded(second));

    private static void RecordRankMegaStationDocked(long second)
        => RecordRankEvent(RankEventMapper.MegaStationDocked(second));

    /// <summary>Учитывает открытую диковинку; планета-аномалия дополнительно картографируется.</summary>
    /// <param name="planetAnomaly">Диковинка является планетой-аномалией.</param>
    /// <param name="second">Игровая секунда события.</param>
    private static void RecordRankCuriosity(bool planetAnomaly, long second)
    {
        RecordRankEvent(RankEventMapper.CurioDiscovered(second));
        if (planetAnomaly)
        {
            RecordRankEvent(RankEventMapper.PlanetCharted(second));
        }
    }

    /// <summary>
    /// Открытое достижение двигает знак, только если его событие не пишется из снимков напрямую
    /// (иначе счётчики удваивались бы).
    /// </summary>
    private void OnRankAchievementUnlocked(AchievementDefinition definition)
    {
        if (definition is null)
        {
            return;
        }

        long second = Ranks.GameSecond(LatestSnapshot?.SimTime ?? _currSnapshot?.SimTime ?? 0.0);
        Ranks.ApplyAchievement(definition.Id, second);
    }

    /// <summary>
    /// Быстрая клавиша <c>J</c>: открывает паузу и поверх неё экран «Знаки и ранги».
    /// В модалках, при уходе из сцены и в сети без сессии клавиша игнорируется.
    /// </summary>
    /// <param name="event">Событие ввода.</param>
    /// <returns><see langword="true"/>, если клавиша обработана.</returns>
    private bool TryHandleRanksHotkey(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key || key.PhysicalKeycode != Key.J)
        {
            return false;
        }

        if (!Controls.AppFocused || Controls.Current != InputContext.Flight)
        {
            return false;
        }

        if (_pauseMenu is null || _pauseOpen || _leaving || _warp.IsTransitioning || _dockedHubOpen
            || _summaryOpen || AnyModalOpen() || ShipInteriorOpen || _photoOpen)
        {
            return false;
        }

        OpenPauseMenu();
        _pauseMenu.OpenRanks();
        GetViewport()?.SetInputAsHandled();
        return true;
    }
}