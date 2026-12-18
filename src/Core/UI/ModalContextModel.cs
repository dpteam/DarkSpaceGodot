using System;

namespace DarkSpace.Core.UI;

/// <summary>Что хосту модальной панели нужно сделать со стеком контекстов ввода.</summary>
public enum ModalContextRequest
{
    /// <summary>Ничего не менять: панель уже в нужном состоянии (повторное нажатие, гонка кадра).</summary>
    None,

    /// <summary>Панель открылась: положить модальный контекст на стек ввода.</summary>
    Push,

    /// <summary>Панель закрылась: снять модальный контекст со стека ввода.</summary>
    Pop,
}

/// <summary>
/// Состояние модальной панели-переключателя вместе с учётом её контекста ввода: открытие/закрытие
/// по клавише (H/F1), защитная пауза закрытия и ровно один push/pop на цикл.
/// </summary>
/// <remarks>
/// <para>
/// Зачем отдельная модель: путеводитель открывается из четырёх хостов (полёт, хаб станции, пауза,
/// главное меню), и каждый раньше сам решал, когда класть и снимать <c>InputContext.GuideModal</c>.
/// Любая рассинхронизация флагов панели и стека контекстов оставляла «съеденный» Esc: верхний
/// контекст висел, а закрывать было уже нечего. Здесь баланс push/pop — инвариант модели:
/// <see cref="ModalContextRequest.Push"/> выдаётся только пока контекст не положен,
/// <see cref="ModalContextRequest.Pop"/> — только пока он лежит.
/// </para>
/// <para>
/// Модель не зависит от Godot и от системных часов: время передаёт хост (<c>nowSeconds</c>),
/// поэтому повторные циклы «открыть/закрыть» проверяются юнит-тестами без запуска движка.
/// </para>
/// </remarks>
public sealed class ModalContextModel
{
    private readonly PanelToggleModel _toggle;
    private bool _contextPushed;

    /// <summary>Создаёт модель с защитной паузой закрытия по умолчанию.</summary>
    public ModalContextModel()
        : this(PanelToggleModel.DefaultCloseGuardSeconds)
    {
    }

    /// <summary>Создаёт модель с явной защитной паузой закрытия.</summary>
    /// <param name="closeGuardSeconds">
    /// Пауза после начала закрытия, секунды; санитизация — как в <see cref="PanelToggleModel"/>.
    /// </param>
    public ModalContextModel(double closeGuardSeconds) => _toggle = new PanelToggleModel(closeGuardSeconds);

    /// <summary>Действующая защитная пауза после начала закрытия, секунды.</summary>
    public double CloseGuardSeconds => _toggle.CloseGuardSeconds;

    /// <summary>Открыта ли панель логически (сразу после открытия; закрытие начинается в <c>Close</c>).</summary>
    public bool IsOpen => _toggle.IsOpen;

    /// <summary>Сохранённая фаза переключателя (без учёта истёкшей защитной паузы; см. <see cref="PhaseAt"/>).</summary>
    public PanelTogglePhase Phase => _toggle.Phase;

    /// <summary>Идёт ли закрытие панели (портальный переход или его защитная пауза).</summary>
    public bool IsClosing => _toggle.IsClosing;

    /// <summary>Лежит ли модальный контекст панели в стеке ввода по мнению модели.</summary>
    public bool HasContext => _contextPushed;

    /// <summary>Фаза панели с учётом времени (для отладки и тестов).</summary>
    /// <param name="nowSeconds">Текущее монотонное время в секундах.</param>
    /// <returns>Актуальная фаза переключателя.</returns>
    public PanelTogglePhase PhaseAt(double nowSeconds) => _toggle.PhaseAt(nowSeconds);

    /// <summary>
    /// Обрабатывает клавишу-переключатель: открытую панель закрывает, закрытую — открывает,
    /// нажатие внутри защитной паузы закрытия игнорирует.
    /// </summary>
    /// <param name="nowSeconds">Текущее монотонное время в секундах.</param>
    /// <param name="panelOpen">Фактическое логическое состояние панели (<c>GuidePanel.IsOpen</c> или флаг хоста).</param>
    /// <returns>Что сделать со стеком контекстов ввода.</returns>
    public ModalContextRequest Toggle(double nowSeconds, bool panelOpen)
        => panelOpen ? Close(nowSeconds, panelOpen: true) : OpenFromToggle(nowSeconds);

