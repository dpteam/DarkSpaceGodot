using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Input;
using DarkSpace.Core.Language;
using DarkSpace.UI.Input;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.UI.Gameplay;

/// <summary>Вкладка панели инопланетного языка.</summary>
public enum AlienLanguagePanelTab
{
    /// <summary>Книга фраз: список фраз, глифы, перевод и произношение.</summary>
    Phrases = 0,

    /// <summary>Словарь корней: статьи лексикона и прогресс изучения.</summary>
    Lexicon = 1,

    /// <summary>Письменность и голос: варианты начертания и параметры TTS.</summary>
    Voice = 2,
}

/// <summary>
/// Автономная PS1-панель инопланетного языка (640×480): книга фраз, словарь, векторные глифы,
/// перевод с учётом класса переводчика/обучения и параметры голоса для TTS.
/// </summary>
/// <remarks>
/// <para>
/// Панель рисует себя сама в <see cref="_Draw"/>: фон, вкладки, списки, векторные штрихи глифов
/// (через <see cref="AlienScriptLayout"/>) и текст шрифтом <see cref="ThemeDB"/>. Внешние ассеты,
/// текстуры и сцена <c>.tscn</c> не нужны. Панель не подключена к сценам и не меняет мир: она
/// держит только собственный <see cref="AlienLanguageLearning"/> (класс переводчика и учебный
/// прогресс) и поднимает события для будущего владельца.
/// </para>
/// <para>
/// Управление: клавиатура (↑/↓/W/S — выбор, ←/→/A/D/Q/E/Tab — вкладка, Enter/Space — выучить,
/// T — класс переводчика, V — начертание, Esc — закрыть), мышь (ЛКМ — вкладки/бейджи/строки,
/// колесо — прокрутка, ПКМ — закрыть), геймпад (D-pad/стик — выбор и вкладки, A — выучить,
/// X — переводчик, Y — начертание, LB/RB — вкладки, B/Start — закрыть).
/// </para>
/// <para>
/// В бесшовном мире панель — presentation-слой: её можно открыть поверх любой сцены/хаба без
/// загрузки и передать ей язык, книгу фраз и прогресс из ядра (<see cref="Configure"/>).
/// </para>
/// </remarks>
public partial class AlienLanguagePanel : Control
{
    /// <summary>Мировой сид демонстрационного языка по умолчанию (до вызова <see cref="Configure"/>).</summary>
    public const ulong DefaultWorldSeed = 0xD4A7_5EED_0001UL;

    private const float DesignWidth = 640f;
    private const float DesignHeight = 480f;
    private const float PanelX = 8f;
    private const float PanelY = 8f;
    private const float PanelW = 624f;
    private const float PanelH = 464f;

    private const float TitleBaselineOffset = 24f;
    private const float SubtitleBaselineOffset = 44f;
    private const float HeaderLineOffset = 51f;

    private const float TabsY = 58f;
    private const float TabsHeight = 22f;
    private const float TabX = 20f;
    private const float TabWidth = 118f;
    private const float TabGap = 6f;
    private const float TierBadgeX = 398f;
    private const float TierBadgeW = 108f;
    private const float VariantBadgeX = 510f;
    private const float VariantBadgeW = 110f;
    private const float TabsLineOffset = 84f;

    private const float ListX = 20f;
    private const float ListY = 90f;
    private const float ListW = 196f;
    private const float ListH = 330f;
    private const float RowHeight = 18f;
    private const int VisibleRows = 17;

    private const float DetailX = 226f;
    private const float DetailY = 90f;
    private const float DetailW = 394f;
    private const float DetailH = 330f;
    private const float DetailPadding = 12f;

    private const float GlyphBoxX = 234f;
    private const float GlyphBoxY = 114f;
    private const float GlyphBoxW = 378f;
    private const float GlyphBoxH = 88f;
    private const float GlyphBoxPadding = 8f;

    private const float FooterLine1Baseline = 438f;
    private const float FooterLine2Baseline = 455f;

    private const int TitleFont = 15;
    private const int TabFont = 9;
    private const int BadgeFont = 8;
    private const int ListHeaderFont = 9;
    private const int ListRowFont = 9;
    private const int DetailHeaderFont = 9;
    private const int AlienTextFont = 14;
    private const int PhonemeFont = 8;
    private const int SmallFont = 8;
    private const int BodyFont = 11;
    private const int StatusFont = 10;
    private const int ChipFont = 8;
    private const int FooterFont = 8;

    private const float StickThreshold = 0.55f;
    private const float StickReleaseThreshold = 0.3f;
    private const int MinGlyphSize = 8;
    private const int MaxGlyphSize = 44;
    private const int MaxWordGlyphSize = 64;
    private const float ChipHeight = 14f;
    private const float ChipGap = 4f;
    private const float ChipPadX = 5f;

    private static readonly Color RowBackground = new(0.025f, 0.035f, 0.055f, 0.88f);
    private static readonly Color RowHover = new(0.05f, 0.08f, 0.11f, 0.92f);
    private static readonly Color GlyphBoxBackground = new(0.012f, 0.02f, 0.036f, 0.96f);
    private static readonly Color DetailBoxBackground = new(0.02f, 0.028f, 0.046f, 0.9f);
    private static readonly Color Amber = new(1.0f, 0.82f, 0.28f);
    private static readonly Color DimText = new(0.5f, 0.6f, 0.75f);
    private static readonly Color MainText = new(0.86f, 0.91f, 0.96f);

    private AlienLanguage? _language;
    private AlienPhrasebook? _phrasebook;
    private AlienLanguageLearning? _learning;
    private AlienVoiceBinding? _voice;
    private AlienLanguagePanelTab _tab = AlienLanguagePanelTab.Phrases;
    private int _phraseIndex;
    private int _wordIndex;
    private int _variantIndex;
    private int _phraseScroll;
    private int _wordScroll;
    private bool _isOpen;
    private bool _stickLatched;
    private float _stickX;
    private float _stickY;
    private Vector2 _pointer = new(-1f, -1f);
    private int _hoverTab = -1;
    private int _hoverRow = -1;

    /// <summary>Язык, отображаемый панелью (или <see langword="null"/> до инициализации).</summary>
    public AlienLanguage? Language => _language;

    /// <summary>Книга фраз и словарь текущего языка.</summary>
    public AlienPhrasebook? Phrasebook => _phrasebook;

    /// <summary>Прогресс обучения и класс переводчика текущего языка.</summary>
    public AlienLanguageLearning? Learning => _learning;

    /// <summary>Привязка голоса языка к процедурному TTS.</summary>
    public AlienVoiceBinding? VoiceBinding => _voice;

    /// <summary>Активная вкладка панели.</summary>
    public AlienLanguagePanelTab ActiveTab => _tab;

    /// <summary>Индекс выбранной фразы в книге фраз.</summary>
    public int SelectedPhraseIndex => _phraseIndex;

    /// <summary>Индекс выбранного слова в словаре.</summary>
    public int SelectedWordIndex => _wordIndex;

    /// <summary>Индекс выбранного варианта начертания.</summary>
    public int GlyphVariantIndex => _variantIndex;

    /// <summary>Открыта ли панель (логическое состояние).</summary>
    public bool IsOpen => _isOpen;

    /// <summary>Игрок запросил закрытие (Esc/B/ПКМ).</summary>
    public event Action? CloseRequested;

    /// <summary>Фраза была повторена/изучена (Enter/A).</summary>
    public event Action<AlienPhrasebookEntry>? PhrasePracticed;

