using DarkSpace.Core.Station;
using Godot;

namespace DarkSpace.Gameplay.Station;

// Станционный научный пост: видимая стойка-терминал в зале ожидания и интерактивная точка,
// которая открывает панель научных лабораторий (см. StationHubController.Labs.cs).
// Только представление: логика живёт в src/Core/Labs (LabTerminalBridge/LabService).
public partial class StationHubView
{
    /// <summary>Стабильный идентификатор научного терминала в <see cref="HubInteractable.Id"/>.</summary>
    public const string ScienceTerminalId = "science_terminal";

    // Стойка стоит у южной стены зала, правее терминала сохранения и левее проёма в буфет.
    // Корень развёрнут на 180°: лицевая сторона (локальная +Z) смотрит в зал (-Z).
    private static readonly Vector3 ScienceCounterPosition = new(1.95f, 0.0f, 4.58f);
    private static readonly Vector3 ScienceInteractPoint = new(1.95f, 0.0f, 3.80f);

    /// <summary>
    /// Строит стойку научного поста (стол, монитор со спектром, микроскоп и пробирки) из примитивов Godot.
    /// </summary>
    /// <remarks>
    /// Процедурная геометрия без ассетов; стойка и точка взаимодействия живут в той же сцене хаба
    /// (бесшовный мир): панель лабораторий — модалка поверх 3D, без подмены сцен и загрузочных экранов.
    /// </remarks>
    /// <param name="hall">Корень зала ожидания.</param>
    private void BuildScienceCounter(Node3D hall)
    {
        var counter = new Node3D
        {
            Name = "ScienceCounter",
            Position = ScienceCounterPosition,
            RotationDegrees = new Vector3(0.0f, 180.0f, 0.0f),
        };
        hall.AddChild(counter);

        Color shell = new(0.075f, 0.13f, 0.16f);
        Color shellTrim = new(0.20f, 0.42f, 0.44f);
        Color accent = new(0.24f, 0.92f, 0.98f);
        Color screenDark = new(0.02f, 0.09f, 0.11f);

        // Стол-стойка.
        AddBox(counter, "Desk", new Vector3(0.0f, 0.52f, 0.02f), new Vector3(1.66f, 1.04f, 0.44f), Lit(shell));
        AddBox(counter, "DeskTop", new Vector3(0.0f, 1.06f, 0.03f), new Vector3(1.74f, 0.05f, 0.52f), Lit(shellTrim));
        AddBox(counter, "DeskKick", new Vector3(0.0f, 0.08f, 0.23f), new Vector3(1.58f, 0.16f, 0.04f), Lit(ColSteelDark));
        AddBox(counter, "DeskInlay", new Vector3(0.0f, 0.52f, 0.245f), new Vector3(1.10f, 0.30f, 0.02f), Lit(new Color(0.05f, 0.09f, 0.12f)));
        AddBox(counter, "DeskInlayNeon", new Vector3(0.0f, 0.69f, 0.256f), new Vector3(1.10f, 0.025f, 0.02f), Unshaded(accent));

        // Монитор со спектром: тёмный экран, базовая линия и «линии излучения» разной высоты.
        AddBox(counter, "MonitorStand", new Vector3(0.0f, 1.17f, 0.06f), new Vector3(0.32f, 0.18f, 0.16f), Lit(ColSteelDark));
        AddBox(counter, "HeaderPostL", new Vector3(-0.62f, 1.50f, 0.02f), new Vector3(0.05f, 0.84f, 0.05f), Lit(shellTrim));
        AddBox(counter, "HeaderPostR", new Vector3(0.62f, 1.50f, 0.02f), new Vector3(0.05f, 0.84f, 0.05f), Lit(shellTrim));
        AddBox(counter, "MonitorBezel", new Vector3(0.0f, 1.52f, 0.10f), new Vector3(0.82f, 0.56f, 0.06f), Lit(ColSteelDark));
        AddBox(counter, "Screen", new Vector3(0.0f, 1.52f, 0.135f), new Vector3(0.70f, 0.44f, 0.02f), Unshaded(screenDark));
        AddBox(counter, "ScreenAxis", new Vector3(0.0f, 1.33f, 0.148f), new Vector3(0.64f, 0.02f, 0.01f), Unshaded(new Color(0.30f, 0.52f, 0.58f)));
        float[] lineOffsets = { -0.24f, -0.11f, 0.02f, 0.14f, 0.25f };
        float[] lineHeights = { 0.16f, 0.26f, 0.20f, 0.30f, 0.22f };
        Color[] lineColors =
        {
            new(0.60f, 0.35f, 1.0f),
            new(0.20f, 0.68f, 1.0f),
            new(0.35f, 0.98f, 1.0f),
            new(0.49f, 0.99f, 0.0f),
            new(1.0f, 0.82f, 0.30f),
        };
        for (int i = 0; i < lineOffsets.Length; i++)
        {
            AddBox(
                counter,
                "SpectrumLine",
                new Vector3(lineOffsets[i], 1.34f + (lineHeights[i] * 0.5f), 0.148f),
                new Vector3(0.03f, lineHeights[i], 0.01f),
                Unshaded(lineColors[i]));
        }

        // Табличка поста.
        AddBox(counter, "HeaderPlate", new Vector3(0.0f, 1.95f, 0.02f), new Vector3(1.55f, 0.26f, 0.06f), Lit(new Color(0.03f, 0.07f, 0.09f)));
        AddBox(counter, "HeaderNeon", new Vector3(0.0f, 1.81f, 0.06f), new Vector3(1.40f, 0.03f, 0.02f), Unshaded(accent));
        AddLabel(
            counter,
            "HeaderLabel",
            new Vector3(0.0f, 1.95f, 0.062f),
            "НАУЧНЫЙ ПОСТ · ЛАБОРАТОРИИ",
            32,
            0.0030f,
            accent,
            HorizontalAlignment.Center,
            0.0f);

        // Приборы на столе: микроскоп, штатив с пробирками и клавиатура.
        AddCylinder(counter, "MicroscopeBase", new Vector3(-0.56f, 1.10f, 0.02f), 0.10f, 0.11f, 0.06f, Lit(ColSteel), null, 10);
        AddBox(counter, "MicroscopeArm", new Vector3(-0.56f, 1.29f, -0.04f), new Vector3(0.06f, 0.32f, 0.06f), Lit(ColSteelLight));
        AddCylinder(counter, "MicroscopeTube", new Vector3(-0.52f, 1.40f, 0.05f), 0.035f, 0.05f, 0.22f, Lit(new Color(0.16f, 0.24f, 0.28f)), new Vector3(22.0f, 0.0f, 0.0f), 8);
        AddSphere(counter, "MicroscopeLens", new Vector3(-0.48f, 1.30f, 0.11f), 0.035f, Unshaded(accent), 8, 4);

        AddBox(counter, "VialRack", new Vector3(0.30f, 1.10f, 0.02f), new Vector3(0.46f, 0.04f, 0.20f), Lit(new Color(0.14f, 0.22f, 0.24f)));
        for (int i = 0; i < 3; i++)
        {
            float vx = 0.18f + (i * 0.12f);
            AddCylinder(counter, "Vial", new Vector3(vx, 1.19f, 0.02f), 0.028f, 0.028f, 0.15f, _materialTheme.Surface(HubSurfaceKind.WindowGlass, new Color(0.55f, 0.90f, 0.95f)), null, 8);
            AddCylinder(counter, "VialFill", new Vector3(vx, 1.15f, 0.02f), 0.030f, 0.030f, 0.055f, Unshaded(lineColors[i]), null, 8);
        }

        AddBox(counter, "Keypad", new Vector3(0.56f, 1.085f, 0.16f), new Vector3(0.30f, 0.03f, 0.14f), Unshaded(new Color(0.20f, 0.52f, 0.58f)));
        AddBox(counter, "KeyLedA", new Vector3(-0.66f, 1.085f, 0.16f), new Vector3(0.06f, 0.025f, 0.05f), Unshaded(accent));
        AddBox(counter, "KeyLedB", new Vector3(-0.55f, 1.085f, 0.16f), new Vector3(0.06f, 0.025f, 0.05f), Unshaded(new Color(0.49f, 0.99f, 0.0f)));

        AddColliderBox(counter, "Collider", new Vector3(0.0f, 0.62f, 0.03f), new Vector3(1.70f, 1.24f, 0.52f));
        AddOmni(counter, "ScienceGlow", new Vector3(0.0f, 1.70f, 0.46f), new Color(0.30f, 0.92f, 0.98f), 0.55f, 3.2f);
    }

    /// <summary>
    /// Регистрирует точку взаимодействия научного терминала в зале (id <see cref="ScienceTerminalId"/>).
    /// </summary>
    /// <remarks>
    /// Категория — <see cref="HubInteractableKind.ScienceTerminal"/>; контроллер хаба открывает по
    /// событию <c>InteractableActivated</c> панель лабораторий и блокирует ввод мира на время модалки.
    /// </remarks>
    private void RegisterScienceInteractable()
    {
        RegisterInteractable(new HubInteractable
        {
            Id = ScienceTerminalId,
            Kind = HubInteractableKind.ScienceTerminal,
            Label = "Научный терминал: лаборатории",
            Position = ScienceInteractPoint,
            Radius = DefaultInteractRange,
        });
    }
}