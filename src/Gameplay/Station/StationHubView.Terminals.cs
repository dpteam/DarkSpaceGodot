using System;
using DarkSpace.Core.Station.Terminals;
using Godot;

namespace DarkSpace.Gameplay.Station;

// Дополнительные терминалы/ПК хаба: корпуса в существующей геометрии зала и зала шлюза,
// панели — общая HubTerminalPanel (640×480). Никаких новых сцен/загрузок: это те же
// Node3D + ArrayMesh, что и остальная станция (AGENT.md §3.2, бесшовный мир).
public partial class StationHubView
{
    /// <summary>
    /// Строит корпуса терминалов в зале ожидания (справка, банк, карта, диагностика,
    /// реестр, вендинг, профиль). Вызывается из <see cref="BuildConcourse"/>.
    /// </summary>
    /// <param name="hall">Корень зала ожидания.</param>
    private void BuildConcourseTerminals(Node3D hall)
    {
        IReadOnlyList<HubTerminalDefinition> terminals = HubTerminalCatalog.ForZone(HubTerminalZone.Concourse);
        for (int i = 0; i < terminals.Count; i++)
        {
            HubTerminalDefinition definition = terminals[i];
            if (definition.Prebuilt)
            {
                continue;
            }

            BuildHubTerminalConsole(hall, definition);
        }
    }

    /// <summary>
    /// Строит корпуса терминалов в зале шлюза (питомцы, доска вакансий). Табло рейсов уже
    /// стоит у окна и получает только интерактив. Вызывается из <see cref="BuildGateHall"/>.
    /// </summary>
    /// <param name="hall">Корень зала шлюза.</param>
    private void BuildGateHallTerminals(Node3D hall)
    {
        IReadOnlyList<HubTerminalDefinition> terminals = HubTerminalCatalog.ForZone(HubTerminalZone.GateHall);
        for (int i = 0; i < terminals.Count; i++)
        {
            HubTerminalDefinition definition = terminals[i];
            if (definition.Prebuilt)
            {
                continue;
            }

            BuildHubTerminalConsole(hall, definition);
        }
    }

    /// <summary>
    /// Регистрирует интерактивы всех терминалов каталога (кроме уже существующего Галнета).
    /// </summary>
    private void RegisterHubTerminalInteractables()
    {
        IReadOnlyList<HubTerminalDefinition> terminals = HubTerminalCatalog.All;
        for (int i = 0; i < terminals.Count; i++)
        {
            HubTerminalDefinition definition = terminals[i];
            if (definition.AlreadyRegistered)
            {
                continue;
            }

            RegisterInteractable(new HubInteractable
            {
                Id = definition.Id,
                Kind = HubInteractableKind.HubTerminal,
                TerminalAction = definition.Action,
                Label = definition.PromptLabel,
                Position = new Vector3(definition.StandX, 0.0f, definition.StandZ),
                Radius = DefaultInteractRange,
            });
        }
    }

