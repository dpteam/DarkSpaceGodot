using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Input;
using DarkSpace.Core.PlayerEditor;
using DarkSpace.Core.Utils;
using DarkSpace.Gameplay;
using DarkSpace.UI.Gameplay;
using DarkSpace.UI.Input;
using DarkSpace.UI.Overlays;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.UI.Menus;

/// <summary>
/// Модальная PS1-панель «Редактор пилота» главного меню: слева прокручиваемый список
/// формы/цветов/косметики/одежды/пресетов, справа — живое 3D-превью колобка (орбитальная камера,
/// зум, авто-вращение) на базе <see cref="SubViewport"/> и процедурной модели
/// <c>PilotAvatar3D</c>.
/// </summary>
/// <remarks>
/// <para>
/// Интерфейс рисуется процедурно в <c>_Draw</c> шрифтом <see cref="ThemeDB.FallbackFont"/>
/// в палитре <see cref="PsxMenuTheme"/> на 640×480, без внешних ассетов. 3D-сцена собирается
/// в <see cref="PlayerEditorPreview3D"/> (свой мир, тёмный космос, подиум, три источника света,
/// low-poly модель из примитивов); состояние камеры — чистое <see cref="PilotPreviewCamera"/>.
/// </para>
/// <para>
/// Клавиатуру и геймпад (навигация, изменение значений, применить, назад) маршрутизирует хост —
/// <c>MainMenu</c>; мышь (выбор строки, стрелки значения, колесо над списком, кнопки «Сохранить»/
/// «Сбросить»/«Закрыть», правый клик) и 3D-камера (перетаскивание и колесо над превью, <c>Q</c>/<c>E</c>,
/// <c>R</c>, правый стик/Y на геймпаде) обрабатываются самой панелью. Открытие/закрытие идёт через
/// <see cref="UiPortalTransition"/>.
/// </para>
/// </remarks>
public partial class PlayerEditorPanel : Control, IUiHandTarget
{
    /// <summary>Пользователь запросил закрыть панель (кнопка мышью, правый клик).</summary>
    [Signal]
    public delegate void CloseRequestedEventHandler();

    private const float PanelMargin = 14f;
    private const float BorderWidth = 2f;
    private const float InnerBorderInset = 4f;
    private const float HeaderPaddingX = 14f;
    private const float ContentTopOffset = 62f;
    private const float ContentBottomInset = 42f;
    private const float FooterLineFromBottom = 36f;
    private const float FooterLine1BaselineFromBottom = 21f;
    private const float FooterLine2BaselineFromBottom = 8f;
    private const float LeftDividerOffset = 326f;
    private const float ColumnGap = 10f;
    private const float SectionHeight = 16f;
    private const float RowHeight = 15f;
    private const float SectionGap = 4f;
    private const float ValueZoneOffset = 126f;
    private const float ValueArrowZone = 16f;
    private const float ScrollBarWidth = 2f;
    private const float ScrollBarInset = 6f;
    private const float ScrollBarMinThumb = 12f;
    private const float ScrollStepPx = 18f;
    private const float PreviewHeight = 236f;
    private const float ColorPreviewHeight = 188f;
    private const float ColorStudioGap = 6f;
    private const float AutoRotateToggleWidth = 134f;
    private const float AutoRotateToggleHeight = 19f;
    private const float AutoRotateToggleInset = 12f;
    private const float SwatchCell = 11f;
    private const float SwatchWidth = 10f;
    private const float SwatchHeight = 13f;
    private const float ColorSliderTop = 33f;
    private const float ColorSliderRowHeight = 15f;
    private const float HexFieldTop = 82f;
    private const float HexFieldHeight = 18f;
    private const float HexFieldWidth = 112f;
    private const int HexLength = 6;
    private const int RgbChannelStep = 8;
    private const float HexErrorSeconds = 1.6f;
    private const float PreviewTopGap = 2f;
    private const float PreviewInfoGap = 15f;
    private const float PreviewDescLineHeight = 11f;
    private const float PreviewSelectedTopGap = 44f;
    private const float ButtonHeight = 20f;
    private const float ButtonGap = 4f;
    private const float CloseButtonWidth = 90f;
    private const float CloseButtonTopGap = 8f;
    private const float StatusFlashSeconds = 2.2f;
    private const float ClickDragThresholdPx = 5f;
    private const float GamepadStickDeadzone = 0.22f;

    private const int HeaderTitleFont = 18;
    private const int HeaderSubtitleFont = 10;
    private const int HeaderStatusFont = 10;
    private const int SectionFont = 10;
    private const int RowFont = 11;
    private const int HintsFont = 10;
    private const int PreviewPresetFont = 12;
    private const int PreviewDescFont = 10;
    private const int PreviewValueFont = 11;
    private const int SmallLabelFont = 10;
    private const int ButtonFont = 10;

    private static readonly Color BackdropColor = new(0f, 0f, 0f, 0.78f);
    private static readonly Color PanelBackground = new(0.015f, 0.02f, 0.035f, 0.97f);
    private static readonly Color InnerBorderColor = new(0f, 0.9f, 0.9f, 0.3f);
    private static readonly Color HeaderLineColor = new(0.49f, 0.99f, 0f, 0.55f);
    private static readonly Color FooterLineColor = new(0.49f, 0.99f, 0f, 0.3f);
    private static readonly Color DividerColor = new(0f, 0.9f, 0.9f, 0.25f);
    private static readonly Color Yellow = new(1f, 0.82f, 0.28f);
    private static readonly Color ErrorColor = new(1f, 0.42f, 0.36f);
    private static readonly Color SelectedRowBackground = new(0f, 0.9f, 0.9f, 0.2f);
    private static readonly Color HoverRowBackground = new(0f, 0.9f, 0.9f, 0.08f);
    private static readonly Color SelectedRowText = new(0.85f, 0.97f, 1f);
    private static readonly Color ButtonBackground = new(0.03f, 0.05f, 0.08f, 0.9f);
    private static readonly Color ButtonHoverBackground = new(0.05f, 0.12f, 0.16f, 0.95f);
    private static readonly Color PreviewBackground = new(0.02f, 0.028f, 0.05f, 1f);
    private static readonly Color PreviewBorder = new(0f, 0.9f, 0.9f, 0.35f);
    private static readonly Color CameraHintColor = new(0f, 0.9f, 0.9f, 0.72f);
    private static readonly Color ToggleOnBackground = new(0.03f, 0.08f, 0.05f, 0.92f);
    private static readonly Color ToggleOffBackground = new(0.03f, 0.04f, 0.07f, 0.92f);
    private static readonly Color ToggleOffColor = new(0.62f, 0.70f, 0.78f, 0.95f);

    private readonly record struct RowLayout(PilotEditorParameter? Parameter, int ParameterIndex, string Header, float Top, float Height);

    private readonly PilotPreviewCamera _previewCamera = new();
    private readonly PilotAppearance _previewAppearance = PilotPresetCatalog.Create(PilotPresetId.Pilot);
    private PilotAppearance _appearance = PilotPresetCatalog.Create(PilotPresetId.Pilot);
    private PlayerEditorPreview3D? _preview;
    private PlayerEditorPanelOverlay? _toggleOverlay;
    private bool _hoverAutoRotate;
    private bool _previewAppearanceValid;
    private string _previewSecretsSignature = string.Empty;
    private bool _open;
    private int _selectedIndex;
    private float _scrollPx;
    private float _maxScrollPx;
    private int _hoverRow = -1;
    private int _hoverButton;
    private int _randomCounter;
    private float _time;
    private string _statusText = string.Empty;
    private Color _statusColor = PsxMenuTheme.Green;
    private float _statusLeft;
    private MouseButton _orbitButton = MouseButton.None;
    private Vector2 _orbitLastPointer;
    private float _orbitTravel;
    private bool _cameraLeftHeld;
    private bool _cameraRightHeld;
    private bool _padAutoRotateHeld;
    private bool _hexEditing;
    private string _hexBuffer = string.Empty;
    private string _hexOriginalHex = string.Empty;
    private bool _hexOriginalCustom;
    private PilotColorSlot _hexSlot;
    private float _hexErrorLeft;
    private int _rgbMode = -1;
    private bool _padRgbHeld;
    private int _dragSlider = -1;
    private int _hoverSwatch = -1;
    private int _hoverStudio;

    /// <summary>
    /// Открыта ли панель логически (сразу после <c>Open</c>; во время портального
    /// закрытия <c>Visible</c> ещё может оставаться true до пика).
    /// </summary>
    public bool IsOpen => _open;

    /// <summary>Индекс выбранной строки в <see cref="PilotEditorCatalog.AllParameters"/>.</summary>
    public int SelectedIndex => _selectedIndex;

    /// <summary>Поставщик мирового сида для строки «Случайный образ»; по умолчанию — <see cref="GameContext"/>.</summary>
    public Func<ulong> WorldSeedProvider { get; set; } = () => GameContext.GetOrCreate().WorldSeed;

    /// <summary>Текущий yaw орбитальной камеры 3D-превью (радианы, <c>[-π, π)</c>).</summary>
    public float PreviewYaw => _previewCamera.Yaw;

    /// <summary>Текущий наклон орбитальной камеры 3D-превью (радианы).</summary>
    public float PreviewPitch => _previewCamera.Pitch;

    /// <summary>Текущая дистанция камеры 3D-превью до цели.</summary>
    public float PreviewDistance => _previewCamera.Distance;

    /// <summary>
    /// Включено ли авто-вращение 3D-превью. Единое состояние для видимого тумблера в превью
    /// (клик мышью/тачем), клавиш <c>T</c>/<c>R</c>, геймпад-кнопок <c>Y</c>/<c>L3</c> и
    /// <see cref="TogglePreviewAutoRotate"/>; по умолчанию включено.
    /// </summary>
    public bool PreviewAutoRotate => _previewCamera.AutoRotate;

    /// <summary>Построена ли 3D-сцена превью (создаётся лениво при первом открытии панели).</summary>
    public bool PreviewBuilt => _preview is not null;

    /// <summary>Идёт ли сейчас ввод HEX-цвета в поле выбранного цветового компонента.</summary>
    public bool IsEditingHex => _hexEditing;

    /// <summary>Текущая строка, введённая в HEX-поле (6 цифр без <c>#</c>), либо пустая строка.</summary>
    public string HexInputText => _hexEditing ? _hexBuffer : string.Empty;

    /// <summary>Цветовой слот выбранной строки списка либо <see langword="null"/> для нецветовых строк.</summary>
    public PilotColorSlot? SelectedColorSlot
        => PilotEditorCatalog.TryGetColorSlot(SelectedParameter(), out PilotColorSlot slot) ? slot : null;

