using System;
using DarkSpace.Core.UI;
using Godot;

namespace DarkSpace.UI.Overlays;

/// <summary>
/// Переиспользуемый вход для лёгкого in-place портального перехода UI: панели меню, пауза,
/// вложенные настройки/путеводитель и т. п. Делегирует в autoload <see cref="WarpOverlay"/>
/// (<c>/root/WarpOverlay</c>, слой 90 — под <c>Ps1Overlay</c> слоя 100), поэтому тот же
/// шейдер портала, PS1-постобработка и <c>ProcessMode = Always</c> работают и в паузе.
/// </summary>
/// <remarks>
/// <para>
/// Если autoload недоступен (например, узел вне дерева или урезанный стенд), либо оверлей
/// в headless-режиме, <see cref="Run"/> сразу вызывает <c>onPeak</c> (и
/// <c>onComplete</c>) — панель открывается/закрывается синхронно, без зависаний.
/// </para>
/// <para>
/// Важно: <c>onPeak</c> должен менять только визуальное/логическое состояние панели
/// (показать/скрыть, вернуть фокус). Повторный <see cref="Run"/> во время всасывания
/// объединяет callback-и в один переход; во время раскрытия — плавно разворачивает портал.
/// </para>
/// </remarks>
public static class UiPortalTransition
{
    /// <summary>Путь autoload-оверлея перехода.</summary>
    public const string WarpOverlayPath = "/root/WarpOverlay";

    /// <summary>Запускает короткий портальный переход вокруг смены состояния UI.</summary>
    /// <param name="context">Узел внутри дерева сцены (для поиска autoload-а).</param>
    /// <param name="onPeak">Действие на пике (портал непрозрачен): показать/скрыть панель, вернуть фокус.</param>
    /// <param name="onComplete">Необязательное действие после полного раскрытия.</param>
    /// <returns><see langword="true"/>, если запущен/продолжен визуальный переход; <see langword="false"/> — состояние применено сразу.</returns>
    public static bool Run(Node context, Action onPeak, Action? onComplete = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(onPeak);

        WarpOverlay? warp = context.IsInsideTree()
            ? context.GetNodeOrNull<WarpOverlay>(WarpOverlayPath)
            : null;
        if (warp == null)
        {
            onPeak();
            onComplete?.Invoke();
            return false;
        }

        return warp.PlayUi(onPeak, onComplete);
    }

    /// <summary>Идёт ли сейчас визуальный UI-переход (autoload найден и активен).</summary>
    /// <param name="context">Узел внутри дерева сцены.</param>
    /// <returns><see langword="true"/>, если <see cref="WarpOverlay.IsUiTransitioning"/> активен.</returns>
    public static bool IsRunning(Node context)
    {
        if (!context.IsInsideTree())
        {
            return false;
        }

        WarpOverlay? warp = context.GetNodeOrNull<WarpOverlay>(WarpOverlayPath);
        return warp != null && warp.IsUiTransitioning;
    }

    /// <summary>Длительности перехода для текущего профиля устройства (для документации/тестов/UI-подсказок).</summary>
    /// <param name="lowSpec">Щадящий режим устройства.</param>
    /// <returns>Санитизированные длительности UI-перехода.</returns>
    public static UiPortalDurations DurationsFor(bool lowSpec) => UiPortalDurations.ForProfile(lowSpec);

    /// <summary>
    /// Снимает фокус с контрола внутри <paramref name="owner"/>, если он там находится:
    /// скрытая панель не должна оставаться фокусируемой.
    /// </summary>
    /// <param name="owner">Корень панели.</param>
    public static void ReleaseFocusInside(Control? owner)
    {
        if (owner == null || !owner.IsInsideTree())
        {
            return;
        }

        Viewport? viewport = owner.GetViewport();
        if (viewport?.GuiGetFocusOwner() is Control focused
            && (ReferenceEquals(focused, owner) || owner.IsAncestorOf(focused)))
        {
            focused.ReleaseFocus();
        }
    }
}
