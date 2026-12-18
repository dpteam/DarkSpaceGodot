using System;
using DarkSpace.Core.Ranks;
using Godot;

namespace DarkSpace.UI.Gameplay.Ranks;

/// <summary>
/// Готовая к встраиванию панель «Знаки отличия и ранги»: держит <see cref="RankBadgesPanel"/>,
/// открывает/закрывает её по запросу хоста, надевает косметический титул и сохраняет прогресс.
/// </summary>
/// <remarks>
/// <para>
/// Хост создаётся в слое HUD паузы/хаба и занимает весь экран, но сам ничего не рисует: панель
/// рисуется примитивами и читает ввод сама. Хост переживает паузу: панель можно открыть как из
/// пункта меню, так и быстрой клавишей <c>J</c> (полёт/хаб), а закрытие возвращает ввод хосту.
/// </para>
/// <para>
/// Мир панель не меняет: единственная запись — косметический титул через
/// <see cref="RankPanelSession.SetActiveTitle"/>, который сразу сохраняется в <c>user://ranks.json</c>.
/// </para>
/// </remarks>
public partial class RankBadgesHost : Control
{
    /// <summary>Подпись быстрой клавиши для подсказок HUD и паузы.</summary>
    public const string QuickKeyHint = "J — знаки и ранги";

    private RankBadgesPanel? _panel;

    /// <summary>Панель закрыта игроком (Esc/B/ПКМ) или хостом.</summary>
    public event Action? Closed;

    /// <summary>Панель открыта логически.</summary>
    public bool IsOpen => _panel is { IsOpen: true } && Visible;

    /// <summary>Панель создана (хост уже открывали).</summary>
    public bool IsReady => _panel is not null;

    /// <summary>Мировой сид для пустого состояния прогресса (задаётся владельцем до открытия).</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Сессия экрана знаков (та же, что у <see cref="Ranks"/>).</summary>
    public RankPanelSession Session
    {
        get
        {
            Ranks.EnsureLoaded(WorldSeed);
            return Ranks.Session;
        }
    }

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        FocusMode = FocusModeEnum.None;
        Visible = false;
        SetProcess(true);
    }

    /// <summary>
    /// Гарантирует загрузку прогресса и создание панели; вызывается перед первым открытием.
    /// </summary>
    /// <param name="worldSeed">Мировой сид; 0 не перетирает уже заданный сид владельца.</param>
    public void EnsureReady(ulong worldSeed)
    {
        if (worldSeed != 0UL)
        {
            WorldSeed = worldSeed;
        }

        Ranks.EnsureLoaded(WorldSeed);
        EnsurePanel();
    }

    /// <summary>Открывает панель знаков отличия поверх текущего экрана.</summary>
    /// <param name="worldSeed">Мировой сид (0 — использовать заданный владельцем).</param>
    public void Open(ulong worldSeed = 0UL)
    {
        EnsureReady(worldSeed);
        if (_panel is null)
        {
            return;
        }

        RankPanelSession session = Session;
        session.Open();
        session.Refresh();
        _panel.Model = session.Model;
        Visible = true;
        _panel.Open();
        SetProcess(true);
    }

    /// <summary>Открывает панель, если она закрыта, и закрывает, если открыта.</summary>
    /// <param name="worldSeed">Мировой сид (0 — использовать заданный владельцем).</param>
    /// <returns><see langword="true"/>, если панель теперь открыта.</returns>
    public bool Toggle(ulong worldSeed = 0UL)
    {
        if (IsOpen)
        {
            Close();
            return false;
        }

        Open(worldSeed);
        return true;
    }

    /// <summary>Закрывает панель, сохраняет прогресс и сообщает хосту через <see cref="Closed"/>.</summary>
    /// <param name="playSound">Проигрывать ли звук закрытия.</param>
    public void Close(bool playSound = true)
    {
        if (!IsOpen)
        {
            return;
        }

        Session.Close();
        _panel?.Close(playSound);
        Visible = false;
        Closed?.Invoke();
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (IsOpen)
        {
            Ranks.Tick(delta);
        }
    }

    private void EnsurePanel()
    {
        if (_panel is not null)
        {
            return;
        }

        _panel = new RankBadgesPanel { Name = "RankBadgesPanel", Visible = false };
        AddChild(_panel);
        _panel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _panel.TitleRequested += OnTitleRequested;
        _panel.CloseRequested += () => Close();
    }

    private void OnTitleRequested(string titleId)
    {
        RankPanelSession session = Session;
        bool active = string.Equals(session.Service.ActiveTitleId, titleId, StringComparison.Ordinal);
        if (!session.SetActiveTitle(active ? string.Empty : titleId))
        {
            return;
        }

        if (_panel is not null)
        {
            _panel.Model = session.Model;
        }

        Ranks.NotifyChanged();
    }
}