    /// <summary>
    /// Собирает настенный корпус ПК: экран, полка клавиатуры, табличка и коллайдер.
    /// Материалы — те же Lit/Unshaded, что у остальной станции; дополнительных источников
    /// света нет, чтобы не раздувать бюджет LowSpec.
    /// </summary>
    /// <param name="parent">Родитель зоны (зал или зал шлюза).</param>
    /// <param name="definition">Определение терминала с координатами и подписью.</param>
    private void BuildHubTerminalConsole(Node3D parent, HubTerminalDefinition definition)
    {
        var root = new Node3D
        {
            Name = "Terminal_" + definition.Id,
            Position = new Vector3(definition.MountX, 0.0f, definition.MountZ),
            RotationDegrees = new Vector3(0.0f, definition.YawDegrees, 0.0f),
        };
        parent.AddChild(root);

        Color accent = TerminalAccent(definition.Action);
        Color shell = new(0.075f, 0.11f, 0.18f);
        Color shellTrim = new(0.20f, 0.28f, 0.42f);
        Color screenDark = new(0.015f, 0.055f, 0.075f);
        Color screenLine = new(0.30f, 0.62f, 0.72f);

        // Опоры и корпус.
        AddBox(root, "Pedestal", new Vector3(0.0f, 0.45f, -0.01f), new Vector3(0.78f, 0.90f, 0.14f), Lit(shell));
        AddBox(root, "Casing", new Vector3(0.0f, 1.48f, -0.02f), new Vector3(1.30f, 0.92f, 0.13f), Lit(shell));
        AddBox(root, "CasingTop", new Vector3(0.0f, 1.955f, 0.01f), new Vector3(1.34f, 0.05f, 0.18f), Lit(shellTrim));
        AddBox(root, "CasingBottom", new Vector3(0.0f, 1.015f, 0.01f), new Vector3(1.34f, 0.05f, 0.18f), Lit(ColSteelDark));

        // Экран: тёмная панель + неоновые строки, читаемые без текста.
        AddBox(root, "ScreenBezel", new Vector3(0.0f, 1.55f, 0.055f), new Vector3(1.12f, 0.64f, 0.05f), Lit(ColSteelDark));
        AddBox(root, "Screen", new Vector3(0.0f, 1.55f, 0.085f), new Vector3(1.00f, 0.54f, 0.02f), Unshaded(screenDark));
        float[] widths = { 0.58f, 0.44f, 0.66f, 0.34f };
        for (int i = 0; i < widths.Length; i++)
        {
            float y = 1.74f - (i * 0.105f);
            AddBox(root, "ScreenLine", new Vector3(-0.48f + (widths[i] * 0.5f), y, 0.098f),
                new Vector3(widths[i], 0.024f, 0.01f), Unshaded(i == 0 ? accent : screenLine));
        }

        AddBox(root, "Cursor", new Vector3(0.40f, 1.36f, 0.098f), new Vector3(0.08f, 0.03f, 0.01f), Unshaded(accent));

        // Табличка над экраном.
        AddBox(root, "HeaderPlate", new Vector3(0.0f, 2.03f, 0.02f), new Vector3(1.24f, 0.24f, 0.06f), Lit(new Color(0.03f, 0.055f, 0.09f)));
        AddBox(root, "HeaderNeon", new Vector3(0.0f, 1.90f, 0.05f), new Vector3(1.10f, 0.025f, 0.02f), Unshaded(accent));
        AddLabel(root, "HeaderLabel", new Vector3(0.0f, 2.03f, 0.055f), definition.Sign, 30, 0.0030f, accent, HorizontalAlignment.Center, 0.0f);

        // Полка клавиатуры и клавиши.
        AddBox(root, "KeyboardShelf", new Vector3(0.0f, 1.02f, 0.20f), new Vector3(1.04f, 0.05f, 0.28f), Lit(shellTrim), new Vector3(10.0f, 0.0f, 0.0f));
        AddBox(root, "Keyboard", new Vector3(0.0f, 1.055f, 0.22f), new Vector3(0.74f, 0.025f, 0.16f), Lit(ColSteelDark));
        AddBox(root, "KeyLedA", new Vector3(-0.34f, 1.065f, 0.30f), new Vector3(0.06f, 0.02f, 0.02f), Unshaded(accent));
        AddBox(root, "KeyLedB", new Vector3(-0.24f, 1.065f, 0.30f), new Vector3(0.06f, 0.02f, 0.02f), Unshaded(new Color(0.30f, 0.92f, 0.42f)));

        // Боковая неоновая кромка и слот карты.
        AddBox(root, "SideNeon", new Vector3(0.66f, 1.42f, 0.04f), new Vector3(0.025f, 0.62f, 0.03f), Unshaded(accent));
        AddBox(root, "CardSlot", new Vector3(-0.50f, 1.06f, 0.06f), new Vector3(0.16f, 0.025f, 0.03f), Unshaded(ColAmber));

        // Тонкий коллайдер по корпусу: сквозь стену-терминал не пройти, но подход свободен.
        AddColliderBox(root, "Collider", new Vector3(0.0f, 1.15f, 0.0f), new Vector3(1.36f, 2.30f, 0.22f));
    }

    /// <summary>Акцентный цвет терминала по действию (единая палитра хаба).</summary>
    /// <param name="action">Действие терминала.</param>
    private static Color TerminalAccent(HubTerminalAction action) => action switch
    {
        HubTerminalAction.Bank => new Color(0.98f, 0.76f, 0.30f),
        HubTerminalAction.MissionBoard => ColAmber,
        HubTerminalAction.FlightSchedule => ColCyanBright,
        HubTerminalAction.Diagnostics => new Color(0.42f, 0.95f, 0.52f),
        HubTerminalAction.Media => new Color(0.62f, 0.42f, 1.0f),
        HubTerminalAction.Vending => new Color(1.0f, 0.52f, 0.26f),
        HubTerminalAction.ShipRegistry => new Color(0.36f, 0.76f, 1.0f),
        HubTerminalAction.NavigationMap => new Color(0.24f, 0.92f, 0.98f),
        HubTerminalAction.Profile => new Color(0.82f, 0.52f, 1.0f),
        HubTerminalAction.Pets => new Color(0.55f, 0.92f, 0.42f),
        _ => ColCyanBright,
    };
}