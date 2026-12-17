using System;

namespace DarkSpace.Core.Secrets;

/// <summary>
/// Тело внутри секретной системы: звезда, планета, луна, пояс, храм, сад, врата или страж.
/// </summary>
/// <remarks>
/// Описание — чистые данные: лор, орбита, опасность и правила вмешательства. Оно не содержит
/// ссылок на <c>StarSystemModel</c> и не зависит от движка, поэтому проверяется unit-тестами.
/// </remarks>
public sealed record SecretBodyDefinition
{
    /// <summary>Максимальный индекс тела (как в <see cref="CosmicEvents.CosmicEventAddress"/>).</summary>
    public const int MaxBodyIndex = 63;

    private const SecretBodyProtection KnownProtection =
        SecretBodyProtection.CannotDestroy
        | SecretBodyProtection.CannotTerraform
        | SecretBodyProtection.DestructionConsequence
        | SecretBodyProtection.TerraformConsequence
        | SecretBodyProtection.Sacred;

    /// <summary>Индекс тела внутри системы, 0..63.</summary>
    public required int Index { get; init; }

    /// <summary>Стабильный машиночитаемый идентификатор тела (<c>earth</c>, <c>quiet-cargo</c>).</summary>
    public required string Id { get; init; }

    /// <summary>Название на русском для карты, сканера и журнала.</summary>
    public required string Name { get; init; }

    /// <summary>Вид тела.</summary>
    public required SecretBodyKind Kind { get; init; }

    /// <summary>Правила защиты: что можно разрушать и терраформировать и чем это грозит.</summary>
    public SecretBodyProtection Protection { get; init; } = SecretBodyProtection.None;

    /// <summary>Большая полуось орбиты вокруг звезды, астрономические единицы (0 — у звезды/без орбиты).</summary>
    public double OrbitAu { get; init; }

    /// <summary>Уровень опасности 0..5.</summary>
    public int DangerLevel { get; init; }

    /// <summary>Ключевое тело: его состояние определяет достижения, лут и последствия системы.</summary>
    public bool IsKeyBody { get; init; }

    /// <summary>Лорное описание тела.</summary>
    public required string Description { get; init; }

    /// <summary>Строка сканера: что видит пилот на подходе.</summary>
    public required string ScannerLine { get; init; }

    /// <summary>Можно ли разрушить тело (не запрещено правилом).</summary>
    public bool CanBeDestroyed => (Protection & SecretBodyProtection.CannotDestroy) == 0;

    /// <summary>Можно ли терраформировать тело (не запрещено правилом).</summary>
    public bool CanBeTerraformed => (Protection & SecretBodyProtection.CannotTerraform) == 0;

    /// <summary>Священно ли тело для верующих.</summary>
    public bool IsSacred => (Protection & SecretBodyProtection.Sacred) != 0;

    /// <summary>Проверяет инварианты описания; бросает исключение при нарушении.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Если индекс, орбита или опасность вне диапазона.</exception>
    /// <exception cref="ArgumentException">Если строки пусты или не задан вид тела.</exception>
    public void Validate()
    {
        if (Index is < 0 or > MaxBodyIndex)
        {
            throw new ArgumentOutOfRangeException(nameof(Index), Index, $"Индекс тела должен быть 0..{MaxBodyIndex}.");
        }

        RequireText(Id, nameof(Id), 64);
        RequireText(Name, nameof(Name), 64);

        if (!Enum.IsDefined(Kind))
        {
            throw new ArgumentException("Неизвестный вид тела секретной системы.", nameof(Kind));
        }

        if ((Protection & ~KnownProtection) != 0)
        {
            throw new ArgumentException("Неизвестные флаги защиты тела.", nameof(Protection));
        }

        if ((Protection & SecretBodyProtection.CannotDestroy) != 0
            && (Protection & SecretBodyProtection.DestructionConsequence) != 0)
        {
            throw new ArgumentException(
                "Разрушение не может быть одновременно запрещено и сопровождаться последствиями.",
                nameof(Protection));
        }

        if ((Protection & SecretBodyProtection.CannotTerraform) != 0
            && (Protection & SecretBodyProtection.TerraformConsequence) != 0)
        {
            throw new ArgumentException(
                "Терраформинг не может быть одновременно запрещён и сопровождаться последствиями.",
                nameof(Protection));
        }

        if (!double.IsFinite(OrbitAu) || OrbitAu < 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(OrbitAu), OrbitAu, "Орбита должна быть неотрицательной.");
        }

        if (DangerLevel is < 0 or > 5)
        {
            throw new ArgumentOutOfRangeException(nameof(DangerLevel), DangerLevel, "Опасность должна быть 0..5.");
        }

        RequireText(Description, nameof(Description), 400);
        RequireText(ScannerLine, nameof(ScannerLine), 200);
    }

    private static void RequireText(string? value, string parameterName, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > maxLength)
        {
            throw new ArgumentException(
                $"Текст «{parameterName}» обязателен и не длиннее {maxLength} символов.",
                parameterName);
        }
    }
}
