using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Rover;
using DarkSpace.Core.Rover.Planets;
using Godot;

namespace DarkSpace.UI.Gameplay.Landing;

/// <summary>
/// Самодrawn PS1-панель ровера на планете (640×480): профиль биома, сцепление/руль/скорость,
/// батарея, корпус, пыль, бурение, опасности, навески и управляемые выгрузка/возврат.
/// </summary>
/// <remarks>
/// <para>
/// Панель — тонкое представление чистого ядра <see cref="RoverPlanetHud"/>: все числа и строки
/// приходят из <see cref="RoverPlanetHudData"/>, панель ничего не пишет в состояние мира.
/// Действия (выгрузка, возврат, установка навески) только поднимают события — решение принимает
/// хост/симуляция, как требует AGENT.md (§4, «UI шлёт команды»).
/// </para>
/// <para>
/// Никаких сцен, ассетов и загрузочных экранов: это оверлей общего мира, который можно открыть
/// у корабля на поверхности. Стрелки ←/→ листают сажаемые биомы для просмотра профиля,
/// <c>D</c> — выгрузка, <c>R</c> — возврат, <c>K</c> — следующая навеска, <c>Esc</c>/ПКМ — закрыть.
/// Рисуется кодом в логической сетке 640×480 шрифтом <see cref="ThemeDB.FallbackFont"/>.
/// </para>
/// </remarks>
public partial class RoverPlanetPanel : Control
{
    /// <summary>Ширина логического кадра панели.</summary>
    public const int LogicalWidth = 640;

    /// <summary>Высота логического кадра панели.</summary>
    public const int LogicalHeight = 480;

    private const int FrameX = 8;
    private const int FrameY = 8;
    private const int FrameWidth = 624;
    private const int FrameHeight = 464;
    private const int LeftColumnX = 20;
    private const int RightColumnX = 330;
    private const int ColumnWidth = 290;
    private const int ColumnTop = 76;
    private const int ColumnHeight = 328;

    private static readonly Color Backdrop = new(0f, 0f, 0f, 0.82f);
    private static readonly Color PanelBackground = new(0.012f, 0.02f, 0.04f, 0.97f);
    private static readonly Color InnerBackground = new(0.006f, 0.012f, 0.026f, 0.96f);
    private static readonly Color Border = new(0.2f, 0.9f, 1f, 0.9f);
    private static readonly Color InnerBorder = new(0.1f, 0.8f, 0.9f, 0.28f);
    private static readonly Color TextMain = new(0.92f, 0.97f, 1f, 1f);
    private static readonly Color TextDim = new(0.58f, 0.68f, 0.8f, 1f);
    private static readonly Color TextWarn = new(1f, 0.62f, 0.28f, 1f);
    private static readonly Color TextBad = new(1f, 0.36f, 0.3f, 1f);
    private static readonly Color Accent = new(0.35f, 0.95f, 0.95f, 1f);
    private static readonly Color BarBack = new(0.08f, 0.11f, 0.18f, 1f);

    private static readonly Rect2 PreviewLeftRect = new(16, 48, 22, 20);
    private static readonly Rect2 PreviewRightRect = new(602, 48, 22, 20);
    private static readonly Rect2 DeployRect = new(20, 412, 140, 26);
    private static readonly Rect2 ReturnRect = new(168, 412, 140, 26);
    private static readonly Rect2 KitRect = new(316, 412, 150, 26);
    private static readonly Rect2 CloseRect = new(584, 14, 40, 20);

    private static readonly RoverPlanetKit[] AllKits =
    {
        RoverPlanetKit.DustFilter,
        RoverPlanetKit.ThermalShell,
        RoverPlanetKit.RadiationLiner,
        RoverPlanetKit.AcidCoating,
        RoverPlanetKit.DeepAuger,
    };

    private RoverPlanetState? _state;
    private RoverConfig _config = RoverConfig.Default;
    private RoverPlanetHudData? _data;
    private PlanetType _previewType;
    private int _previewIndex;
    private bool _previewing;
    private bool _suppressed;
    private Vector2 _hover = new(-1f, -1f);

    /// <summary>Панель открыта и показывает состояние ровера.</summary>
    public bool IsOpen => _state is not null;

    /// <summary>Просматриваемый биом (совпадает с текущим, пока игрок не листает каталог).</summary>
    public PlanetType PreviewPlanetType => _previewType;

    /// <summary>Листается ли каталог биомов (просмотр, а не состояние ровера).</summary>
    public bool IsPreviewing => _previewing;

