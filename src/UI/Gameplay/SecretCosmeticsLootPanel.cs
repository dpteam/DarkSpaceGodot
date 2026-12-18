using System;
using System.Collections.Generic;
using DarkSpace.Core.PlayerEditor;
using DarkSpace.Core.Secrets.CosmeticsLoot;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.UI.Gameplay;

/// <summary>
/// Автономная PS1-панель «ТАЙНИКИ И НАХОДКИ» (640×480): коллекция секретных предметов, прогресс
/// фрагментов, слухи и сектора без точных координат. Рисует себя сама через <c>_Draw</c>, без сцен,
/// внешних ассетов и шрифтов (<see cref="ThemeDB.FallbackFont"/>).
/// </summary>
/// <remarks>
/// <para>
/// Панель — только представление: она не выдаёт лут и не меняет профиль. Источник данных —
/// <see cref="SecretCosmeticsState"/> (коллекция) и <see cref="SecretCosmeticsLootLedger"/> (журнал
/// исследования мира). Выдачу выполняет мир через журнал и <c>PlayerProfileStore.AcquireSecret</c>.
/// </para>
/// <para>
/// Управление: <c>W/S</c>, <c>↑/↓</c>, D-pad или колесо — выбор находки; <c>Esc</c>/<c>B</c>/ПКМ —
/// закрыть. Мышь: клик по строке выбирает её. Панель не телепортирует и не открывает сцен: она
/// показывает уже известные слухи, а маршрут остаётся обычным полётом в бесшовном мире.
/// </para>
/// </remarks>
public partial class SecretCosmeticsLootPanel : Control, IUiHandTarget
{
    private const float PanelMarginX = 14f;
    private const float PanelMarginY = 12f;
    private const float HeaderBaseline = 22f;
    private const float ContentTopOffset = 58f;
    private const float ContentPaddingX = 10f;
    private const float RowHeight = 26f;
    private const float RowGap = 2f;
    private const float SplitGap = 12f;
    private const float LeftRatio = 0.55f;
    private const float FooterFromBottom = 28f;
    private const float DetailLineHeight = 16f;
    private const int TitleFont = 15;
    private const int SubtitleFont = 9;
    private const int RowFont = 11;
    private const int DetailFont = 11;
    private const int SmallFont = 9;

    private static readonly Color Backdrop = new(0f, 0f, 0f, 0.72f);
    private static readonly Color PanelBg = new(0.012f, 0.017f, 0.032f, 0.96f);
    private static readonly Color RowBg = new(0.025f, 0.035f, 0.055f, 0.88f);
    private static readonly Color RowSelected = new(0.10f, 0.20f, 0.11f, 0.92f);
    private static readonly Color Green = RunUiFormat.Green;
    private static readonly Color Cyan = RunUiFormat.Cyan;
    private static readonly Color TextMain = RunUiFormat.TextMain;
    private static readonly Color TextDim = RunUiFormat.TextDim;
    private static readonly Color Yellow = RunUiFormat.Yellow;
    private static readonly Color Border = new(0.22f, 0.38f, 0.26f, 0.85f);

    private readonly Dictionary<string, List<SecretCosmeticsLootSite>> _sitesByItem =
        new(StringComparer.Ordinal);

    private SecretCosmeticsState? _cosmetics;
    private SecretCosmeticsLootLedger? _ledger;
    private ulong _worldSeed;
    private bool _isOpen;
    private int _selected;
    private int _hoverRow = -1;
    private int _joyYState;
    private ulong _openedFrame;

    /// <summary>Панель закрыта (<c>Esc</c>, <c>B</c>, ПКМ или кнопка закрытия).</summary>
    public event Action? Closed;

    /// <summary>Открыта ли панель логически.</summary>
    public bool IsOpen => _isOpen;

    /// <summary>Выбранная строка коллекции (0..<see cref="SecretCosmeticsCatalog.Count"/>−1).</summary>
    public int SelectedRow => _selected;

    /// <summary>Мировой сид, к которому привязан журнал (0 — журнал не привязан).</summary>
    public ulong WorldSeed => _worldSeed;

    /// <summary>Привязанная коллекция находок (может быть <see langword="null"/>).</summary>
    public SecretCosmeticsState? Cosmetics => _cosmetics;

