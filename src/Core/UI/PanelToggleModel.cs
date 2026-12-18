using System;

namespace DarkSpace.Core.UI;

/// <summary>
/// Фаза панели-переключателя (путеводитель, карта, пауза): закрыта, открыта или закрывается.
/// </summary>
public enum PanelTogglePhase
{
    /// <summary>Панель закрыта: следующее нажатие клавиши-переключателя её откроет.</summary>
    Closed,

    /// <summary>Панель открыта (в том числе ещё раскрывается порталом).</summary>
    Open,

    /// <summary>
    /// Панель закрывается: логически уже не открыта, но визуальный переход ещё идёт.
    /// Нажатия в этой фазе игнорируются, иначе панель «заново открылась» бы сбросом прокрутки.
    /// </summary>
    Closing,
}

/// <summary>Что хост должен сделать с панелью по нажатию клавиши-переключателя.</summary>
public enum PanelToggleRequest
{
    /// <summary>Ничего не делать: нажатие попало в идущее закрытие.</summary>
    None,

    /// <summary>Открыть панель.</summary>
    Open,

    /// <summary>Закрыть панель.</summary>
    Close,
}

/// <summary>
/// Чистое состояние панели-переключателя: первое нажатие открывает, второе — закрывает,
/// а нажатия во время закрывающего перехода игнорируются.
/// </summary>
/// <remarks>
/// <para>
/// Зачем это нужно: <c>GuidePanel.Close()</c> снимает логический признак «открыт» сразу, а
/// визуальное скрытие происходит на пике портального перехода (~0.18 с). Если в этом окне
/// нажать клавишу путеводителя ещё раз, хост видел «панель закрыта» и снова вызывал
/// <c>Open()</c> — панель не закрывалась, а сбрасывала раздел, фокус и прокрутку на статью-список.
/// Модель превращает такое нажатие в <see cref="PanelToggleRequest.None"/>.
/// </para>
/// <para>
/// Модель не зависит от Godot и от системных часов: время передаёт вызывающий код
/// (<c>nowSeconds</c>), поэтому «залипание» проверяется юнит-тестами без запуска движка.
/// </para>
/// <para>
/// Контракт для хоста: решение принимается один раз на кадр (<see cref="Decide"/>), а сама
/// панель обязана сообщать о своих переходах через <see cref="MarkOpened"/>/<see cref="MarkClosing"/>/
/// <see cref="Reset"/>, чтобы модель не разошлась с реальным состоянием панели.
/// </para>
/// </remarks>
public sealed class PanelToggleModel
{
    /// <summary>
    /// Пауза после начала закрытия, в течение которой нажатие не открывает панель заново, секунды.
    /// </summary>
    /// <remarks>
    /// Значение заведомо больше полного портального перехода
    /// (<see cref="UiPortalDurations.Normal"/>, 0.18 с) и короткого профиля (0.10 с),
    /// чтобы «двойной тап» по клавише путеводителя не мог воскресить панель.
    /// </remarks>
    public const double DefaultCloseGuardSeconds = 0.25;

    /// <summary>Верхняя граница защитной паузы закрытия, секунды.</summary>
    public const double MaxCloseGuardSeconds = 1.0;

    /// <summary>Нижняя граница защитной паузы закрытия, секунды (0 — переходы выключены).</summary>
    public const double MinCloseGuardSeconds = 0.0;

    private double _closingSinceSeconds;

    /// <summary>Создаёт модель с защитной паузой по умолчанию (<see cref="DefaultCloseGuardSeconds"/>).</summary>
    public PanelToggleModel()
        : this(DefaultCloseGuardSeconds)
    {
    }

    /// <summary>Создаёт модель с явной защитной паузой закрытия.</summary>
    /// <param name="closeGuardSeconds">
    /// Пауза после начала закрытия, секунды. Нечисло или отрицательное значение — пауза по
    /// умолчанию, слишком большое значение зажимается до <see cref="MaxCloseGuardSeconds"/>.
    /// </param>
    public PanelToggleModel(double closeGuardSeconds)
    {
        CloseGuardSeconds = NormalizeGuard(closeGuardSeconds);
        Phase = PanelTogglePhase.Closed;
    }