    /// <summary>Активный RGB-канал геймпад-режима (0 — R, 1 — G, 2 — B) либо −1, если выключен.</summary>
    public int RgbChannelMode => _rgbMode;

    /// <summary>
    /// Начинает ввод HEX-цвета для выбранной цветовой строки (если она выбрана).
    /// </summary>
    /// <returns><see langword="true"/>, если выбран цветовой компонент и ввод начат.</returns>
    public bool BeginHexEdit()
    {
        if (!_open || !PilotEditorCatalog.TryGetColorSlot(SelectedParameter(), out PilotColorSlot slot))
        {
            return false;
        }

        if (_hexEditing)
        {
            return true;
        }

        _rgbMode = -1;
        _dragSlider = -1;
        _hexEditing = true;
        _hexSlot = slot;
        _hexOriginalHex = _appearance.GetColorHex(slot);
        _hexOriginalCustom = _appearance.IsCustomColor(slot);
        _hexBuffer = _hexOriginalHex.TrimStart('#');
        _hexErrorLeft = 0f;
        _cameraLeftHeld = false;
        _cameraRightHeld = false;
        QueueRedrawAll();
        return true;
    }

    /// <summary>Отменяет ввод HEX и возвращает исходный цвет выбранного компонента.</summary>
    public void CancelHexEdit()
    {
        if (!_hexEditing)
        {
            return;
        }

        _hexEditing = false;
        _hexBuffer = string.Empty;
        if (PilotColorValue.TryParse(_hexOriginalHex, out PilotColorValue original))
        {
            bool custom = _hexOriginalCustom || PilotPaletteCatalog.FindByHex(_hexOriginalHex) is null;
            _appearance.SetColor(_hexSlot, original.WithCustom(custom));
        }

        ApplyAppearanceToStore();
        SyncPreviewAppearance();
        QueueRedrawAll();
    }

    /// <summary>
    /// Завершает ввод HEX: корректные 6 цифр применяются как «свой цвет», битые — отменяются
    /// с сообщением «НЕВЕРНЫЙ HEX».
    /// </summary>
    /// <returns><see langword="true"/>, если введён корректный цвет и он применён.</returns>
    public bool CommitHexEdit()
    {
        if (!_hexEditing)
        {
            return false;
        }

        string digits = _hexBuffer.Trim();
        if (digits.Length != HexLength
            || !PilotPaletteCatalog.TryParseHex(digits, out byte r, out byte g, out byte b))
        {
            CancelHexEdit();
            _hexErrorLeft = HexErrorSeconds;
            ShowStatus("НЕВЕРНЫЙ HEX", ErrorColor);
            return false;
        }

        _hexEditing = false;
        _hexBuffer = string.Empty;
        _appearance.SetColor(_hexSlot, new PilotColorValue(r, g, b, true));
        ApplyAppearanceToStore();
        SyncPreviewAppearance();
        _rgbMode = -1;
        QueueRedrawAll();
        return true;
    }

    /// <summary>
    /// Применяет произвольный HEX-цвет к выбранному цветовому компоненту (например, из кнопки
    /// «Свой цвет» или автоматической проверки). Битая строка отклоняется.
    /// </summary>
    /// <param name="hex">Цвет <c>#RRGGBB</c> или <c>RRGGBB</c>.</param>
    /// <param name="custom">Пометить ли цвет как «свой» (по умолчанию да).</param>
    /// <returns><see langword="true"/>, если цвет изменился.</returns>
    public bool ApplySelectedColorHex(string? hex, bool custom = true)
    {
        if (!PilotEditorCatalog.TryGetColorSlot(SelectedParameter(), out PilotColorSlot slot)
            || !PilotColorValue.TryParse(hex, out PilotColorValue parsed, custom))
        {
            return false;
        }

        return ApplyColor(slot, parsed);
    }

    /// <summary>
    /// Применяет произвольный RGB-цвет к выбранному цветовому компоненту.
    /// </summary>
    /// <param name="color">Новый цвет (RGB 0..255 и признак «свой цвет»).</param>
    /// <returns><see langword="true"/>, если цвет изменился.</returns>
    public bool ApplySelectedColor(PilotColorValue color)
        => PilotEditorCatalog.TryGetColorSlot(SelectedParameter(), out PilotColorSlot slot) && ApplyColor(slot, color);

    /// <summary>Поворачивает камеру 3D-превью на заданный шаг (цель сглаживается в <c>_Process</c>).</summary>
    /// <param name="deltaYaw">Приращение yaw в радианах.</param>
    /// <param name="deltaPitch">Приращение наклона в радианах.</param>
    public void PreviewOrbitBy(float deltaYaw, float deltaPitch)
    {
        _previewCamera.OrbitBy(deltaYaw, deltaPitch);
        UpdatePreviewCamera();
    }

    /// <summary>Приближает (положительный шаг) или отдаляет (отрицательный) камеру 3D-превью.</summary>
    /// <param name="steps">Число шагов зума (как у колеса мыши).</param>
    public void PreviewZoomBy(float steps)
    {
        _previewCamera.ZoomBy(steps);
        UpdatePreviewCamera();
    }

    /// <summary>
    /// Переключает авто-вращение 3D-превью (тот же тумблер, что <c>T</c>/<c>R</c>/клик/Y/L3)
    /// и возвращает новое состояние. Ракурс, наклон и зум не сбрасываются; при выключении
    /// колобок плавно останавливается на текущем угле.
    /// </summary>
    /// <returns><see langword="true"/>, если авто-вращение включено.</returns>
    public bool TogglePreviewAutoRotate()
    {
        bool enabled = _previewCamera.ToggleAutoRotate();
        AudioDirector.PlayUi(UiCue.Click, -4f);
        QueueRedrawAll();
        return enabled;
    }

