using System;

namespace DarkSpace.Core.UI;

/// <summary>
/// Правила «атмосферных» карточек HUD: что показывается только при наличии данных, что живёт
/// коротким окном-событием и что уступает открытой модалке.
/// </summary>
/// <remarks>
/// <para>
/// Политика не зависит от Godot и не знает о конкретных узлах: виды (<c>QuestHudPrompt</c>,
/// <c>CrewOverlay</c>, <c>HubChatOverlay</c>, <c>FlightSystemsOverlay</c>, <c>RunHudOverlay</c>)
/// передают ей только факты (сколько заданий, есть ли строки чата, открыта ли панель). Так правила
/// «пустая плашка не висит вечно» и «карточка не лезет поверх путеводителя/карты/паузы» проверяются
/// unit-тестами без запуска движка.
/// </para>
/// <para>
/// Никаких системных часов: время жизни считает <see cref="HudTransientCard"/>, а «сейчас» передаёт
/// вызывающий вид.
/// </para>
/// </remarks>
public static class HudAmbientPolicy
{
    /// <summary>Сколько секунд держится карточка-событие (прибытие автопилота, подсказка станции).</summary>
    public const double EventCardSeconds = HudHintLifetime.DefaultVisibleSeconds;

    /// <summary>
    /// Тишина в компактном чате, после которой карточка убирается сама, секунды. Совпадает с
    /// временем жизни строки <c>CrewOverlay.ChatLifeSeconds</c>: карточка живёт ровно столько же,
    /// сколько последнее видимое сообщение.
    /// </summary>
    public const double ChatQuietSeconds = 8.0;

    /// <summary>Показывать ли постоянную плашку трекера заданий.</summary>
    /// <param name="activeQuests">Сколько заданий активно.</param>
    /// <param name="trackedQuests">Сколько активных заданий отслеживается.</param>
    /// <returns><see langword="false"/> для пустого журнала — плашка не должна висеть с нулями.</returns>
    public static bool ShowQuestTracker(int activeQuests, int trackedQuests)
        => activeQuests > 0 || trackedQuests > 0;

    /// <summary>
    /// Показывать ли короткий намёк журнала при пустом трекере (одно окно после изменения состояния).
    /// </summary>
    /// <param name="activeQuests">Сколько заданий активно.</param>
    /// <param name="trackedQuests">Сколько активных заданий отслеживается.</param>
    /// <param name="hintWindowActive">Не истекло ли окно подсказки <see cref="HudHintSchedule"/>.</param>
    /// <returns><see langword="true"/>, если журнал пуст и окно подсказки ещё активно.</returns>
    public static bool ShowEmptyQuestHint(int activeQuests, int trackedQuests, bool hintWindowActive)
        => activeQuests <= 0 && trackedQuests <= 0 && hintWindowActive;

    /// <summary>
    /// Показывать ли HUD-плашку журнала заданий целиком: трекер с активными заданиями или короткий
    /// намёк пустого журнала. Функция решает только «есть что показать», поэтому не зависит от
    /// прошлой видимости самой плашки: иначе плашка, один раз скрывшись после истечения намёка,
    /// не вернулась бы и при появлении задания.
    /// </summary>
    /// <param name="hostAllowed">Хост разрешает плашку (нет модалок, паузы и открытого журнала).</param>
    /// <param name="activeQuests">Сколько заданий активно.</param>
    /// <param name="trackedQuests">Сколько активных заданий отслеживается.</param>
    /// <param name="hintWindowActive">Не истекло ли окно намёка пустого журнала.</param>
    /// <returns><see langword="true"/>, если в этом кадре есть что рисовать и хост не против.</returns>
    public static bool ShowQuestPanel(bool hostAllowed, int activeQuests, int trackedQuests, bool hintWindowActive)
        => hostAllowed
            && (ShowQuestTracker(activeQuests, trackedQuests)
                || ShowEmptyQuestHint(activeQuests, trackedQuests, hintWindowActive));

