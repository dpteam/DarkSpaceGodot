using System;
using System.Collections.Generic;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Data.Save;
using DarkSpace.Core.Input;
using DarkSpace.Core.Law;
using DarkSpace.Core.UI;
using DarkSpace.UI.Gameplay.Ranks;
using DarkSpace.UI.Guide;
using DarkSpace.UI.Input;
using DarkSpace.UI.Menus;
using DarkSpace.UI.Overlays;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.UI.Gameplay;

/// <summary>В каком сетевом режиме открыта пауза (влияет на тексты и пункт выхода).</summary>
public enum PauseMenuMode
{
    /// <summary>Одиночная игра: симуляция замирает, выход теряет смену.</summary>
    Single,

    /// <summary>Хост сетевой комнаты: симуляция продолжается, выход закрывает комнату.</summary>
    Host,

    /// <summary>Клиент комнаты: симуляция продолжается на хосте, выход — покинуть комнату.</summary>
    Client,
}

/// <summary>Где открыта пауза: в полёте или в 3D-хабе станции (влияет на тексты и подсказки).</summary>
public enum PauseMenuContext
{
    /// <summary>Полёт / «Полётный лист»: пауза поверх симуляции.</summary>
    Flight,

    /// <summary>Свободный 3D-хаб станции: игрок замер на станции, симуляция смены ещё не началась.</summary>
    StationHub,
}

/// <summary>Что именно подтвердил игрок в паузе (реакцию выполняет вид полёта).</summary>
public enum PauseLeaveKind
{
    /// <summary>Одиночная игра: выйти в главное меню (смена теряется).</summary>
    ToMenu,

    /// <summary>Хост: закрыть комнату для всех и выйти в главное меню.</summary>
    CloseRoom,

    /// <summary>Клиент: покинуть комнату и выйти в главное меню.</summary>
    LeaveRoom,

    /// <summary>Закрыть игру (в сети — с корректным закрытием комнаты).</summary>
    Quit,

    /// <summary>Досрочно завершить смену и открыть «Полётный лист» (только одиночная игра/хост).</summary>
    FinishRun,
}

/// <summary>
/// PS1-пауза поверх полёта (640×480): затемнённый кадр мира, заголовок «ПАУЗА»/«ПАУЗА · СЕТЬ»,
/// пункты «Продолжить», «Настройки», «Путеводитель», выход в меню/комнату и выход из игры.
/// </summary>
/// <remarks>
/// <para>
/// Панель рисуется процедурно в <see cref="_Draw"/> через <see cref="ThemeDB"/> и палитру
/// <see cref="RunUiFormat"/>; внешних ассетов нет. Ввод опрашивается через
/// <see cref="Controls"/>: Esc/B/Start — продолжить (или отмена подтверждения), W/S/↑/↓/D-pad —
/// выбор, Enter/Space/A — активировать. Мышь видна и работает наведением/кликом.
/// </para>
/// <para>
/// «Опасные» пункты (выход в меню, закрытие/покидание комнаты, выход из игры) сначала переходят
/// в подсостояние подтверждения: Enter/A — да, Esc/B — нет. Выход в меню мягче прочих: «да»
/// держится <see cref="DangerCooldown.MenuExitHoldSeconds"/> (2 с), а если незаписанной смены нет
/// (хаб до старта, отмена новой игры, нет сессии), панель выходит сразу без подтверждения —
/// решение принимает <see cref="MenuExitPolicy"/>. Остальные подтверждения держатся стандартные
/// <see cref="DangerCooldown.StandardDurationSeconds"/> (3 с). Сама панель мир не меняет: она лишь
/// поднимает события <see cref="ResumeRequested"/> и <see cref="LeaveRequested"/>, а решение о
/// заморозке симуляции, портале и сетевой очистке принимает <c>SystemFlightView</c>.
/// </para>
/// <para>
/// «Настройки» и «Путеводитель» открываются дочерними оверлеями из меню: панель сама поднимает
/// контексты <see cref="InputContext.MenuModal"/> / <see cref="InputContext.GuideModal"/> и снимает
/// их при закрытии, поэтому полётный ввод остаётся заблокированным и в подпанелях.
/// Путеводитель работает как переключатель (H/F1): первое нажатие открывает его из списка паузы,
/// второе — закрывает, а нажатия внутри портального перехода закрытия игнорируются
/// (<see cref="ModalContextModel"/>), чтобы панель не «воскресала» со сбросом навигации.
/// </para>
/// </remarks>
public partial class PauseMenuPanel : Control, IUiHandTarget
{
    private const string SettingsPanelScene = "res://src/UI/Menus/SettingsPanel.tscn";
    private const string GuidePanelScene = "res://src/UI/Guide/GuidePanel.tscn";

    private const float PanelWidth = 376f;
    private const float PanelMarginOuter = 3f;
    private const float PanelInnerBorderInset = 6f;
    private const float TitleBaselineOffset = 34f;
    private const float SubtitleBaselineOffset = 55f;
    private const float SessionBaselineOffset = 71f;
    private const float HeaderLineOffset = 82f;
    private const float ItemsTopOffset = 94f;
    private const float ItemHeight = 30f;
    private const float ItemGap = 4f;
    private const float ItemInsetX = 20f;
    private const float ItemLabelInsetX = 24f;
    private const float ItemBaselineOffset = 20f;

    /// <summary>Отступ строки описания от низа списка пунктов.</summary>
    private const float DescriptionGapFromItems = 16f;

    /// <summary>Резерв под линию и текст футера под строкой описания.</summary>
    private const float FooterReserve = 70f;

    private const float FooterLineFromBottom = 36f;
    private const float FooterBaselineFromBottom = 16f;

    private const float ConfirmBoxTopOffset = 94f;
    private const float ConfirmBoxHeight = 190f;
    private const float ConfirmTitleBaselineOffset = 26f;
    private const float ConfirmLineBaselineOffset = 54f;
    private const float ConfirmLineStep = 17f;
    private const float ConfirmButtonWidth = 152f;
    private const float ConfirmButtonHeight = 26f;
    private const float ConfirmButtonGap = 16f;
    private const float ConfirmButtonBottomInset = 14f;

    /// <summary>
    /// Удержание «да» для подтверждений, не связанных с выходом в меню (выход из игры, завершение
    /// смены), с.
    /// </summary>
    private const float ConfirmHoldSeconds = (float)DangerCooldown.StandardDurationSeconds;

    /// <summary>Удержание «да» для выхода в главное меню (самый частый и мягкий выход), с.</summary>
    private const float MenuExitConfirmHoldSeconds = (float)DangerCooldown.MenuExitHoldSeconds;

    private const int TitleFontSize = 20;
    private const int SubtitleFontSize = 10;
    private const int SessionFontSize = 9;
    private const int ItemFontSize = 12;
    private const int DescriptionFontSize = 9;
    private const int FooterFontSize = 9;
    private const int ConfirmTitleFontSize = 13;
    private const int ConfirmLineFontSize = 10;
    private const int ConfirmButtonFontSize = 10;

    private static readonly Color ItemBg = new(0.02f, 0.03f, 0.05f, 0.88f);
    private static readonly Color PanelBg = new(0.012f, 0.017f, 0.032f, 0.97f);
    private static readonly Color Backdrop = new(0.0f, 0.0f, 0.0f, 0.64f);

    private static readonly InputAction[] GuideNavigateActions =
    {
        InputAction.UiLeft, InputAction.UiRight, InputAction.UiPageUp, InputAction.UiPageDown,
        InputAction.UiTabPrev, InputAction.UiTabNext, InputAction.UiConfirm, InputAction.GuideBackToList,
    };

    private enum PauseItem
    {
        Continue,
        SaveAction,
        LoadAction,
        Settings,
        Guide,
        Diary,
        Achievements,
        Ranks,
        Wanted,
        QuestJournal,
        FinishRun,
        Leave,
        Quit,
    }

    private readonly List<PauseItem> _items = new();
    private PauseMenuMode _mode = PauseMenuMode.Single;
    private PauseMenuContext _context = PauseMenuContext.Flight;
    private bool _hubFromContinue;
    private bool _stationRun;
    private bool _runActive;
    private string _sessionInfo = string.Empty;
    private int _selected;
    private bool _open;
    private bool _confirming;
    private bool _confirmPending;
    private int _confirmHover = -1;
    private readonly DangerCooldown _confirmCooldown = new();
    private float _animTime;
    private bool _confirmMouseHeld;
    private bool _confirmTouchHeld;
    private readonly PointerGestureTracker _touch = new();

    // Путеводитель — модалка паузы: тоггл H/F1, защитная пауза закрытия и один push/pop
    // GuideModal на цикл (см. ModalContextModel), иначе Esc «съедался» застрявшим контекстом.
    private readonly ModalContextModel _guideModal = new();
    private PauseLeaveKind _confirmKind = PauseLeaveKind.ToMenu;
    private SettingsPanel? _settings;
    private GuidePanel? _guide;
    private WantedPanel? _wantedPanel;
    private AchievementPanel? _achievementsPanel;
    private DiaryHost? _diaryHost;
    private RankBadgesHost? _ranksHost;
    private WantedSession? _wanted;