    /// <summary>
    /// Открывает панель по клавише-переключателю с учётом защитной паузы закрытия.
    /// </summary>
    /// <param name="nowSeconds">Текущее монотонное время в секундах.</param>
    /// <returns><see cref="ModalContextRequest.Push"/> при открытии, иначе <see cref="ModalContextRequest.None"/>.</returns>
    public ModalContextRequest OpenFromToggle(double nowSeconds)
    {
        if (_toggle.IsOpen)
        {
            // Модель разошлась с хостом (панель закрыли в обход): иначе клавиша «умерла» бы навсегда.
            _toggle.Reset();
        }

        if (_toggle.Decide(nowSeconds) != PanelToggleRequest.Open)
        {
            return ModalContextRequest.None;
        }

        return Open(panelOpen: false);
    }

    /// <summary>
    /// Открывает панель принудительно (пункт меню, палитра команд): защитная пауза не проверяется,
    /// потому что это осознанное действие игрока, а не повторное нажатие клавиши.
    /// </summary>
    /// <param name="panelOpen">Фактическое состояние панели; при <see langword="true"/> открытие не повторяется.</param>
    /// <returns><see cref="ModalContextRequest.Push"/>, если контекст нужно положить.</returns>
    public ModalContextRequest Open(bool panelOpen)
    {
        if (!panelOpen)
        {
            _toggle.MarkOpened();
        }

        return _contextPushed ? ModalContextRequest.None : MarkPushed();
    }

    /// <summary>
    /// Закрывает панель и снимает её контекст. Защитная пауза ставится всегда — в том числе когда
    /// панель закрывают в обход клавиши (Esc, палитра, правый клик), иначе следующий тап по H/F1
    /// «воскресил» бы панель со сбросом прокрутки и фокуса.
    /// </summary>
    /// <param name="nowSeconds">Текущее монотонное время в секундах.</param>
    /// <param name="panelOpen">Фактическое состояние панели на момент закрытия.</param>
    /// <returns><see cref="ModalContextRequest.Pop"/>, если контекст нужно снять.</returns>
    public ModalContextRequest Close(double nowSeconds, bool panelOpen)
    {
        _toggle.MarkClosing(nowSeconds);
        if (!panelOpen && !_contextPushed)
        {
            return ModalContextRequest.None;
        }

        return MarkPopped();
    }

    /// <summary>
    /// Сверяет модель с фактическим состоянием панели и лечит рассинхрон: закрытая панель не
    /// оставляет контекст в стеке, открытая — не остаётся без него. Безопасно вызывать каждый кадр.
    /// </summary>
    /// <param name="panelOpen">Фактическое логическое состояние панели.</param>
    /// <returns>Что сделать со стеком контекстов ввода, чтобы он совпал с панелью.</returns>
    public ModalContextRequest Sync(bool panelOpen)
    {
        if (panelOpen)
        {
            if (_toggle.IsClosed)
            {
                _toggle.MarkOpened();
            }

            return _contextPushed ? ModalContextRequest.None : MarkPushed();
        }

        return _contextPushed ? MarkPopped() : ModalContextRequest.None;
    }

    /// <summary>
    /// Сбрасывает модель в «закрыта» без защитной паузы — для нового рейса, выхода в меню и
    /// принудительной очистки UI. Контекст при этом не снимается: хост сбрасывает стек ввода
    /// целиком (смена сцены/контекста), а модель просто забывает о нём.
    /// </summary>
    public void Reset()
    {
        _toggle.Reset();
        _contextPushed = false;
    }

    private ModalContextRequest MarkPushed()
    {
        _contextPushed = true;
        return ModalContextRequest.Push;
    }

    private ModalContextRequest MarkPopped()
    {
        _contextPushed = false;
        return ModalContextRequest.Pop;
    }
}