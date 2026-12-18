using System;
using DarkSpace.Core.Media;
using DarkSpace.Core.Media.Reader;
using DarkSpace.Core.Utils.Logging;
using Godot;

namespace DarkSpace.UI.Gameplay.Media;

/// <summary>
/// Адаптер терминала инопланетных СМИ: держит <see cref="MediaReaderSession"/> и
/// <see cref="AlienMediaPanel"/> на слое UI хаба, открывает/закрывает панель, подхватывает живое
/// <see cref="MediaState"/> и сохраняет закладки игрока.
/// </summary>
/// <remarks>
/// <para>
/// Это единственный файл, который знает про <see cref="AlienMediaPanel"/>: сам терминал остаётся
/// автономной панелью без сцены, а хаб/компьютер общается только с этим адаптером. Открытие и
/// закрытие — обычные оверлеи в общей сцене (AGENT.md §3.2): без загрузки, подмены сцены и
/// телепортов, панель просто перекрывает HUD и забирает ввод.
/// </para>
/// <para>
/// Ввод модальный: пока терминал открыт, интегратор вызывает <c>SetInputBlocked</c> и входит в
/// <c>InputContext.StationModal</c> (это делает хост-контроллер), а панель сама разбирает
/// клавиатуру/мышь/геймпад/тач. <see cref="Closed"/> поднимается и при Esc/ПКМ/B внутри панели.
/// </para>
/// <para>
/// Настройки (закладки, режим заголовка, сортировка, вкладка, архив) сохраняются в
/// <see cref="IMediaReaderPreferencesStore"/> после каждой закладки и при закрытии терминала;
/// подписки живут в ленте <see cref="MediaState"/> и сохраняются вместе с миром.
/// </para>
/// </remarks>
public sealed partial class AlienMediaHost : Node
{
    private MediaReaderSession? _session;
    private AlienMediaPanel? _panel;
    private IMediaReaderPreferencesStore _store = new AlienMediaPreferencesStore();
    private bool _attached;

    /// <summary>Сессия терминала или <see langword="null"/> до <see cref="Attach"/>.</summary>
    public MediaReaderSession? Session => _session;

    /// <summary>Открыт ли терминал.</summary>
    public bool IsOpen => _session is { IsOpen: true };

    /// <summary>Терминал закрыт игроком или программно (после этого хост возвращает ввод хабу).</summary>
    public event Action? Closed;

    /// <summary>
    /// Подключает терминал к уже живущему столу СМИ: грузит настройки, создаёт скрытую панель и
    /// подписывается на её закрытие/закладки.
    /// </summary>
    /// <param name="layer">Слой UI хаба (панель займёт весь экран).</param>
    /// <param name="desk">Живой стол СМИ станции (не <see langword="null"/>).</param>
    /// <param name="store">Хранилище настроек или <see langword="null"/> для <c>user://</c>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="layer"/> или <paramref name="desk"/> равны <see langword="null"/>.</exception>
    public void Attach(CanvasLayer layer, MediaStationDesk desk, IMediaReaderPreferencesStore? store = null)
    {
        ArgumentNullException.ThrowIfNull(layer);
        ArgumentNullException.ThrowIfNull(desk);
        if (_attached)
        {
            Bind(desk);
            return;
        }

        _attached = true;
        _store = store ?? new AlienMediaPreferencesStore();
        _session = new MediaReaderSession(desk.State);
        MediaStateLoadStatus status = _session.LoadPreferences(_store);
        if (status is MediaStateLoadStatus.Repaired or MediaStateLoadStatus.Corrupt)
        {
            Log.Warning("AlienMedia", $"Настройки читателя СМИ загружены со статусом {status}; часть закладок могла быть отброшена.");
        }

        _panel = new AlienMediaPanel { Name = "AlienMediaPanel" };
        layer.AddChild(_panel);
        _panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _panel.Configure(desk.State, _session.Preferences);
        _panel.CloseRequested += OnPanelCloseRequested;
        _panel.BookmarkChanged += OnBookmarkChanged;

        // Панель в _Ready открывается сама (автономный запуск): терминал стартует закрытым.
        _panel.Close();
    }

    /// <summary>Привязывает обновлённое живое состояние СМИ, сохраняя закладки и режимы игрока.</summary>
    /// <param name="desk">Тот же стол после публикации новостей (не <see langword="null"/>).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="desk"/> равен <see langword="null"/>.</exception>
    public void Bind(MediaStationDesk desk)
    {
        ArgumentNullException.ThrowIfNull(desk);
        if (_session is null || _panel is null)
        {
            return;
        }

        _session.Bind(desk.State);
        _panel.Configure(desk.State, _session.Preferences);
        if (_session.IsOpen)
        {
            _panel.Open();
        }
    }

    /// <summary>Продвигает игровые часы терминала (обратный ход игнорируется).</summary>
    /// <param name="nowSecond">Текущая игровая секунда.</param>
    public void SyncClock(long nowSecond) => _session?.SyncClock(nowSecond);

    /// <summary>Открывает терминал и перерисовывает панель на живом состоянии.</summary>
    /// <returns><see langword="true"/>, если терминал открыт.</returns>
    public bool Open()
    {
        if (_session is null || _panel is null || !_session.Open())
        {
            return IsOpen;
        }

        _panel.Configure(_session.State, _session.Preferences);
        _panel.Open();
        return true;
    }

    /// <summary>Закрывает терминал, сохраняя настройки игрока.</summary>
    /// <returns><see langword="true"/>, если терминал был открыт.</returns>
    public bool Close()
    {
        if (_session is null || _panel is null || !_session.Close())
        {
            return false;
        }

        _panel.Close();
        _session.SavePreferences(_store);
        return true;
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        if (_panel is not null)
        {
            _panel.CloseRequested -= OnPanelCloseRequested;
            _panel.BookmarkChanged -= OnBookmarkChanged;
        }

        _panel = null;
        _session = null;
        _attached = false;
    }

    private void OnPanelCloseRequested()
    {
        if (Close())
        {
            Closed?.Invoke();
        }
    }

    private void OnBookmarkChanged(MediaArticle article, bool bookmarked)
    {
        _ = article;
        _ = bookmarked;
        _session?.SavePreferences(_store);
    }
}