    /// <summary>
    /// Активная сессия розыска (для пункта «Розыск»). <see langword="null"/> — пункт не показывается
    /// (например, пауза в хабе до старта смены: розыск живёт только внутри рейса).
    /// </summary>
    public WantedSession? Wanted
    {
        get => _wanted;
        set
        {
            _wanted = value;
            if (_open)
            {
                BuildItems();
                _selected = Math.Clamp(_selected, 0, Math.Max(0, _items.Count - 1));
                QueueRedraw();
            }
        }
    }

    /// <summary>Разрешены ли отладочные правонарушения на экране розыска (сеть — нет).</summary>
    public bool WantedDemosEnabled { get; set; } = true;

    /// <summary>
    /// Мировой сид для пустого прогресса знаков отличия; владелец паузы задаёт его до открытия
    /// экрана «Знаки и ранги» (0 — прогресс уже записан на диск).
    /// </summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Экран «Знаки и ранги» открыт поверх паузы.</summary>
    public bool RanksOpen => _ranksHost?.IsOpen ?? false;

    /// <summary>Игрок выбрал способ сброса розыска на экране «Розыск».</summary>
    public event Action<WantedResetMethod>? WantedResetRequested;

    /// <summary>Игрок нажал отладочное правонарушение на экране «Розыск».</summary>
    public event Action<WantedPlayerAction>? WantedActionRequested;
    private SaveSlotsPanel? _slots;
    private SaveDecision _saveDecision = SaveDecision.Allow;

    /// <summary>
    /// Панель открыта логически (сразу после <c>Open</c>; во время портального
    /// открытия/закрытия <c>Visible</c> может меняться на пике перехода).
    /// </summary>
    public bool IsOpen => _open;

    /// <summary>Открыт вложенный оверлей («Настройки», «Путеводитель» или слоты).</summary>
    public bool SubpanelOpen => (_settings?.IsOpen ?? false) || (_guide?.IsOpen ?? false)
        || (_wantedPanel?.IsOpen ?? false) || (_achievementsPanel?.IsOpen ?? false)
        || (_ranksHost?.IsOpen ?? false) || (_slots?.IsOpen ?? false)
        || (_diaryHost?.IsOpen ?? false);

    /// <summary>
    /// Путеводитель открыт поверх паузы. Владелец паузы передаёт это в
    /// <see cref="HudOverlayKind.Guide"/>, чтобы HUD-политика считала путеводитель верхней модалкой.
    /// </summary>
    public bool GuideOpen => _guide?.IsOpen ?? false;

    /// <summary>
    /// Дневник пилота, общий с полётом и хабом. <see langword="null"/> — пункт «Дневник» не
    /// показывается (например, экран без игрового мира).
    /// </summary>
    public DiaryHost? Diary
    {
        get => _diaryHost;
        set
        {
            if (ReferenceEquals(_diaryHost, value))
            {
                return;
            }

            if (_diaryHost is not null)
            {
                _diaryHost.Closed -= OnDiaryHostClosed;
            }

            _diaryHost = value;
            if (value is not null)
            {
                value.Closed += OnDiaryHostClosed;
            }

            if (_open)
            {
                BuildItems();
                _selected = Math.Clamp(_selected, 0, Math.Max(0, _items.Count - 1));
                QueueRedraw();
            }
        }
    }


    /// <summary>Игрок выбрал «Продолжить» (Esc/B/Start в списке).</summary>
    public event Action? ResumeRequested;

    /// <summary>Игрок подтвердил выход из паузы (после подсостояния подтверждения).</summary>
    public event Action<PauseLeaveKind>? LeaveRequested;

    /// <summary>
    /// Игрок подтвердил «Завершить смену сейчас»: вид полёта отправляет <c>AbandonRunCommand</c>
    /// (в одиночной игре или на хосте) и показывает «Полётный лист».
    /// </summary>
    public event Action? FinishRunRequested;

    /// <summary>Игрок выбрал «Журнал заданий»: вид полёта закрывает паузу и открывает журнал.</summary>
    public event Action? QuestJournalRequested;

    /// <summary>
    /// Игрок выбрал «Сохранить»/«Загрузить»: вид полёта открывает панель слотов с актуальными
    /// метаданными и политикой записи.
    /// </summary>
    public event Action<SaveSlotsMode>? SlotMenuRequested;

    /// <summary>Игрок выбрал слот в панели слотов (запись или загрузка — зависит от режима).</summary>
    public event Action<SaveSlotId>? SlotChosen;

    /// <summary>Панель слотов открыта поверх паузы (ввод принадлежит ей).</summary>
    public bool SlotsOpen => _slots?.IsOpen ?? false;

    /// <summary>
    /// Разрешение политики сохранений на момент открытия паузы: причина отказа видна в пункте
    /// «Сохранить», а панель слотов показывает её же.
    /// </summary>
    public SaveDecision SaveBlockDecision
    {
        get => _saveDecision;
        set => _saveDecision = value;
    }

    /// <summary>
    /// Открывает вложенную панель слотов (запись/чтение) с готовыми метаданными.
    /// </summary>
    /// <param name="mode">Запись или чтение.</param>
    /// <param name="slots">Метаданные слотов в порядке отображения.</param>
    /// <param name="decision">Политика записи; по умолчанию — текущая (<see cref="SaveBlockDecision"/>).</param>
    /// <param name="selected">Слот, на котором стоит курсор.</param>
    /// <param name="note">Строка-подсказка для футера панели.</param>
    public void OpenSlots(
        SaveSlotsMode mode,
        IReadOnlyList<SaveSlotMetadata> slots,
        SaveDecision? decision = null,
        SaveSlotId? selected = null,
        string? note = null)
    {
        EnsureSlots();
        if (_slots is null)
        {
            return;
        }

        _slots.Open(mode, slots, decision ?? _saveDecision, selected);
        if (!string.IsNullOrWhiteSpace(note))
        {
            _slots.SetNote(note);
        }

        QueueRedraw();
    }

    /// <summary>Обновляет список слотов в открытой панели.</summary>
    /// <param name="slots">Новые метаданные.</param>
    public void UpdateSlots(IReadOnlyList<SaveSlotMetadata> slots) => _slots?.SetSlots(slots);

    /// <summary>Показывает результат записи/ошибку в футере панели слотов.</summary>
    /// <param name="note">Текст (пустая строка убирает подсказку).</param>
    public void SetSlotNote(string note) => _slots?.SetNote(note);

