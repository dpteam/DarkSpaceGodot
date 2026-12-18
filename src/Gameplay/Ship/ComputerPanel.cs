using System.Globalization;
using DarkSpace.Core.Computers;
using DarkSpace.Core.Simulation;
using DarkSpace.UI.Input;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.Gameplay.Ship;

/// <summary>
/// Чистое представление экрана бортового компьютера «Архитектор-16»: затемнение, корпус ЭЛТ-терминала,
/// растровый экран 512x288 (сетка 32x12, масштаб x2) и строки заголовка, статуса и подсказок.
/// </summary>
/// <remarks>
/// <para>
/// Панель не обрабатывает ввод и не отправляет команды: <see cref="Snapshot"/> лишь отображает
/// последний снимок симуляции, полученный от вида полёта.
/// </para>
/// <para>
/// Текстура экрана пересоздаётся только при изменении содержимого <see cref="Archi16Snapshot.ScreenLines"/>
/// или <see cref="Archi16Snapshot.ScreenAttributes"/>; при неизменном экране используется кэш.
/// </para>
/// </remarks>
public partial class ComputerPanel : Control
{
    /// <summary>
    /// Последний снимок симуляции; экран читает из него <see cref="SimulationSnapshot.Computer"/>.
    /// </summary>
    public SimulationSnapshot? Snapshot { get; set; }

    /// <summary>Выбранный слот прошивки (0..<c>Archi16Programs.Count</c> - 1): LB/RB или D-pad ←/→, A — загрузить.</summary>
    public int SelectedProgram { get; set; }

    private const float BackdropAlpha = 0.72f;
    private const float ScanlineAlpha = 0.08f;
    private const int ScreenScale = 2;
    private const float ScreenWidth = Archi16Font.ScreenPixelWidth * ScreenScale;
    private const float ScreenHeight = Archi16Font.ScreenPixelHeight * ScreenScale;
    private const float ScreenTop = 96f;
    private const float BezelPadding = 12f;
    private const float BezelWidth = ScreenWidth + (BezelPadding * 2f);
    private const float BezelHeight = ScreenHeight + (BezelPadding * 2f);
    private const float BorderWidth = 2f;
    private const float InnerBorderWidth = 2f;
    private const float ScanlineSpacing = 4f;
    private const float ScanlineHeight = 1f;
    private const int ScanlineCount = (int)(ScreenHeight / ScanlineSpacing);
    private const float TitleBaseline = 33f;
    private const float SubtitleBaseline = 57f;
    private const float StatusBaseline = 420f;
    private const float ControlsBaseline = 446f;
    private const float TerminalBaseline = 470f;
    private const int TitleFontSize = 15;
    private const int SubtitleFontSize = 13;
    private const int StatusFontSize = 12;
    private const int ControlsFontSize = 12;
    private const int ChargeTenthsPerPercent = 10;
    private const int FaultPaletteIndex = 12;
    private const int HaltedPaletteIndex = 14;

    private const string TitleText = "БОРТОВОЙ ПК „АРХИТЕКТОР-16“";
    private const string SubtitleText = "Intel 4004 inside (шутка) · 2300 транзисторов · 740 кГц · PS/1";
    private const string ControlsText = "1-4 — прошивка · R — пуск · S — стоп · C/Esc — выход";
    private const string TerminalHintText = "T — консоль · B — загрузка · H — help · PgUp/PgDn — страницы · Enter — команда";
    private const string NoProgramText = "не загружена";

    private static readonly Color BackdropColor = new(0f, 0f, 0f, BackdropAlpha);
    private static readonly Color InnerBorderColor = new(0.004f, 0.006f, 0.012f, 1f);
    private static readonly Color ScanlineColor = new(0f, 0f, 0f, ScanlineAlpha);
    private static readonly string EmptyLine = new string(' ', Archi16Font.Columns);

    private readonly string[] _cachedLines = CreateEmptyLines();
    private readonly byte[] _cachedAttributes = new byte[Archi16Font.Columns * Archi16Font.Rows];
    private ImageTexture? _texture;
    private bool _hasRenderedScreen;

    private float ScreenLeft => (Size.X - ScreenWidth) * 0.5f;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.Nearest;
        TextureRepeat = TextureRepeatEnum.Disabled;
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        // Панель компьютера позиционируется по Size: держим размер кадра 640×480 по центру.
        UiDesignFrame.Apply(this);
        UpdateScreenTexture();
        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        SimulationSnapshot? simulation = Snapshot;
        Archi16Snapshot? computer = simulation?.Computer;
        if (computer is null)
        {
            return;
        }

        DrawRect(new Rect2(Vector2.Zero, Size), BackdropColor);

        float screenX = ScreenLeft;
        float bezelX = screenX - BezelPadding;
        float bezelY = ScreenTop - BezelPadding;
        var bezelRect = new Rect2(bezelX, bezelY, BezelWidth, BezelHeight);
        DrawRect(bezelRect, PsxMenuTheme.PanelBg);
        DrawRect(bezelRect, PsxMenuTheme.Cyan, false, BorderWidth);

        var accentRect = new Rect2(
            bezelX + BorderWidth,
            bezelY + BorderWidth,
            BezelWidth - (BorderWidth * 2f),
            BezelHeight - (BorderWidth * 2f));
        DrawRect(accentRect, PsxMenuTheme.Green, false, BorderWidth);

        var innerBorderRect = new Rect2(
            screenX - InnerBorderWidth,
            ScreenTop - InnerBorderWidth,
            ScreenWidth + (InnerBorderWidth * 2f),
            ScreenHeight + (InnerBorderWidth * 2f));
        DrawRect(innerBorderRect, InnerBorderColor);

