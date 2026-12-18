using System;
using DarkSpace.Core.Input;
using DarkSpace.UI.Input;
using Godot;

namespace DarkSpace.UI.Gameplay.Quests;

/// <summary>
/// Горячая клавиша журнала заданий (F3, <see cref="InputAction.QuestJournal"/>): опрашивает
/// каноническое действие и переключает журнал через делегат хоста.
/// </summary>
/// <remarks>
/// Отдельный узел нужен, чтобы не плодить копии опроса ввода в хабе и полёте: хост передаёт
/// <see cref="CanToggle"/>, который учитывает модалки/паузу/старт сцены. Пока журнал открыт,
/// его панель сама перехватывает ввод, а этот узел продолжает работать и может закрыть журнал
/// той же клавишей.
/// </remarks>
public partial class QuestJournalHotkey : Node
{
    /// <summary>Проверка «сейчас можно переключить журнал» (модалки, пауза, старт).</summary>
    public Func<bool>? CanToggle { get; set; }

    /// <summary>
    /// Проверка «журнал уже открыт». Открытая панель сама закрывается по той же клавише,
    /// поэтому горячая клавиша не должна переоткрывать её в том же кадре.
    /// </summary>
    public Func<bool>? IsOpen { get; set; }

    /// <summary>Действие переключения журнала (открыть/закрыть).</summary>
    public Action? Toggle { get; set; }

    private bool _wasOpen;

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (Toggle is null)
        {
            return;
        }

        if (IsOpen is not null && IsOpen())
        {
            // Открытая панель сама закрывается той же клавишей; запоминаем, чтобы не переоткрыть.
            _wasOpen = true;
            return;
        }

        bool closedThisFrame = _wasOpen;
        _wasOpen = false;
        if (!Controls.PressedOnce(InputAction.QuestJournal) || closedThisFrame)
        {
            return;
        }

        if (CanToggle is not null && !CanToggle())
        {
            return;
        }

        Toggle();
    }
}