    /// <summary>Действующая защитная пауза после начала закрытия, секунды.</summary>
    public double CloseGuardSeconds { get; }

    /// <summary>Сохранённая фаза панели (без учёта истёкшей защитной паузы; см. <see cref="PhaseAt"/>).</summary>
    public PanelTogglePhase Phase { get; private set; }

    /// <summary>Открыта ли панель по сохранённому состоянию.</summary>
    public bool IsOpen => Phase == PanelTogglePhase.Open;

    /// <summary>Идёт ли закрытие панели.</summary>
    public bool IsClosing => Phase == PanelTogglePhase.Closing;

    /// <summary>Закрыта ли панель по сохранённому состоянию.</summary>
    public bool IsClosed => Phase == PanelTogglePhase.Closed;

    /// <summary>
    /// Фаза панели с учётом времени: если закрытие началось раньше, чем
    /// <see cref="CloseGuardSeconds"/> назад, панель уже считается закрытой (переход завершился
    /// или его событие потерялось).
    /// </summary>
    /// <param name="nowSeconds">Текущее монотонное время в секундах.</param>
    /// <returns>Актуальная фаза панели.</returns>
    public PanelTogglePhase PhaseAt(double nowSeconds)
    {
        if (Phase != PanelTogglePhase.Closing)
        {
            return Phase;
        }

        double elapsed = NormalizeClock(nowSeconds) - _closingSinceSeconds;
        return elapsed >= CloseGuardSeconds ? PanelTogglePhase.Closed : PanelTogglePhase.Closing;
    }

    /// <summary>
    /// Решает, что делать с панелью по нажатию клавиши-переключателя. Состояние не меняет:
    /// переход применяет хост через <see cref="MarkOpened"/>/<see cref="MarkClosing"/>/
    /// <see cref="Reset"/>.
    /// </summary>
    /// <param name="nowSeconds">Текущее монотонное время в секундах.</param>
    /// <returns>
    /// <see cref="PanelToggleRequest.Open"/> для закрытой панели,
    /// <see cref="PanelToggleRequest.Close"/> для открытой,
    /// <see cref="PanelToggleRequest.None"/> пока идёт закрытие (в том числе «двойной тап»).
    /// </returns>
    public PanelToggleRequest Decide(double nowSeconds)
    {
        return PhaseAt(nowSeconds) switch
        {
            PanelTogglePhase.Closed => PanelToggleRequest.Open,
            PanelTogglePhase.Open => PanelToggleRequest.Close,
            _ => PanelToggleRequest.None,
        };
    }

    /// <summary>Отмечает, что панель открыта (например, открыта из палитры команд, а не клавишей).</summary>
    public void MarkOpened() => Phase = PanelTogglePhase.Open;

    /// <summary>Отмечает начало закрытия панели: с этого момента действует защитная пауза.</summary>
    /// <param name="nowSeconds">Текущее монотонное время в секундах; нечисло считается нулём.</param>
    public void MarkClosing(double nowSeconds)
    {
        Phase = PanelTogglePhase.Closing;
        _closingSinceSeconds = NormalizeClock(nowSeconds);
    }

    /// <summary>
    /// Сбрасывает модель в «закрыта» без защитной паузы — для смены рейса, выхода в меню и
    /// принудительного закрытия панели хостом.
    /// </summary>
    public void Reset()
    {
        Phase = PanelTogglePhase.Closed;
        _closingSinceSeconds = 0.0;
    }

    private static double NormalizeGuard(double seconds)
    {
        // Отрицательное значение — почти наверняка ошибка вызова, а не «выключить защиту»:
        // такие и нечисловые значения откатываются к безопасному профилю по умолчанию.
        if (!double.IsFinite(seconds) || seconds < MinCloseGuardSeconds)
        {
            return DefaultCloseGuardSeconds;
        }

        return Math.Min(seconds, MaxCloseGuardSeconds);
    }

    private static double NormalizeClock(double seconds)
        => double.IsFinite(seconds) ? Math.Max(0.0, seconds) : 0.0;
}