    /// <summary>Текущие данные HUD (для хоста/тестов).</summary>
    public RoverPlanetHudData? Data => _data;

    /// <summary>Панель запросила закрытие.</summary>
    public event Action? Closed;

    /// <summary>Игрок запросил выгрузку ровера на текущий биом.</summary>
    public event Action? DeployRequested;

    /// <summary>Игрок запросил возврат ровера к кораблю.</summary>
    public event Action? ReturnRequested;

    /// <summary>Игрок запросил установку биомной навески.</summary>
    public event Action<RoverPlanetKit>? KitRequested;

    /// <inheritdoc />
    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        FocusMode = FocusModeEnum.None;
        Visible = false;
    }

    /// <summary>Открывает панель на состоянии ровера.</summary>
    /// <param name="state">Состояние ровера на планете.</param>
    /// <param name="config">Параметры ровера; <see langword="null"/> — значения по умолчанию.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public void Open(RoverPlanetState state, RoverConfig? config = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        _state = state;
        _config = config ?? RoverConfig.Default;
        _previewType = state.PlanetType;
        _previewIndex = IndexOf(state.PlanetType);
        _previewing = false;
        _suppressed = false;
        _hover = new Vector2(-1f, -1f);
        Visible = true;
        MouseFilter = MouseFilterEnum.Stop;
        Rebuild();
    }

    /// <summary>Обновляет данные, сохраняя просматриваемый биом и ввод.</summary>
    /// <param name="state">Состояние ровера на планете.</param>
    /// <param name="config">Параметры ровера; <see langword="null"/> — значения по умолчанию.</param>
    public void Refresh(RoverPlanetState state, RoverConfig? config = null)
    {
        if (state is null || _state is null)
        {
            return;
        }

        _state = state;
        _config = config ?? _config;
        _previewing = _previewType != state.PlanetType;
        Rebuild();
    }

    /// <summary>Закрывает панель без события <see cref="Closed"/>.</summary>
    public void Close()
    {
        if (_state is null)
        {
            return;
        }

        _state = null;
        _data = null;
        _previewing = false;
        _suppressed = false;
        Visible = false;
        MouseFilter = MouseFilterEnum.Ignore;
        QueueRedraw();
    }

    /// <summary>Запрашивает закрытие; если хост не подписан — закрывается сама.</summary>
    public void RequestClose()
    {
        Closed?.Invoke();
        if (IsOpen)
        {
            Close();
        }
    }

    /// <summary>Подавляет ввод (например, пока поверх открыт системный диалог).</summary>
    /// <param name="suppressed">Подавить ввод.</param>
    public void SetInputSuppressed(bool suppressed) => _suppressed = suppressed;

    /// <summary>Выбирает биом для просмотра профиля (без выгрузки и без изменения мира).</summary>
    /// <param name="planetType">Тип сажаемой планеты.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если тип планеты не сажается.</exception>
    public void SetPreview(PlanetType planetType)
    {
        if (!RoverPlanetCatalog.IsLandable(planetType))
        {
            throw new ArgumentOutOfRangeException(nameof(planetType), planetType, "Биом не сажается.");
        }

        _previewType = planetType;
        _previewIndex = IndexOf(planetType);
        _previewing = _state is not null && planetType != _state.PlanetType;
        Rebuild();
    }

    /// <summary>Листает каталог сажаемых биомов вперёд/назад.</summary>
    /// <param name="delta">Сдвиг по каталогу.</param>
    public void CyclePreview(int delta)
    {
        int count = RoverPlanetCatalog.LandableTypes.Count;
        if (count == 0)
        {
            return;
        }

        _previewIndex = ((_previewIndex + delta) % count + count) % count;
        _previewType = RoverPlanetCatalog.LandableTypes[_previewIndex];
        _previewing = _state is not null && _previewType != _state.PlanetType;
        Rebuild();
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (!IsOpen || _suppressed)
        {
            return;
        }

        switch (@event)
        {
            case InputEventKey { Pressed: true, Echo: false } key:
                HandleKey(key);
                GetViewport().SetInputAsHandled();
                break;
            case InputEventMouseButton { Pressed: true } mouse:
                HandleMouse(mouse);
                GetViewport().SetInputAsHandled();
                break;
            case InputEventMouseMotion motion:
                _hover = ToLogical(motion.Position);
                QueueRedraw();
                break;
        }
    }

    private void HandleKey(InputEventKey key)
    {
        switch (key.Keycode)
        {
            case Key.Escape:
                RequestClose();
                break;
            case Key.Left:
            case Key.Q:
                CyclePreview(-1);
                break;
            case Key.Right:
            case Key.E:
                CyclePreview(1);
                break;
            case Key.D:
                DeployRequested?.Invoke();
                break;
            case Key.R:
                ReturnRequested?.Invoke();
                break;
            case Key.K:
                KitRequested?.Invoke(NextKit());
                break;
            case Key.Home:
                SetPreview(RoverPlanetCatalog.LandableTypes[0]);
                break;
            case Key.End:
                SetPreview(RoverPlanetCatalog.LandableTypes[^1]);
                break;
        }
    }

    private void HandleMouse(InputEventMouseButton mouse)
    {
        Vector2 point = ToLogical(mouse.Position);
        switch (mouse.ButtonIndex)
        {
            case MouseButton.Right:
                RequestClose();
                return;
            case MouseButton.WheelUp:
                CyclePreview(-1);
                return;
            case MouseButton.WheelDown:
                CyclePreview(1);
                return;
            case MouseButton.Left:
                break;
            default:
                return;
        }

        if (CloseRect.HasPoint(point))
        {
            RequestClose();
        }
        else if (PreviewLeftRect.HasPoint(point))
        {
            CyclePreview(-1);
        }
        else if (PreviewRightRect.HasPoint(point))
        {
            CyclePreview(1);
        }
        else if (DeployRect.HasPoint(point))
        {
            DeployRequested?.Invoke();
        }
        else if (ReturnRect.HasPoint(point))
        {
            ReturnRequested?.Invoke();
        }
        else if (KitRect.HasPoint(point))
        {
            KitRequested?.Invoke(NextKit());
        }
    }

    /// <summary>Переводит экранную точку в логическую сетку 640×480.</summary>
    /// <param name="point">Точка в координатах панели.</param>
    private Vector2 ToLogical(Vector2 point)
    {
        float scale = ComputeScale();
        if (scale <= 0.0001f)
        {
            return point;
        }

        Vector2 offset = ComputeOffset(scale);
        return (point - offset) / scale;
    }

    private float ComputeScale()
        => Mathf.Min(Size.X / LogicalWidth, Size.Y / LogicalHeight);

    private Vector2 ComputeOffset(float scale)
        => new(
            Mathf.Round((Size.X - (LogicalWidth * scale)) * 0.5f),
            Mathf.Round((Size.Y - (LogicalHeight * scale)) * 0.5f));

    private void Rebuild()
    {
        if (_state is null)
        {
            _data = null;
            return;
        }

        _data = _previewing
            ? RoverPlanetHud.BuildPreview(_previewType, _state.Rover, _config, _state.DustLoad01)
            : RoverPlanetHud.Build(_state, _config, _state.Rover.SpeedKmH);
        QueueRedraw();
    }

    private RoverPlanetKit NextKit()
    {
        RoverPlanetKit installed = _state?.Kits ?? RoverPlanetKit.None;
        foreach (RoverPlanetKit kit in AllKits)
        {
            if ((installed & kit) == 0)
            {
                return kit;
            }
        }

        return AllKits[0];
    }

    private static int IndexOf(PlanetType type)
    {
        for (int i = 0; i < RoverPlanetCatalog.LandableTypes.Count; i++)
        {
            if (RoverPlanetCatalog.LandableTypes[i] == type)
            {
                return i;
            }
        }

        return 0;
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        RoverPlanetHudData? data = _data;
        if (!Visible || data is null || _state is null)
        {
            return;
        }

        float scale = ComputeScale();
        if (scale <= 0.0001f)
        {
            return;
        }

        DrawSetTransform(ComputeOffset(scale), 0.0f, new Vector2(scale, scale));
        Font? font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        Color accent = PlanetAccent(_previewType);
        DrawRect(new Rect2(Vector2.Zero, new Vector2(LogicalWidth, LogicalHeight)), Backdrop);
        DrawRect(new Rect2(FrameX, FrameY, FrameWidth, FrameHeight), PanelBackground);
        DrawRect(new Rect2(FrameX, FrameY, FrameWidth, FrameHeight), accent, false, 2f);
        DrawRect(
            new Rect2(FrameX + 3, FrameY + 3, FrameWidth - 6, FrameHeight - 6),
            InnerBorder,
            false,
            1f);

        DrawText(font, 20, 30, data.Title, 15, accent.Lerp(Colors.White, 0.3f));
        DrawTextRight(font, 624, 30, data.Subtitle, 9, TextDim);
        DrawRect(new Rect2(20, 38, 600, 1), WithA(accent, 0.55f));

        DrawTextCentered(font, 320, 54, _previewing ? "ПРОСМОТР БИОМА · НЕ ВЫГРУЖЕН" : data.StatusLine, 8, _previewing ? TextWarn : TextDim);
        DrawTextCentered(font, 320, 69, data.PlanetName, 11, accent);
        DrawButton(font, PreviewLeftRect, "<", false, accent);
        DrawButton(font, PreviewRightRect, ">", false, accent);

        DrawColumn(font, LeftColumnX, accent, "ПРОФИЛЬ БИОМА", BuildProfileLines(data));
        DrawColumn(font, RightColumnX, accent, "СОСТОЯНИЕ", Array.Empty<string>());
        DrawBars(font, data, accent);
        DrawFooter(font, data, accent);
    }

    private IReadOnlyList<string> BuildProfileLines(RoverPlanetHudData data)
    {
        var lines = new List<string>(8)
        {
            data.BiomeLine,
            data.HazardLine,
            data.KitLine,
            data.CargoLine,
            string.Empty,
            data.Note,
        };
        return lines;
    }

    private void DrawColumn(Font font, int x, Color accent, string title, IReadOnlyList<string> lines)
    {
        DrawRect(new Rect2(x, ColumnTop, ColumnWidth, ColumnHeight), InnerBackground);
        DrawRect(new Rect2(x, ColumnTop, ColumnWidth, ColumnHeight), WithA(InnerBorder, 0.45f), false, 1f);
        DrawText(font, x + 8, ColumnTop + 18, title, 10, accent);

        Font? wrappedFont = font;
        int y = ColumnTop + 34;
        for (int i = 0; i < lines.Count; i++)
        {
            if (string.IsNullOrEmpty(lines[i]))
            {
                y += 6;
                continue;
            }

            bool note = i == lines.Count - 1;
            IReadOnlyList<string> wrapped = WrapText(wrappedFont, lines[i], ColumnWidth - 16, note ? 9 : 8, note ? 4 : 2);
            foreach (string part in wrapped)
            {
                DrawText(font, x + 8, y, part, note ? 9 : 8, note ? TextDim : TextMain);
                y += note ? 12 : 11;
            }
        }
    }

    private void DrawBars(Font font, RoverPlanetHudData data, Color accent)
    {
        int x = RightColumnX + 8;
        int width = ColumnWidth - 16;
        int y = ColumnTop + 34;

        DrawBar(font, new Rect2(x, y, width, 8), data.BatteryPercent / 100.0, accent, data.BatteryLine);
        y += 28;
        DrawBar(font, new Rect2(x, y, width, 8), data.HullPercent / 100.0, GaugeColor(data.HullPercent), data.HullLine);
        y += 28;
        DrawBar(font, new Rect2(x, y, width, 8), data.DustPercent / 100.0, TextWarn, data.DustLine);
        y += 28;
        DrawBar(font, new Rect2(x, y, width, 8), data.BurrowProgress01, GaugeColor(100.0 - (data.BurrowProgress01 * 100.0)), data.BurrowLine);
        y += 30;

        DrawText(font, x, y, data.SpeedLine, 10, TextMain);
        y += 20;

        if (data.HazardGust)
        {
            DrawText(font, x, y, "ПОРЫВ: УКРЫТИЕ ИЛИ ГАЗ", 9, TextBad);
        }
        else if (data.BurrowLimitReached)
        {
            DrawText(font, x, y, "ГРУНТ ВЫРАБОТАН: НОВАЯ ТОЧКА", 9, TextWarn);
        }
        else
        {
            DrawText(font, x, y, "СИСТЕМЫ В НОРМЕ", 9, TextDim);
        }
    }

    private void DrawBar(Font font, Rect2 rect, double value01, Color color, string label)
    {
        DrawText(font, rect.Position.X, rect.Position.Y - 4, label, 8, TextMain);
        DrawRect(rect, BarBack);
        float fill = rect.Size.X * Mathf.Clamp((float)value01, 0f, 1f);
        DrawRect(new Rect2(rect.Position.X, rect.Position.Y, fill, rect.Size.Y), color);
        DrawRect(rect, WithA(InnerBorder, 0.5f), false, 1f);
    }

    private void DrawFooter(Font font, RoverPlanetHudData data, Color accent)
    {
        bool deployed = _state?.Deployed == true && !_previewing;
        bool canDeploy = _state?.Deployed == false;
        string deployLabel = canDeploy ? "D · ВЫГРУЗИТЬ" : "ВЫГРУЖЕН";
        string returnLabel = deployed ? "R · ВЕРНУТЬ" : "R · У КОРАБЛЯ";

        DrawButton(font, DeployRect, deployLabel, canDeploy, accent);
        DrawButton(font, ReturnRect, returnLabel, deployed, accent);
        DrawButton(font, KitRect, "K · НАВЕСКА", true, accent);
        DrawButton(font, CloseRect, "X", true, accent);

        DrawText(font, 20, 456, "←/→ БИОМ · K НАВЕСКА · D ВЫГРУЗКА · R ВОЗВРАТ · ESC ЗАКРЫТЬ", 8, TextDim);
        DrawTextRight(font, 624, 456, data.PlanetName, 8, accent);
    }

    private void DrawButton(Font font, Rect2 rect, string text, bool enabled, Color accent)
    {
        bool hover = rect.HasPoint(_hover);
        Color border = enabled ? WithA(accent, hover ? 0.95f : 0.6f) : WithA(TextDim, 0.4f);
        Color fill = hover && enabled
            ? new Color(0.06f, 0.16f, 0.2f, 0.95f)
            : new Color(0.02f, 0.06f, 0.09f, 0.92f);
        DrawRect(rect, fill);
        DrawRect(rect, border, false, 1f);
        DrawTextCentered(font, rect.Position.X + (rect.Size.X * 0.5f), rect.Position.Y + 17, text, 9, enabled ? TextMain : TextDim);
    }

    private void DrawText(Font font, float x, float baseline, string text, int size, Color color)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        DrawString(
            font,
            new Vector2(x + 1f, baseline + 1f),
            text,
            HorizontalAlignment.Left,
            -1f,
            size,
            new Color(0f, 0f, 0f, 0.9f));
        DrawString(font, new Vector2(x, baseline), text, HorizontalAlignment.Left, -1f, size, color);
    }

    private void DrawTextRight(Font font, float right, float baseline, string text, int size, Color color)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        float width = font.GetStringSize(text, HorizontalAlignment.Left, -1f, size).X;
        DrawText(font, right - width, baseline, text, size, color);
    }

    private void DrawTextCentered(Font font, float centerX, float baseline, string text, int size, Color color)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        float width = font.GetStringSize(text, HorizontalAlignment.Left, -1f, size).X;
        DrawText(font, Mathf.Round(centerX - (width * 0.5f)), baseline, text, size, color);
    }

    private static IReadOnlyList<string> WrapText(Font font, string text, float maxWidth, int size, int maxLines)
    {
        var lines = new List<string>(maxLines);
        string[] words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        string current = string.Empty;
        foreach (string word in words)
        {
            string candidate = current.Length == 0 ? word : current + " " + word;
            if (current.Length > 0 && font.GetStringSize(candidate, HorizontalAlignment.Left, -1f, size).X > maxWidth)
            {
                lines.Add(current);
                current = word;
                if (lines.Count >= maxLines)
                {
                    return lines;
                }
            }
            else
            {
                current = candidate;
            }
        }

        if (current.Length > 0 && lines.Count < maxLines)
        {
            lines.Add(current);
        }

        return lines;
    }

    private static Color WithA(Color color, float alpha)
        => new(color.R, color.G, color.B, Mathf.Clamp(alpha, 0f, 1f));

    private static Color GaugeColor(double percent)
    {
        if (percent <= 25.0)
        {
            return new Color(1f, 0.36f, 0.3f, 1f);
        }

        if (percent <= 55.0)
        {
            return new Color(1f, 0.72f, 0.3f, 1f);
        }

        return new Color(0.42f, 0.95f, 0.55f, 1f);
    }

    private static Color PlanetAccent(PlanetType type) => type switch
    {
        PlanetType.Rocky => new Color(0.82f, 0.72f, 0.55f, 1f),
        PlanetType.Desert => new Color(0.95f, 0.78f, 0.42f, 1f),
        PlanetType.Oceanic => new Color(0.35f, 0.72f, 0.98f, 1f),
        PlanetType.Jungle => new Color(0.45f, 0.92f, 0.5f, 1f),
        PlanetType.Ice => new Color(0.65f, 0.9f, 1f, 1f),
        PlanetType.Volcanic => new Color(1f, 0.5f, 0.28f, 1f),
        PlanetType.Toxic => new Color(0.72f, 0.95f, 0.32f, 1f),
        PlanetType.Radioactive => new Color(0.9f, 0.95f, 0.35f, 1f),
        PlanetType.Exotic => new Color(0.85f, 0.55f, 0.98f, 1f),
        _ => new Color(0.4f, 0.9f, 0.95f, 1f),
    };
}