    /// <summary>Привязанный журнал исследования мира (может быть <see langword="null"/>).</summary>
    public SecretCosmeticsLootLedger? Ledger => _ledger;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        FocusMode = FocusModeEnum.None;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Visible = _isOpen;
        SetProcess(false);
    }

    /// <summary>
    /// Привязывает состояние коллекции и журнал исследования. Панель не копирует и не меняет их.
    /// </summary>
    /// <param name="cosmetics">Коллекция находок (может быть <see langword="null"/>).</param>
    /// <param name="ledger">Журнал исследования мира (может быть <see langword="null"/>).</param>
    public void Bind(SecretCosmeticsState? cosmetics, SecretCosmeticsLootLedger? ledger)
    {
        _cosmetics = cosmetics;
        _ledger = ledger;
        _worldSeed = ledger?.WorldSeed ?? 0UL;
        _sitesByItem.Clear();
        if (ledger is not null)
        {
            foreach (SecretCosmeticsLootSite site in SecretCosmeticsLootCatalog.Layout(_worldSeed))
            {
                if (!site.HasItem)
                {
                    continue;
                }

                if (!_sitesByItem.TryGetValue(site.ItemKey, out List<SecretCosmeticsLootSite>? list))
                {
                    list = new List<SecretCosmeticsLootSite>();
                    _sitesByItem[site.ItemKey] = list;
                }

                list.Add(site);
            }
        }

        _selected = Math.Clamp(_selected, 0, Math.Max(0, SecretCosmeticsCatalog.Count - 1));
        QueueRedraw();
    }

    /// <summary>Перерисовывает панель после изменения коллекции или журнала хостом.</summary>
    public void Refresh()
    {
        _worldSeed = _ledger?.WorldSeed ?? _worldSeed;
        QueueRedraw();
    }

    /// <summary>Открывает панель и ставит фокус на выбранную находку.</summary>
    public void Open()
    {
        _isOpen = true;
        _openedFrame = Engine.GetProcessFrames();
        Visible = true;
        _selected = Math.Clamp(_selected, 0, Math.Max(0, SecretCosmeticsCatalog.Count - 1));
        QueueRedraw();
    }

    /// <summary>Закрывает панель без события <see cref="Closed"/> (например, при смене оверлея).</summary>
    public void Close()
    {
        _isOpen = false;
        _hoverRow = -1;
        _joyYState = 0;
        Visible = false;
    }

    /// <summary>Выбирает строку коллекции с зацикливанием.</summary>
    /// <param name="row">Индекс строки.</param>
    public void SelectRow(int row)
    {
        int count = SecretCosmeticsCatalog.Count;
        if (count <= 0)
        {
            return;
        }

        int normalized = ((row % count) + count) % count;
        if (_selected == normalized)
        {
            return;
        }

        _selected = normalized;
        QueueRedraw();
    }

    /// <inheritdoc />
    public bool IsHandTarget(Vector2 localPosition)
    {
        if (!_isOpen || !Visible)
        {
            return false;
        }

        return HitTestRow(localPosition) >= 0;
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (!_isOpen || !Visible)
        {
            return;
        }

        if (Engine.GetProcessFrames() == _openedFrame)
        {
            return;
        }

        switch (@event)
        {
            case InputEventKey key:
                HandleKey(key);
                break;
            case InputEventJoypadButton button when button.Pressed:
                if (button.ButtonIndex is JoyButton.DpadDown or JoyButton.DpadRight)
                {
                    SelectRow(_selected + 1);
                    GetViewport()?.SetInputAsHandled();
                }
                else if (button.ButtonIndex is JoyButton.DpadUp or JoyButton.DpadLeft)
                {
                    SelectRow(_selected - 1);
                    GetViewport()?.SetInputAsHandled();
                }
                else if (button.ButtonIndex == JoyButton.B)
                {
                    CloseAndNotify();
                    GetViewport()?.SetInputAsHandled();
                }

                break;
            case InputEventJoypadMotion motion:
                if (HandleJoyMotion(motion))
                {
                    GetViewport()?.SetInputAsHandled();
                }

                break;
            case InputEventMouseMotion mouseMotion:
                int hover = HitTestRow(mouseMotion.Position);
                if (hover != _hoverRow)
                {
                    _hoverRow = hover;
                    QueueRedraw();
                }

                break;
            case InputEventMouseButton mouseButton:
                HandleMouseButton(mouseButton);
                break;
        }
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        Font? font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        Vector2 size = ViewportSize();
        DrawRect(new Rect2(Vector2.Zero, size), Backdrop);
        Rect2 panel = GetPanelRect(size);
        DrawRect(panel, PanelBg);
        DrawRect(panel, Green, false, 2f);
        DrawRect(
            new Rect2(panel.Position + new Vector2(4f, 4f), panel.Size - new Vector2(8f, 8f)),
            Border,
            false,
            1f);

        float innerX = panel.Position.X + ContentPaddingX;
        float innerWidth = panel.Size.X - (ContentPaddingX * 2f);
        float panelTop = panel.Position.Y;

        DrawString(
            font,
            new Vector2(innerX, panelTop + HeaderBaseline),
            "ТАЙНИКИ И НАХОДКИ",
            HorizontalAlignment.Left,
            -1f,
            TitleFont,
            Green);

        SecretCosmeticsLootProgress progress = SecretCosmeticsLootProgress.Compute(
            _cosmetics,
            _ledger,
            _worldSeed);
        DrawString(
            font,
            new Vector2(innerX, panelTop + HeaderBaseline),
            SecretCosmeticsLootHints.ProgressLine(progress),
            HorizontalAlignment.Right,
            innerWidth,
            SubtitleFont,
            _ledger is null ? TextDim : Cyan);

        DrawRows(font, panel);
        DrawDetails(font, panel, progress);

        float footerLineY = panel.Position.Y + panel.Size.Y - FooterFromBottom;
        DrawLine(
            new Vector2(innerX, footerLineY),
            new Vector2(innerX + innerWidth, footerLineY),
            Border,
            1f);
        DrawString(
            font,
            new Vector2(innerX, footerLineY + 15f),
            SecretCosmeticsLootHints.ProgressLine(progress),
            HorizontalAlignment.Left,
            innerWidth,
            SmallFont,
            TextDim);
        DrawString(
            font,
            new Vector2(innerX, footerLineY + 15f),
            "W/S — выбор · Esc/B — закрыть · находки не продаются",
            HorizontalAlignment.Right,
            innerWidth,
            SmallFont,
            TextDim);
    }

    private void DrawRows(Font font, Rect2 panel)
    {
        Rect2 content = GetContentRect(panel);
        float leftWidth = content.Size.X * LeftRatio;
        IReadOnlyList<SecretCosmeticItem> items = SecretCosmeticsCatalog.All;
        for (int i = 0; i < items.Count; i++)
        {
            SecretCosmeticItem item = items[i];
            Rect2 row = new(
                content.Position.X,
                content.Position.Y + (i * (RowHeight + RowGap)),
                leftWidth,
                RowHeight - RowGap);
            bool selected = i == _selected;
            bool hover = i == _hoverRow;
            bool owned = _cosmetics is not null && _cosmetics.IsOwned(item.Key);
            int collected = _ledger?.FragmentCount(item.Key) ?? 0;
            int required = SecretCosmeticsLootTables.FragmentRequirement(item.Rarity);

            DrawRect(row, selected ? RowSelected : RowBg);
            DrawRect(row, selected ? Green : (hover ? Cyan : Border), false, 1f);

            string number = (i + 1).ToString("00", System.Globalization.CultureInfo.InvariantCulture);
            DrawString(
                font,
                new Vector2(row.Position.X + 5f, row.Position.Y + 17f),
                number,
                HorizontalAlignment.Left,
                -1f,
                SmallFont,
                selected ? Green : TextDim);

            string title = owned ? item.Title : "неизвестная находка";
            Color titleColor = owned ? Green : (collected > 0 ? TextMain : TextDim);
            DrawString(
                font,
                new Vector2(row.Position.X + 28f, row.Position.Y + 17f),
                RunUiFormat.FitSingleLine(font, title, row.Size.X - 76f, RowFont),
                HorizontalAlignment.Left,
                -1f,
                RowFont,
                titleColor);

            string counter = required <= 0
                ? "—"
                : collected.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    + "/"
                    + required.ToString(System.Globalization.CultureInfo.InvariantCulture);
            DrawString(
                font,
                new Vector2(row.Position.X, row.Position.Y + 17f),
                counter,
                HorizontalAlignment.Right,
                row.Size.X - 6f,
                SmallFont,
                owned ? Green : (collected > 0 ? Yellow : TextDim));
        }
    }

    private void DrawDetails(Font font, Rect2 panel, SecretCosmeticsLootProgress progress)
    {
        Rect2 content = GetContentRect(panel);
        float leftWidth = content.Size.X * LeftRatio;
        float x = content.Position.X + leftWidth + SplitGap;
        float width = content.Size.X - leftWidth - SplitGap;
        float y = content.Position.Y + 12f;

        IReadOnlyList<SecretCosmeticItem> items = SecretCosmeticsCatalog.All;
        if (_selected < 0 || _selected >= items.Count)
        {
            DrawString(font, new Vector2(x, y), "Коллекция пуста.", HorizontalAlignment.Left, -1f, RowFont, TextDim);
            return;
        }

        SecretCosmeticItem item = items[_selected];
        bool owned = _cosmetics is not null && _cosmetics.IsOwned(item.Key);
        int collected = _ledger?.FragmentCount(item.Key) ?? 0;
        int required = SecretCosmeticsLootTables.FragmentRequirement(item.Rarity);
        IReadOnlyList<SecretCosmeticsLootSite> itemSites = SitesOf(item.Key);
        SecretCosmeticsLootSite? primary = itemSites.Count > 0 ? itemSites[0] : null;

        string title = owned ? item.Title : "НЕИЗВЕСТНАЯ НАХОДКА";
        DrawString(
            font,
            new Vector2(x, y),
            RunUiFormat.FitSingleLine(font, title, width, DetailFont + 2),
            HorizontalAlignment.Left,
            -1f,
            DetailFont + 2,
            owned ? Green : TextMain);
        y += 22f;

        DrawString(
            font,
            new Vector2(x, y),
            SecretCosmeticsCatalog.SlotTitle(item.Slot).ToUpperInvariant()
                + " · " + SecretCosmeticsLootTables.RarityTitle(item.Rarity),
            HorizontalAlignment.Left,
            -1f,
            DetailFont,
            Cyan);
        y += DetailLineHeight + 2f;

        if (primary.HasValue)
        {
            DrawString(
                font,
                new Vector2(x, y),
                SecretCosmeticsLootTables.KindTitle(primary.Value.Kind)
                    + " · " + SecretCosmeticsLootHints.SectorLabel(primary.Value.SystemIndex),
                HorizontalAlignment.Left,
                -1f,
                SmallFont,
                TextDim);
            y += DetailLineHeight;
        }

        DrawString(
            font,
            new Vector2(x, y),
            SecretCosmeticsLootHints.FragmentLine(collected, required),
            HorizontalAlignment.Left,
            -1f,
            DetailFont,
            collected >= required && required > 0 ? Green : Yellow);
        y += DetailLineHeight + 2f;

        string status = owned
            ? (_cosmetics is not null
                && string.Equals(
                    _cosmetics.WornFor(item.Slot),
                    item.Key,
                    StringComparison.Ordinal)
                ? "НАДЕТО"
                : "В КОЛЛЕКЦИИ")
            : collected > 0 ? "СОБРАНО ЧАСТИЧНО" : "НЕ НАЙДЕНО";
        DrawString(
            font,
            new Vector2(x, y),
            status,
            HorizontalAlignment.Left,
            -1f,
            DetailFont,
            owned ? Green : (collected > 0 ? Yellow : TextDim));
        y += DetailLineHeight + 6f;

        string rumor = SecretCosmeticsLootHints.RumorFor(_worldSeed, item.Key);
        DrawMultilineString(
            font,
            new Vector2(x, y),
            rumor,
            HorizontalAlignment.Left,
            width,
            SmallFont,
            4,
            TextMain);
        y += 58f;

        SecretCosmeticsLootSite? next = NextUnvisited(itemSites);
        string route = next.HasValue
            ? "СЛЕДУЮЩИЙ ФРАГМЕНТ: " + SecretCosmeticsLootHints.SiteHint(next.Value)
            : "ВСЕ ФРАГМЕНТЫ СОБРАНЫ";
        DrawMultilineString(
            font,
            new Vector2(x, y),
            route,
            HorizontalAlignment.Left,
            width,
            SmallFont,
            3,
            next.HasValue ? Cyan : Green);
        y += 48f;

        DrawString(
            font,
            new Vector2(x, y),
            "ОБСЛЕДОВАНО " + progress.SitesExplored + " / " + progress.SitesTotal,
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            TextDim);
    }

    private IReadOnlyList<SecretCosmeticsLootSite> SitesOf(string key)
        => _sitesByItem.TryGetValue(key, out List<SecretCosmeticsLootSite>? sites)
            ? sites
            : Array.Empty<SecretCosmeticsLootSite>();

    private SecretCosmeticsLootSite? NextUnvisited(IReadOnlyList<SecretCosmeticsLootSite> sites)
    {
        if (_ledger is null)
        {
            return sites.Count > 0 ? sites[0] : null;
        }

        for (int i = 0; i < sites.Count; i++)
        {
            if (!_ledger.IsVisited(sites[i].SiteIndex))
            {
                return sites[i];
            }
        }

        return null;
    }

    private void HandleKey(InputEventKey key)
    {
        if (!key.Pressed || key.Echo)
        {
            return;
        }

        switch (key.Keycode)
        {
            case Key.W:
            case Key.Up:
                SelectRow(_selected - 1);
                GetViewport()?.SetInputAsHandled();
                break;
            case Key.S:
            case Key.Down:
                SelectRow(_selected + 1);
                GetViewport()?.SetInputAsHandled();
                break;
            case Key.Escape:
            case Key.B:
            case Key.Q:
                CloseAndNotify();
                GetViewport()?.SetInputAsHandled();
                break;
        }
    }

    private bool HandleJoyMotion(InputEventJoypadMotion motion)
    {
        if (motion.Axis is not (JoyAxis.LeftY or JoyAxis.RightY))
        {
            return false;
        }

        float value = motion.AxisValue;
        if (Math.Abs(value) < 0.55f)
        {
            _joyYState = 0;
            return false;
        }

        if (_joyYState != 0)
        {
            return true;
        }

        _joyYState = value > 0f ? 1 : -1;
        SelectRow(_selected + _joyYState);
        return true;
    }

    private void HandleMouseButton(InputEventMouseButton button)
    {
        if (!button.Pressed)
        {
            return;
        }

        if (button.ButtonIndex == MouseButton.Right)
        {
            CloseAndNotify();
            GetViewport()?.SetInputAsHandled();
            return;
        }

        if (button.ButtonIndex == MouseButton.WheelUp)
        {
            SelectRow(_selected - 1);
            GetViewport()?.SetInputAsHandled();
            return;
        }

        if (button.ButtonIndex == MouseButton.WheelDown)
        {
            SelectRow(_selected + 1);
            GetViewport()?.SetInputAsHandled();
            return;
        }

        if (button.ButtonIndex == MouseButton.Left)
        {
            int row = HitTestRow(button.Position);
            if (row >= 0)
            {
                SelectRow(row);
                GetViewport()?.SetInputAsHandled();
            }
        }
    }

    private int HitTestRow(Vector2 position)
    {
        Rect2 panel = GetPanelRect(ViewportSize());
        Rect2 content = GetContentRect(panel);
        float leftWidth = content.Size.X * LeftRatio;
        for (int i = 0; i < SecretCosmeticsCatalog.Count; i++)
        {
            Rect2 row = new(
                content.Position.X,
                content.Position.Y + (i * (RowHeight + RowGap)),
                leftWidth,
                RowHeight - RowGap);
            if (row.Grow(1f).HasPoint(position))
            {
                return i;
            }
        }

        return -1;
    }

    private void CloseAndNotify()
    {
        _isOpen = false;
        _hoverRow = -1;
        _joyYState = 0;
        Visible = false;
        Closed?.Invoke();
    }

    private Vector2 ViewportSize()
    {
        Vector2 size = Size;
        return size.X < 1f || size.Y < 1f ? new Vector2(640f, 480f) : size;
    }

    private static Rect2 GetPanelRect(Vector2 size)
        => new(PanelMarginX, PanelMarginY, size.X - (PanelMarginX * 2f), size.Y - (PanelMarginY * 2f));

    private static Rect2 GetContentRect(Rect2 panel)
        => new(
            panel.Position.X + ContentPaddingX,
            panel.Position.Y + ContentTopOffset,
            panel.Size.X - (ContentPaddingX * 2f),
            panel.Size.Y - ContentTopOffset - FooterFromBottom);
}