    /// <summary>Возвращает камеру 3D-превью к ракурсу 3/4 спереди (углы и дистанция по умолчанию).</summary>
    public void PreviewResetCamera()
    {
        _previewCamera.Reset();
        UpdatePreviewCamera();
    }

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        PlayerProfileStore.EnsureLoaded();
        _appearance = PlayerProfileStore.Current.Clone();
        _appearance.Normalize();
    }

    /// <summary>Открывает панель с портальным переходом, подтягивая профиль из <see cref="PlayerProfileStore"/>.</summary>
    public void Open()
    {
        PlayerProfileStore.EnsureLoaded();
        _appearance = PlayerProfileStore.Current.Clone();
        _appearance.Normalize();
        _selectedIndex = 0;
        _scrollPx = 0f;
        _hoverRow = -1;
        _hoverButton = 0;
        _statusLeft = 0f;
        ResetColorInteraction();
        ResetPreviewInteraction();
        _previewCamera.Reset();
        _open = true;
        EnsurePreview();
        SyncPreviewAppearance(force: true);
        UpdatePreviewCamera();
        QueueRedrawAll();
        UiPortalTransition.Run(this, () =>
        {
            if (!_open)
            {
                return;
            }

            Visible = true;
            EnsurePreview();
            UpdatePreviewBounds();
            SyncPreviewAppearance(force: true);
            UpdatePreviewCamera();
            _preview?.SetActive(true);
            EnsureSelectionVisible();
            QueueRedrawAll();
        });
    }

    /// <summary>Закрывает панель с портальным переходом, сбрасывая отложенную запись профиля на диск.</summary>
    public void Close()
    {
        if (!_open)
        {
            if (Visible)
            {
                Visible = false;
                _preview?.SetActive(false);
                UiPortalTransition.ReleaseFocusInside(this);
            }

            return;
        }

        if (_hexEditing)
        {
            CommitHexEdit();
        }

        _open = false;
        ResetColorInteraction();
        ResetPreviewInteraction();
        PlayerProfileStore.SaveNowIfDirty();
        UiPortalTransition.ReleaseFocusInside(this);
        UiPortalTransition.Run(this, () =>
        {
            if (_open)
            {
                return;
            }

            Visible = false;
            _preview?.SetActive(false);
            UiPortalTransition.ReleaseFocusInside(this);
            QueueRedrawAll();
        });
    }

    /// <summary>Перемещает выбор по списку параметров (с закольцовыванием) и прокручивает к строке.</summary>
    /// <param name="delta">Шаг выбора: −1 вверх, +1 вниз.</param>
    public void MoveSelection(int delta)
    {
        int count = PilotEditorCatalog.AllParameters.Count;
        if (count == 0 || delta == 0 || _hexEditing)
        {
            return;
        }

        _rgbMode = -1;
        _dragSlider = -1;
        _selectedIndex = ((_selectedIndex + delta) % count + count) % count;
        EnsureSelectionVisible();
        QueueRedrawAll();
    }

    /// <summary>Изменяет значение выбранного параметра на шаг (влево/вправо, LB/RB).</summary>
    /// <param name="direction">Направление: −1 назад/меньше, +1 вперёд/больше.</param>
    /// <returns><see langword="true"/>, если значение изменилось.</returns>
    public bool AdjustValue(int direction)
    {
        if (_hexEditing)
        {
            return false;
        }

        PilotEditorParameter parameter = SelectedParameter();
        if (SecretCosmeticsEditor.TryGetSlot(parameter, out SecretCosmeticSlot secretSlot))
        {
            string next = PlayerProfileStore.Secrets.NextWornKey(secretSlot, direction);
            bool changedSecret = PlayerProfileStore.SetSecretWorn(secretSlot, next);
            if (changedSecret)
            {
                SyncPreviewAppearance(force: true);
                ShowStatus(next.Length == 0 ? "НАХОДКА СНЯТА" : "НАДЕТО: " + SecretCosmeticsCatalog.TitleOf(next).ToUpperInvariant(), PsxMenuTheme.Cyan);
            }

            QueueRedrawAll();
            return changedSecret;
        }

        if (SecretCosmeticsEditor.IsSecretParameter(parameter))
        {
            // Строка «Коллекция находок» — только индикатор прогресса, менять нечего.
            return false;
        }

        bool changed;
        if (_rgbMode >= 0 && PilotEditorCatalog.TryGetColorSlot(parameter, out PilotColorSlot slot))
        {
            int channel = Math.Clamp(_rgbMode, 0, 2);
            PilotColorValue current = _appearance.GetColor(slot);
            int currentValue = current.GetChannel(channel);
            int nextValue = Math.Clamp(currentValue + (direction * RgbChannelStep), 0, 255);
            if (nextValue == currentValue)
            {
                return false;
            }

            _appearance.SetColor(slot, current.WithChannel(channel, nextValue, isCustom: true));
            changed = true;
        }
        else
        {
            changed = PilotEditorCatalog.Adjust(_appearance, parameter, direction);
        }

        if (changed)
        {
            ApplyAppearanceToStore();
            SyncPreviewAppearance();
        }

        QueueRedrawAll();
        return changed;
    }

    /// <summary>
    /// Действие Enter/Space/A для выбранной строки: применить пресет/следующее значение или
    /// сгенерировать детерминированный случайный образ по сиду мира.
    /// </summary>
    /// <returns><see langword="true"/>, если внешность изменилась.</returns>
    public bool ActivateSelected()
    {
        PilotEditorParameter parameter = SelectedParameter();
        if (PilotEditorCatalog.TryGetColorSlot(parameter, out _))
        {
            // Enter/A на цветовой строке: начать ввод HEX; повторное нажатие во время ввода — применить.
            if (_hexEditing)
            {
                return CommitHexEdit();
            }

            BeginHexEdit();
            return false;
        }

        if (_hexEditing)
        {
            return false;
        }

        if (SecretCosmeticsEditor.IsSecretParameter(parameter))
        {
            // Enter/A на строке находки: надеть следующий найденный предмет (или снять).
            return AdjustValue(1);
        }

        ulong seed = SeedHelper.Combine(WorldSeedProvider(), "player-editor-random", (ulong)_randomCounter++);
        bool changed = PilotEditorCatalog.Activate(_appearance, parameter, seed);
        if (changed)
        {
            ApplyAppearanceToStore();
            SyncPreviewAppearance();
            if (parameter == PilotEditorParameter.RandomPreset)
            {
                ShowStatus("СЛУЧАЙНЫЙ ОБРАЗ", PsxMenuTheme.Cyan);
            }
        }
        else if (parameter == PilotEditorParameter.RandomPreset)
        {
            ShowStatus("СЛУЧАЙНЫЙ ОБРАЗ", PsxMenuTheme.Cyan);
        }

        QueueRedrawAll();
        return changed;
    }

    /// <summary>Прокручивает левый список на заданное число шагов (отрицательное — вверх).</summary>
    /// <param name="steps">Число шагов прокрутки (шаг — 18 px).</param>
    public void ScrollBy(int steps)
    {
        if (steps == 0)
        {
            return;
        }

        float max = ComputeMaxScroll();
        float next = Math.Clamp(_scrollPx + (steps * ScrollStepPx), 0f, max);
        if (MathF.Abs(next - _scrollPx) < 0.01f)
        {
            return;
        }

        _scrollPx = next;
        QueueRedrawAll();
    }

    /// <summary>Немедленно сохраняет текущую внешность в профиль (кнопка «Сохранить»).</summary>
    /// <returns><see langword="true"/>, если запись на диск удалась.</returns>
    public bool SaveNow()
    {
        _appearance.Normalize();
        PlayerProfileStore.Replace(_appearance);
        bool saved = PlayerProfileStore.SaveNow();
        if (saved)
        {
            ShowStatus("ПРОФИЛЬ СОХРАНЁН", PsxMenuTheme.Green);
        }
        else
        {
            ShowStatus("ОШИБКА ЗАПИСИ", ErrorColor);
        }

        QueueRedrawAll();
        return saved;
    }

    /// <summary>Сбрасывает редактируемую внешность к пресету «Пилот» (кнопка «Сбросить»).</summary>
    public void ResetToDefault()
    {
        ResetColorInteraction();
        _appearance = PilotPresetCatalog.Create(PilotPresetId.Pilot);
        PlayerProfileStore.Replace(_appearance);
        SyncPreviewAppearance();
        ShowStatus("СБРОШЕНО К ПИЛОТУ", Yellow);
        QueueRedrawAll();
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        _time += (float)delta;
        if (_statusLeft > 0f)
        {
            _statusLeft = MathF.Max(0f, _statusLeft - (float)delta);
        }

        if (_hexErrorLeft > 0f)
        {
            _hexErrorLeft = MathF.Max(0f, _hexErrorLeft - (float)delta);
        }

        if (_open && Visible)
        {
            PlayerProfileStore.Tick(delta);
            float dt = (float)delta;
            UpdateColorGamepadInput();
            UpdatePreviewCameraInput(dt);
            UpdatePreviewBounds();
            SyncPreviewAppearance();
            _preview?.SetActive(true);
            _preview?.Advance(_time);
            _preview?.UpdateCamera(_previewCamera);
            QueueRedrawAll();
        }
        else
        {
            _preview?.SetActive(false);
        }
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (!_open || !Visible)
        {
            return;
        }

        if (@event is not InputEventKey key)
        {
            return;
        }

        if (_hexEditing)
        {
            HandleHexEditKey(key);
            return;
        }

        Key code = key.PhysicalKeycode is Key.Q or Key.E or Key.R or Key.T ? key.PhysicalKeycode : key.Keycode;
        switch (code)
        {
            case Key.Q:
                _cameraLeftHeld = key.Pressed;
                GetViewport()?.SetInputAsHandled();
                break;
            case Key.E:
                _cameraRightHeld = key.Pressed;
                GetViewport()?.SetInputAsHandled();
                break;
            case Key.R:
            case Key.T:
                // R (как раньше) и T — одна и та же кнопка-тумблер авто-вращения, без двух состояний.
                if (key.Pressed && !key.Echo)
                {
                    TogglePreviewAutoRotate();
                }

                GetViewport()?.SetInputAsHandled();
                break;
        }
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        PlayerProfileStore.SaveNowIfDirty();
        base._ExitTree();
    }

    /// <inheritdoc />
    public override void _GuiInput(InputEvent @event)
    {
        if (!_open || !Visible)
        {
            return;
        }

        if (@event is InputEventMouseMotion motion)
        {
            if (_dragSlider >= 0)
            {
                SetSliderChannelFromMouse(motion.Position, _dragSlider);
                AcceptEvent();
                return;
            }

            if (_orbitButton != MouseButton.None)
            {
                HandleOrbitDrag(motion);
                return;
            }

            UpdateHover(motion.Position);
            return;
        }

        if (@event is not InputEventMouseButton mouse)
        {
            return;
        }

        if (!mouse.Pressed)
        {
            HandleMouseRelease(mouse);
            return;
        }

        Vector2 position = mouse.Position;
        Rect2 panel = GetPanelRect();
        bool overPreview = GetPreviewRect(panel).HasPoint(position);
        bool overStudio = IsColorParameterSelected() && GetColorStudioRect(panel).HasPoint(position);

        if (mouse.ButtonIndex == MouseButton.Right)
        {
            AcceptEvent();
            if (overPreview)
            {
                // Правый клик по превью без перетаскивания закрывает панель (на отпускании);
                // перетаскивание правой кнопкой вращает камеру, как и левой.
                BeginOrbitDrag(mouse.ButtonIndex, position);
            }
            else
            {
                EmitSignal(SignalName.CloseRequested);
            }

            return;
        }

        if (mouse.ButtonIndex == MouseButton.WheelUp || mouse.ButtonIndex == MouseButton.WheelDown)
        {
            AcceptEvent();
            if (overPreview)
            {
                _previewCamera.ZoomBy(mouse.ButtonIndex == MouseButton.WheelUp ? 1f : -1f);
                UpdatePreviewCamera();
            }
            else if (!overStudio)
            {
                ScrollBy(mouse.ButtonIndex == MouseButton.WheelUp ? -1 : 1);
            }

            return;
        }

        if (mouse.ButtonIndex != MouseButton.Left)
        {
            return;
        }

        if (overPreview)
        {
            AcceptEvent();
            if (GetAutoRotateToggleRect(panel).HasPoint(position))
            {
                // Клик по видимому тумблеру в углу превью: не начинаем орбиту, только переключаем вращение.
                if (_hexEditing)
                {
                    CommitHexEdit();
                }

                TogglePreviewAutoRotate();
                return;
            }

            if (_hexEditing)
            {
                CommitHexEdit();
            }

            BeginOrbitDrag(MouseButton.Left, position);
            return;
        }

        if (overStudio)
        {
            AcceptEvent();
            HandleColorStudioClick(panel, position);
            return;
        }

        if (_hexEditing)
        {
            CommitHexEdit();
        }

        if (GetCloseButtonRect(panel).HasPoint(position))
        {
            AcceptEvent();
            EmitSignal(SignalName.CloseRequested);
            return;
        }

        if (GetSaveButtonRect(panel).HasPoint(position))
        {
            AcceptEvent();
            AudioDirector.PlayUi(SaveNow() ? UiCue.Confirm : UiCue.Denied);
            return;
        }

        if (GetResetButtonRect(panel).HasPoint(position))
        {
            AcceptEvent();
            ResetToDefault();
            AudioDirector.PlayUi(UiCue.Click);
            return;
        }

        int rowIndex = FindRowAt(position);
        if (rowIndex < 0)
        {
            return;
        }

        AcceptEvent();
        bool selectionChanged = _selectedIndex != rowIndex;
        _selectedIndex = rowIndex;
        if (selectionChanged)
        {
            _rgbMode = -1;
            _dragSlider = -1;
        }

        PilotEditorParameter parameter = SelectedParameter();
        if (PilotEditorCatalog.TryGetColorSlot(parameter, out _) && _rgbMode >= 0)
        {
            _rgbMode = -1;
        }
        float listX = panel.Position.X + HeaderPaddingX;
        if (parameter == PilotEditorParameter.RandomPreset)
        {
            if (position.X >= listX + ValueZoneOffset)
            {
                ActivateWithFeedback();
            }
            else if (selectionChanged)
            {
                AudioDirector.PlayUi(UiCue.Hover, -6f);
            }
        }
        else if (position.X >= listX + ValueZoneOffset)
        {
            bool decrement = position.X <= listX + ValueZoneOffset + ValueArrowZone;
            AdjustWithFeedback(decrement ? -1 : 1);
        }
        else if (selectionChanged)
        {
            AudioDirector.PlayUi(UiCue.Hover, -6f);
        }

        EnsureSelectionVisible();
        QueueRedrawAll();
    }

    private void BeginOrbitDrag(MouseButton button, Vector2 position)
    {
        _orbitButton = button;
        _orbitLastPointer = position;
        _orbitTravel = 0f;
        _hoverRow = -1;
        _hoverButton = 0;
        _hoverAutoRotate = false;
    }

    private void HandleOrbitDrag(InputEventMouseMotion motion)
    {
        Vector2 delta = motion.Position - _orbitLastPointer;
        if (delta.LengthSquared() < 0.000001f)
        {
            delta = motion.Relative;
        }

        _orbitLastPointer = motion.Position;
        float travel = delta.Length();
        if (travel <= 0.0001f)
        {
            AcceptEvent();
            return;
        }

        _orbitTravel += travel;
        // «Хватаем» модель: движение мыши вправо вращает камеру влево (модель как будто поворачивается вправо),
        // движение вниз поднимает камеру (виден верх).
        _previewCamera.OrbitBy(-delta.X * PilotPreviewCamera.DragSensitivity, delta.Y * PilotPreviewCamera.DragSensitivity);
        UpdatePreviewCamera();
        AcceptEvent();
    }

    private void HandleMouseRelease(InputEventMouseButton mouse)
    {
        if (mouse.ButtonIndex == MouseButton.Left && _dragSlider >= 0)
        {
            _dragSlider = -1;
            AcceptEvent();
            QueueRedrawAll();
            return;
        }

        if (_orbitButton == MouseButton.None || mouse.ButtonIndex != _orbitButton)
        {
            return;
        }

        bool closeAfterRightClick = _orbitButton == MouseButton.Right && _orbitTravel < ClickDragThresholdPx;
        _orbitButton = MouseButton.None;
        _orbitTravel = 0f;
        AcceptEvent();
        if (closeAfterRightClick)
        {
            EmitSignal(SignalName.CloseRequested);
        }
    }

    private void UpdatePreviewCameraInput(float deltaSeconds)
    {
        float stickX = Godot.Input.GetJoyAxis(0, JoyAxis.RightX);
        float stickY = Godot.Input.GetJoyAxis(0, JoyAxis.RightY);
        if (MathF.Abs(stickX) < GamepadStickDeadzone)
        {
            stickX = 0f;
        }

        if (MathF.Abs(stickY) < GamepadStickDeadzone)
        {
            stickY = 0f;
        }

        if (stickX != 0f || stickY != 0f)
        {
            _previewCamera.RotateInput(stickX, -stickY, deltaSeconds);
        }

        // Y — прежняя кнопка авто-вращения; L3 (нажатие левого стика) — свободная кнопка-дублёр для того же тумблера.
        bool padAuto = Godot.Input.IsJoyButtonPressed(0, JoyButton.Y)
            || Godot.Input.IsJoyButtonPressed(0, JoyButton.LeftStick);
        if (padAuto && !_padAutoRotateHeld)
        {
            TogglePreviewAutoRotate();
        }

        _padAutoRotateHeld = padAuto;

        if (_cameraLeftHeld)
        {
            _previewCamera.RotateInput(-1f, 0f, deltaSeconds);
        }

        if (_cameraRightHeld)
        {
            _previewCamera.RotateInput(1f, 0f, deltaSeconds);
        }

        bool manual = _orbitButton != MouseButton.None
            || _cameraLeftHeld
            || _cameraRightHeld
            || stickX != 0f
            || stickY != 0f;
        _previewCamera.Advance(deltaSeconds, manual);
    }

    private void ResetPreviewInteraction()
    {
        _orbitButton = MouseButton.None;
        _orbitTravel = 0f;
        _cameraLeftHeld = false;
        _cameraRightHeld = false;
        _padAutoRotateHeld = false;
        _hoverAutoRotate = false;
    }

    private void ResetColorInteraction()
    {
        _hexEditing = false;
        _hexBuffer = string.Empty;
        _hexErrorLeft = 0f;
        _rgbMode = -1;
        _padRgbHeld = false;
        _dragSlider = -1;
        _hoverSwatch = -1;
        _hoverStudio = 0;
    }

    // ------------------------------------------------------------------ Цветовой редактор и HEX-ввод

    private void HandleHexEditKey(InputEventKey key)
    {
        if (!key.Pressed || !_hexEditing)
        {
            return;
        }

        if (IsKey(key, Key.Escape))
        {
            CancelHexEdit();
            // Esc в MainMenu привязан и к UiBack, и к UiPause: гасим оба, чтобы отмена ввода не закрыла панель.
            Controls.RequireRelease(InputAction.UiBack);
            Controls.RequireRelease(InputAction.UiPause);
            GetViewport()?.SetInputAsHandled();
            return;
        }

        if (IsKey(key, Key.Enter) || IsKey(key, Key.KpEnter) || IsKey(key, Key.Space))
        {
            CommitHexEdit();
            Controls.RequireRelease(InputAction.UiConfirm);
            GetViewport()?.SetInputAsHandled();
            return;
        }

        if (IsKey(key, Key.Backspace))
        {
            if (_hexBuffer.Length > 0)
            {
                _hexBuffer = _hexBuffer[..^1];
                UpdateHexPreviewFromBuffer();
            }

            QueueRedrawAll();
            GetViewport()?.SetInputAsHandled();
            return;
        }

        if (key.CtrlPressed && IsKey(key, Key.V))
        {
            string clipboard = DisplayServer.ClipboardGet() ?? string.Empty;
            string filtered = FilterHexDigits(clipboard, HexLength);
            if (filtered.Length > 0)
            {
                _hexBuffer = filtered;
                UpdateHexPreviewFromBuffer();
                QueueRedrawAll();
            }

            GetViewport()?.SetInputAsHandled();
            return;
        }

        char hexChar = HexCharFor(key);
        if (hexChar == '\0')
        {
            return;
        }

        if (_hexBuffer.Length < HexLength)
        {
            _hexBuffer += hexChar;
            UpdateHexPreviewFromBuffer();
            QueueRedrawAll();
        }

        GetViewport()?.SetInputAsHandled();
    }

    private void UpdateHexPreviewFromBuffer()
    {
        _hexErrorLeft = 0f;
        if (_hexBuffer.Length != HexLength || !PilotEditorCatalog.TryGetColorSlot(SelectedParameter(), out _))
        {
            return;
        }

        if (!PilotPaletteCatalog.TryParseHex(_hexBuffer, out byte r, out byte g, out byte b))
        {
            _hexErrorLeft = HexErrorSeconds;
            return;
        }

        if (!_appearance.SetColorHex(_hexSlot, PilotPaletteCatalog.ToHex(r, g, b), isCustom: true))
        {
            return;
        }

        ApplyAppearanceToStore();
        SyncPreviewAppearance();
    }

    private static bool IsKey(InputEventKey key, Key code)
        => key.Keycode == code || key.PhysicalKeycode == code;

    private static char HexCharFor(InputEventKey key)
    {
        char physical = HexCharForCode(key.PhysicalKeycode);
        return physical != '\0' ? physical : HexCharForCode(key.Keycode);
    }

    private static char HexCharForCode(Key code) => code switch
    {
        Key.Key0 or Key.Kp0 => '0',
        Key.Key1 or Key.Kp1 => '1',
        Key.Key2 or Key.Kp2 => '2',
        Key.Key3 or Key.Kp3 => '3',
        Key.Key4 or Key.Kp4 => '4',
        Key.Key5 or Key.Kp5 => '5',
        Key.Key6 or Key.Kp6 => '6',
        Key.Key7 or Key.Kp7 => '7',
        Key.Key8 or Key.Kp8 => '8',
        Key.Key9 or Key.Kp9 => '9',
        Key.A => 'A',
        Key.B => 'B',
        Key.C => 'C',
        Key.D => 'D',
        Key.E => 'E',
        Key.F => 'F',
        _ => '\0',
    };

    private static string FilterHexDigits(string text, int maxLength)
    {
        var builder = new System.Text.StringBuilder(maxLength);
        foreach (char ch in text)
        {
            if (builder.Length >= maxLength)
            {
                break;
            }

            if ((ch >= '0' && ch <= '9') || (ch >= 'a' && ch <= 'f') || (ch >= 'A' && ch <= 'F'))
            {
                builder.Append(char.ToUpperInvariant(ch));
            }
        }

        return builder.ToString();
    }

    private void UpdateColorGamepadInput()
    {
        bool held = Godot.Input.IsJoyButtonPressed(0, JoyButton.X);
        bool pressed = held && !_padRgbHeld;
        _padRgbHeld = held;
        if (!pressed || _hexEditing || !PilotEditorCatalog.TryGetColorSlot(SelectedParameter(), out _))
        {
            return;
        }

        _rgbMode = _rgbMode >= 2 ? -1 : _rgbMode + 1;
        string status = _rgbMode switch
        {
            0 => "КАНАЛ R",
            1 => "КАНАЛ G",
            2 => "КАНАЛ B",
            _ => "ПАЛИТРА",
        };
        ShowStatus(status, PsxMenuTheme.Cyan);
        QueueRedrawAll();
    }

    private bool ApplyColor(PilotColorSlot slot, PilotColorValue color)
    {
        PilotColorValue before = _appearance.GetColor(slot);
        bool sameHex = string.Equals(before.Hex, color.Hex, StringComparison.OrdinalIgnoreCase);
        bool custom = color.IsCustom || PilotPaletteCatalog.FindByHex(color.Hex) is null;
        if (sameHex && before.IsCustom == custom)
        {
            return false;
        }

        _appearance.SetColor(slot, color);
        _rgbMode = -1;
        ApplyAppearanceToStore();
        SyncPreviewAppearance();
        QueueRedrawAll();
        return true;
    }

    private void HandleColorStudioClick(Rect2 panel, Vector2 position)
    {
        if (!PilotEditorCatalog.TryGetColorSlot(SelectedParameter(), out _))
        {
            return;
        }

        if (GetCustomButtonRect(panel).HasPoint(position))
        {
            if (_hexEditing)
            {
                bool committed = CommitHexEdit();
                AudioDirector.PlayUi(committed ? UiCue.Confirm : UiCue.Denied, -4f);
            }
            else if (BeginHexEdit())
            {
                AudioDirector.PlayUi(UiCue.Click, -4f);
            }

            return;
        }

        if (GetHexFieldRect(panel).HasPoint(position))
        {
            if (!_hexEditing && BeginHexEdit())
            {
                AudioDirector.PlayUi(UiCue.Click, -4f);
            }

            return;
        }

        int swatchIndex = FindSwatchAt(panel, position);
        if (swatchIndex >= 0)
        {
            if (_hexEditing)
            {
                CancelHexEdit();
            }

            PilotColorSwatch swatch = PilotPaletteCatalog.Swatches[swatchIndex];
            if (PilotColorValue.TryParse(swatch.Hex, out PilotColorValue color, isCustom: false))
            {
                bool changed = ApplyColor(SelectedColorSlot!.Value, color);
                AudioDirector.PlayUi(changed ? UiCue.Click : UiCue.Hover, -4f);
            }

            return;
        }

        int slider = FindSliderAt(panel, position);
        if (slider >= 0)
        {
            if (_hexEditing)
            {
                CancelHexEdit();
            }

            _rgbMode = -1;
            _dragSlider = slider;
            SetSliderChannelFromMouse(position, slider);
            AudioDirector.PlayUi(UiCue.Click, -6f);
            return;
        }

        if (_hexEditing)
        {
            CommitHexEdit();
        }
    }

    private void SetSliderChannelFromMouse(Vector2 position, int channel)
    {
        if (!TryGetSelectedColorSlot(out PilotColorSlot slot))
        {
            return;
        }

        Rect2 track = GetSliderTrackRect(GetPanelRect(), channel);
        float t = Math.Clamp((position.X - track.Position.X) / MathF.Max(1f, track.Size.X), 0f, 1f);
        int value = (int)MathF.Round(t * 255f);
        PilotColorValue current = _appearance.GetColor(slot);
        if (current.GetChannel(channel) == value && current.IsCustom)
        {
            return;
        }

        _appearance.SetColor(slot, current.WithChannel(channel, value, isCustom: true));
        ApplyAppearanceToStore();
        SyncPreviewAppearance();
        QueueRedrawAll();
    }

    private bool TryGetSelectedColorSlot(out PilotColorSlot slot)
        => PilotEditorCatalog.TryGetColorSlot(SelectedParameter(), out slot);

    private bool IsColorParameterSelected()
        => PilotEditorCatalog.TryGetColorSlot(SelectedParameter(), out _);

    private int FindSwatchAt(Rect2 panel, Vector2 position)
    {
        if (!IsColorParameterSelected())
        {
            return -1;
        }

        Rect2 studio = GetColorStudioRect(panel);
        float relY = position.Y - (studio.Position.Y + 15f);
        if (relY < 0f || relY > SwatchHeight)
        {
            return -1;
        }

        float relX = position.X - studio.Position.X;
        if (relX < 0f)
        {
            return -1;
        }

        int index = (int)(relX / SwatchCell);
        if (index < 0 || index >= PilotPaletteCatalog.Swatches.Count)
        {
            return -1;
        }

        float cellX = relX - (index * SwatchCell);
        return cellX <= SwatchWidth ? index : -1;
    }

    private int FindSliderAt(Rect2 panel, Vector2 position)
    {
        if (!IsColorParameterSelected())
        {
            return -1;
        }

        Rect2 studio = GetColorStudioRect(panel);
        if (!studio.HasPoint(position))
        {
            return -1;
        }

        for (int channel = 0; channel < 3; channel++)
        {
            float top = studio.Position.Y + ColorSliderTop + (channel * ColorSliderRowHeight);
            if (position.Y >= top && position.Y < top + ColorSliderRowHeight)
            {
                return channel;
            }
        }

        return -1;
    }

    private Rect2 GetColorStudioRect(Rect2 panel)
    {
        float rightX = panel.Position.X + LeftDividerOffset + ColumnGap;
        float rightRight = panel.Position.X + panel.Size.X - HeaderPaddingX;
        float top = panel.Position.Y + ContentTopOffset + PreviewTopGap + CurrentPreviewHeight + ColorStudioGap;
        float bottom = GetSaveButtonRect(panel).Position.Y - 4f;
        return new Rect2(rightX, top, MathF.Max(1f, rightRight - rightX), MathF.Max(1f, bottom - top));
    }

    private Rect2 GetHexFieldRect(Rect2 panel)
    {
        Rect2 studio = GetColorStudioRect(panel);
        return new Rect2(studio.Position.X, studio.Position.Y + HexFieldTop, HexFieldWidth, HexFieldHeight);
    }

    private Rect2 GetCustomButtonRect(Rect2 panel)
    {
        Rect2 studio = GetColorStudioRect(panel);
        float x = studio.Position.X + HexFieldWidth + 4f;
        return new Rect2(x, studio.Position.Y + HexFieldTop, MathF.Max(1f, studio.Position.X + studio.Size.X - x), HexFieldHeight);
    }

    private Rect2 GetSliderTrackRect(Rect2 panel, int channel)
    {
        Rect2 studio = GetColorStudioRect(panel);
        return new Rect2(
            studio.Position.X + 12f,
            studio.Position.Y + ColorSliderTop + (channel * ColorSliderRowHeight) + 3f,
            MathF.Max(10f, studio.Size.X - 46f),
            9f);
    }

    private static Color ToColor(PilotColorValue color)
        => new(color.R / 255f, color.G / 255f, color.B / 255f, 1f);

    private void QueueRedrawAll()
    {
        QueueRedraw();
        _toggleOverlay?.QueueRedraw();
    }

    private void EnsurePreview()
    {
        if (_preview is not null)
        {
            return;
        }

        _preview = new PlayerEditorPreview3D();
        AddChild(_preview.View);
        _toggleOverlay = new PlayerEditorPanelOverlay
        {
            Name = "AutoRotateOverlay",
            MouseFilter = MouseFilterEnum.Ignore,
            FocusMode = FocusModeEnum.None,
            DrawRequested = DrawAutoRotateToggle,
        };
        AddChild(_toggleOverlay);
        _toggleOverlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        UpdatePreviewBounds();
        UpdatePreviewCamera();
    }

    private void SyncPreviewAppearance(bool force = false)
    {
        if (_preview is null)
        {
            return;
        }

        SecretCosmeticsState secrets = PlayerProfileStore.Secrets;
        string signature = secrets.WornSignature;
        if (!force && _previewAppearanceValid && signature == _previewSecretsSignature
            && PilotPresetCatalog.Matches(_previewAppearance, _appearance))
        {
            return;
        }

        _previewAppearanceValid = true;
        _previewSecretsSignature = signature;
        _previewAppearance.CopyFrom(_appearance);
        _preview.SetAppearance(_previewAppearance, secrets);
    }

    private void UpdatePreviewBounds()
    {
        if (_preview is null)
        {
            return;
        }

        Rect2 inner = GetPreviewRect(GetPanelRect()).Grow(-1f);
        _preview.SetBounds(inner);
    }

    private void UpdatePreviewCamera()
    {
        _preview?.UpdateCamera(_previewCamera);
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        Vector2 viewport = Size;
        if (viewport.X < 1f || viewport.Y < 1f)
        {
            viewport = new Vector2(640f, 480f);
        }

        DrawRect(new Rect2(Vector2.Zero, viewport), BackdropColor);
        Rect2 panel = GetPanelRect();
        if (panel.Size.X < 1f || panel.Size.Y < 1f)
        {
            return;
        }

        DrawRect(panel, PanelBackground);
        DrawRect(panel, PsxMenuTheme.Green, false, BorderWidth);
        DrawRect(
            new Rect2(
                panel.Position.X + InnerBorderInset,
                panel.Position.Y + InnerBorderInset,
                panel.Size.X - (InnerBorderInset * 2f),
                panel.Size.Y - (InnerBorderInset * 2f)),
            InnerBorderColor,
            false,
            1f);

        Font? font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        DrawHeader(font, panel);
        float contentTop = panel.Position.Y + ContentTopOffset;
        float contentBottom = panel.Position.Y + panel.Size.Y - ContentBottomInset;
        float footerLineY = panel.Position.Y + panel.Size.Y - FooterLineFromBottom;
        DrawLine(
            new Vector2(panel.Position.X + HeaderPaddingX, footerLineY),
            new Vector2(panel.Position.X + panel.Size.X - HeaderPaddingX, footerLineY),
            FooterLineColor,
            1f);

        float left = panel.Position.X + HeaderPaddingX;
        float dividerX = panel.Position.X + LeftDividerOffset;
        float right = panel.Position.X + panel.Size.X - HeaderPaddingX;
        DrawLine(new Vector2(dividerX, contentTop), new Vector2(dividerX, contentBottom + 2f), DividerColor, 1f);

        DrawList(font, panel, contentTop, contentBottom, left, dividerX);
        DrawRightPane(font, panel, contentTop, contentBottom, dividerX + ColumnGap, right);
        DrawFooter(font, panel);
    }

    private void DrawHeader(Font font, Rect2 panel)
    {
        float left = panel.Position.X + HeaderPaddingX;
        float right = panel.Position.X + panel.Size.X - HeaderPaddingX;
        DrawString(
            font,
            new Vector2(left, panel.Position.Y + 28f),
            "РЕДАКТОР ПИЛОТА",
            HorizontalAlignment.Left,
            -1f,
            HeaderTitleFont,
            PsxMenuTheme.Green);

        Rect2 closeButton = GetCloseButtonRect(panel);
        bool dirty = PlayerProfileStore.Dirty;
        string status = _statusLeft > 0f
            ? _statusText
            : dirty ? "ЕСТЬ ИЗМЕНЕНИЯ" : "СОХРАНЕНО";
        Color statusColor = _statusLeft > 0f
            ? _statusColor
            : dirty ? Yellow : PsxMenuTheme.Green;
        DrawString(
            font,
            new Vector2(closeButton.Position.X - 218f, closeButton.Position.Y + 14f),
            RunUiFormat.FitSingleLine(font, status, 210f, HeaderStatusFont),
            HorizontalAlignment.Right,
            210f,
            HeaderStatusFont,
            statusColor);

        DrawString(
            font,
            new Vector2(left, panel.Position.Y + 45f),
            "Колобок-пилот 3D · форма, цвета, крестик, косметика, одежда · всё бесплатно · мышь: клик/колесо",
            HorizontalAlignment.Left,
            -1f,
            HeaderSubtitleFont,
            PsxMenuTheme.TextDim);
        DrawLine(
            new Vector2(left, panel.Position.Y + 52f),
            new Vector2(right, panel.Position.Y + 52f),
            HeaderLineColor,
            1f);

        DrawButton(font, closeButton, "ЗАКРЫТЬ", PsxMenuTheme.Cyan, _hoverButton == 1, false);
    }

    private void DrawList(Font font, Rect2 panel, float contentTop, float contentBottom, float left, float dividerX)
    {
        float listWidth = dividerX - 10f - left;
        List<RowLayout> rows = BuildRows(out float totalHeight);
        float contentHeight = Math.Max(1f, contentBottom - contentTop);
        _maxScrollPx = Math.Max(0f, MathF.Ceiling(totalHeight - contentHeight));
        _scrollPx = Math.Clamp(_scrollPx, 0f, _maxScrollPx);

        for (int i = 0; i < rows.Count; i++)
        {
            RowLayout row = rows[i];
            float rowTop = contentTop + row.Top - _scrollPx;
            float rowBottom = rowTop + row.Height;
            if (rowBottom <= contentTop || rowTop >= contentBottom)
            {
                continue;
            }

            float clippedTop = MathF.Max(contentTop, rowTop);
            float clippedBottom = MathF.Min(contentBottom, rowBottom);
            if (clippedBottom - clippedTop < 4f)
            {
                continue;
            }

            if (row.Parameter is null)
            {
                float baseline = rowTop + 11f;
                if (baseline >= contentTop + 10f && baseline <= contentBottom)
                {
                    DrawString(
                        font,
                        new Vector2(left, baseline),
                        row.Header,
                        HorizontalAlignment.Left,
                        listWidth,
                        SectionFont,
                        PsxMenuTheme.Green);
                }

                continue;
            }

            bool selected = row.ParameterIndex == _selectedIndex;
            bool hovered = row.ParameterIndex == _hoverRow;
            if (selected)
            {
                DrawRect(new Rect2(left, clippedTop, listWidth, clippedBottom - clippedTop), SelectedRowBackground);
                DrawRect(new Rect2(left, clippedTop, 2f, clippedBottom - clippedTop), PsxMenuTheme.Green);
            }
            else if (hovered)
            {
                DrawRect(new Rect2(left, clippedTop, listWidth, clippedBottom - clippedTop), HoverRowBackground);
            }

            float baselineRow = rowTop + 11f;
            if (baselineRow < contentTop + 10f || baselineRow > contentBottom)
            {
                continue;
            }

            PilotEditorParameter parameter = row.Parameter.Value;
            string label = PilotEditorCatalog.Label(parameter);
            Color labelColor = selected ? SelectedRowText : PsxMenuTheme.TextMain;
            float labelIndent = selected ? 7f : 5f;
            DrawString(
                font,
                new Vector2(left + labelIndent, baselineRow),
                RunUiFormat.FitSingleLine(font, label, ValueZoneOffset - 8f, RowFont),
                HorizontalAlignment.Left,
                -1f,
                RowFont,
                labelColor);

            float valueStart = left + ValueZoneOffset + ValueArrowZone;
            float valueWidth = MathF.Max(10f, (left + listWidth - 18f) - valueStart);
            string value = ParameterValueText(parameter);
            Color valueColor = selected ? Yellow : new Color(1f, 0.82f, 0.28f, 0.72f);
            DrawString(
                font,
                new Vector2(valueStart, baselineRow),
                RunUiFormat.FitSingleLine(font, value, valueWidth, RowFont),
                HorizontalAlignment.Center,
                valueWidth,
                RowFont,
                valueColor);

            Color arrowColor = selected ? PsxMenuTheme.Cyan : PsxMenuTheme.TextDim;
            DrawString(font, new Vector2(left + ValueZoneOffset + 3f, baselineRow), "<", HorizontalAlignment.Left, -1f, RowFont, arrowColor);
            DrawString(font, new Vector2(left + listWidth - 12f, baselineRow), ">", HorizontalAlignment.Left, -1f, RowFont, arrowColor);
        }

        DrawScrollBar(left + listWidth, contentTop, contentBottom);
    }

    private void DrawScrollBar(float rightEdge, float contentTop, float contentBottom)
    {
        if (_maxScrollPx <= 0f)
        {
            return;
        }

        float height = Math.Max(1f, contentBottom - contentTop);
        float x = rightEdge + ScrollBarInset;
        DrawRect(new Rect2(x, contentTop, ScrollBarWidth, height), new Color(0f, 0.9f, 0.9f, 0.18f));
        float total = height + _maxScrollPx;
        float thumb = Math.Max(ScrollBarMinThumb, height * (height / total));
        float travel = Math.Max(0f, height - thumb);
        float ratio = _maxScrollPx > 0f ? Math.Clamp(_scrollPx / _maxScrollPx, 0f, 1f) : 0f;
        DrawRect(new Rect2(x, contentTop + (travel * ratio), ScrollBarWidth, thumb), new Color(0.49f, 0.99f, 0f, 0.85f));
    }

    private void DrawRightPane(Font font, Rect2 panel, float contentTop, float contentBottom, float rightX, float rightRight)
    {
        float rightWidth = MathF.Max(1f, rightRight - rightX);
        bool colorRow = IsColorParameterSelected();
        Rect2 preview = new(rightX, contentTop + PreviewTopGap, rightWidth, CurrentPreviewHeight);
        DrawPreviewFrame(font, preview);

        Rect2 saveButton = GetSaveButtonRect(panel);
        Rect2 resetButton = GetResetButtonRect(panel);
        if (colorRow)
        {
            DrawColorStudio(font, panel);
            DrawButton(font, saveButton, "СОХРАНИТЬ", PsxMenuTheme.Green, _hoverButton == 2, true);
            DrawButton(font, resetButton, "СБРОСИТЬ", Yellow, _hoverButton == 3, false);
            return;
        }

        float infoTop = preview.Position.Y + preview.Size.Y + PreviewInfoGap;
        PilotEditorParameter selected = SelectedParameter();
        bool secretRow = SecretCosmeticsEditor.IsSecretParameter(selected);
        if (secretRow)
        {
            SecretCosmeticsState secrets = PlayerProfileStore.Secrets;
            DrawString(
                font,
                new Vector2(rightX, infoTop),
                RunUiFormat.FitSingleLine(font, SecretCosmeticsEditor.ProgressLine(secrets), rightWidth, PreviewPresetFont),
                HorizontalAlignment.Left,
                -1f,
                PreviewPresetFont,
                Yellow);
            DrawString(
                font,
                new Vector2(rightX, infoTop + 12f),
                RunUiFormat.FitSingleLine(font, SecretCosmeticsEditor.SlotLine(secrets, selected), rightWidth, PreviewDescFont),
                HorizontalAlignment.Left,
                -1f,
                PreviewDescFont,
                PsxMenuTheme.Cyan);
        }
        else
        {
            PilotPresetId? detected = PilotPresetCatalog.Detect(_appearance);
            string presetTitle = detected is null ? "Вручную" : PilotPresetCatalog.Get(detected.Value).Title;
            string description = detected is null
                ? "Ручная настройка: форма, цвета, косметика и одежда под ваш вкус."
                : PilotPresetCatalog.Get(detected.Value).Description;

            DrawString(
                font,
                new Vector2(rightX, infoTop),
                RunUiFormat.FitSingleLine(font, "ПРЕСЕТ: " + presetTitle.ToUpperInvariant(), rightWidth, PreviewPresetFont),
                HorizontalAlignment.Left,
                -1f,
                PreviewPresetFont,
                Yellow);

            List<string> descriptionLines = WrapLines(font, description, rightWidth, PreviewDescFont, 2);
            float y = infoTop + 12f;
            for (int i = 0; i < descriptionLines.Count; i++)
            {
                DrawString(
                    font,
                    new Vector2(rightX, y),
                    RunUiFormat.FitSingleLine(font, descriptionLines[i], rightWidth, PreviewDescFont),
                    HorizontalAlignment.Left,
                    -1f,
                    PreviewDescFont,
                    PsxMenuTheme.TextDim);
                y += PreviewDescLineHeight;
            }
        }

        float selectedTop = preview.Position.Y + preview.Size.Y + PreviewSelectedTopGap;
        DrawLine(new Vector2(rightX, selectedTop), new Vector2(rightRight, selectedTop), DividerColor, 1f);
        DrawString(
            font,
            new Vector2(rightX, selectedTop + 13f),
            RunUiFormat.FitSingleLine(
                font,
                "ВЫБРАНО: " + PilotEditorCatalog.Label(selected).ToUpperInvariant(),
                rightWidth,
                SmallLabelFont),
            HorizontalAlignment.Left,
            -1f,
            SmallLabelFont,
            PsxMenuTheme.Cyan);
        DrawString(
            font,
            new Vector2(rightX, selectedTop + 28f),
            RunUiFormat.FitSingleLine(
                font,
                ParameterValueText(selected),
                rightWidth,
                PreviewValueFont),
            HorizontalAlignment.Left,
            -1f,
            PreviewValueFont,
            Yellow);

        if (secretRow)
        {
            // Слух «где искать» — без точных координат, чтобы находка осталась находкой.
            string? hint = SecretCosmeticsEditor.HintLine(PlayerProfileStore.Secrets, WorldSeedProvider(), selected);
            string hintText = hint ?? "СЛУХ: все предметы этого слота уже найдены";
            DrawString(
                font,
                new Vector2(rightX, selectedTop + 41f),
                RunUiFormat.FitSingleLine(font, hintText, rightWidth, PreviewDescFont),
                HorizontalAlignment.Left,
                -1f,
                PreviewDescFont,
                PsxMenuTheme.TextDim);
        }

        DrawButton(font, saveButton, "СОХРАНИТЬ", PsxMenuTheme.Green, _hoverButton == 2, true);
        DrawButton(font, resetButton, "СБРОСИТЬ", Yellow, _hoverButton == 3, false);
    }

    private void DrawColorStudio(Font font, Rect2 panel)
    {
        if (!PilotEditorCatalog.TryGetColorSlot(SelectedParameter(), out PilotColorSlot slot))
        {
            return;
        }

        Rect2 studio = GetColorStudioRect(panel);
        PilotEditorParameter parameter = SelectedParameter();
        PilotColorValue color = _appearance.GetColor(slot);
        PilotColorSwatch? swatch = color.IsCustom ? null : PilotPaletteCatalog.FindByHex(color.Hex);

        string title = $"{PilotEditorCatalog.Label(parameter).ToUpperInvariant()}  {color.Hex}";
        DrawString(
            font,
            new Vector2(studio.Position.X, studio.Position.Y + 10f),
            RunUiFormat.FitSingleLine(font, title, studio.Size.X - 68f, RowFont),
            HorizontalAlignment.Left,
            -1f,
            RowFont,
            Yellow);
        string badge = swatch is null ? "Свой цвет" : swatch.Title;
        DrawString(
            font,
            new Vector2(studio.Position.X + studio.Size.X - 66f, studio.Position.Y + 10f),
            RunUiFormat.FitSingleLine(font, badge, 66f, SmallLabelFont),
            HorizontalAlignment.Right,
            66f,
            SmallLabelFont,
            PsxMenuTheme.Cyan);

        IReadOnlyList<PilotColorSwatch> swatches = PilotPaletteCatalog.Swatches;
        for (int i = 0; i < swatches.Count; i++)
        {
            if (!PilotColorValue.TryParse(swatches[i].Hex, out PilotColorValue swatchColor))
            {
                continue;
            }

            var cell = new Rect2(studio.Position.X + (i * SwatchCell), studio.Position.Y + 15f, SwatchWidth, SwatchHeight);
            DrawRect(cell, ToColor(swatchColor));
            bool selectedSwatch = !color.IsCustom && string.Equals(swatches[i].Hex, color.Hex, StringComparison.OrdinalIgnoreCase);
            if (selectedSwatch)
            {
                DrawRect(cell, Colors.White, false, 1f);
                DrawRect(cell.Grow(1f), Yellow, false, 1f);
            }
            else if (i == _hoverSwatch)
            {
                DrawRect(cell, Colors.White, false, 1f);
            }
            else
            {
                DrawRect(cell, new Color(0f, 0f, 0f, 0.55f), false, 1f);
            }
        }

        string[] channelLabels = { "R", "G", "B" };
        Color[] channelColors =
        {
            new(0.95f, 0.32f, 0.30f, 1f),
            new(0.34f, 0.86f, 0.42f, 1f),
            new(0.32f, 0.58f, 0.98f, 1f),
        };
        for (int channel = 0; channel < 3; channel++)
        {
            float rowY = studio.Position.Y + ColorSliderTop + (channel * ColorSliderRowHeight);
            byte value = color.GetChannel(channel);
            bool active = _rgbMode == channel || _dragSlider == channel;
            DrawString(
                font,
                new Vector2(studio.Position.X, rowY + 11f),
                channelLabels[channel],
                HorizontalAlignment.Left,
                -1f,
                SmallLabelFont,
                active ? Yellow : PsxMenuTheme.TextDim);

            Rect2 track = GetSliderTrackRect(panel, channel);
            DrawRect(track, new Color(0f, 0.9f, 0.9f, 0.14f));
            float fill = track.Size.X * (value / 255f);
            if (fill > 0f)
            {
                DrawRect(new Rect2(track.Position, new Vector2(fill, track.Size.Y)), channelColors[channel]);
            }

            float knobX = Math.Clamp(track.Position.X + fill - 1.5f, track.Position.X, track.Position.X + track.Size.X - 3f);
            DrawRect(new Rect2(knobX, track.Position.Y - 1f, 3f, track.Size.Y + 2f), active ? Colors.White : Yellow);
            DrawRect(track, new Color(0f, 0.9f, 0.9f, 0.35f), false, 1f);
            DrawString(
                font,
                new Vector2(studio.Position.X + studio.Size.X - 30f, rowY + 11f),
                value.ToString(CultureInfo.InvariantCulture),
                HorizontalAlignment.Right,
                30f,
                SmallLabelFont,
                active ? Yellow : PsxMenuTheme.TextMain);
        }

        Rect2 hexRect = GetHexFieldRect(panel);
        Color hexBorder = _hexErrorLeft > 0f
            ? ErrorColor
            : _hexEditing
                ? Yellow
                : _hoverStudio == 1 ? PsxMenuTheme.Cyan : new Color(0f, 0.9f, 0.9f, 0.45f);
        DrawRect(hexRect, new Color(0.02f, 0.035f, 0.06f, 0.95f));
        DrawRect(hexRect, hexBorder, false, 1f);
        string hexText = _hexEditing ? "#" + _hexBuffer + "_" : color.Hex;
        DrawString(
            font,
            new Vector2(hexRect.Position.X + 5f, hexRect.Position.Y + 13f),
            RunUiFormat.FitSingleLine(font, hexText, hexRect.Size.X - 10f, RowFont),
            HorizontalAlignment.Left,
            -1f,
            RowFont,
            _hexEditing ? Yellow : PsxMenuTheme.TextMain);

        Rect2 customRect = GetCustomButtonRect(panel);
        DrawButton(
            font,
            customRect,
            _hexEditing ? "ГОТОВО" : "СВОЙ ЦВЕТ",
            _hexEditing ? Yellow : PsxMenuTheme.Cyan,
            _hoverStudio == 2,
            false);

        string hint = _hexEditing
            ? "HEX: 6 цифр · Enter — ОК · Esc — отмена"
            : _rgbMode >= 0
                ? $"ГЕЙМПАД: X — канал {ChannelLetter(_rgbMode)} · ←/→ — изменить"
                : "Клик: палитра/ползунки/HEX · Enter — ввод";
        DrawString(
            font,
            new Vector2(studio.Position.X, studio.Position.Y + 116f),
            RunUiFormat.FitSingleLine(font, hint, studio.Size.X, SmallLabelFont),
            HorizontalAlignment.Left,
            -1f,
            SmallLabelFont,
            PsxMenuTheme.TextDim);
    }

    private static string ChannelLetter(int channel) => channel switch
    {
        0 => "R",
        1 => "G",
        _ => "B",
    };

    private void DrawPreviewFrame(Font font, Rect2 stage)
    {
        DrawRect(stage, PreviewBackground);
        DrawRect(stage, PreviewBorder, false, 1f);

        // Уголковые метки видоискателя в духе PS1-интерфейса.
        const float corner = 9f;
        Color cornerColor = new(0.49f, 0.99f, 0f, 0.85f);
        Vector2 topLeft = stage.Position + new Vector2(2f, 2f);
        Vector2 topRight = new Vector2(stage.Position.X + stage.Size.X - 2f, stage.Position.Y + 2f);
        Vector2 bottomLeft = new Vector2(stage.Position.X + 2f, stage.Position.Y + stage.Size.Y - 2f);
        Vector2 bottomRight = new Vector2(topRight.X, bottomLeft.Y);
        DrawRect(new Rect2(topLeft, new Vector2(corner, 1f)), cornerColor);
        DrawRect(new Rect2(topLeft, new Vector2(1f, corner)), cornerColor);
        DrawRect(new Rect2(topRight - new Vector2(corner, 0f), new Vector2(corner, 1f)), cornerColor);
        DrawRect(new Rect2(topRight - new Vector2(1f, 0f), new Vector2(1f, corner)), cornerColor);
        DrawRect(new Rect2(bottomLeft - new Vector2(0f, 1f), new Vector2(corner, 1f)), cornerColor);
        DrawRect(new Rect2(bottomLeft - new Vector2(0f, corner), new Vector2(1f, corner)), cornerColor);
        DrawRect(new Rect2(bottomRight - new Vector2(corner, 1f), new Vector2(corner, 1f)), cornerColor);
        DrawRect(new Rect2(bottomRight - new Vector2(1f, corner), new Vector2(1f, corner)), cornerColor);

        if (_preview is null)
        {
            DrawString(
                font,
                new Vector2(stage.Position.X, stage.Position.Y + (stage.Size.Y * 0.5f)),
                "3D-ПРЕВЬЮ",
                HorizontalAlignment.Center,
                stage.Size.X,
                PreviewPresetFont,
                PsxMenuTheme.TextDim);
        }
    }

    private void DrawFooter(Font font, Rect2 panel)
    {
        float maxWidth = MathF.Max(40f, panel.Size.X - (HeaderPaddingX * 2f));
        float left = panel.Position.X + HeaderPaddingX;
        float line1Y = panel.Position.Y + panel.Size.Y - FooterLine1BaselineFromBottom;
        float line2Y = panel.Position.Y + panel.Size.Y - FooterLine2BaselineFromBottom;
        DrawString(
            font,
            new Vector2(left, line1Y),
            RunUiFormat.FitSingleLine(font, BuildNavigationHint(), maxWidth, HintsFont),
            HorizontalAlignment.Left,
            -1f,
            HintsFont,
            PsxMenuTheme.TextDim);
        DrawString(
            font,
            new Vector2(left, line2Y),
            RunUiFormat.FitSingleLine(font, BuildCameraHint(), maxWidth, HintsFont),
            HorizontalAlignment.Left,
            -1f,
            HintsFont,
            CameraHintColor);
    }

    private static string BuildNavigationHint()
    {
        bool gamepad = PromptFormatter.IsGamepad(Controls.HintDevice);
        string template = gamepad
            ? "{pad_v} выбор/значение · {tab_prev}/{tab_next} значение · {confirm} применить · {back} назад"
            : "{move_forward}/{move_back}/{up}/{down} выбор · {move_left}/{move_right}/{left}/{right} значение · {confirm} применить · {back} назад";
        return Controls.Format(template);
    }

    private static string BuildCameraHint()
    {
        bool gamepad = PromptFormatter.IsGamepad(Controls.HintDevice);
        return gamepad
            ? "3D-камера: правый стик — вращать/наклон · Y/L3 или тумблер — вращение вкл/выкл"
            : "3D-камера: Q/E или мышь — вращать · колесо — зум · R/T или тумблер — вращение вкл/выкл";
    }

    private void DrawAutoRotateToggle(CanvasItem canvas)
    {
        Rect2 rect = GetAutoRotateToggleRect(GetPanelRect());
        bool enabled = _previewCamera.AutoRotate;
        bool gamepad = PromptFormatter.IsGamepad(Controls.HintDevice);
        Color border = _hoverAutoRotate ? Yellow : enabled ? PsxMenuTheme.Green : ToggleOffColor;
        Color background = _hoverAutoRotate
            ? ButtonHoverBackground
            : enabled ? ToggleOnBackground : ToggleOffBackground;
        canvas.DrawRect(rect, background);
        canvas.DrawRect(rect, border, false, 1f);

        var indicator = new Rect2(rect.Position.X + 5f, rect.Position.Y + 5.5f, 8f, 8f);
        if (enabled)
        {
            canvas.DrawRect(indicator, PsxMenuTheme.Green);
        }
        else
        {
            canvas.DrawRect(indicator, ToggleOffColor, false, 1f);
        }

        Font? font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        string label = enabled ? "ВРАЩЕНИЕ: ВКЛ" : "ВРАЩЕНИЕ: ВЫКЛ";
        float hotkeyWidth = 15f;
        float labelX = rect.Position.X + 17f;
        float labelWidth = MathF.Max(10f, rect.Size.X - 17f - hotkeyWidth - 4f);
        float baseline = rect.Position.Y + 13.5f;
        canvas.DrawString(
            font,
            new Vector2(labelX, baseline),
            RunUiFormat.FitSingleLine(font, label, labelWidth, SmallLabelFont),
            HorizontalAlignment.Left,
            -1f,
            SmallLabelFont,
            enabled ? PsxMenuTheme.Green : SelectedRowText);
        canvas.DrawString(
            font,
            new Vector2(rect.Position.X + rect.Size.X - hotkeyWidth - 4f, baseline),
            gamepad ? "Y" : "T",
            HorizontalAlignment.Right,
            hotkeyWidth,
            SmallLabelFont,
            _hoverAutoRotate ? Yellow : PsxMenuTheme.TextDim);
    }

    private void DrawButton(Font font, Rect2 rect, string text, Color border, bool hovered, bool primary)
    {
        DrawRect(rect, hovered ? ButtonHoverBackground : ButtonBackground);
        DrawRect(rect, border, false, 1f);
        DrawString(
            font,
            new Vector2(rect.Position.X, rect.Position.Y + 14f),
            text,
            HorizontalAlignment.Center,
            rect.Size.X,
            ButtonFont,
            primary ? PsxMenuTheme.Green : border);
    }

    // ------------------------------------------------------------------ Геометрия и ввод

    private PilotEditorParameter SelectedParameter()
    {
        IReadOnlyList<PilotEditorParameter> all = PilotEditorCatalog.AllParameters;
        if (all.Count == 0)
        {
            return PilotEditorParameter.Shape;
        }

        int index = Math.Clamp(_selectedIndex, 0, all.Count - 1);
        return all[index];
    }

    /// <summary>
    /// Значение строки списка: строки находок берут данные из коллекции профиля, остальные —
    /// из внешности (<see cref="PilotEditorCatalog.ValueText"/>).
    /// </summary>
    private string ParameterValueText(PilotEditorParameter parameter)
        => SecretCosmeticsEditor.IsSecretParameter(parameter)
            ? SecretCosmeticsEditor.ValueText(PlayerProfileStore.Secrets, parameter)
            : PilotEditorCatalog.ValueText(_appearance, parameter);

    private void ApplyAppearanceToStore()
    {
        _appearance.Normalize();
        PlayerProfileStore.Replace(_appearance);
        _statusLeft = 0f;
    }

    private void AdjustWithFeedback(int direction)
    {
        bool changed = AdjustValue(direction);
        AudioDirector.PlayUi(changed ? UiCue.Click : UiCue.Hover, -4f);
    }

    private void ActivateWithFeedback()
    {
        bool changed = ActivateSelected();
        AudioDirector.PlayUi(changed ? UiCue.Confirm : UiCue.Click, -4f);
    }

    private void ShowStatus(string text, Color color)
    {
        _statusText = text;
        _statusColor = color;
        _statusLeft = StatusFlashSeconds;
    }

    private void UpdateHover(Vector2 position)
    {
        Rect2 panel = GetPanelRect();
        int button = 0;
        if (GetCloseButtonRect(panel).HasPoint(position))
        {
            button = 1;
        }
        else if (GetSaveButtonRect(panel).HasPoint(position))
        {
            button = 2;
        }
        else if (GetResetButtonRect(panel).HasPoint(position))
        {
            button = 3;
        }

        int studioHover = 0;
        int swatchHover = -1;
        if (button == 0 && IsColorParameterSelected())
        {
            if (GetHexFieldRect(panel).HasPoint(position))
            {
                studioHover = 1;
            }
            else if (GetCustomButtonRect(panel).HasPoint(position))
            {
                studioHover = 2;
            }

            swatchHover = FindSwatchAt(panel, position);
        }

        bool overToggle = button == 0 && GetAutoRotateToggleRect(panel).HasPoint(position);
        int row = button == 0 && studioHover == 0 && swatchHover < 0 && !overToggle ? FindRowAt(position) : -1;
        if (row != _hoverRow || button != _hoverButton || studioHover != _hoverStudio || swatchHover != _hoverSwatch
            || overToggle != _hoverAutoRotate)
        {
            _hoverRow = row;
            _hoverButton = button;
            _hoverStudio = studioHover;
            _hoverSwatch = swatchHover;
            _hoverAutoRotate = overToggle;
            QueueRedrawAll();
        }
    }

    /// <inheritdoc />
    public bool IsHandTarget(Vector2 localPosition)
    {
        if (!_open || !Visible)
        {
            return false;
        }

        UpdateHover(localPosition);

        // Кнопки, строки параметров, палитра, поле HEX, 3D-студия и тумблер авто-вращения.
        return _hoverButton != 0 || _hoverRow >= 0 || _hoverSwatch >= 0 || _hoverStudio != 0 || _hoverAutoRotate;
    }

    private int FindRowAt(Vector2 position)
    {
        Rect2 panel = GetPanelRect();
        float contentTop = panel.Position.Y + ContentTopOffset;
        float contentBottom = panel.Position.Y + panel.Size.Y - ContentBottomInset;
        float listX = panel.Position.X + HeaderPaddingX;
        float listRight = panel.Position.X + LeftDividerOffset - 10f;
        if (position.X < listX || position.X > listRight || position.Y < contentTop || position.Y > contentBottom)
        {
            return -1;
        }

        List<RowLayout> rows = BuildRows(out _);
        foreach (RowLayout row in rows)
        {
            if (row.Parameter is null)
            {
                continue;
            }

            float rowTop = contentTop + row.Top - _scrollPx;
            if (position.Y >= rowTop && position.Y < rowTop + row.Height)
            {
                return row.ParameterIndex;
            }
        }

        return -1;
    }

    private List<RowLayout> BuildRows(out float totalHeight)
    {
        var rows = new List<RowLayout>(48);
        float y = 0f;
        int parameterIndex = 0;
        foreach (PilotEditorSection section in PilotEditorCatalog.Sections)
        {
            rows.Add(new RowLayout(null, -1, section.Title, y, SectionHeight));
            y += SectionHeight;
            foreach (PilotEditorParameter parameter in section.Parameters)
            {
                rows.Add(new RowLayout(parameter, parameterIndex, string.Empty, y, RowHeight));
                y += RowHeight;
                parameterIndex++;
            }

            y += SectionGap;
        }

        totalHeight = y;
        return rows;
    }

    private float ComputeContentAreaHeight()
    {
        Rect2 panel = GetPanelRect();
        float contentTop = panel.Position.Y + ContentTopOffset;
        float contentBottom = panel.Position.Y + panel.Size.Y - ContentBottomInset;
        return Math.Max(1f, contentBottom - contentTop);
    }

    private float ComputeMaxScroll()
    {
        BuildRows(out float totalHeight);
        return Math.Max(0f, MathF.Ceiling(totalHeight - ComputeContentAreaHeight()));
    }

    private void EnsureSelectionVisible()
    {
        List<RowLayout> rows = BuildRows(out float totalHeight);
        float contentHeight = ComputeContentAreaHeight();
        _maxScrollPx = Math.Max(0f, MathF.Ceiling(totalHeight - contentHeight));
        foreach (RowLayout row in rows)
        {
            if (row.ParameterIndex != _selectedIndex || row.Parameter is null)
            {
                continue;
            }

            float top = row.Top;
            float bottom = row.Top + row.Height;
            if (top < _scrollPx)
            {
                _scrollPx = top;
            }
            else if (bottom > _scrollPx + contentHeight)
            {
                _scrollPx = bottom - contentHeight;
            }

            break;
        }

        _scrollPx = Math.Clamp(_scrollPx, 0f, _maxScrollPx);
    }

    private Rect2 GetPanelRect()
    {
        Vector2 size = Size;
        if (size.X < 1f || size.Y < 1f)
        {
            size = new Vector2(640f, 480f);
        }

        return new Rect2(
            PanelMargin,
            PanelMargin,
            Math.Max(0f, size.X - (PanelMargin * 2f)),
            Math.Max(0f, size.Y - (PanelMargin * 2f)));
    }

    private float CurrentPreviewHeight => IsColorParameterSelected() ? ColorPreviewHeight : PreviewHeight;

    private Rect2 GetPreviewRect(Rect2 panel)
    {
        float rightX = panel.Position.X + LeftDividerOffset + ColumnGap;
        float rightRight = panel.Position.X + panel.Size.X - HeaderPaddingX;
        return new Rect2(
            rightX,
            panel.Position.Y + ContentTopOffset + PreviewTopGap,
            MathF.Max(1f, rightRight - rightX),
            CurrentPreviewHeight);
    }

    private Rect2 GetAutoRotateToggleRect(Rect2 panel)
    {
        Rect2 preview = GetPreviewRect(panel);
        return new Rect2(
            preview.Position.X + AutoRotateToggleInset,
            preview.Position.Y + AutoRotateToggleInset,
            AutoRotateToggleWidth,
            AutoRotateToggleHeight);
    }

    private static Rect2 GetCloseButtonRect(Rect2 panel)
        => new(
            panel.Position.X + panel.Size.X - HeaderPaddingX - CloseButtonWidth,
            panel.Position.Y + CloseButtonTopGap,
            CloseButtonWidth,
            ButtonHeight);

    private static Rect2 GetSaveButtonRect(Rect2 panel)
    {
        float rightX = panel.Position.X + LeftDividerOffset + ColumnGap;
        float rightWidth = panel.Position.X + panel.Size.X - HeaderPaddingX - rightX;
        float width = MathF.Floor((rightWidth - ButtonGap) * 0.54f);
        float y = panel.Position.Y + panel.Size.Y - ContentBottomInset - ButtonHeight;
        return new Rect2(rightX, y, width, ButtonHeight);
    }

    private static Rect2 GetResetButtonRect(Rect2 panel)
    {
        float rightX = panel.Position.X + LeftDividerOffset + ColumnGap;
        float rightWidth = panel.Position.X + panel.Size.X - HeaderPaddingX - rightX;
        float saveWidth = MathF.Floor((rightWidth - ButtonGap) * 0.54f);
        float y = panel.Position.Y + panel.Size.Y - ContentBottomInset - ButtonHeight;
        return new Rect2(rightX + saveWidth + ButtonGap, y, rightWidth - saveWidth - ButtonGap, ButtonHeight);
    }

    // ------------------------------------------------------------------ Текст и раскладка

    private static List<string> WrapLines(Font font, string text, float maxWidth, int fontSize, int maxLines)
    {
        var lines = new List<string>();
        if (string.IsNullOrWhiteSpace(text) || maxWidth <= 0f || maxLines <= 0)
        {
            return lines;
        }

        string[] words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        string current = string.Empty;
        for (int i = 0; i < words.Length; i++)
        {
            string word = words[i];
            string candidate = current.Length == 0 ? word : current + " " + word;
            if (font.GetStringSize(candidate, HorizontalAlignment.Left, -1, fontSize).X <= maxWidth)
            {
                current = candidate;
                continue;
            }

            if (current.Length > 0)
            {
                lines.Add(current);
                if (lines.Count >= maxLines)
                {
                    return lines;
                }
            }

            current = word;
        }

        if (current.Length > 0 && lines.Count < maxLines)
        {
            lines.Add(current);
        }

        return lines;
    }
}
