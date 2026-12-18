using System;
using DarkSpace.Core.Diary;
using DarkSpace.Core.Utils.Logging;
using Godot;

namespace DarkSpace.UI.Gameplay;

/// <summary>
/// Тонкий хост панели дневника: владеет <see cref="DiaryPanel"/>, открывает/закрывает её поверх
/// текущего кадра и сохраняет JSON <c>user://diary.json</c> после правок.
/// </summary>
/// <remarks>
/// <para>
/// Хост не создаёт сцен и не трогает состояние мира: полёт, хаб, пауза и бортовой компьютер
/// добавляют его в свой UI-слой, вызывают <see cref="Sync"/> с игровым временем и местом, а по
/// горячей клавише — <see cref="Toggle"/>. Открытая панель сама читает ввод (модально) и
/// сообщает о закрытии через <see cref="Closed"/>; хост в этот момент вызывает
/// <see cref="DiaryRuntime.SaveIfDirty"/>.
/// </para>
/// <para>
/// Бесшовность: панель — оверлей поверх текущего кадра, без подмены сцены и загрузочных экранов.
/// Место записи (<see cref="DiaryPlace"/>) приходит от вызывающего, поэтому полёт, стыковка,
/// станция и поверхность пишут в одну летопись.
/// </para>
/// </remarks>
public partial class DiaryHost : Control
{
    /// <summary>Слой отрисовки дневника: выше паузы хаба (30), ниже портальных переходов (90).</summary>
    public const int CanvasLayerIndex = 40;

    /// <summary>Задержка автосохранения после последней правки, секунды реального времени.</summary>
    public const double AutoSaveDebounceSeconds = 4.0;

    private CanvasLayer? _canvas;
    private DiaryPanel? _panel;
    private DiaryJournal? _journal;
    private ulong _worldSeed;
    private long _gameSecond;
    private DiaryPlace _place = DiaryPlace.Empty;
    private double _dirtyAge;
    private bool _suppressed;

    /// <summary>Дневник открыт.</summary>
    public bool IsOpen => _panel is { IsOpen: true };

    /// <summary>Журнал текущего мира или <see langword="null"/>, если хост не настроен.</summary>
    public DiaryJournal? Journal => _journal;

    /// <summary>
    /// Хост привязан к миру (<see cref="Configure"/> вызван) и может открывать панель.
    /// </summary>
    public bool IsConfigured => _journal is not null;

    /// <summary>Дневник открыт поверх текущего кадра (ввод принадлежит панели).</summary>
    public event Action? Opened;

    /// <summary>Дневник закрыт (Esc/ПКМ/B или повторная клавиша); пора вернуть ввод хосту.</summary>
    public event Action? Closed;

    /// <inheritdoc />
    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        FocusMode = FocusModeEnum.None;
        SetProcess(true);
    }

    /// <summary>Привязывает хост к миру и загружает (или создаёт) журнал.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    public void Configure(ulong worldSeed)
    {
        if (_journal is not null && _worldSeed == worldSeed)
        {
            return;
        }

        _worldSeed = worldSeed;
        _journal = DiaryRuntime.Journal(worldSeed);
    }

    /// <summary>Обновляет игровое время и место для новых заметок и автособытий.</summary>
    /// <param name="gameSecond">Текущая игровая секунда.</param>
    /// <param name="place">Текущее место (необязательно).</param>
    public void Sync(long gameSecond, DiaryPlace? place = null)
    {
        _gameSecond = Math.Max(0L, gameSecond);
        _place = place ?? DiaryPlace.Empty;
    }

    /// <summary>Подавляет ввод панели (например, пока поверх открыт системный диалог).</summary>
    /// <param name="suppressed">Подавить ввод.</param>
    public void SetInputSuppressed(bool suppressed)
    {
        _suppressed = suppressed;
        _panel?.SetInputSuppressed(suppressed);
    }

    /// <summary>Открывает дневник; повторный вызов не сбрасывает вкладку.</summary>
    public void Open()
    {
        EnsurePanel();
        if (_journal is null)
        {
            // Хост без Configure(_worldSeed) не может открыть панель: молчание здесь читалось
            // игроком как «клавиша U не работает», поэтому причина уходит в лог.
            Log.Warning("Diary", $"Дневник не привязан к миру ({Name}): вызовите Configure(worldSeed) при создании хоста.");
            return;
        }

        if (_panel!.IsOpen)
        {
            _panel.Refresh(_journal.State, _gameSecond);
            return;
        }

        _panel.Open(_journal.State, _gameSecond, _place);
        _panel.SetInputSuppressed(_suppressed);
        Opened?.Invoke();
    }

    /// <summary>Переключает дневник: открыть, если закрыт, и наоборот.</summary>
    /// <returns><see langword="true"/>, если дневник теперь открыт.</returns>
    public bool Toggle()
    {
        if (IsOpen)
        {
            RequestClose();
            return false;
        }

        Open();
        return IsOpen;
    }

    /// <summary>Закрывает дневник, сохраняет изменения и сообщает хосту.</summary>
    public void Close()
    {
        if (_panel is null || !_panel.IsOpen)
        {
            return;
        }

        _panel.Close();
        DiaryRuntime.SaveIfDirty(_gameSecond);
        Closed?.Invoke();
    }

    /// <summary>Запрашивает закрытие так, будто игрок нажал Esc/ПКМ/B.</summary>
    public void RequestClose()
    {
        if (!IsOpen)
        {
            return;
        }

        _panel!.RequestClose();
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (_journal is null || !_journal.Dirty)
        {
            _dirtyAge = 0.0;
            return;
        }

        _dirtyAge += Math.Max(0.0, delta);
        if (_dirtyAge >= AutoSaveDebounceSeconds)
        {
            _dirtyAge = 0.0;
            DiaryRuntime.Save(_gameSecond);
        }
    }

    private void EnsurePanel()
    {
        if (_panel is not null)
        {
            return;
        }

        // Панель живёт на собственном CanvasLayer: дневник остаётся над паузой хаба и HUD,
        // даже если хост добавлен в другой слой (полёт, хаб, меню).
        _canvas = new CanvasLayer { Name = "DiaryCanvas", Layer = CanvasLayerIndex };
        AddChild(_canvas);
        _panel = new DiaryPanel { Name = "DiaryPanel" };
        _canvas.AddChild(_panel);
        _panel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _panel.DiaryChanged += OnDiaryChanged;
        _panel.Closed += OnPanelClosed;
    }

    private void OnDiaryChanged()
    {
        _journal?.MarkDirty();
        _dirtyAge = 0.0;
    }

    private void OnPanelClosed()
    {
        // Панель уже закрыла себя в RequestClose; здесь только фиксируем файл и возвращаем ввод.
        DiaryRuntime.SaveIfDirty(_gameSecond);
        Closed?.Invoke();
    }
}