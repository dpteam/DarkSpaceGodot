namespace DarkSpace.Core.Animation;

/// <summary>
/// Вид правила перехода между последовательностями.
/// </summary>
public enum AnimationRuleKind
{
    /// <summary>Кто-то запросил конкретный кадр.</summary>
    Requested,

    /// <summary>Текущая последовательность доиграла до конца.</summary>
    Completed,

    /// <summary>Дочерняя анимация достигла значения.</summary>
    ChildState,
}

/// <summary>
/// Правило перехода: чистое условие над <see cref="IAnimationState"/>.
/// </summary>
/// <remarks>
/// <para>
/// Правила внутри одного перехода объединяются логическим «И» (все должны выполняться).
/// Порядок правил и переходов в конфиге — единственный источник приоритета, поэтому
/// вычисление детерминировано и не зависит от хеш-таблиц.
/// </para>
/// <para>
/// <see cref="Frame"/> используется только правилом <see cref="AnimationRuleKind.Requested"/>
/// и означает «запрошен ровно этот кадр». <see cref="Child"/> и <see cref="Value"/> используются
/// правилом <see cref="AnimationRuleKind.ChildState"/> и означают «состояние ребёнка не меньше
/// значения» (обычно 1.0 — «доиграл»).
/// </para>
/// </remarks>
public sealed record AnimationRule
{
    /// <summary>Вид правила.</summary>
    public AnimationRuleKind Kind { get; init; }

    /// <summary>Кадр, который должен быть запрошен (для <see cref="AnimationRuleKind.Requested"/>).</summary>
    public int Frame { get; init; }

    /// <summary>Имя дочерней анимации (для <see cref="AnimationRuleKind.ChildState"/>).</summary>
    public string Child { get; init; } = string.Empty;

    /// <summary>Пороговое значение состояния ребёнка (для <see cref="AnimationRuleKind.ChildState"/>).</summary>
    public double Value { get; init; }

    /// <summary>Создаёт правило «запрошен кадр».</summary>
    /// <param name="frame">Индекс кадра внутри текущей последовательности.</param>
    /// <returns>Правило <see cref="AnimationRuleKind.Requested"/>.</returns>
    public static AnimationRule Requested(int frame)
    {
        return new AnimationRule { Kind = AnimationRuleKind.Requested, Frame = frame };
    }

    /// <summary>Создаёт правило «последовательность завершена».</summary>
    /// <returns>Правило <see cref="AnimationRuleKind.Completed"/>.</returns>
    public static AnimationRule Completed()
    {
        return new AnimationRule { Kind = AnimationRuleKind.Completed };
    }

    /// <summary>Создаёт правило «дочерняя анимация достигла значения».</summary>
    /// <param name="child">Имя дочерней анимации.</param>
    /// <param name="value">Порог значения, по умолчанию 1.0.</param>
    /// <returns>Правило <see cref="AnimationRuleKind.ChildState"/>.</returns>
    public static AnimationRule ChildState(string child, double value = 1.0)
    {
        return new AnimationRule { Kind = AnimationRuleKind.ChildState, Child = child, Value = value };
    }

    /// <summary>Проверяет, выполнено ли правило для снимка состояния.</summary>
    /// <param name="state">Снимок состояния анимации.</param>
    /// <returns><see langword="true"/>, если условие выполнено.</returns>
    public bool IsSatisfiedBy(IAnimationState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        return Kind switch
        {
            AnimationRuleKind.Requested => state.RequestedFrame == Frame,
            AnimationRuleKind.Completed => state.SequenceCompleted,
            AnimationRuleKind.ChildState =>
                state.TryGetChildState(Child, out double value) && value >= Value,
            _ => false,
        };
    }
}