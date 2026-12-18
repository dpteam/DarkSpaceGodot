namespace DarkSpace.Core.Animation;

/// <summary>
/// Переход из текущей последовательности в другую (или в себя — так делается цикл).
/// </summary>
/// <remarks>
/// <para>
/// Переход срабатывает, когда выполнены <b>все</b> его правила, в порядке объявления в
/// последовательности. Первый подходящий переход выигрывает — это делает поведение
/// предсказуемым и не зависящим от порядка перебора словарей.
/// </para>
/// <para>
/// <see cref="StartFrame"/> позволяет войти в целевую последовательность не с начала
/// (например, в середину цикла открытия двери), поэтому значение проверяется при разборе.
/// </para>
/// </remarks>
public sealed record AnimationTransition
{
    /// <summary>Имя целевой последовательности в том же определении.</summary>
    public string Target { get; init; } = string.Empty;

    /// <summary>Кадр, с которого начинается целевая последовательность.</summary>
    public int StartFrame { get; init; }

    /// <summary>Правила перехода (объединяются через «И»).</summary>
    public IReadOnlyList<AnimationRule> Rules { get; init; } = Array.Empty<AnimationRule>();

    /// <summary>Создаёт переход с набором правил.</summary>
    /// <param name="target">Имя целевой последовательности.</param>
    /// <param name="rules">Правила перехода.</param>
    /// <returns>Готовый переход.</returns>
    public static AnimationTransition Create(string target, params AnimationRule[] rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return new AnimationTransition { Target = target, Rules = rules };
    }

    /// <summary>Проверяет, выполнены ли все правила перехода.</summary>
    /// <param name="state">Снимок состояния анимации.</param>
    /// <returns><see langword="true"/>, если переход должен сработать.</returns>
    public bool IsSatisfiedBy(IAnimationState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        // Пустой набор правил не должен превращаться в «переход всегда»: это почти наверняка
        // ошибка конфига, и молчаливое срабатывание сломало бы последовательность.
        if (Rules.Count == 0)
        {
            return false;
        }

        for (int i = 0; i < Rules.Count; i++)
        {
            if (!Rules[i].IsSatisfiedBy(state))
            {
                return false;
            }
        }

        return true;
    }
}