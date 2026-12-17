namespace DarkSpace.Core.UI;

/// <summary>
/// Форма указателя мыши, которую слой представления должен показать в текущем кадре.
/// </summary>
public enum CursorIntent
{
    /// <summary>Обычная стрелка: не-кликабельная область, disabled-элемент или занятый указатель.</summary>
    Arrow,

    /// <summary>«Рука» (<c>PointingHand</c>): под указателем кликабельный элемент.</summary>
    Hand,

    /// <summary>Не вмешиваться: элемент сам задаёт форму (текстовое поле — I-beam).</summary>
    Native,
}

/// <summary>
/// Снимок состояния указателя для <see cref="CursorPolicy"/>: что под курсором и можно ли
/// сейчас вообще показывать «руку».
/// </summary>
/// <param name="HasTarget">Под курсором есть <c>Control</c>, которому можно сменить форму.</param>
/// <param name="Clickable">Цель кликабельна: кнопка, ползунок, строка списка, карточка.</param>
/// <param name="Disabled">Цель кликабельна по типу, но сейчас недоступна (disabled).</param>
/// <param name="TextInput">Цель — текстовый ввод: форма остаётся родной (I-beam).</param>
/// <param name="PointerBlocked">
/// Указатель занят чем-то другим: мышь захвачена полётом, окно потеряло фокус или сверху
/// висит непрозрачный портал/загрузка. В этом состоянии «рука» неуместна.
/// </param>
public readonly record struct CursorContext(
    bool HasTarget,
    bool Clickable,
    bool Disabled,
    bool TextInput,
    bool PointerBlocked)
{
    /// <summary>Пустой контекст: под курсором ничего нет.</summary>
    public static CursorContext None => default;
}

/// <summary>
/// Чистые правила формы указателя: одна таблица решений для меню, панелей, HUD и 3D-хаба.
/// </summary>
/// <remarks>
/// Правило игры: «рука» появляется только там, где клик действительно что-то делает. Порядок
/// проверок важен, потому что исключения сильнее кликабельности:
/// <list type="number">
///   <item>указатель занят (<see cref="CursorContext.PointerBlocked"/>) — стрелка, даже если
///   под курсором осталась кнопка закрытой панели;</item>
///   <item>под курсором пусто — стрелка (некликабельный фон, полёт, 3D-мир);</item>
///   <item>текстовый ввод — <see cref="CursorIntent.Native"/>, чтобы не ломать I-beam;</item>
///   <item>кликабельно и не disabled — <see cref="CursorIntent.Hand"/>;</item>
///   <item>кликабельно, но disabled — стрелка: недоступная кнопка не приглашает клик.</item>
/// </list>
/// Модуль намеренно не знает про Godot: слой UI передаёт сюда флаги из дерева сцены, а
/// решение применяет <c>UiCursorRouter</c>.
/// </remarks>
public static class CursorPolicy
{
    /// <summary>Решает, какую форму должен показывать указатель в этом кадре.</summary>
    /// <param name="context">Состояние цели под курсором.</param>
    /// <returns>Намерение для слоя представления.</returns>
    public static CursorIntent Resolve(in CursorContext context)
    {
        if (context.PointerBlocked || !context.HasTarget)
        {
            return CursorIntent.Arrow;
        }

        if (context.TextInput)
        {
            return CursorIntent.Native;
        }

        return context.Clickable && !context.Disabled ? CursorIntent.Hand : CursorIntent.Arrow;
    }

    /// <summary>Нужна ли «рука» в этом кадре.</summary>
    /// <param name="context">Состояние цели под курсором.</param>
    /// <returns><see langword="true"/> — кликабельный доступный элемент под курсором.</returns>
    public static bool WantsHand(in CursorContext context) => Resolve(context) == CursorIntent.Hand;

    /// <summary>Нужно ли вернуть элемент в его собственную форму (I-beam текстового поля).</summary>
    /// <param name="context">Состояние цели под курсором.</param>
    /// <returns><see langword="true"/> — форму задаёт сам элемент.</returns>
    public static bool KeepsNativeShape(in CursorContext context) => Resolve(context) == CursorIntent.Native;
}