using SysMath = System.Math;

namespace DarkSpace.Core.MathCore;

/// <summary>
/// Описание математической константы: стабильный идентификатор, значение, допуск, происхождение и теги.
/// </summary>
/// <param name="Id">Стабильный строковый идентификатор (латиница, kebab-case).</param>
/// <param name="Symbol">Короткое обозначение для интерфейса (π, φ, δ).</param>
/// <param name="Name">Русское название константы.</param>
/// <param name="Value">Точное или эталонное значение в <see cref="double"/>.</param>
/// <param name="Tolerance">Абсолютный допуск для сравнения значений.</param>
/// <param name="Tags">Теги каталога.</param>
/// <param name="Origin">Происхождение/определение и краткий лорный комментарий.</param>
/// <param name="Aliases">Альтернативные имена для поиска (латиница и кириллица).</param>
public sealed record MathConstantDefinition(
    string Id,
    string Symbol,
    string Name,
    double Value,
    double Tolerance,
    MathConstantTag Tags,
    string Origin,
    IReadOnlyList<string> Aliases)
{
    /// <summary>Проверяет, содержит ли константа указанный тег.</summary>
    /// <param name="tag">Проверяемый тег.</param>
    /// <returns><see langword="true"/>, если тег установлен.</returns>
    public bool HasTag(MathConstantTag tag) => tag == MathConstantTag.None || (Tags & tag) == tag;

    /// <summary>Проверяет, совпадает ли значение с эталоном в пределах допуска.</summary>
    /// <param name="candidate">Проверяемое значение.</param>
    /// <returns><see langword="true"/>, если отклонение не превышает <see cref="Tolerance"/>.</returns>
    public bool IsClose(double candidate)
        => double.IsFinite(candidate) && SysMath.Abs(candidate - Value) <= Tolerance;

    /// <summary>Ищет подстроку в идентификаторе, символе, названии и псевдонимах без учёта регистра.</summary>
    /// <param name="query">Поисковый запрос.</param>
    /// <returns><see langword="true"/>, если константа соответствует запросу.</returns>
    public bool Matches(string query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return false;
        }

        string trimmed = query.Trim();
        if (Contains(Id, trimmed) || Contains(Symbol, trimmed) || Contains(Name, trimmed))
        {
            return true;
        }

        if (Aliases is not null)
        {
            for (int i = 0; i < Aliases.Count; i++)
            {
                if (Aliases[i] is { Length: > 0 } alias && Contains(alias, trimmed))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool Contains(string value, string query)
        => value.Length > 0 && value.Contains(query, StringComparison.OrdinalIgnoreCase);
}