        var screenRect = new Rect2(screenX, ScreenTop, ScreenWidth, ScreenHeight);
        if (_texture is not null)
        {
            DrawTextureRect(_texture, screenRect, false);
        }
        else
        {
            DrawRect(screenRect, Colors.Black);
        }

        // Полупрозрачные скан-линии каждые 4 px поверх растрового экрана (72 полосы).
        for (int i = 0; i < ScanlineCount; i++)
        {
            float lineY = ScreenTop + (i * ScanlineSpacing);
            DrawRect(new Rect2(screenX, lineY, ScreenWidth, ScanlineHeight), ScanlineColor);
        }

        DrawTextBlock(computer);
    }

    private void UpdateScreenTexture()
    {
        Archi16Snapshot? computer = Snapshot?.Computer;
        if (computer is null)
        {
            _hasRenderedScreen = false;
            return;
        }

        if (_hasRenderedScreen && ScreenMatches(computer))
        {
            return;
        }

        CacheScreen(computer);
        Image image = Archi16Font.RenderScreen(computer);
        _texture = ImageTexture.CreateFromImage(image);
        _hasRenderedScreen = true;
    }

    private bool ScreenMatches(Archi16Snapshot computer)
    {
        string[]? lines = computer.ScreenLines;
        byte[]? attributes = computer.ScreenAttributes;

        for (int row = 0; row < Archi16Font.Rows; row++)
        {
            if (!string.Equals(_cachedLines[row], NormalizeLine(lines, row), StringComparison.Ordinal))
            {
                return false;
            }
        }

        for (int i = 0; i < _cachedAttributes.Length; i++)
        {
            if (_cachedAttributes[i] != GetAttribute(attributes, i))
            {
                return false;
            }
        }

        return true;
    }

    private void CacheScreen(Archi16Snapshot computer)
    {
        string[]? lines = computer.ScreenLines;
        byte[]? attributes = computer.ScreenAttributes;

        for (int row = 0; row < Archi16Font.Rows; row++)
        {
            _cachedLines[row] = NormalizeLine(lines, row);
        }

        for (int i = 0; i < _cachedAttributes.Length; i++)
        {
            _cachedAttributes[i] = GetAttribute(attributes, i);
        }
    }

    private void DrawTextBlock(Archi16Snapshot computer)
    {
        Font? font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        float left = ScreenLeft - BezelPadding;
        DrawString(
            font,
            new Vector2(left, TitleBaseline),
            TitleText,
            HorizontalAlignment.Left,
            BezelWidth,
            TitleFontSize,
            PsxMenuTheme.Cyan);
        DrawString(
            font,
            new Vector2(left, SubtitleBaseline),
            SubtitleText,
            HorizontalAlignment.Left,
            BezelWidth,
            SubtitleFontSize,
            PsxMenuTheme.TextDim);
        DrawString(
            font,
            new Vector2(left, StatusBaseline),
            FormatStatus(computer),
            HorizontalAlignment.Left,
            BezelWidth,
            StatusFontSize,
            GetStatusColor(computer));
        DrawString(
            font,
            new Vector2(left, ControlsBaseline),
            Controls.ComputerHint(SelectedProgram),
            HorizontalAlignment.Left,
            BezelWidth,
            ControlsFontSize,
            PsxMenuTheme.TextDim);
        DrawString(
            font,
            new Vector2(left, TerminalBaseline),
            TerminalHintText,
            HorizontalAlignment.Left,
            BezelWidth,
            ControlsFontSize,
            PsxMenuTheme.TextDim);
    }

    private static string FormatStatus(Archi16Snapshot computer)
    {
        string programName = string.IsNullOrWhiteSpace(computer.LoadedProgramName)
            ? NoProgramText
            : computer.LoadedProgramName;
        int chargePercent = computer.JumpCharge / ChargeTenthsPerPercent;
        string chargeState = computer.ChargeEnabled ? "ВКЛ" : "ВЫКЛ";
        string runState = computer.Faulted
            ? "СБОЙ"
            : computer.Halted
                ? "ОСТАНОВЛЕН"
                : "ЗАПУЩЕН";

        return string.Format(
            CultureInfo.InvariantCulture,
            "Прошивка: {0} · такт {1} · заряд {2}% [{3}] · тревога {4} · {5}",
            programName,
            computer.Cycles,
            chargePercent,
            chargeState,
            computer.Alarm,
            runState);
    }

    private static Color GetStatusColor(Archi16Snapshot computer)
    {
        if (computer.Faulted)
        {
            return Archi16Font.GetColor(FaultPaletteIndex);
        }

        if (computer.Halted)
        {
            return Archi16Font.GetColor(HaltedPaletteIndex);
        }

        return PsxMenuTheme.Green;
    }

    private static string[] CreateEmptyLines()
    {
        var lines = new string[Archi16Font.Rows];
        for (int i = 0; i < lines.Length; i++)
        {
            lines[i] = EmptyLine;
        }

        return lines;
    }

    private static string NormalizeLine(string[]? lines, int row)
    {
        if (lines is null || row >= lines.Length)
        {
            return EmptyLine;
        }

        string? line = lines[row];
        if (string.IsNullOrEmpty(line))
        {
            return EmptyLine;
        }

        if (line.Length == Archi16Font.Columns)
        {
            return line;
        }

        return line.Length > Archi16Font.Columns
            ? line[..Archi16Font.Columns]
            : line.PadRight(Archi16Font.Columns);
    }

    private static byte GetAttribute(byte[]? attributes, int index)
    {
        if (attributes is null || index >= attributes.Length)
        {
            return (byte)Archi16Font.DefaultAttribute;
        }

        return attributes[index];
    }
}