    /// <summary>Показывать ли компактную карточку чата: пустая лента не рисует ни плашку, ни строку.</summary>
    /// <param name="visibleLines">Сколько строк чата ещё не истекло по времени жизни.</param>
    /// <returns><see langword="true"/> только при наличии видимых строк.</returns>
    public static bool ShowAmbientChat(int visibleLines) => visibleLines > 0;

    /// <summary>Показывать ли компактную карточку чата, если видимость уже посчитана как признак.</summary>
    /// <param name="hasVisibleLines">Есть ли хотя бы одна неистёкшая строка.</param>
    /// <returns><paramref name="hasVisibleLines"/> без изменений.</returns>
    public static bool ShowAmbientChat(bool hasVisibleLines) => hasVisibleLines;

    /// <summary>
    /// Показывать ли карточку-событие (автопилот, новости, станционная подсказка): контент есть и
    /// поверх HUD не открыта модальная панель.
    /// </summary>
    /// <param name="hasContent">Есть ли что рисовать в этом кадре.</param>
    /// <param name="stack">Стек открытых оверлеев (не <see langword="null"/>).</param>
    /// <returns><see langword="false"/> при открытой модалке/развёрнутом чате.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="stack"/> равен <see langword="null"/>.</exception>
    public static bool ShowEventCard(bool hasContent, OverlayStackModel stack)
    {
        ArgumentNullException.ThrowIfNull(stack);
        return hasContent && !stack.BlocksBackgroundHud;
    }

    /// <summary>Видны ли атмосферные карточки при текущем стеке оверлеев.</summary>
    /// <param name="stack">Стек открытых оверлеев (не <see langword="null"/>).</param>
    /// <returns><see langword="false"/>, если открыта модалка или развёрнутый чат.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="stack"/> равен <see langword="null"/>.</exception>
    public static bool AmbientCardsVisible(OverlayStackModel stack)
    {
        ArgumentNullException.ThrowIfNull(stack);
        return !stack.BlocksBackgroundHud;
    }
}

/// <summary>
/// Короткое окно жизни карточки-события: показать на несколько секунд и убрать, не оставляя
/// вечную подсказку. Время передаёт вызывающий вид через дельту кадра.
/// </summary>
/// <remarks>
/// Используется карточкой прибытия/отказа автопилота и станцией «контракта нет»: событие случилось —
/// карточка видна <see cref="VisibleSeconds"/> секунд, повторный вызов <see cref="Show"/> продлевает
/// окно. Системные часы не читаются, поэтому поведение воспроизводимо в тестах.
/// </remarks>
public sealed class HudTransientCard
{
    /// <summary>Создаёт окно карточки-события.</summary>
    /// <param name="visibleSeconds">
    /// Время показа; нормализуется через <see cref="HudHintLifetime.ResolveVisibleSeconds"/> (4–6 с).
    /// </param>
    public HudTransientCard(double visibleSeconds = HudAmbientPolicy.EventCardSeconds)
    {
        VisibleSeconds = HudHintLifetime.ResolveVisibleSeconds(visibleSeconds);
    }

    /// <summary>Полное время показа карточки, секунды.</summary>
    public double VisibleSeconds { get; }

    /// <summary>Сколько секунд карточка ещё провисит (0 — скрыта).</summary>
    public double RemainingSeconds { get; private set; }

    /// <summary>Видна ли карточка в этом кадре.</summary>
    public bool IsVisible => RemainingSeconds > 0.0;

    /// <summary>Запускает (или продлевает) окно показа.</summary>
    public void Show() => RemainingSeconds = VisibleSeconds;

    /// <summary>Скрывает карточку до следующего события.</summary>
    public void Hide() => RemainingSeconds = 0.0;

    /// <summary>Уменьшает остаток окна; отрицательная или нечисловая дельта игнорируется.</summary>
    /// <param name="deltaSeconds">Дельта кадра в секундах.</param>
    public void Tick(double deltaSeconds)
    {
        if (!double.IsFinite(deltaSeconds) || deltaSeconds <= 0.0)
        {
            return;
        }

        RemainingSeconds = Math.Max(0.0, RemainingSeconds - deltaSeconds);
    }
}