    /// <summary>Класс переводчика изменён (T/X или клик по бейджу).</summary>
    public event Action<AlienTranslatorTier>? TranslatorTierChanged;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        FocusMode = FocusModeEnum.None;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        ProcessMode = ProcessModeEnum.Always;
        if (_language == null)
        {
            Configure(AlienLanguage.GenerateForRace(DefaultWorldSeed, RaceArchetype.Reptilian, 0));
        }

        _isOpen = true;
        Visible = true;
        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (Visible)
        {
            QueueRedraw();
        }
    }

    /// <summary>
    /// Настраивает панель на язык, книгу фраз и прогресс обучения (для будущей интеграции).
    /// </summary>
    /// <param name="language">Язык (не <see langword="null"/>).</param>
    /// <param name="learning">Готовый прогресс языка или <see langword="null"/> (создаётся новый).</param>
    /// <param name="phrasebook">Готовая книга фраз или <see langword="null"/> (строится заново).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="language"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Если книга фраз или прогресс относятся к другому языку.</exception>
    public void Configure(
        AlienLanguage language,
        AlienLanguageLearning? learning = null,
        AlienPhrasebook? phrasebook = null)
    {
        ArgumentNullException.ThrowIfNull(language);
        AlienPhrasebook resolvedPhrasebook = phrasebook ?? AlienPhrasebook.Generate(language);
        if (resolvedPhrasebook.LanguageSeed != language.Seed)
        {
            throw new ArgumentException("Книга фраз относится к другому языку.", nameof(phrasebook));
        }

        if (learning != null
            && (learning.LanguageSeed != language.Seed
                || learning.Archetype != language.Archetype
                || learning.RaceIndex != language.RaceIndex))
        {
            throw new ArgumentException("Прогресс изучения относится к другому языку.", nameof(learning));
        }

        _language = language;
        _phrasebook = resolvedPhrasebook;
        _learning = learning ?? new AlienLanguageLearning(language);
        _voice = AlienVoiceBinding.FromLanguage(language);
        _variantIndex = Math.Clamp(_variantIndex, 0, Math.Max(0, language.Script.Variants.Count - 1));
        _phraseIndex = 0;
        _wordIndex = 0;
        _phraseScroll = 0;
        _wordScroll = 0;
        _hoverTab = -1;
        _hoverRow = -1;
        QueueRedraw();
    }

    /// <summary>Показывает панель (при первом открытии создаёт демонстрационный язык).</summary>
    public void Open()
    {
        if (_language == null)
        {
            Configure(AlienLanguage.GenerateForRace(DefaultWorldSeed, RaceArchetype.Reptilian, 0));
        }

        _isOpen = true;
        Visible = true;
        QueueRedraw();
    }

    /// <summary>Скрывает панель.</summary>
    public void Close()
    {
        if (!_isOpen)
        {
            return;
        }

        _isOpen = false;
        Visible = false;
        _hoverTab = -1;
        _hoverRow = -1;
        QueueRedraw();
    }

    /// <summary>Переключает вкладку по индексу (с зацикливанием).</summary>
    /// <param name="tab">Нужная вкладка.</param>
    public void SelectTab(AlienLanguagePanelTab tab)
    {
        int count = Enum.GetValues<AlienLanguagePanelTab>().Length;
        int index = ((int)tab % count + count) % count;
        if (_tab == (AlienLanguagePanelTab)index)
        {
            return;
        }

        _tab = (AlienLanguagePanelTab)index;
        _hoverRow = -1;
        QueueRedraw();
    }

    /// <summary>Переключает вкладку на шаг вперёд/назад (с зацикливанием).</summary>
    /// <param name="step">Шаг (+1 / -1).</param>
    public void SwitchTab(int step)
    {
        int count = Enum.GetValues<AlienLanguagePanelTab>().Length;
        int next = (((int)_tab + step) % count + count) % count;
        SelectTab((AlienLanguagePanelTab)next);
    }

    /// <summary>Перемещает выбор в текущем списке (или меняет вариант на вкладке голоса).</summary>
    /// <param name="delta">Шаг выбора (+1 вниз / -1 вверх).</param>
    public void MoveSelection(int delta)
    {
        if (_phrasebook == null || _language == null)
        {
            return;
        }

        switch (_tab)
        {
            case AlienLanguagePanelTab.Phrases:
                SelectPhrase(WrapIndex(_phraseIndex + delta, _phrasebook.Entries.Count));
                break;
            case AlienLanguagePanelTab.Lexicon:
                SelectWord(WrapIndex(_wordIndex + delta, _phrasebook.Dictionary.Count));
                break;
            case AlienLanguagePanelTab.Voice:
                CycleGlyphVariant(delta >= 0 ? 1 : -1);
                break;
        }
    }

    /// <summary>Повторяет выбранную фразу/слово (открывает слова ученику) или меняет вариант.</summary>
    public void ActivateSelected()
    {
        if (_language == null || _phrasebook == null || _learning == null)
        {
            return;
        }

        switch (_tab)
        {
            case AlienLanguagePanelTab.Phrases:
            {
                if (_phrasebook.Entries.Count == 0)
                {
                    return;
                }

                AlienPhrasebookEntry entry = _phrasebook.Entries[Math.Clamp(_phraseIndex, 0, _phrasebook.Entries.Count - 1)];
                _learning.DiscoverEntry(_language, entry);
                PhrasePracticed?.Invoke(entry);
                QueueRedraw();
                break;
            }

            case AlienLanguagePanelTab.Lexicon:
            {
                if (_phrasebook.Dictionary.Count == 0)
                {
                    return;
                }

                AlienDictionaryEntry entry = _phrasebook.Dictionary[Math.Clamp(_wordIndex, 0, _phrasebook.Dictionary.Count - 1)];
                AlienWordDiscovery discovery = _learning.DiscoverWord(_language, entry.Meaning);
                if (discovery.IsNew)
                {
                    Achievements.Apply(svc => svc.RecordAlienWordLearned(1, Achievements.LastGameSecond));
                }

                QueueRedraw();
                break;
            }

            case AlienLanguagePanelTab.Voice:
                CycleGlyphVariant(1);
                break;
        }
    }

    /// <summary>Циклически переключает класс переводчика.</summary>
    /// <param name="step">Шаг (+1 / -1).</param>
    public void CycleTranslatorTier(int step)
    {
        if (_learning == null)
        {
            return;
        }

        AlienTranslatorTier previous = _learning.TranslatorTier;
        AlienTranslatorTier next = _learning.CycleTranslatorTier(step);
        if (next != previous)
        {
            TranslatorTierChanged?.Invoke(next);
        }

        QueueRedraw();
    }

    /// <summary>Циклически переключает вариант начертания письменности.</summary>
    /// <param name="step">Шаг (+1 / -1).</param>
    public void CycleGlyphVariant(int step)
    {
        if (_language == null)
        {
            return;
        }

        int count = _language.Script.Variants.Count;
        if (count <= 0)
        {
            return;
        }

        _variantIndex = WrapIndex(_variantIndex + step, count);
        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (!_isOpen || !Visible || _language == null)
        {
            return;
        }

        switch (@event)
        {
            case InputEventKey key when key.Pressed && !key.Echo:
            {
                Key code = key.PhysicalKeycode != Key.None ? key.PhysicalKeycode : key.Keycode;
                HandleKey(code);
                GetViewport()?.SetInputAsHandled();
                break;
            }

            case InputEventMouseMotion motion:
                HandleMouseMotion(PointerGestureTracker.ToLocal(this, motion.Position));
                break;

            case InputEventMouseButton button when button.Pressed:
                HandleMouseButton(button.ButtonIndex, PointerGestureTracker.ToLocal(this, button.Position));
                GetViewport()?.SetInputAsHandled();
                break;

            case InputEventJoypadButton joy when joy.Pressed:
                HandleJoyButton(joy.ButtonIndex);
                GetViewport()?.SetInputAsHandled();
                break;

            case InputEventJoypadMotion motion:
                HandleJoyAxis(motion);
                GetViewport()?.SetInputAsHandled();
                break;
        }
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        if (!_isOpen)
        {
            return;
        }

        AlienLanguage? language = _language;
        AlienPhrasebook? phrasebook = _phrasebook;
        AlienLanguageLearning? learning = _learning;
        AlienVoiceBinding? voice = _voice;
        Font? font = ThemeDB.FallbackFont;
        if (language == null || phrasebook == null || learning == null || voice == null || font == null)
        {
            return;
        }

        Vector2 size = Size;
        if (size.X < 1f || size.Y < 1f)
        {
            size = new Vector2(DesignWidth, DesignHeight);
        }

        DrawRect(new Rect2(Vector2.Zero, size), RunUiFormat.Backdrop);
        var panel = new Rect2(PanelX, PanelY, PanelW, PanelH);
        DrawRect(panel, RunUiFormat.PanelBg);
        DrawRect(panel, RunUiFormat.Green, false, 2f);
        DrawRect(
            new Rect2(panel.Position + new Vector2(3f, 3f), panel.Size - new Vector2(6f, 6f)),
            RunUiFormat.DimBorder,
            false,
            1f);

        DrawHeader(font, language);
        DrawTabs(font, language, learning);
        switch (_tab)
        {
            case AlienLanguagePanelTab.Phrases:
                DrawPhrasesTab(font, language, phrasebook, learning);
                break;
            case AlienLanguagePanelTab.Lexicon:
                DrawLexiconTab(font, language, phrasebook, learning);
                break;
            case AlienLanguagePanelTab.Voice:
                DrawVoiceTab(font, language, voice);
                break;
        }

        DrawFooter(font);
    }

    private void HandleKey(Key code)
    {
        switch (code)
        {
            case Key.Escape:
                RequestClose();
                return;
            case Key.Tab:
            case Key.E:
            case Key.D:
            case Key.Right:
                SwitchTab(1);
                return;
            case Key.Q:
            case Key.A:
            case Key.Left:
                SwitchTab(-1);
                return;
            case Key.Up:
            case Key.W:
                MoveSelection(-1);
                return;
            case Key.Down:
            case Key.S:
                MoveSelection(1);
                return;
            case Key.Pageup:
                MoveSelection(-VisibleRows);
                return;
            case Key.Pagedown:
                MoveSelection(VisibleRows);
                return;
            case Key.Enter:
            case Key.KpEnter:
            case Key.Space:
                ActivateSelected();
                return;
            case Key.T:
                CycleTranslatorTier(1);
                return;
            case Key.V:
                CycleGlyphVariant(1);
                return;
        }
    }

    private void HandleMouseMotion(Vector2 position)
    {
        _pointer = position;
        int hoverTab = HitTestTab(position);
        int hoverRow = HitTestListRow(position);
        if (hoverTab != _hoverTab || hoverRow != _hoverRow)
        {
            _hoverTab = hoverTab;
            _hoverRow = hoverRow;
            QueueRedraw();
        }
    }

    private void HandleMouseButton(MouseButton button, Vector2 position)
    {
        _pointer = position;
        if (button == MouseButton.Right)
        {
            RequestClose();
            return;
        }

        if (button == MouseButton.WheelUp)
        {
            MoveSelection(-1);
            return;
        }

        if (button == MouseButton.WheelDown)
        {
            MoveSelection(1);
            return;
        }

        if (button != MouseButton.Left)
        {
            return;
        }

        int tab = HitTestTab(position);
        if (tab >= 0)
        {
            SelectTab((AlienLanguagePanelTab)tab);
            return;
        }

        if (GetTierBadgeRect().HasPoint(position))
        {
            CycleTranslatorTier(1);
            return;
        }

        if (GetVariantBadgeRect().HasPoint(position))
        {
            CycleGlyphVariant(1);
            return;
        }

        int row = HitTestListRow(position);
        if (row >= 0)
        {
            bool alreadySelected;
            if (_tab == AlienLanguagePanelTab.Phrases)
            {
                alreadySelected = row == _phraseIndex;
                SelectPhrase(row);
            }
            else if (_tab == AlienLanguagePanelTab.Lexicon)
            {
                alreadySelected = row == _wordIndex;
                SelectWord(row);
            }
            else
            {
                alreadySelected = row == _variantIndex;
                SelectVariant(row);
                if (alreadySelected)
                {
                    CycleGlyphVariant(1);
                }
            }

            if (alreadySelected && _tab != AlienLanguagePanelTab.Voice)
            {
                ActivateSelected();
            }
        }
    }

    private void HandleJoyButton(JoyButton button)
    {
        switch (button)
        {
            case JoyButton.A:
                ActivateSelected();
                break;
            case JoyButton.B:
            case JoyButton.Back:
            case JoyButton.Start:
                RequestClose();
                break;
            case JoyButton.DpadUp:
                MoveSelection(-1);
                break;
            case JoyButton.DpadDown:
                MoveSelection(1);
                break;
            case JoyButton.DpadLeft:
            case JoyButton.LeftShoulder:
                SwitchTab(-1);
                break;
            case JoyButton.DpadRight:
            case JoyButton.RightShoulder:
                SwitchTab(1);
                break;
            case JoyButton.X:
                CycleTranslatorTier(1);
                break;
            case JoyButton.Y:
                CycleGlyphVariant(1);
                break;
        }
    }

    private void HandleJoyAxis(InputEventJoypadMotion motion)
    {
        if (motion.Axis == JoyAxis.LeftX)
        {
            _stickX = motion.AxisValue;
        }
        else if (motion.Axis == JoyAxis.LeftY)
        {
            _stickY = motion.AxisValue;
        }
        else
        {
            return;
        }

        float absX = MathF.Abs(_stickX);
        float absY = MathF.Abs(_stickY);
        if (!_stickLatched)
        {
            if (absY >= StickThreshold)
            {
                _stickLatched = true;
                MoveSelection(_stickY < 0f ? -1 : 1);
            }
            else if (absX >= StickThreshold)
            {
                _stickLatched = true;
                SwitchTab(_stickX < 0f ? -1 : 1);
            }
        }
        else if (absX < StickReleaseThreshold && absY < StickReleaseThreshold)
        {
            _stickLatched = false;
        }
    }

    private void RequestClose()
    {
        if (CloseRequested != null)
        {
            CloseRequested.Invoke();
            return;
        }

        Close();
    }

    private void SelectPhrase(int index)
    {
        if (_phrasebook == null || _phrasebook.Entries.Count == 0)
        {
            return;
        }

        _phraseIndex = WrapIndex(index, _phrasebook.Entries.Count);
        EnsureVisible(ref _phraseScroll, _phraseIndex, _phrasebook.Entries.Count);
        QueueRedraw();
    }

    private void SelectWord(int index)
    {
        if (_phrasebook == null || _phrasebook.Dictionary.Count == 0)
        {
            return;
        }

        _wordIndex = WrapIndex(index, _phrasebook.Dictionary.Count);
        EnsureVisible(ref _wordScroll, _wordIndex, _phrasebook.Dictionary.Count);
        QueueRedraw();
    }

    private void SelectVariant(int index)
    {
        if (_language == null || _language.Script.Variants.Count == 0)
        {
            return;
        }

        _variantIndex = WrapIndex(index, _language.Script.Variants.Count);
        QueueRedraw();
    }

    private void DrawHeader(Font font, AlienLanguage language)
    {
        float x = PanelX;
        float w = PanelW;
        string title = RunUiFormat.FitSingleLine(
            font,
            "ИНОПЛАНЕТНЫЙ ЯЗЫК · " + language.RussianName,
            w - 150f,
            TitleFont);
        DrawString(
            font,
            new Vector2(x + 14f, PanelY + TitleBaselineOffset),
            title,
            HorizontalAlignment.Left,
            -1f,
            TitleFont,
            RunUiFormat.Green);
        DrawString(
            font,
            new Vector2(x + w - 134f, PanelY + TitleBaselineOffset),
            "СИД " + (language.Seed & 0xFFFFFFUL).ToString("X6"),
            HorizontalAlignment.Right,
            124f,
            9,
            DimText);

        AlienScriptVariant variant = language.Script.Variant(_variantIndex);
        string subtitle =
            language.Archetype + " · письмо: " + variant.Name +
            " · " + DirectionName(language.Script.Direction) +
            " · " + language.Script.Variants.Count + " начертаний";
        DrawString(
            font,
            new Vector2(x + 14f, PanelY + SubtitleBaselineOffset),
            RunUiFormat.FitSingleLine(font, subtitle, w - 28f, 9),
            HorizontalAlignment.Left,
            -1f,
            9,
            RunUiFormat.Cyan);
        DrawLine(
            new Vector2(x + 12f, PanelY + HeaderLineOffset),
            new Vector2(x + w - 12f, PanelY + HeaderLineOffset),
            RunUiFormat.DimBorder,
            1f);
    }

    private void DrawTabs(Font font, AlienLanguage language, AlienLanguageLearning learning)
    {
        string[] titles = { "ФРАЗЫ", "СЛОВАРЬ", "ГОЛОС" };
        for (int index = 0; index < titles.Length; index++)
        {
            var rect = new Rect2(TabX + (index * (TabWidth + TabGap)), TabsY, TabWidth, TabsHeight);
            bool selected = (int)_tab == index;
            bool hovered = _hoverTab == index;
            DrawRect(rect, selected ? RunUiFormat.Highlight : hovered ? RowHover : RowBackground);
            DrawRect(rect, selected ? RunUiFormat.Green : RunUiFormat.DimBorder, false, selected ? 1.5f : 1f);
            DrawString(
                font,
                new Vector2(rect.Position.X, rect.Position.Y + 15f),
                titles[index],
                HorizontalAlignment.Center,
                rect.Size.X,
                TabFont,
                selected ? RunUiFormat.Green : hovered ? RunUiFormat.Cyan : DimText);
        }

        Rect2 tierRect = GetTierBadgeRect();
        bool tierHover = tierRect.HasPoint(_pointer);
        DrawRect(tierRect, tierHover ? RowHover : RowBackground);
        DrawRect(tierRect, tierHover ? RunUiFormat.Cyan : RunUiFormat.DimBorder, false, 1f);
        DrawString(
            font,
            new Vector2(tierRect.Position.X, tierRect.Position.Y + 15f),
            RunUiFormat.FitSingleLine(
                font,
                "ПЕРЕВОДЧИК " + AlienTranslatorCatalog.Roman(learning.TranslatorTier),
                tierRect.Size.X - 8f,
                BadgeFont),
            HorizontalAlignment.Center,
            tierRect.Size.X,
            BadgeFont,
            learning.TranslatorTier == AlienTranslatorTier.None ? DimText : RunUiFormat.Green);

        Rect2 variantRect = GetVariantBadgeRect();
        bool variantHover = variantRect.HasPoint(_pointer);
        DrawRect(variantRect, variantHover ? RowHover : RowBackground);
        DrawRect(variantRect, variantHover ? RunUiFormat.Cyan : RunUiFormat.DimBorder, false, 1f);
        DrawString(
            font,
            new Vector2(variantRect.Position.X, variantRect.Position.Y + 15f),
            RunUiFormat.FitSingleLine(
                font,
                "СТИЛЬ " + (_variantIndex + 1) + "/" + language.Script.Variants.Count,
                variantRect.Size.X - 8f,
                BadgeFont),
            HorizontalAlignment.Center,
            variantRect.Size.X,
            BadgeFont,
            RunUiFormat.Cyan);

        DrawLine(
            new Vector2(PanelX + 12f, PanelY + TabsLineOffset),
            new Vector2(PanelX + PanelW - 12f, PanelY + TabsLineOffset),
            RunUiFormat.DimBorder,
            1f);
    }

    private void DrawFooter(Font font)
    {
        InputDeviceKind device = Controls.HintDevice;
        string line1 = PromptFormatter.Format(
            "{pad_v} — выбор · {tab_prev}/{tab_next} — вкладка · {confirm} — выучить · {back} — закрыть",
            device);
        DrawString(
            font,
            new Vector2(PanelX + 14f, PanelY + FooterLine1Baseline),
            RunUiFormat.FitSingleLine(font, line1, PanelW - 28f, FooterFont),
            HorizontalAlignment.Left,
            -1f,
            FooterFont,
            RunUiFormat.Cyan);

        string line2 =
            "T/X — класс переводчика · V/Y — начертание · ЛКМ — выбрать/выучить · ПКМ — закрыть";
        DrawString(
            font,
            new Vector2(PanelX + 14f, PanelY + FooterLine2Baseline),
            RunUiFormat.FitSingleLine(font, line2, PanelW - 28f, FooterFont),
            HorizontalAlignment.Left,
            -1f,
            FooterFont,
            DimText);
    }

    private void DrawPhrasesTab(
        Font font,
        AlienLanguage language,
        AlienPhrasebook phrasebook,
        AlienLanguageLearning learning)
    {
        IReadOnlyList<AlienPhrasebookEntry> entries = phrasebook.Entries;
        if (entries.Count == 0)
        {
            return;
        }

        _phraseIndex = Math.Clamp(_phraseIndex, 0, entries.Count - 1);
        EnsureVisible(ref _phraseScroll, _phraseIndex, entries.Count);
        DrawListFrame(font, "ФРАЗЫ · " + entries.Count.ToString());
        for (int row = 0; row < VisibleRows; row++)
        {
            int index = _phraseScroll + row;
            if (index >= entries.Count)
            {
                break;
            }

            AlienPhrasebookEntry entry = entries[index];
            AlienPhraseTranslation translation = learning.TranslatePhrase(language, entry);
            bool selected = index == _phraseIndex;
            bool hovered = index == _hoverRow;
            Rect2 rect = GetListRowRect(row);
            DrawListRowBackground(rect, selected, hovered);
            Color color = selected
                ? RunUiFormat.Green
                : hovered ? RunUiFormat.Cyan : LevelColor(translation.Level);
            string text = (selected ? "▸ " : "  ") + entry.Russian;
            DrawString(
                font,
                new Vector2(rect.Position.X + 6f, rect.Position.Y + 13f),
                RunUiFormat.FitSingleLine(font, text, rect.Size.X - 10f, ListRowFont),
                HorizontalAlignment.Left,
                -1f,
                ListRowFont,
                color);
        }

        DrawListScrollbar(entries.Count, _phraseScroll);

        var detail = new Rect2(DetailX, DetailY, DetailW, DetailH);
        DrawRect(detail, DetailBoxBackground);
        DrawRect(detail, RunUiFormat.DimBorder, false, 1f);

        AlienPhrasebookEntry chosen = entries[_phraseIndex];
        AlienPhraseTranslation chosenTranslation = learning.TranslatePhrase(language, chosen);
        float x = detail.Position.X;
        float y = detail.Position.Y;
        float w = detail.Size.X;
        DrawString(
            font,
            new Vector2(x + DetailPadding, y + 16f),
            RunUiFormat.FitSingleLine(
                font,
                "ФРАЗА · " + CategoryName(chosen.Category) + " · " + chosen.Key,
                w - (DetailPadding * 2f),
                DetailHeaderFont),
            HorizontalAlignment.Left,
            -1f,
            DetailHeaderFont,
            RunUiFormat.Cyan);

        var glyphBox = new Rect2(GlyphBoxX, GlyphBoxY, GlyphBoxW, GlyphBoxH);
        DrawRect(glyphBox, GlyphBoxBackground);
        DrawRect(glyphBox, RunUiFormat.WithAlpha(RunUiFormat.Cyan, 0.45f), false, 1f);
        DrawBaseline(glyphBox);
        AlienTextLayout layout = FitTextLayout(language.Script, chosen.Alien, _variantIndex, glyphBox);
        DrawTextLayout(layout, RunUiFormat.Cyan);

        DrawString(
            font,
            new Vector2(x + DetailPadding, y + 132f),
            RunUiFormat.FitSingleLine(font, chosen.Alien, w - (DetailPadding * 2f), AlienTextFont),
            HorizontalAlignment.Left,
            -1f,
            AlienTextFont,
            MainText);
        DrawString(
            font,
            new Vector2(x + DetailPadding, y + 146f),
            RunUiFormat.FitSingleLine(font, chosen.Phonemes, w - (DetailPadding * 2f), PhonemeFont),
            HorizontalAlignment.Left,
            -1f,
            PhonemeFont,
            DimText);
        DrawString(
            font,
            new Vector2(x + DetailPadding, y + 160f),
            RunUiFormat.FitSingleLine(font, "Подстрочник: " + chosen.Literal, w - (DetailPadding * 2f), SmallFont),
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            DimText);
        DrawLine(
            new Vector2(x + DetailPadding, y + 167f),
            new Vector2(x + w - DetailPadding, y + 167f),
            RunUiFormat.DimBorder,
            1f);

        Color levelColor = LevelColor(chosenTranslation.Level);
        DrawString(
            font,
            new Vector2(x + DetailPadding, y + 182f),
            "ПЕРЕВОД: " + LevelLabel(chosenTranslation.Level) +
                " · " + chosenTranslation.CoveragePercent + "%",
            HorizontalAlignment.Left,
            -1f,
            StatusFont,
            levelColor);
        DrawString(
            font,
            new Vector2(x + w - DetailPadding - 150f, y + 182f),
            "переводчик " + AlienTranslatorCatalog.Roman(learning.TranslatorTier),
            HorizontalAlignment.Right,
            150f,
            SmallFont,
            DimText);
        DrawString(
            font,
            new Vector2(x + DetailPadding, y + 195f),
            RunUiFormat.FitSingleLine(font, chosenTranslation.Note, w - (DetailPadding * 2f), SmallFont),
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            levelColor);

        var translationBox = new Rect2(x + 8f, y + 202f, w - 16f, 44f);
        DrawRect(translationBox, RowBackground);
        DrawRect(translationBox, RunUiFormat.WithAlpha(levelColor, 0.55f), false, 1f);
        DrawMultilineString(
            font,
            new Vector2(translationBox.Position.X + 8f, translationBox.Position.Y + 16f),
            chosenTranslation.DisplayRussian,
            HorizontalAlignment.Left,
            translationBox.Size.X - 16f,
            BodyFont,
            2,
            chosenTranslation.Level == AlienTranslationLevel.Unknown ? DimText : MainText);

        DrawString(
            font,
            new Vector2(x + DetailPadding, y + 261f),
            "СЛОВА (повтор фразы открывает неизвестные слова):",
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            DimText);
        var chipsArea = new Rect2(x + DetailPadding, y + 267f, w - (DetailPadding * 2f), 56f);
        DrawWordChips(font, chipsArea, chosenTranslation);
    }

    private void DrawLexiconTab(
        Font font,
        AlienLanguage language,
        AlienPhrasebook phrasebook,
        AlienLanguageLearning learning)
    {
        IReadOnlyList<AlienDictionaryEntry> dictionary = phrasebook.Dictionary;
        if (dictionary.Count == 0)
        {
            return;
        }

        _wordIndex = Math.Clamp(_wordIndex, 0, dictionary.Count - 1);
        EnsureVisible(ref _wordScroll, _wordIndex, dictionary.Count);
        DrawListFrame(font, "СЛОВАРЬ · " + dictionary.Count.ToString());
        for (int row = 0; row < VisibleRows; row++)
        {
            int index = _wordScroll + row;
            if (index >= dictionary.Count)
            {
                break;
            }

            AlienDictionaryEntry entry = dictionary[index];
            AlienWordTranslation translation = learning.TranslateWord(language, entry.Meaning);
            bool selected = index == _wordIndex;
            bool hovered = index == _hoverRow;
            Rect2 rect = GetListRowRect(row);
            DrawListRowBackground(rect, selected, hovered);
            Color color = selected
                ? RunUiFormat.Green
                : hovered ? RunUiFormat.Cyan : LevelColor(translation.Level);
            string gloss = translation.Level == AlienTranslationLevel.Unknown ? "???" : entry.RussianGloss;
            string text = (selected ? "▸ " : "  ") + entry.Form + " — " + gloss;
            DrawString(
                font,
                new Vector2(rect.Position.X + 6f, rect.Position.Y + 13f),
                RunUiFormat.FitSingleLine(font, text, rect.Size.X - 10f, ListRowFont),
                HorizontalAlignment.Left,
                -1f,
                ListRowFont,
                color);
        }

        DrawListScrollbar(dictionary.Count, _wordScroll);

        var detail = new Rect2(DetailX, DetailY, DetailW, DetailH);
        DrawRect(detail, DetailBoxBackground);
        DrawRect(detail, RunUiFormat.DimBorder, false, 1f);

        AlienDictionaryEntry chosen = dictionary[_wordIndex];
        AlienWordTranslation chosenTranslation = learning.TranslateWord(language, chosen.Meaning);
        float x = detail.Position.X;
        float y = detail.Position.Y;
        float w = detail.Size.X;
        DrawString(
            font,
            new Vector2(x + DetailPadding, y + 16f),
            RunUiFormat.FitSingleLine(
                font,
                "СЛОВО · " + chosen.Meaning + " · " + PartOfSpeechName(chosen.Class),
                w - (DetailPadding * 2f),
                DetailHeaderFont),
            HorizontalAlignment.Left,
            -1f,
            DetailHeaderFont,
            RunUiFormat.Cyan);

        var glyphBox = new Rect2(GlyphBoxX, GlyphBoxY, GlyphBoxW, 96f);
        DrawRect(glyphBox, GlyphBoxBackground);
        DrawRect(glyphBox, RunUiFormat.WithAlpha(RunUiFormat.Cyan, 0.45f), false, 1f);
        DrawBaseline(glyphBox);
        AlienWordLayout layout = FitWordLayout(language.Script, chosen.Form, _variantIndex, glyphBox);
        DrawWordLayout(layout, RunUiFormat.Cyan);

        DrawString(
            font,
            new Vector2(x + DetailPadding, y + 138f),
            RunUiFormat.FitSingleLine(font, chosen.Form, w - (DetailPadding * 2f), 20),
            HorizontalAlignment.Left,
            -1f,
            20,
            MainText);

        Color levelColor = LevelColor(chosenTranslation.Level);
        DrawString(
            font,
            new Vector2(x + DetailPadding, y + 156f),
            "ПОНИМАНИЕ: " + LevelLabel(chosenTranslation.Level) +
                " · " + chosenTranslation.ConfidencePercent + "%",
            HorizontalAlignment.Left,
            -1f,
            StatusFont,
            levelColor);
        DrawString(
            font,
            new Vector2(x + w - DetailPadding - 170f, y + 156f),
            "встреч: " + chosenTranslation.Discoveries + "/" + AlienLanguageLearning.DiscoveriesForFull,
            HorizontalAlignment.Right,
            170f,
            SmallFont,
            DimText);

        string meaningText;
        if (chosenTranslation.Level == AlienTranslationLevel.Unknown)
        {
            meaningText = "Перевод недоступен — слово показано как есть.";
        }
        else if (chosenTranslation.Level == AlienTranslationLevel.Partial)
        {
            meaningText = chosen.RussianGloss + " (неточно)";
        }
        else
        {
            meaningText = chosen.RussianGloss;
        }

        DrawString(
            font,
            new Vector2(x + DetailPadding, y + 176f),
            RunUiFormat.FitSingleLine(font, meaningText, w - (DetailPadding * 2f), 13),
            HorizontalAlignment.Left,
            -1f,
            13,
            chosenTranslation.Level == AlienTranslationLevel.Unknown ? DimText : MainText);
        DrawString(
            font,
            new Vector2(x + DetailPadding, y + 192f),
            RunUiFormat.FitSingleLine(font, "Произношение: " + chosen.Phonemes, w - (DetailPadding * 2f), SmallFont),
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            DimText);

        DrawLine(
            new Vector2(x + DetailPadding, y + 201f),
            new Vector2(x + w - DetailPadding, y + 201f),
            RunUiFormat.DimBorder,
            1f);

        float barX = x + DetailPadding;
        float barY = y + 214f;
        float barW = w - (DetailPadding * 2f);
        const float barH = 8f;
        DrawString(
            font,
            new Vector2(barX, barY - 4f),
            "Изучение учеником: " + chosenTranslation.Discoveries + "/" + AlienLanguageLearning.DiscoveriesForFull,
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            DimText);
        DrawRect(new Rect2(barX, barY, barW, barH), new Color(0f, 0f, 0f, 0.65f));
        DrawRect(new Rect2(barX, barY, barW, barH), RunUiFormat.DimBorder, false, 1f);
        float learnerFraction = Math.Clamp(
            chosenTranslation.Discoveries / (float)AlienLanguageLearning.DiscoveriesForFull,
            0f,
            1f);
        if (learnerFraction > 0f)
        {
            DrawRect(new Rect2(barX + 1f, barY + 1f, (barW - 2f) * learnerFraction, barH - 2f), RunUiFormat.Cyan);
        }

        DrawString(
            font,
            new Vector2(barX, y + 240f),
            "Переводчик: " + AlienTranslatorCatalog.Describe(learning.TranslatorTier),
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            RunUiFormat.Green);
        DrawString(
            font,
            new Vector2(barX, y + 254f),
            "Ученик: " + LevelLabel(learning.LearnerLevel(chosen.Meaning)) +
                " · всего слов: " + learning.LearnedWordCount +
                " · освоено: " + learning.MasteredWordCount,
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            DimText);
        DrawString(
            font,
            new Vector2(barX, y + 280f),
            "Enter/A — повторить слово (+1 встреча).",
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            RunUiFormat.Cyan);
        DrawString(
            font,
            new Vector2(barX, y + 294f),
            "Первая встреча — частичное понимание, третья — полное.",
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            DimText);
        DrawString(
            font,
            new Vector2(barX, y + 308f),
            "Без переводчика alien-текст показывается как есть.",
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            DimText);
    }

    private void DrawVoiceTab(
        Font font,
        AlienLanguage language,
        AlienVoiceBinding voice)
    {
        AlienScript script = language.Script;
        int variantCount = script.Variants.Count;
        _variantIndex = Math.Clamp(_variantIndex, 0, Math.Max(0, variantCount - 1));
        DrawListFrame(font, "НАЧЕРТАНИЯ · " + variantCount.ToString());
        for (int row = 0; row < variantCount && row < VisibleRows; row++)
        {
            AlienScriptVariant variant = script.Variants[row];
            bool selected = row == _variantIndex;
            bool hovered = row == _hoverRow;
            Rect2 rect = GetListRowRect(row);
            DrawListRowBackground(rect, selected, hovered);
            Color color = selected ? RunUiFormat.Green : hovered ? RunUiFormat.Cyan : MainText;
            string text = (selected ? "▸ " : "  ") + (row + 1) + ". " + variant.Name;
            DrawString(
                font,
                new Vector2(rect.Position.X + 6f, rect.Position.Y + 13f),
                RunUiFormat.FitSingleLine(font, text, rect.Size.X - 10f, ListRowFont),
                HorizontalAlignment.Left,
                -1f,
                ListRowFont,
                color);
        }

        string sampleWord = language.Lexicon.Word("peace");
        var detail = new Rect2(DetailX, DetailY, DetailW, DetailH);
        DrawRect(detail, DetailBoxBackground);
        DrawRect(detail, RunUiFormat.DimBorder, false, 1f);
        float x = detail.Position.X;
        float y = detail.Position.Y;
        float w = detail.Size.X;

        AlienScriptVariant chosenVariant = script.Variant(_variantIndex);
        DrawString(
            font,
            new Vector2(x + DetailPadding, y + 16f),
            RunUiFormat.FitSingleLine(
                font,
                "ПИСЬМО · " + chosenVariant.Name + " · " + DirectionName(script.Direction) +
                    " · наклон " + chosenVariant.Slant.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture),
                w - (DetailPadding * 2f),
                DetailHeaderFont),
            HorizontalAlignment.Left,
            -1f,
            DetailHeaderFont,
            RunUiFormat.Cyan);

        var glyphBox = new Rect2(GlyphBoxX, GlyphBoxY, GlyphBoxW, 86f);
        DrawRect(glyphBox, GlyphBoxBackground);
        DrawRect(glyphBox, RunUiFormat.WithAlpha(RunUiFormat.Cyan, 0.45f), false, 1f);
        DrawBaseline(glyphBox);
        AlienWordLayout sampleLayout = FitWordLayout(script, sampleWord, _variantIndex, glyphBox);
        DrawWordLayout(sampleLayout, RunUiFormat.Cyan);

        DrawString(
            font,
            new Vector2(x + DetailPadding, y + 126f),
            "Язык: " + language.Name + " · " + language.RussianName,
            HorizontalAlignment.Left,
            -1f,
            DetailHeaderFont,
            MainText);
        DrawString(
            font,
            new Vector2(x + DetailPadding, y + 140f),
            RunUiFormat.FitSingleLine(font, language.Description, w - (DetailPadding * 2f), SmallFont),
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            DimText);
        DrawString(
            font,
            new Vector2(x + DetailPadding, y + 154f),
            "Образец «" + language.Lexicon.Root("peace")!.RussianGloss + "»: " + sampleWord +
                " · " + voice.Voice.SpeakableText(sampleWord),
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            DimText);
        DrawLine(
            new Vector2(x + DetailPadding, y + 162f),
            new Vector2(x + w - DetailPadding, y + 162f),
            RunUiFormat.DimBorder,
            1f);

        AlienVoiceProfile profile = voice.Voice;
        DrawString(
            font,
            new Vector2(x + DetailPadding, y + 176f),
            "ГОЛОС И TTS · " + AlienVoiceBinding.VoiceCharacterName(profile.Character) +
                " · " + AlienVoiceBinding.ArticulationName(profile.Articulation),
            HorizontalAlignment.Left,
            -1f,
            StatusFont,
            RunUiFormat.Green);
        DrawString(
            font,
            new Vector2(x + DetailPadding, y + 191f),
            RunUiFormat.FitSingleLine(font, voice.Describe(), w - (DetailPadding * 2f), SmallFont),
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            RunUiFormat.Cyan);
        DrawString(
            font,
            new Vector2(x + DetailPadding, y + 205f),
            ParamsLine1(profile),
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            MainText);
        DrawString(
            font,
            new Vector2(x + DetailPadding, y + 219f),
            ParamsLine2(profile),
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            MainText);
        DrawString(
            font,
            new Vector2(x + DetailPadding, y + 233f),
            RunUiFormat.FitSingleLine(
                font,
                "TTS-профиль: " + voice.TtsProfile.Id + " · паузы " + profile.PauseMs + "/" + profile.ShortPauseMs + " мс",
                w - (DetailPadding * 2f),
                SmallFont),
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            DimText);

        AlienPhrasebookEntry? selectedPhrase = _phrasebook?.Entries.Count > 0
            ? _phrasebook.Entries[Math.Clamp(_phraseIndex, 0, _phrasebook.Entries.Count - 1)]
            : null;
        if (selectedPhrase != null)
        {
            string spoken = selectedPhrase.IsQuestion ? selectedPhrase.Alien + "?" : selectedPhrase.Alien;
            int durationMs = voice.EstimateDurationMs(spoken);
            DrawString(
                font,
                new Vector2(x + DetailPadding, y + 249f),
                "Оценка озвучки фразы «" + selectedPhrase.Russian + "»: ~" + durationMs + " мс",
                HorizontalAlignment.Left,
                -1f,
                SmallFont,
                DimText);
        }

        DrawString(
            font,
            new Vector2(x + DetailPadding, y + 276f),
            "Варианты начертания: " + variantCount + " · стиль " + script.PrimaryStyle,
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            DimText);
        DrawString(
            font,
            new Vector2(x + DetailPadding, y + 290f),
            "Направление: " + DirectionName(script.Direction) +
                " · межбуквенный интервал " +
                script.LetterSpacing.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture),
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            DimText);
        DrawString(
            font,
            new Vector2(x + DetailPadding, y + 312f),
            "Enter/A/Y — сменить начертание · X — класс переводчика.",
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            RunUiFormat.Cyan);
    }

    private static string ParamsLine1(AlienVoiceProfile profile)
    {
        var culture = System.Globalization.CultureInfo.InvariantCulture;
        return "Pitch " + profile.PitchHz.ToString("0", culture) + " Гц · диапазон " +
            profile.PitchRangeSemitones.ToString("0.#", culture) + " пт · темп ×" +
            profile.Speed.ToString("0.00", culture) + " · рот " + profile.Mouth.ToString("0.00", culture) +
            " · горло " + profile.Throat.ToString("0.00", culture);
    }

    private static string ParamsLine2(AlienVoiceProfile profile)
    {
        var culture = System.Globalization.CultureInfo.InvariantCulture;
        return "Вибрато " + profile.VibratoHz.ToString("0.0", culture) + " Гц/" +
            profile.VibratoDepth.ToString("0.00", culture) + " · дыхание " +
            profile.Breath.ToString("0.00", culture) + " · шум " + profile.Noise.ToString("0.00", culture) +
            " · рык " + profile.Growl.ToString("0.00", culture) + " · шёпот " +
            profile.Whisper.ToString("0.00", culture) + " · пение " + profile.Singing.ToString("0.00", culture);
    }

    private void DrawListFrame(Font font, string title)
    {
        var box = new Rect2(ListX, ListY, ListW, ListH);
        DrawRect(box, RowBackground);
        DrawRect(box, RunUiFormat.DimBorder, false, 1f);
        DrawString(
            font,
            new Vector2(ListX + 8f, ListY + 15f),
            RunUiFormat.FitSingleLine(font, title, ListW - 16f, ListHeaderFont),
            HorizontalAlignment.Left,
            -1f,
            ListHeaderFont,
            RunUiFormat.Cyan);
        DrawLine(
            new Vector2(ListX + 6f, ListY + 20f),
            new Vector2(ListX + ListW - 6f, ListY + 20f),
            RunUiFormat.DimBorder,
            1f);
    }

    private static Rect2 GetListRowRect(int row)
        => new(ListX + 4f, ListY + 23f + (row * RowHeight), ListW - 8f, RowHeight - 1f);

    private void DrawListRowBackground(Rect2 rect, bool selected, bool hovered)
    {
        if (selected)
        {
            DrawRect(rect, RunUiFormat.Highlight);
            DrawRect(new Rect2(rect.Position.X, rect.Position.Y, 2.5f, rect.Size.Y), RunUiFormat.Green);
        }
        else if (hovered)
        {
            DrawRect(rect, RowHover);
        }
    }

    private void DrawListScrollbar(int count, int scroll)
    {
        int maxScroll = Math.Max(0, count - VisibleRows);
        if (maxScroll <= 0)
        {
            return;
        }

        float trackX = ListX + ListW - 5f;
        float trackY = ListY + 24f;
        float trackH = ListH - 30f;
        DrawRect(new Rect2(trackX, trackY, 2f, trackH), new Color(0.12f, 0.18f, 0.22f, 0.9f));
        float thumbH = MathF.Max(10f, trackH * ((float)VisibleRows / count));
        float thumbY = trackY + ((trackH - thumbH) * ((float)scroll / maxScroll));
        DrawRect(new Rect2(trackX, thumbY, 2f, thumbH), RunUiFormat.Cyan);
    }

    private void DrawBaseline(Rect2 box)
    {
        float baseline = box.Position.Y + box.Size.Y - 12f;
        Color color = RunUiFormat.WithAlpha(RunUiFormat.DimBorder, 0.55f);
        DrawLine(
            new Vector2(box.Position.X + 8f, baseline),
            new Vector2(box.Position.X + box.Size.X - 8f, baseline),
            color,
            1f);
    }

    private void DrawTextLayout(AlienTextLayout layout, Color color)
    {
        foreach (AlienWordLayout word in layout.Words)
        {
            DrawWordLayout(word, color);
        }
    }

    private void DrawWordLayout(AlienWordLayout layout, Color color)
    {
        foreach (AlienGlyphPlacement glyph in layout.Glyphs)
        {
            foreach (AlienViewStroke stroke in glyph.Strokes)
            {
                if (stroke.IsDot)
                {
                    if (stroke.Points.Count == 0)
                    {
                        continue;
                    }

                    AlienViewPoint center = stroke.Points[0];
                    DrawCircle(new Vector2(center.X, center.Y), MathF.Max(1f, stroke.RadiusPx), color);
                    continue;
                }

                if (stroke.Points.Count < 2)
                {
                    continue;
                }

                var points = new Vector2[stroke.Points.Count];
                for (int index = 0; index < stroke.Points.Count; index++)
                {
                    points[index] = new Vector2(stroke.Points[index].X, stroke.Points[index].Y);
                }

                DrawPolyline(points, color, MathF.Max(1f, stroke.WidthPx), false);
            }
        }
    }

    private static AlienTextLayout FitTextLayout(AlienScript script, string text, int variantIndex, Rect2 box)
    {
        float innerX = box.Position.X + GlyphBoxPadding;
        float innerY = box.Position.Y + GlyphBoxPadding;
        float innerW = MathF.Max(1f, box.Size.X - (GlyphBoxPadding * 2f));
        float innerH = MathF.Max(1f, box.Size.Y - (GlyphBoxPadding * 2f));
        AlienTextLayout chosen = AlienScriptLayout.LayoutText(script, text, variantIndex, 0f, 0f, MinGlyphSize);
        for (int size = MaxGlyphSize; size >= MinGlyphSize; size -= 2)
        {
            AlienTextLayout trial = AlienScriptLayout.LayoutText(script, text, variantIndex, 0f, 0f, size);
            chosen = trial;
            float inkW = trial.BoundsMaxX - trial.BoundsMinX;
            float inkH = trial.BoundsMaxY - trial.BoundsMinY;
            if (inkW <= innerW && inkH <= innerH)
            {
                break;
            }
        }

        float width = chosen.BoundsMaxX - chosen.BoundsMinX;
        float height = chosen.BoundsMaxY - chosen.BoundsMinY;
        float originX = innerX + ((innerW - width) * 0.5f) - chosen.BoundsMinX;
        float originY = innerY + ((innerH - height) * 0.5f) - chosen.BoundsMinY;
        return AlienScriptLayout.LayoutText(script, text, variantIndex, originX, originY, chosen.SizePx);
    }

    private static AlienWordLayout FitWordLayout(AlienScript script, string word, int variantIndex, Rect2 box)
    {
        float innerX = box.Position.X + GlyphBoxPadding;
        float innerY = box.Position.Y + GlyphBoxPadding;
        float innerW = MathF.Max(1f, box.Size.X - (GlyphBoxPadding * 2f));
        float innerH = MathF.Max(1f, box.Size.Y - (GlyphBoxPadding * 2f));
        AlienWordLayout chosen = AlienScriptLayout.LayoutWord(script, word, variantIndex, 0f, 0f, MinGlyphSize);
        for (int size = MaxWordGlyphSize; size >= MinGlyphSize; size -= 2)
        {
            AlienWordLayout trial = AlienScriptLayout.LayoutWord(script, word, variantIndex, 0f, 0f, size);
            chosen = trial;
            float inkW = trial.BoundsMaxX - trial.BoundsMinX;
            float inkH = trial.BoundsMaxY - trial.BoundsMinY;
            if (inkW <= innerW && inkH <= innerH)
            {
                break;
            }
        }

        float width = chosen.BoundsMaxX - chosen.BoundsMinX;
        float height = chosen.BoundsMaxY - chosen.BoundsMinY;
        float originX = innerX + ((innerW - width) * 0.5f) - chosen.BoundsMinX;
        float originY = innerY + ((innerH - height) * 0.5f) - chosen.BoundsMinY;
        return AlienScriptLayout.LayoutWord(script, word, variantIndex, originX, originY, chosen.SizePx);
    }

    private void DrawWordChips(Font font, Rect2 area, AlienPhraseTranslation translation)
    {
        float cursorX = area.Position.X;
        float cursorY = area.Position.Y;
        foreach (AlienWordTranslation word in translation.Words)
        {
            if (word.IsParticle && word.Level == AlienTranslationLevel.Unknown)
            {
                continue;
            }

            string label = word.IsParticle
                ? word.Form
                : word.Level == AlienTranslationLevel.Unknown
                    ? "[" + word.Form + "]"
                    : word.Level == AlienTranslationLevel.Partial
                        ? word.RussianGloss + "?"
                        : word.RussianGloss;
            float textWidth = font.GetStringSize(label, HorizontalAlignment.Left, -1f, ChipFont).X;
            float chipWidth = MathF.Min(area.Size.X, textWidth + (ChipPadX * 2f));
            if (cursorX + chipWidth > area.Position.X + area.Size.X)
            {
                cursorX = area.Position.X;
                cursorY += ChipHeight + ChipGap;
            }

            if (cursorY + ChipHeight > area.Position.Y + area.Size.Y)
            {
                break;
            }

            Color color = LevelColor(word.Level);
            var chip = new Rect2(cursorX, cursorY, chipWidth, ChipHeight);
            DrawRect(chip, RowBackground);
            DrawRect(chip, RunUiFormat.WithAlpha(color, 0.6f), false, 1f);
            DrawString(
                font,
                new Vector2(chip.Position.X + ChipPadX, chip.Position.Y + 11f),
                RunUiFormat.FitSingleLine(font, label, chipWidth - (ChipPadX * 2f), ChipFont),
                HorizontalAlignment.Left,
                -1f,
                ChipFont,
                color);
            cursorX += chipWidth + ChipGap;
        }
    }

    private int HitTestTab(Vector2 position)
    {
        for (int index = 0; index < 3; index++)
        {
            var rect = new Rect2(TabX + (index * (TabWidth + TabGap)), TabsY, TabWidth, TabsHeight);
            if (rect.HasPoint(position))
            {
                return index;
            }
        }

        return -1;
    }

    private int HitTestListRow(Vector2 position)
    {
        if (_language == null || _phrasebook == null)
        {
            return -1;
        }

        var box = new Rect2(ListX, ListY, ListW, ListH);
        if (!box.HasPoint(position))
        {
            return -1;
        }

        float relativeY = position.Y - (ListY + 23f);
        if (relativeY < 0f)
        {
            return -1;
        }

        int row = (int)(relativeY / RowHeight);
        if (row < 0 || row >= VisibleRows)
        {
            return -1;
        }

        int index;
        int count;
        switch (_tab)
        {
            case AlienLanguagePanelTab.Phrases:
                index = _phraseScroll + row;
                count = _phrasebook.Entries.Count;
                break;
            case AlienLanguagePanelTab.Lexicon:
                index = _wordScroll + row;
                count = _phrasebook.Dictionary.Count;
                break;
            default:
                index = row;
                count = _language.Script.Variants.Count;
                break;
        }

        return index >= 0 && index < count ? index : -1;
    }

    private static Rect2 GetTierBadgeRect() => new(TierBadgeX, TabsY, TierBadgeW, TabsHeight);

    private static Rect2 GetVariantBadgeRect() => new(VariantBadgeX, TabsY, VariantBadgeW, TabsHeight);

    private static void EnsureVisible(ref int scroll, int selected, int count)
    {
        if (selected < scroll)
        {
            scroll = selected;
        }

        if (selected >= scroll + VisibleRows)
        {
            scroll = selected - VisibleRows + 1;
        }

        int maxScroll = Math.Max(0, count - VisibleRows);
        scroll = Math.Clamp(scroll, 0, maxScroll);
    }

    private static int WrapIndex(int value, int count)
    {
        if (count <= 0)
        {
            return 0;
        }

        return ((value % count) + count) % count;
    }

    private static Color LevelColor(AlienTranslationLevel level) => level switch
    {
        AlienTranslationLevel.Full => RunUiFormat.Green,
        AlienTranslationLevel.Partial => Amber,
        _ => DimText,
    };

    private static string LevelLabel(AlienTranslationLevel level) => level switch
    {
        AlienTranslationLevel.Full => "ПОЛНЫЙ",
        AlienTranslationLevel.Partial => "ЧАСТИЧНЫЙ",
        _ => "НЕИЗВЕСТЕН",
    };

    private static string CategoryName(AlienPhraseCategory category) => category switch
    {
        AlienPhraseCategory.Ui => "интерфейс",
        AlienPhraseCategory.Social => "общение",
        AlienPhraseCategory.Trade => "торговля",
        AlienPhraseCategory.Navigation => "навигация",
        AlienPhraseCategory.Danger => "опасность",
        AlienPhraseCategory.Ship => "корабль",
        AlienPhraseCategory.Lore => "предания",
        _ => "прочее",
    };

    private static string DirectionName(AlienScriptDirection direction) => direction switch
    {
        AlienScriptDirection.LeftToRight => "слева направо",
        AlienScriptDirection.RightToLeft => "справа налево",
        AlienScriptDirection.VerticalTopDown => "вертикально",
        _ => "неизвестно",
    };

    private static string PartOfSpeechName(AlienWordClass wordClass) => wordClass switch
    {
        AlienWordClass.Noun => "существительное",
        AlienWordClass.Verb => "глагол",
        AlienWordClass.Adjective => "прилагательное",
        AlienWordClass.Adverb => "наречие",
        AlienWordClass.Particle => "частица",
        _ => "слово",
    };
}