    /// <summary>Блокирует панель слотов на время файловой операции.</summary>
    /// <param name="busy">Идёт запись/чтение.</param>
    public void SetSlotsBusy(bool busy) => _slots?.SetBusy(busy);

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        FocusMode = FocusModeEnum.None;
        Theme = PsxMenuTheme.Create();
        Visible = false;
        SetProcess(true);
    }

    /// <summary>
    /// Показывает панель в нужном сетевом режиме. <paramref name="sessionInfo"/> — короткая строка
    /// о сессии (комната/пинг); в одиночной игре передаётся пустая строка.
    /// </summary>
    /// <param name="mode">Режим (одиночный/хост/клиент) — влияет на тексты и пункт выхода.</param>
    /// <param name="sessionInfo">Строка сессии для шапки панели (может быть пустой).</param>
    /// <param name="runActive">Идёт ли сейчас активная смена (показывает пункт «Завершить смену сейчас»).</param>
    public void Open(PauseMenuMode mode, string sessionInfo, bool runActive = true)
        => Open(mode, sessionInfo, PauseMenuContext.Flight, hubFromContinue: false, runActive);

    /// <summary>
    /// Показывает паузу в 3D-хабе станции (запуск из главного меню: «Новая игра» или «Продолжить»).
    /// Пункт выхода подписывается под контекст: отмена новой игры или выход из текущей сессии.
    /// </summary>
    /// <param name="stationName">Название станции для строки сессии (может быть пустой).</param>
    /// <param name="hubFromContinue"><see langword="true"/> — хаб открыт кнопкой «Продолжить».</param>
    public void OpenForStation(string stationName, bool hubFromContinue = false)
        => OpenForStation(stationName, PauseMenuMode.Single, string.Empty, hubFromContinue);

    /// <summary>
    /// Показывает паузу в 3D-хабе станции с учётом текущего сетевого режима (доковый хаб поверх полёта):
    /// в сети пункты выхода работают как «Закрыть комнату»/«Покинуть комнату», симуляция не встаёт.
    /// </summary>
    /// <param name="stationName">Название станции для строки сессии (может быть пустой).</param>
    /// <param name="mode">Режим панели: одиночный, хост или клиент.</param>
    /// <param name="sessionInfo">Строка сессии (комната/роль/пинг) для сетевых режимов; может быть пустой.</param>
    /// <param name="hubFromContinue"><see langword="true"/> — хаб открыт кнопкой «Продолжить».</param>
    /// <param name="dockedRun">
    /// <see langword="true"/> — доковый хаб поверх активной смены (SystemFlightView): в одиночной игре
    /// пауза замораживает смену, а выход в меню теряет прогресс смены, как в полётной паузе.
    /// </param>
    public void OpenForStation(string stationName, PauseMenuMode mode, string sessionInfo, bool hubFromContinue = false, bool dockedRun = false)
    {
        string station = string.IsNullOrWhiteSpace(stationName) ? string.Empty : $"СТАНЦИЯ «{stationName}»";
        string info;
        if (mode == PauseMenuMode.Single)
        {
            info = station;
        }
        else
        {
            string session = string.IsNullOrWhiteSpace(sessionInfo) ? string.Empty : sessionInfo.Trim();
            info = session.Length == 0 ? station : (station.Length == 0 ? session : $"{session} · {station}");
        }

        Open(mode, info, PauseMenuContext.StationHub, hubFromContinue, runActive: false);
        _stationRun = dockedRun && mode == PauseMenuMode.Single;
    }

    private void Open(PauseMenuMode mode, string sessionInfo, PauseMenuContext context, bool hubFromContinue, bool runActive)
    {
        _mode = mode;
        _context = context;
        _hubFromContinue = hubFromContinue;
        _stationRun = false;
        _runActive = runActive;
        _sessionInfo = sessionInfo ?? string.Empty;
        BuildItems();
        _selected = 0;
        _confirming = false;
        _confirmPending = false;
        _confirmHover = -1;
        _confirmCooldown.Cancel();
        _confirmMouseHeld = false;
        _confirmTouchHeld = false;
        _animTime = 0f;
        _touch.Reset();
        _slots?.Close();
        // Новый показ паузы всегда начинается с закрытого путеводителя и без защитной паузы.
        _guideModal.Reset();
        _open = true;
        AudioDirector.PlayUi(UiCue.PanelOpen);
        QueueRedraw();
        UiPortalTransition.Run(this, () =>
        {
            if (!_open)
            {
                return;
            }

            Visible = true;
            QueueRedraw();
        });
    }

    private bool IsStationHub => _context == PauseMenuContext.StationHub;

    /// <summary>
    /// Есть ли незаписанный прогресс смены, который выход в меню уничтожит: активная смена в полёте
    /// (в т.ч. пауза интерьера) или доковый хаб поверх неё. В хабе до старта смены (отмена новой игры,
    /// «Продолжить» из главного меню) и без сессии терять нечего.
    /// </summary>
    private bool HasUnsavedRun => _runActive || _stationRun;

    /// <summary>
    /// Нужен ли удерживаемый шаг подтверждения для этого вида выхода. Выход в меню без незаписанной
    /// смены выполняется сразу (см. <see cref="MenuExitPolicy"/>); закрытие/покидание комнаты и выход
    /// из игры затрагивают других игроков или закрывают приложение — подтверждение всегда.
    /// </summary>
    private bool RequiresHold(PauseLeaveKind kind)
        => kind != PauseLeaveKind.ToMenu || MenuExitPolicy.RequiresHold(HasUnsavedRun);

    /// <summary>Сколько секунд держать «да» в текущем подтверждении (выход в меню — 2 с, остальное — 3 с), с.</summary>
    private float CurrentConfirmHoldSeconds => _confirmKind switch
    {
        PauseLeaveKind.ToMenu or PauseLeaveKind.CloseRoom or PauseLeaveKind.LeaveRoom
            => MenuExitConfirmHoldSeconds,
        _ => ConfirmHoldSeconds,
    };

    /// <summary>Подпись длительности для текстов панели: «2 с»/«3 с» (без дробной части у целых).</summary>
    private static string HoldSecondsLabel(float seconds)
        => seconds.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " с";

    /// <summary>Скрывает панель и закрывает вложенные оверлеи, снимая их контексты ввода.</summary>
    /// <param name="playSound">Проигрывать ли звук закрытия панели.</param>
    /// <param name="animate">
    /// true — короткий портальный переход (панель скрывается на пике); false — скрыть немедленно
    /// (выход из игры, очистка при уничтожении сцены).
    /// </param>
    public void Close(bool playSound = true, bool animate = true)
    {
        if (!_open)
        {
            if (!animate)
            {
                Visible = false;
                _confirming = false;
                _confirmPending = false;
                UiPortalTransition.ReleaseFocusInside(this);
            }

            return;
        }

        _open = false;
        _confirmPending = false;
        _confirming = false;
        _confirmHover = -1;
        _confirmCooldown.Cancel();
        _confirmMouseHeld = false;
        _confirmTouchHeld = false;
        _touch.Reset();
        CloseSubpanels();
        UiPortalTransition.ReleaseFocusInside(this);
        if (playSound)
        {
            AudioDirector.PlayUi(UiCue.PanelClose);
        }

        if (!animate)
        {
            Visible = false;
            UiPortalTransition.ReleaseFocusInside(this);
            QueueRedraw();
            return;
        }

        UiPortalTransition.Run(this, () =>
        {
            if (_open)
            {
                return;
            }

            Visible = false;
            UiPortalTransition.ReleaseFocusInside(this);
            QueueRedraw();
        });
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        // Панель паузы рисуется в кадре 640×480: при Expand/масштабе UI кадр центрируется.
        UiDesignFrame.Apply(this);

        if (!_open || !Visible)
        {
            _touch.Reset();
            return;
        }

        // Сверяем путеводитель с его контекстом ввода каждый кадр: закрытая панель не должна
        // оставлять GuideModal в стеке (иначе Esc уходит в несуществующую модалку).
        switch (_guideModal.Sync(GuideOpen))
        {
            case ModalContextRequest.Push:
                Controls.Push(InputContext.GuideModal);
                break;

            case ModalContextRequest.Pop when Controls.In(InputContext.GuideModal):
                Controls.Pop(InputContext.GuideModal);
                break;
        }

        // Настройки, путеводитель и слоты — модальные дочерние оверлеи: их ввод обрабатывают они сами.
        if (_settings is { IsOpen: true } || _guide is { IsOpen: true }
            || _wantedPanel is { IsOpen: true } || _achievementsPanel is { IsOpen: true }
            || _ranksHost is { IsOpen: true } || _slots is { IsOpen: true }
            || _diaryHost is { IsOpen: true })
        {
            _touch.Reset();
            if (_guide is { IsOpen: true })
            {
                HandleGuideKeys();
            }

            QueueRedraw();
            return;
        }

        // Идёт портальный переход списка/подтверждения: не принимаем ввод до пика.
        if (_confirmPending)
        {
            QueueRedraw();
            return;
        }

        float dt = (float)Math.Clamp(delta, 0.0, 0.1);
        _animTime += dt;

        PointerGestureEvent? gesture = _touch.Poll(PointerGestureTracker.NowMs);
        if (gesture is { Kind: PointerGestureKind.LongPress })
        {
            HandleBackGesture();
            return;
        }

        if (_confirming)
        {
            if (Controls.PressedOnce(InputAction.UiPause) || Controls.PressedOnce(InputAction.UiBack))
            {
                CancelConfirm();
                return;
            }

            bool held = IsConfirmHeld();
            if (held)
            {
                if (!_confirmCooldown.IsActive)
                {
                    _confirmCooldown.Begin(CurrentConfirmHoldSeconds);
                    AudioDirector.PlayUi(UiCue.Click, -6f);
                }

                if (_confirmCooldown.Advance(dt, held: true))
                {
                    ExecuteConfirm();
                    return;
                }
            }
            else if (_confirmCooldown.IsActive)
            {
                _confirmCooldown.Cancel();
                AudioDirector.PlayUi(UiCue.Back, -8f);
            }

            QueueRedraw();
            return;
        }

        // H/F1 — переключатель путеводителя и в паузе: первое нажатие открывает его прямо из списка,
        // второе (уже внутри панели) закрывает. Защитная пауза закрытия не даёт «воскресить» панель.
        if (Controls.PressedOnce(InputAction.FlightGuide)
            || (Controls.PressedOnce(InputAction.GuideToggle) && Controls.LastDevice != InputDeviceKind.KeyboardMouse))
        {
            if (_guideModal.OpenFromToggle(PanelToggleClock()) == ModalContextRequest.Push)
            {
                OpenGuide();
            }

            return;
        }

        if (Controls.PressedOnce(InputAction.UiPause) || Controls.PressedOnce(InputAction.UiBack))
        {
            ResumeRequested?.Invoke();
            return;
        }

        // U в самой паузе — быстрый вход в «Дневник пилота» без навигации по списку
        // (на клавиатуре это основной путь; пункт списка остаётся для мыши/геймпада).
        if (Controls.PressedOnce(InputAction.Diary))
        {
            OpenDiary();
            return;
        }

        if (Controls.RepeatPressed(InputAction.UiUp))
        {
            MoveSelection(-1);
        }
        else if (Controls.RepeatPressed(InputAction.UiDown))
        {
            MoveSelection(1);
        }
        else if (Controls.PressedOnce(InputAction.UiConfirm))
        {
            ActivateSelected();
            return;
        }

        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (!_open || !Visible || SubpanelOpen || _confirmPending)
        {
            return;
        }

        if (@event is InputEventScreenTouch confirmTouch && _confirming)
        {
            Vector2 confirmLocal = PointerGestureTracker.ToLocal(this, confirmTouch.Position);
            if (confirmTouch.Pressed)
            {
                if (GetConfirmRect(true).ExpandToTouch().HasPoint(confirmLocal))
                {
                    _confirmTouchHeld = true;
                    GetViewport().SetInputAsHandled();
                }
                else if (GetConfirmRect(false).ExpandToTouch().HasPoint(confirmLocal))
                {
                    CancelConfirm();
                    GetViewport().SetInputAsHandled();
                }
            }
            else if (_confirmTouchHeld)
            {
                _confirmTouchHeld = false;
                GetViewport().SetInputAsHandled();
            }

            return;
        }

        if (_confirming || @event is not (InputEventScreenTouch or InputEventScreenDrag))
        {
            return;
        }

        Vector2 local = PointerGestureTracker.ToLocal(this, GetTouchPosition(@event));
        PointerGestureEvent? gesture = _touch.ProcessTouch(@event, local, PointerGestureTracker.NowMs);
        switch (gesture?.Kind)
        {
            case PointerGestureKind.Tap:
                GetViewport().SetInputAsHandled();
                HandlePointerTap(new Vector2(gesture.Value.X, gesture.Value.Y));
                break;
            case PointerGestureKind.LongPress:
                GetViewport().SetInputAsHandled();
                HandleBackGesture();
                break;
            case PointerGestureKind.DragBegin:
            case PointerGestureKind.Drag:
            case PointerGestureKind.DragEnd:
            case PointerGestureKind.Cancel:
                GetViewport().SetInputAsHandled();
                break;
        }
    }

    /// <inheritdoc />
    public override void _GuiInput(InputEvent @event)
    {
        if (!_open || !Visible || SubpanelOpen || _confirmPending || PointerGestureTracker.IsEmulatedMouse(@event))
        {
            return;
        }

        switch (@event)
        {
            case InputEventMouseMotion motion:
            {
                if (_confirming)
                {
                    UpdateConfirmHover(motion.Position);
                    return;
                }

                // Смена режима мыши на Visible у верхней границы кадра присылает нулевое движение
                // с текущей позицией курсора: не перехватываем ею выбор, пока игрок реально не двинет мышью.
                if (motion.Relative.LengthSquared() < 0.01f)
                {
                    return;
                }

                int hovered = HitTestItem(motion.Position);
                if (hovered >= 0 && hovered != _selected)
                {
                    _selected = hovered;
                    AudioDirector.PlayUi(UiCue.Hover, -6f);
                    QueueRedraw();
                }

                break;
            }

            case InputEventMouseButton mouseButton:
            {
                if (mouseButton.ButtonIndex == MouseButton.Left && !mouseButton.Pressed)
                {
                    if (_confirmMouseHeld)
                    {
                        _confirmMouseHeld = false;
                        AcceptEvent();
                    }

                    return;
                }

                if (!mouseButton.Pressed)
                {
                    return;
                }

                if (mouseButton.ButtonIndex == MouseButton.Right)
                {
                    AcceptEvent();
                    HandleBackGesture();
                    return;
                }

                if (mouseButton.ButtonIndex != MouseButton.Left)
                {
                    return;
                }

                AcceptEvent();
                if (_confirming)
                {
                    if (GetConfirmRect(true).Grow(4f).HasPoint(mouseButton.Position))
                    {
                        _confirmMouseHeld = true;
                    }
                    else if (GetConfirmRect(false).Grow(4f).HasPoint(mouseButton.Position))
                    {
                        CancelConfirm();
                    }

                    return;
                }

                int index = HitTestItem(mouseButton.Position);
                if (index >= 0)
                {
                    _selected = index;
                    ActivateSelected();
                }

                break;
            }
        }
    }

    private void HandleBackGesture()
    {
        if (_confirming)
        {
            CancelConfirm();
            return;
        }

        ResumeRequested?.Invoke();
    }

    private void HandlePointerTap(Vector2 position)
    {
        if (_confirming)
        {
            return;
        }

        int index = HitTestItem(position);
        if (index >= 0)
        {
            _selected = index;
            ActivateSelected();
        }
    }

    private void UpdateConfirmHover(Vector2 position)
    {
        int hovered = GetConfirmRect(true).Grow(4f).HasPoint(position)
            ? 1
            : GetConfirmRect(false).Grow(4f).HasPoint(position) ? 0 : -1;
        if (hovered == _confirmHover)
        {
            return;
        }

        _confirmHover = hovered;
        if (hovered >= 0)
        {
            AudioDirector.PlayUi(UiCue.Hover, -6f);
        }

        QueueRedraw();
    }

    private static Vector2 GetTouchPosition(InputEvent @event) => @event switch
    {
        InputEventScreenTouch touch => touch.Position,
        InputEventScreenDrag drag => drag.Position,
        _ => Vector2.Zero,
    };

    /// <inheritdoc />
    public override void _Draw()
    {
        // Пока открыта панель слотов, она рисует собственный затемнённый кадр — пауза не дублируется.
        if (_slots is { IsOpen: true })
        {
            return;
        }

        Font font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        Vector2 size = Size;
        if (size.X < 1f || size.Y < 1f)
        {
            size = new Vector2(640f, 480f);
        }

        DrawRect(new Rect2(Vector2.Zero, size), Backdrop);

        Rect2 panel = GetPanelRect(size);
        float x = panel.Position.X;
        float y = panel.Position.Y;
        float w = panel.Size.X;
        float h = panel.Size.Y;

        DrawRect(panel, PanelBg);
        DrawRect(panel, RunUiFormat.Green, false, 2f);
        DrawRect(
            new Rect2(panel.Position + new Vector2(PanelMarginOuter, PanelMarginOuter),
                panel.Size - new Vector2(PanelMarginOuter * 2f, PanelMarginOuter * 2f)),
            RunUiFormat.WithAlpha(RunUiFormat.Cyan, 0.55f),
            false,
            1f);
        DrawRect(
            new Rect2(panel.Position + new Vector2(PanelInnerBorderInset, PanelInnerBorderInset),
                panel.Size - new Vector2(PanelInnerBorderInset * 2f, PanelInnerBorderInset * 2f)),
            RunUiFormat.DimBorder,
            false,
            1f);

        DrawString(
            font,
            new Vector2(x + ItemInsetX, y + TitleBaselineOffset),
            _mode == PauseMenuMode.Single ? "ПАУЗА" : "ПАУЗА · СЕТЬ",
            HorizontalAlignment.Left,
            -1f,
            TitleFontSize,
            RunUiFormat.Green);

        string subtitle = _mode == PauseMenuMode.Single
            ? (IsStationHub
                ? (_stationRun ? "СИМУЛЯЦИЯ НА ПАУЗЕ · СМЕНА ОСТАНОВЛЕНА" : "СТАНЦИЯ НА ПАУЗЕ · ИГРОК ЗАМЕР")
                : "СИМУЛЯЦИЯ НА ПАУЗЕ · СМЕНА ОСТАНОВЛЕНА")
            : "СИМУЛЯЦИЯ ПРОДОЛЖАЕТСЯ — ВЫ В СЕТЕВОЙ ИГРЕ";
        DrawString(
            font,
            new Vector2(x + ItemInsetX, y + SubtitleBaselineOffset),
            RunUiFormat.FitSingleLine(font, subtitle, w - ItemInsetX * 2f, SubtitleFontSize),
            HorizontalAlignment.Left,
            -1f,
            SubtitleFontSize,
            _mode == PauseMenuMode.Single ? RunUiFormat.Cyan : RunUiFormat.Yellow);

        if (_sessionInfo.Length > 0)
        {
            DrawString(
                font,
                new Vector2(x + ItemInsetX, y + SessionBaselineOffset),
                RunUiFormat.FitSingleLine(font, _sessionInfo, w - ItemInsetX * 2f, SessionFontSize),
                HorizontalAlignment.Left,
                -1f,
                SessionFontSize,
                RunUiFormat.TextDim);
        }

        DrawLine(
            new Vector2(x + 12f, y + HeaderLineOffset),
            new Vector2(x + w - 12f, y + HeaderLineOffset),
            RunUiFormat.DimBorder,
            1f);

        if (_confirming)
        {
            DrawConfirmation(font, panel);
        }
        else
        {
            DrawItems(font, panel);
        }

        DrawLine(
            new Vector2(x + 12f, y + h - FooterLineFromBottom),
            new Vector2(x + w - 12f, y + h - FooterLineFromBottom),
            RunUiFormat.DimBorder,
            1f);
        DrawString(
            font,
            new Vector2(x + 12f, y + h - FooterBaselineFromBottom),
            RunUiFormat.FitSingleLine(font, FooterHint(), w - 24f, FooterFontSize),
            HorizontalAlignment.Center,
            w - 24f,
            FooterFontSize,
            RunUiFormat.TextDim);
    }

    private static bool KeyboardHints => Controls.HintDevice == InputDeviceKind.KeyboardMouse;

    private string FooterHint()
    {
        if (_confirming)
        {
            if (_confirmCooldown.IsActive)
            {
                string busy = DangerButtonFx.BusyLabel("ДЕРЖИТЕ", _confirmCooldown.Percent);
                return KeyboardHints ? busy + " · отпустите/Esc — отмена" : busy + " · отпустите/B — отмена";
            }

            return KeyboardHints
                ? "Удерживайте Enter/Space на «да» " + HoldSecondsLabel(CurrentConfirmHoldSeconds) + " · Esc — нет"
                : "Удерживайте A на «да» " + HoldSecondsLabel(CurrentConfirmHoldSeconds) + " · B — нет";
        }

        return KeyboardHints
            ? "W/S или ↑/↓ — выбор · Enter — выбрать · J — знаки и ранги · Esc — продолжить"
            : "D-pad — выбор · A — выбрать · B — продолжить";
    }

    private bool IsConfirmHeld()
    {
        if (Controls.IsPressed(InputAction.UiConfirm))
        {
            return true;
        }

        if (_confirmMouseHeld)
        {
            if (!Godot.Input.IsMouseButtonPressed(MouseButton.Left)
                || !GetConfirmRect(true).Grow(4f).HasPoint(GetLocalMousePosition()))
            {
                _confirmMouseHeld = false;
            }
            else
            {
                return true;
            }
        }

        return _confirmTouchHeld;
    }

    private void ExecuteConfirm() => ResolveLeave(_confirmKind, heldConfirm: true);

    /// <summary>
    /// Выход в меню без подтверждения: незаписанной смены нет (пре-ран/нет сессии), терять нечего,
    /// поэтому ни диалога, ни удержания не показываем — игрок уходит сразу.
    /// </summary>
    /// <param name="kind">Вид выхода (на практике — <see cref="PauseLeaveKind.ToMenu"/>).</param>
    private void ExecuteLeaveImmediately(PauseLeaveKind kind) => ResolveLeave(kind, heldConfirm: false);

    /// <summary>Снимает состояние подтверждения и передаёт решение виду полёта/меню.</summary>
    /// <param name="kind">Вид выхода.</param>
    /// <param name="heldConfirm">
    /// <see langword="true"/> — «да» подтверждено удержанием; <see langword="false"/> — выход сразу.
    /// </param>
    private void ResolveLeave(PauseLeaveKind kind, bool heldConfirm)
    {
        if (_confirmPending)
        {
            return;
        }

        _confirmCooldown.Cancel();
        _confirmMouseHeld = false;
        _confirmTouchHeld = false;
        _confirming = false;
        _confirmHover = -1;
        if (kind == PauseLeaveKind.FinishRun)
        {
            AudioDirector.PlayUi(UiCue.Confirm);
            FinishRunRequested?.Invoke();
            QueueRedraw();
            return;
        }

        AudioDirector.PlayUi(heldConfirm ? (kind == PauseLeaveKind.Quit ? UiCue.Back : UiCue.Denied) : UiCue.Confirm);
        LeaveRequested?.Invoke(kind);
    }

    /// <summary>Входит в подсостояние подтверждения через короткий портальный переход.</summary>
    private void BeginConfirm(PauseLeaveKind kind)
    {
        if (_confirming || _confirmPending || !_open)
        {
            return;
        }

        _confirmPending = true;
        _confirmHover = -1;
        _confirmCooldown.Cancel();
        _confirmMouseHeld = false;
        _confirmTouchHeld = false;
        Controls.RequireRelease(InputAction.UiConfirm);
        AudioDirector.PlayUi(UiCue.Click);
        UiPortalTransition.Run(this, () =>
        {
            _confirmPending = false;
            if (!_open)
            {
                return;
            }

            _confirming = true;
            _confirmKind = kind;
            QueueRedraw();
        });
        QueueRedraw();
    }

    /// <summary>Отменяет подтверждение (Esc/B/«нет») через короткий портальный переход.</summary>
    private void CancelConfirm()
    {
        if (!_confirming || _confirmPending || !_open)
        {
            return;
        }

        _confirmPending = true;
        _confirmHover = -1;
        _confirmCooldown.Cancel();
        _confirmMouseHeld = false;
        _confirmTouchHeld = false;
        AudioDirector.PlayUi(UiCue.Back);
        UiPortalTransition.Run(this, () =>
        {
            _confirmPending = false;
            if (!_open)
            {
                return;
            }

            _confirming = false;
            QueueRedraw();
        });
        QueueRedraw();
    }

    private bool HasFinishRunItem => _items.Contains(PauseItem.FinishRun);

    /// <summary>Шаг строки списка: при 10+ пунктах уплотняется, чтобы панель влезала в 480 px.</summary>
    private float ItemStride => _items.Count > 10 ? 25f : _items.Count > 9 ? 28f : ItemHeight + ItemGap;

    /// <summary>Высота прямоугольника пункта (уплотняется вместе с шагом).</summary>
    private float ItemBoxHeight => _items.Count > 10 ? 23f : _items.Count > 9 ? 25f : ItemHeight;

    /// <summary>Высота списка пунктов (растёт с новыми пунктами: сохранение/загрузка).</summary>
    private float ItemsHeight => _items.Count * ItemStride;

    /// <summary>Строка описания выбранного пункта под списком.</summary>
    private float DescriptionBaseline => ItemsTopOffset + ItemsHeight + DescriptionGapFromItems;

    /// <summary>Высота панели считается по числу пунктов, чтобы ничего не вылезало за 480 px.</summary>
    private float CurrentPanelHeight => Math.Min(DescriptionBaseline + FooterReserve, 460f);

    private Rect2 GetPanelRect(Vector2 size) => new(
        (size.X - PanelWidth) * 0.5f,
        (size.Y - CurrentPanelHeight) * 0.5f,
        PanelWidth,
        CurrentPanelHeight);

    private Rect2 GetItemRect(int index)
    {
        Vector2 size = Size;
        if (size.X < 1f || size.Y < 1f)
        {
            size = new Vector2(640f, 480f);
        }

        Rect2 panel = GetPanelRect(size);
        float top = panel.Position.Y + ItemsTopOffset + (index * ItemStride);
        return new Rect2(panel.Position.X + ItemInsetX, top, panel.Size.X - (ItemInsetX * 2f), ItemBoxHeight);
    }

    private Rect2 GetConfirmRect(bool yes)
    {
        Vector2 size = Size;
        if (size.X < 1f || size.Y < 1f)
        {
            size = new Vector2(640f, 480f);
        }

        Rect2 panel = GetPanelRect(size);
        float boxTop = panel.Position.Y + ConfirmBoxTopOffset;
        float totalWidth = (ConfirmButtonWidth * 2f) + ConfirmButtonGap;
        float left = panel.Position.X + ((panel.Size.X - totalWidth) * 0.5f);
        float buttonY = boxTop + ConfirmBoxHeight - ConfirmButtonHeight - ConfirmButtonBottomInset;
        return new Rect2(yes ? left : left + ConfirmButtonWidth + ConfirmButtonGap, buttonY, ConfirmButtonWidth, ConfirmButtonHeight);
    }

    private int HitTestItem(Vector2 position)
    {
        for (int i = 0; i < _items.Count; i++)
        {
            if (GetItemRect(i).HasPoint(position))
            {
                return i;
            }
        }

        return -1;
    }

    /// <inheritdoc />
    public bool IsHandTarget(Vector2 localPosition)
    {
        if (!_open || !Visible || SubpanelOpen || _confirmPending || _slots is { IsOpen: true })
        {
            return false;
        }

        if (_confirming)
        {
            // В подтверждении интерактивны только две кнопки, остальное — текст.
            return GetConfirmRect(true).Grow(4f).HasPoint(localPosition)
                || GetConfirmRect(false).Grow(4f).HasPoint(localPosition);
        }

        return HitTestItem(localPosition) >= 0;
    }

    private void MoveSelection(int delta)
    {
        if (_items.Count == 0)
        {
            return;
        }

        int count = _items.Count;
        int next = ((_selected + delta) % count + count) % count;
        if (next == _selected)
        {
            return;
        }

        _selected = next;
        AudioDirector.PlayUi(UiCue.Hover);
    }

    private void ActivateSelected()
    {
        if (_selected < 0 || _selected >= _items.Count)
        {
            return;
        }

        switch (_items[_selected])
        {
            case PauseItem.Continue:
                AudioDirector.PlayUi(UiCue.Confirm);
                ResumeRequested?.Invoke();
                break;

            case PauseItem.SaveAction:
                AudioDirector.PlayUi(UiCue.Click);
                SlotMenuRequested?.Invoke(SaveSlotsMode.Save);
                break;

            case PauseItem.LoadAction:
                AudioDirector.PlayUi(UiCue.Click);
                SlotMenuRequested?.Invoke(SaveSlotsMode.Load);
                break;

            case PauseItem.Settings:
                OpenSettings();
                break;

            case PauseItem.Guide:
                OpenGuide();
                break;

            case PauseItem.Diary:
                OpenDiary();
                break;

            case PauseItem.Achievements:
                OpenAchievements();
                break;

            case PauseItem.Ranks:
                OpenRanks();
                break;

            case PauseItem.Wanted:
                OpenWanted();
                break;

            case PauseItem.QuestJournal:
                AudioDirector.PlayUi(UiCue.Click);
                QuestJournalRequested?.Invoke();
                break;

            case PauseItem.FinishRun:
                if (_mode == PauseMenuMode.Client)
                {
                    // Завершение смены — host-only команда; клиенту показываем отказ без подтверждения.
                    AudioDirector.PlayUi(UiCue.Denied);
                    break;
                }

                BeginConfirm(PauseLeaveKind.FinishRun);
                break;

            case PauseItem.Leave:
                if (!RequiresHold(PendingLeaveKind))
                {
                    // Незаписанной смены нет (пре-ран/нет сессии) — терять нечего: выходим сразу.
                    ExecuteLeaveImmediately(PendingLeaveKind);
                    break;
                }

                BeginConfirm(PendingLeaveKind);
                break;

            case PauseItem.Quit:
                BeginConfirm(PauseLeaveKind.Quit);
                break;
        }

        QueueRedraw();
    }

    private PauseLeaveKind PendingLeaveKind => _mode switch
    {
        PauseMenuMode.Host => PauseLeaveKind.CloseRoom,
        PauseMenuMode.Client => PauseLeaveKind.LeaveRoom,
        _ => PauseLeaveKind.ToMenu,
    };

    private void BuildItems()
    {
        _items.Clear();
        _items.Add(PauseItem.Continue);
        if (!IsStationHub)
        {
            _items.Add(PauseItem.SaveAction);
            _items.Add(PauseItem.LoadAction);
        }

        _items.Add(PauseItem.Settings);
        _items.Add(PauseItem.Guide);
        if (_diaryHost is { IsConfigured: true })
        {
            _items.Add(PauseItem.Diary);
        }

        _items.Add(PauseItem.Achievements);
        _items.Add(PauseItem.Ranks);
        if (_wanted is not null)
        {
            _items.Add(PauseItem.Wanted);
        }

        if (!IsStationHub)
        {
            _items.Add(PauseItem.QuestJournal);
        }
        if (_runActive && !IsStationHub)
        {
            _items.Add(PauseItem.FinishRun);
        }

        _items.Add(PauseItem.Leave);
        _items.Add(PauseItem.Quit);
    }

    private string ItemLabel(PauseItem item) => item switch
    {
        PauseItem.Continue => "Продолжить",
        PauseItem.SaveAction => _mode == PauseMenuMode.Client
            ? "Сохранить (только хост)"
            : "Сохранить",
        PauseItem.LoadAction => _mode == PauseMenuMode.Single ? "Загрузить" : "Загрузить (только одиночная)",
        PauseItem.Settings => "Настройки",
        PauseItem.Guide => "Путеводитель",
        PauseItem.Diary => "Дневник пилота",
        PauseItem.Achievements => "Достижения",
        PauseItem.Ranks => "Знаки и ранги",
        PauseItem.Wanted => "Розыск",
        PauseItem.QuestJournal => "Журнал заданий",
        PauseItem.FinishRun => _mode == PauseMenuMode.Client
            ? "Завершить смену сейчас (только хост)"
            : "Завершить смену сейчас",
        PauseItem.Leave => _mode switch
        {
            PauseMenuMode.Host => "Закрыть комнату и выйти в меню",
            PauseMenuMode.Client => "Покинуть комнату",
            _ => IsStationHub
                ? (_stationRun
                    ? "В меню (смена будет потеряна)"
                    : (_hubFromContinue ? "В меню (выйти в меню)" : "В меню (отменить новую игру)"))
                : "В меню (смена будет потеряна)",
        },
        PauseItem.Quit => "Выход из игры",
        _ => string.Empty,
    };

    private string ItemDescription(PauseItem item) => item switch
    {
        PauseItem.Continue => IsStationHub
            ? "Вернуться на станцию — мышь снова захвачена."
            : "Вернуться в полёт — мышь снова захвачена.",
        PauseItem.SaveAction => _saveDecision.Allowed
            ? "Ручные слоты и быстрое сохранение (F5)."
            : "Сохранить сейчас нельзя: " + _saveDecision.Message,
        PauseItem.LoadAction => _mode == PauseMenuMode.Single
            ? "Ручные, быстрые и автосохранения (F9 — быстрая загрузка)."
            : "Загрузка мира — только в одиночной игре: мир принадлежит хосту.",
        PauseItem.Settings => "Звук, вид и управление. Изменения применяются сразу.",
        PauseItem.Guide => "Путеводитель отдела пропаганды: клавиши, полёт, станции.",
        PauseItem.Diary => "Записи рейса, ручные заметки, поиск и сводка смены. Клавиша U.",
        PauseItem.Achievements => "Открытые достижения, награды и прогресс пилота.",
        PauseItem.Ranks => "Ранг, знаки отличия, степени и титулы. Быстрая клавиша — J.",
        PauseItem.Wanted => "Что я сделал и как исправить: доказательства, взятка, транспондер, схрон, срок.",
        PauseItem.QuestJournal => "Журнал заданий: сюжет, побочные, личные поручения и активности (F3).",
        PauseItem.FinishRun => _mode == PauseMenuMode.Client
            ? "Только хост может завершить смену в сетевой игре."
            : "Досрочно закрыть смену и открыть «Полётный лист».",
        PauseItem.Leave => _mode switch
        {
            PauseMenuMode.Host => "Комната закроется для всех. Удерживайте «да» "
                + HoldSecondsLabel(MenuExitConfirmHoldSeconds) + ".",
            PauseMenuMode.Client => "Выход из комнаты в главное меню. Удерживайте «да» "
                + HoldSecondsLabel(MenuExitConfirmHoldSeconds) + ".",
            _ => HasUnsavedRun
                ? "Смена будет потеряна. Удерживайте «да» " + HoldSecondsLabel(MenuExitConfirmHoldSeconds) + "."
                : IsStationHub && !_hubFromContinue
                    ? "Новая игра отменится сразу, без подтверждения."
                    : "Выход в главное меню без подтверждения.",
        },
        PauseItem.Quit => _mode == PauseMenuMode.Host
            ? "Комната закроется для всех, игра завершится."
            : IsStationHub && !_stationRun
                ? "Закрыть игру. Прогресс станции не сохраняется."
                : "Закрыть игру. Прогресс текущей смены не сохраняется.",
        _ => string.Empty,
    };

    private Color ItemColor(PauseItem item, bool selected)
    {
        if (selected)
        {
            return RunUiFormat.Green;
        }

        return item switch
        {
            PauseItem.SaveAction => !_saveDecision.Allowed ? RunUiFormat.TextDim : RunUiFormat.Cyan,
            PauseItem.LoadAction => _mode == PauseMenuMode.Single ? RunUiFormat.Cyan : RunUiFormat.TextDim,
            PauseItem.Achievements => RunUiFormat.Cyan,
            PauseItem.Diary => RunUiFormat.Cyan,
            PauseItem.Ranks => RunUiFormat.Cyan,
            PauseItem.Wanted => _wanted is { HasWanted: true } ? RunUiFormat.Yellow : RunUiFormat.TextMain,
            PauseItem.QuestJournal => RunUiFormat.Cyan,
            PauseItem.FinishRun => _mode == PauseMenuMode.Client ? RunUiFormat.TextDim : RunUiFormat.Cyan,
            PauseItem.Leave => RunUiFormat.Yellow,
            PauseItem.Quit => RunUiFormat.TextDim,
            _ => RunUiFormat.TextMain,
        };
    }

    private void DrawItems(Font font, Rect2 panel)
    {
        for (int i = 0; i < _items.Count; i++)
        {
            Rect2 rect = GetItemRect(i);
            bool selected = i == _selected;
            DrawRect(rect, selected ? RunUiFormat.Highlight : ItemBg);
            DrawRect(rect, selected ? RunUiFormat.Green : RunUiFormat.DimBorder, false, selected ? 1.5f : 1f);
            if (selected)
            {
                DrawRect(
                    new Rect2(rect.Position.X + 2f, rect.Position.Y + 2f, 3f, rect.Size.Y - 4f),
                    RunUiFormat.Green);
            }

            float baseline = _items.Count > 9 ? 18f : ItemBaselineOffset;
            DrawString(
                font,
                new Vector2(rect.Position.X + 10f, rect.Position.Y + baseline),
                selected ? "▸" : " ",
                HorizontalAlignment.Left,
                -1f,
                ItemFontSize,
                RunUiFormat.Green);
            DrawString(
                font,
                new Vector2(rect.Position.X + ItemLabelInsetX, rect.Position.Y + baseline),
                RunUiFormat.FitSingleLine(font, ItemLabel(_items[i]), rect.Size.X - ItemLabelInsetX - 10f, ItemFontSize),
                HorizontalAlignment.Left,
                -1f,
                ItemFontSize,
                ItemColor(_items[i], selected));
        }

        if (_selected >= 0 && _selected < _items.Count)
        {
            DrawString(
                font,
                new Vector2(panel.Position.X + ItemInsetX, panel.Position.Y + DescriptionBaseline),
                RunUiFormat.FitSingleLine(
                    font,
                    ItemDescription(_items[_selected]),
                    panel.Size.X - (ItemInsetX * 2f),
                    DescriptionFontSize),
                HorizontalAlignment.Left,
                -1f,
                DescriptionFontSize,
                RunUiFormat.Cyan);
        }
    }

    private void DrawConfirmation(Font font, Rect2 panel)
    {
        (string title, string line1, string line2) = ConfirmationText();
        var box = new Rect2(
            panel.Position.X + ItemInsetX,
            panel.Position.Y + ConfirmBoxTopOffset,
            panel.Size.X - (ItemInsetX * 2f),
            ConfirmBoxHeight);
        DrawRect(box, ItemBg);
        DrawRect(box, RunUiFormat.Yellow, false, 2f);
        DrawRect(
            new Rect2(box.Position + new Vector2(3f, 3f), box.Size - new Vector2(6f, 6f)),
            RunUiFormat.DimBorder,
            false,
            1f);

        DrawString(
            font,
            new Vector2(box.Position.X + 10f, box.Position.Y + ConfirmTitleBaselineOffset),
            RunUiFormat.FitSingleLine(font, title, box.Size.X - 20f, ConfirmTitleFontSize),
            HorizontalAlignment.Center,
            box.Size.X - 20f,
            ConfirmTitleFontSize,
            RunUiFormat.Yellow);

        DrawString(
            font,
            new Vector2(box.Position.X + 10f, box.Position.Y + ConfirmLineBaselineOffset),
            RunUiFormat.FitSingleLine(font, line1, box.Size.X - 20f, ConfirmLineFontSize),
            HorizontalAlignment.Center,
            box.Size.X - 20f,
            ConfirmLineFontSize,
            RunUiFormat.TextMain);
        DrawString(
            font,
            new Vector2(box.Position.X + 10f, box.Position.Y + ConfirmLineBaselineOffset + ConfirmLineStep),
            RunUiFormat.FitSingleLine(font, line2, box.Size.X - 20f, ConfirmLineFontSize),
            HorizontalAlignment.Center,
            box.Size.X - 20f,
            ConfirmLineFontSize,
            RunUiFormat.TextMain);

        DrawString(
            font,
            new Vector2(box.Position.X + 10f, box.Position.Y + ConfirmLineBaselineOffset + (ConfirmLineStep * 2f)),
            _mode == PauseMenuMode.Single
                ? "Необратимо. Удерживайте «да» " + HoldSecondsLabel(CurrentConfirmHoldSeconds) + "."
                : "Удерживайте «да» " + HoldSecondsLabel(CurrentConfirmHoldSeconds) + "; остальные получат уведомление.",
            HorizontalAlignment.Center,
            box.Size.X - 20f,
            DescriptionFontSize,
            RunUiFormat.TextDim);

        Rect2 yes = GetConfirmRect(true);
        Rect2 no = GetConfirmRect(false);
        bool yesHover = _confirmHover == 1;
        bool noHover = _confirmHover == 0;
        bool cooling = _confirmCooldown.IsActive;
        DrawRect(yes, yesHover || cooling ? RunUiFormat.Highlight.Lerp(RunUiFormat.Green, 0.22f) : RunUiFormat.Highlight);
        DrawRect(yes, RunUiFormat.Green, false, yesHover || cooling ? 2f : 1.5f);
        DrawRect(no, noHover ? ItemBg.Lerp(RunUiFormat.Cyan, 0.16f) : ItemBg);
        DrawRect(no, RunUiFormat.Cyan, false, noHover ? 2f : 1f);
        if (cooling)
        {
            DangerButtonFx.DrawCooldownFill(this, yes, _confirmCooldown.Progress01, _animTime, RunUiFormat.Green);
        }

        DrawString(
            font,
            new Vector2(yes.Position.X + 4f, yes.Position.Y + 18f),
            cooling ? DangerButtonFx.BusyLabel("ДЕРЖИ", _confirmCooldown.Percent) : "Enter — да",
            HorizontalAlignment.Center,
            yes.Size.X - 8f,
            ConfirmButtonFontSize,
            RunUiFormat.Green);
        DrawString(
            font,
            new Vector2(no.Position.X + 4f, no.Position.Y + 18f),
            "Esc — нет",
            HorizontalAlignment.Center,
            no.Size.X - 8f,
            ConfirmButtonFontSize,
            RunUiFormat.Cyan);

        DrawString(
            font,
            new Vector2(panel.Position.X + ItemInsetX, panel.Position.Y + DescriptionBaseline),
            RunUiFormat.FitSingleLine(font, ItemDescription(LeaveItemForConfirm()), panel.Size.X - (ItemInsetX * 2f), DescriptionFontSize),
            HorizontalAlignment.Left,
            -1f,
            DescriptionFontSize,
            RunUiFormat.TextDim);
    }

    private PauseItem LeaveItemForConfirm() => _confirmKind switch
    {
        PauseLeaveKind.Quit => PauseItem.Quit,
        PauseLeaveKind.FinishRun => PauseItem.FinishRun,
        _ => PauseItem.Leave,
    };

    private (string Title, string Line1, string Line2) ConfirmationText() => _confirmKind switch
    {
        PauseLeaveKind.FinishRun => (
            "ЗАВЕРШИТЬ СМЕНУ СЕЙЧАС?",
            "Завершить смену и открыть «Полётный лист»?",
            _mode == PauseMenuMode.Host
                ? "Хост завершит смену для всех игроков."
                : "Награды и статистика попадут в «Полётный лист»."),
        PauseLeaveKind.ToMenu => IsStationHub && !_stationRun
            ? (
                "ВЫЙТИ В МЕНЮ?",
                _hubFromContinue ? "Текущая смена не сохраняется." : "Новая игра будет отменена.",
                "Вы вернётесь в главное меню.")
            : (
                "ВЫЙТИ В МЕНЮ?",
                "Прогресс смены не сохраняется.",
                "Корабль и контракты будут потеряны."),
        PauseLeaveKind.CloseRoom => (
            "ЗАКРЫТЬ КОМНАТУ?",
            "Комната закроется для всех игроков.",
            "Клиенты вернутся в главное меню."),
        PauseLeaveKind.LeaveRoom => (
            "ПОКИНУТЬ КОМНАТУ?",
            "Вы вернётесь в главное меню.",
            "Корабль останется без пилота."),
        _ => (
            "ВЫЙТИ ИЗ ИГРЫ?",
            _mode == PauseMenuMode.Host ? "Комната закроется для всех." : "Настройки будут сохранены.",
            IsStationHub && !_stationRun ? "Прогресс станции не сохраняется." : "Прогресс смены не сохраняется."),
    };

    private void EnsureSlots()
    {
        if (_slots is not null)
        {
            return;
        }

        _slots = new SaveSlotsPanel { Name = "PauseSaveSlots", Visible = false };
        AddChild(_slots);
        _slots.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _slots.CloseRequested += OnSlotsCloseRequested;
        _slots.SlotActivated += OnSlotActivated;
    }

    private void OnSlotsCloseRequested()
    {
        _slots?.Close();
        AudioDirector.PlayUi(UiCue.PanelClose);
        QueueRedraw();
    }

    private void OnSlotActivated(SaveSlotId slot) => SlotChosen?.Invoke(slot);

    private void OpenSettings()
    {
        EnsureSettings();
        if (_settings is null)
        {
            return;
        }

        _settings.Open();
        Controls.Push(InputContext.MenuModal);
        AudioDirector.PlayUi(UiCue.Confirm);
    }

    private void EnsureSettings()
    {
        if (_settings is not null)
        {
            return;
        }

        var scene = GD.Load<PackedScene>(SettingsPanelScene);
        _settings = scene.Instantiate<SettingsPanel>();
        _settings.Name = "PauseSettings";
        AddChild(_settings);
        _settings.Closed += OnSettingsClosed;
    }

    private void OnSettingsClosed()
    {
        if (Controls.In(InputContext.MenuModal))
        {
            Controls.Pop(InputContext.MenuModal);
        }

        AudioDirector.PlayUi(UiCue.PanelClose);
        QueueRedraw();
    }

    private void OpenGuide()
    {
        EnsureGuide();
        if (_guide is null)
        {
            return;
        }

        bool alreadyOpen = _guide.IsOpen;
        _guide.Open();
        if (_guideModal.Open(alreadyOpen) == ModalContextRequest.Push)
        {
            Controls.Push(InputContext.GuideModal);
        }

        AudioDirector.PlayUi(UiCue.PanelOpen);
    }

    private void EnsureGuide()
    {
        if (_guide is not null)
        {
            return;
        }

        var scene = GD.Load<PackedScene>(GuidePanelScene);
        _guide = scene.Instantiate<GuidePanel>();
        _guide.Name = "PauseGuide";
        AddChild(_guide);
    }

    private void HandleGuideKeys()
    {
        if (_guide is null)
        {
            return;
        }

        bool keyboardBack = Controls.PressedOnce(InputAction.UiBack)
            && Controls.LastDevice == InputDeviceKind.KeyboardMouse;
        bool closeByKey = Controls.PressedOnce(InputAction.UiPause)
            || Controls.PressedOnce(InputAction.FlightGuide)
            || Controls.PressedOnce(InputAction.GuideToggle)
            || keyboardBack;
        if (closeByKey)
        {
            CloseGuide();
            return;
        }

        if (Controls.PressedOnce(InputAction.UiBack))
        {
            if (!_guide.HandleAction(InputAction.UiBack))
            {
                CloseGuide();
            }

            return;
        }

        if (Controls.RepeatPressed(InputAction.UiDown))
        {
            _guide.HandleAction(InputAction.UiDown);
            return;
        }

        if (Controls.RepeatPressed(InputAction.UiUp))
        {
            _guide.HandleAction(InputAction.UiUp);
            return;
        }

        foreach (InputAction action in GuideNavigateActions)
        {
            if (Controls.PressedOnce(action))
            {
                _guide.HandleAction(action);
                return;
            }
        }
    }

    private void CloseGuide()
    {
        bool wasOpen = _guide?.IsOpen ?? false;
        _guide?.Close();
        // Защитная пауза ставится и при закрытии в обход клавиши (Esc/ПКМ), а контекст снимается
        // только если он реально лежит в стеке — иначе он «застрял» бы и съел следующий Esc.
        if (_guideModal.Close(PanelToggleClock(), wasOpen) == ModalContextRequest.Pop
            && Controls.In(InputContext.GuideModal))
        {
            Controls.Pop(InputContext.GuideModal);
        }

        if (wasOpen)
        {
            AudioDirector.PlayUi(UiCue.PanelClose);
        }

        QueueRedraw();
    }

    /// <summary>
    /// Монотонное время UI в секундах для защитной паузы закрытия панелей. Это не игровая логика:
    /// симуляция и реплей сюда не обращаются, поэтому часы Godot допустимы.
    /// </summary>
    private static double PanelToggleClock() => Time.GetTicksMsec() / 1000.0;

    private void CloseSubpanels()
    {
        if (_settings is { IsOpen: true })
        {
            _settings.Close();
            if (Controls.In(InputContext.MenuModal))
            {
                Controls.Pop(InputContext.MenuModal);
            }
        }

        if (_slots is { IsOpen: true })
        {
            _slots.Close();
        }

        if (_wantedPanel is { IsOpen: true })
        {
            CloseWanted();
        }

        if (_achievementsPanel is { IsOpen: true })
        {
            CloseAchievements();
        }

        if (_ranksHost is { IsOpen: true })
        {
            CloseRanks();
        }

        if (_guide is { IsOpen: true })
        {
            CloseGuide();
        }

        if (_diaryHost is { IsOpen: true })
        {
            _diaryHost.Close();
        }
    }
    /// <summary>
    /// Открывает экран «Розыск»: модель строится из сессии розыска (или из хоста через
    /// <see cref="Wanted"/>), ввод уходит в панель, полёт остаётся заблокированным.
    /// </summary>
    private void OpenWanted()
    {
        if (_wanted is null && _wantedPanel is null)
        {
            AudioDirector.PlayUi(UiCue.Denied);
            return;
        }

        EnsureWantedPanel();
        if (_wantedPanel is null)
        {
            return;
        }

        RefreshWanted();
        _wantedPanel.DemosEnabled = WantedDemosEnabled;
        _wantedPanel.Open();
        Controls.Push(InputContext.MenuModal);
        AudioDirector.PlayUi(UiCue.PanelOpen);
    }

    /// <summary>Пересчитывает модель экрана розыска (после инцидента или попытки сброса).</summary>
    public void RefreshWanted()
    {
        if (_wantedPanel is null)
        {
            return;
        }

        _wantedPanel.Model = _wanted?.Describe();
        BuildItems();
        QueueRedraw();
    }

    private void EnsureWantedPanel()
    {
        if (_wantedPanel is not null)
        {
            return;
        }

        _wantedPanel = new WantedPanel { Name = "PauseWanted" };
        AddChild(_wantedPanel);
        _wantedPanel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _wantedPanel.ResetRequested += method => WantedResetRequested?.Invoke(method);
        _wantedPanel.DemoRequested += action => WantedActionRequested?.Invoke(action);
        _wantedPanel.CloseRequested += CloseWanted;
    }

    private void CloseWanted()
    {
        if (_wantedPanel is not { IsOpen: true })
        {
            return;
        }

        _wantedPanel.Close();
        if (Controls.In(InputContext.MenuModal))
        {
            Controls.Pop(InputContext.MenuModal);
        }

        AudioDirector.PlayUi(UiCue.PanelClose);
        QueueRedraw();
    }

    /// <summary>
    /// Открывает экран «Достижения» поверх паузы: ввод уходит в панель, полёт остаётся заблокированным.
    /// </summary>
    private void OpenAchievements()
    {
        EnsureAchievementsPanel();
        if (_achievementsPanel is null)
        {
            return;
        }

        _achievementsPanel.Open();
        Controls.Push(InputContext.MenuModal);
    }

    private void EnsureAchievementsPanel()
    {
        if (_achievementsPanel is not null)
        {
            return;
        }

        _achievementsPanel = new AchievementPanel { Name = "PauseAchievements" };
        AddChild(_achievementsPanel);
        _achievementsPanel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _achievementsPanel.CloseRequested += CloseAchievements;
    }

    private void CloseAchievements()
    {
        if (_achievementsPanel is not { IsOpen: true })
        {
            return;
        }

        _achievementsPanel.Close();
        if (Controls.In(InputContext.MenuModal))
        {
            Controls.Pop(InputContext.MenuModal);
        }

        QueueRedraw();
    }

    /// <summary>
    /// Открывает дневник пилота поверх паузы: ввод уходит в панель, пауза остаётся фоном.
    /// </summary>
    private void OpenDiary()
    {
        if (_diaryHost is null || !_diaryHost.IsConfigured)
        {
            AudioDirector.PlayUi(UiCue.Denied);
            return;
        }

        _diaryHost.Open();
        if (_diaryHost.IsOpen)
        {
            Controls.Push(InputContext.MenuModal);
        }
        else
        {
            AudioDirector.PlayUi(UiCue.Denied);
        }
    }

    private void OnDiaryHostClosed()
    {
        if (Controls.In(InputContext.MenuModal))
        {
            Controls.Pop(InputContext.MenuModal);
        }

        QueueRedraw();
    }

    /// <summary>
    /// Открывает экран «Знаки и ранги» поверх паузы: прогресс читается с диска через
    /// <see cref="Ranks"/>, ввод уходит в панель, полёт/хаб остаются заблокированными.
    /// </summary>
    public void OpenRanks()
    {
        EnsureRanksHost();
        if (_ranksHost is null)
        {
            return;
        }

        _ranksHost.Open(WorldSeed);
        Controls.Push(InputContext.MenuModal);
        AudioDirector.PlayUi(UiCue.PanelOpen);
        QueueRedraw();
    }

    private void EnsureRanksHost()
    {
        if (_ranksHost is not null)
        {
            return;
        }

        _ranksHost = new RankBadgesHost { Name = "PauseRanks", WorldSeed = WorldSeed };
        AddChild(_ranksHost);
        _ranksHost.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _ranksHost.Closed += OnRanksClosed;
    }

    private void CloseRanks()
    {
        if (_ranksHost is not { IsOpen: true })
        {
            return;
        }

        // Хост поднимает Closed → OnRanksClosed снимает MenuModal и перерисовывает паузу.
        _ranksHost.Close();
    }

    private void OnRanksClosed()
    {
        if (Controls.In(InputContext.MenuModal))
        {
            Controls.Pop(InputContext.MenuModal);
        }

        QueueRedraw();
    }

    private string WantedLabel()
    {
        if (_wanted is null)
        {
            return "Розыск";
        }

        int maxLevel = _wanted.Law.Config.MaxLevel;
        return _wanted.HasWanted
            ? "Розыск: " + _wanted.Level.ToString(System.Globalization.CultureInfo.InvariantCulture) + "/"
                + maxLevel.ToString(System.Globalization.CultureInfo.InvariantCulture)
            : "Розыск: нет";
    }

}
