using System;
using System.Collections.Generic;
using DarkSpace.Core.Simulation;

namespace DarkSpace.Core.Input;

/// <summary>Команды палитры/колеса команд корабля.</summary>
public enum PaletteCommand
{
    Close,
    Market,
    Board,
    Refuel,
    Computer,
    Guide,
    Map,
    AutoNav,
    Cascade,
    LandTakeoff,
    Dock,
    LeaveStation,
    /// <summary>Рюкзак и склад экспедиции.</summary>
    Inventory,
}

/// <summary>Пункт палитры команд: доступность и причина отказа.</summary>
public readonly record struct PaletteEntry(
    PaletteCommand Command,
    string Title,
    bool Enabled,
    string DisabledReason);

/// <summary>Снимок состояния полёта, нужный палитре команд (чистые данные, без Godot).</summary>
public readonly record struct PaletteState(
    bool DockedStation,
    LandingPhase LandingPhase,
    bool Destroyed,
    bool HasStation,
    bool AutoNavActive,
    CascadeDrivePhase CascadePhase,
    bool HasTarget,
    FlightMode Mode = FlightMode.EliteAligned);

/// <summary>Чистая модель палитры команд: состав пунктов, доступность по состоянию и причина отказа.</summary>
public static class PaletteModel
{
    public const string ReasonDockOnly = "только в доке";
    public const string ReasonLanding = "в посадке недоступно";
    public const string ReasonDestroyed = "корабль разрушен";
    public const string ReasonInTransit = "транзит: отмена невозможна";
    public const string ReasonManeuver = "манёвр уже идёт";
    public const string ReasonNoStation = "в системе нет станции";
    public const string ReasonNoTarget = "цель не выбрана";

    /// <summary>Строит список пунктов палитры для текущего состояния полёта.</summary>
    public static IReadOnlyList<PaletteEntry> Build(PaletteState state)
    {
        var entries = new List<PaletteEntry>(13);
        bool docked = state.DockedStation;
        bool landing = state.LandingPhase != LandingPhase.None;
        bool destroyed = state.Destroyed;
        bool landed = state.LandingPhase == LandingPhase.Landed;
        bool maneuvering = state.LandingPhase is LandingPhase.Descent or LandingPhase.Takeoff;

        entries.Add(Entry(PaletteCommand.Market, "Рынок", docked, ReasonDockOnly));
        entries.Add(Entry(PaletteCommand.Board, "Доска контрактов", docked, ReasonDockOnly));
        entries.Add(Entry(PaletteCommand.Inventory, "Рюкзак и снаряжение [I]", !destroyed, ReasonDestroyed));
        entries.Add(Entry(PaletteCommand.Refuel, "Заправка", !destroyed, ReasonDestroyed));
        entries.Add(Entry(PaletteCommand.Computer, "Бортовой ПК", true, ReasonDestroyed));
        entries.Add(Entry(PaletteCommand.Guide, "Путеводитель", true, ReasonDestroyed));

        bool mapEnabled = !landing;
        entries.Add(Entry(PaletteCommand.Map, "Карта системы", mapEnabled, ReasonLanding));

        bool classic = state.Mode == FlightMode.EliteAligned;
        const string ClassicOnly = "только в ClassicElite";
        bool autoEnabled = classic && !destroyed && !landing;
        string autoTitle = state.AutoNavActive ? "Автонавигация: выкл" : "Автонавигация: вкл";
        entries.Add(new PaletteEntry(
            PaletteCommand.AutoNav,
            autoTitle,
            autoEnabled,
            !classic ? ClassicOnly : destroyed ? ReasonDestroyed : ReasonLanding));

        bool cascadeEnabled = classic && !destroyed && !landing && state.CascadePhase != CascadeDrivePhase.Stage1
            && state.CascadePhase != CascadeDrivePhase.Stage2 && state.CascadePhase != CascadeDrivePhase.Stage3;
        string cascadeTitle = state.CascadePhase switch
        {
            CascadeDrivePhase.Charging => "«Каскадёр»: отменить зарядку",
            CascadeDrivePhase.Stage1 or CascadeDrivePhase.Stage2 or CascadeDrivePhase.Stage3 => "«Каскадёр»: транзит",
            _ => "«Каскадёр»: запуск",
        };
        entries.Add(new PaletteEntry(
            PaletteCommand.Cascade,
            cascadeTitle,
            cascadeEnabled,
            !classic ? ClassicOnly : destroyed ? ReasonDestroyed : landing ? ReasonLanding : ReasonInTransit));

        string landTitle = landed ? "Взлёт" : "Посадка";
        bool landEnabled = !destroyed && !maneuvering;
        entries.Add(new PaletteEntry(
            PaletteCommand.LandTakeoff,
            landTitle,
            landEnabled,
            destroyed ? ReasonDestroyed : ReasonManeuver));

        bool dockEnabled = !destroyed && !landing && state.HasStation;
        entries.Add(new PaletteEntry(
            PaletteCommand.Dock,
            "Стыковка",
            dockEnabled,
            destroyed ? ReasonDestroyed : landing ? ReasonLanding : ReasonNoStation));

        entries.Add(Entry(PaletteCommand.LeaveStation, "Сойти на станцию", docked, ReasonDockOnly));
        entries.Add(new PaletteEntry(PaletteCommand.Close, "Закрыть", true, string.Empty));
        return entries;
    }

    /// <summary>Преобразует угол (радианы, 0 — вверх) в индекс сектора радиального колеса.</summary>
    public static int AngleToIndex(double angleRadians, int count)
    {
        if (count <= 0)
        {
            return -1;
        }

        double normalized = angleRadians % (Math.PI * 2.0);
        if (normalized < 0.0)
        {
            normalized += Math.PI * 2.0;
        }

        double sector = (normalized + (Math.PI / count)) % (Math.PI * 2.0);
        return (int)(sector / (Math.PI * 2.0 / count)) % count;
    }

    private static PaletteEntry Entry(PaletteCommand command, string title, bool enabled, string reason) =>
        new(command, title, enabled, enabled ? string.Empty : reason);
}
