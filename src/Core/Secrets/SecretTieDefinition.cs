using System;

namespace DarkSpace.Core.Secrets;

/// <summary>
/// Связь секретной системы с существующими подсистемами мира: Храмом, «Тихим грузом»,
/// сектантами, переводчиками, законом и религией.
/// </summary>
public sealed record SecretTieDefinition
{
    /// <summary>Вид связи.</summary>
    public required SecretTieKind Kind { get; init; }

    /// <summary>Идентификатор связанного объекта (организации, фракции, предмета) или пустая строка.</summary>
    public string TargetId { get; init; } = string.Empty;

    /// <summary>Описание связи для лора и подсказок.</summary>
    public required string Description { get; init; }

    /// <summary>Проверяет инварианты связи; бросает исключение при нарушении.</summary>
    /// <exception cref="ArgumentException">Если вид неизвестен или описание пусто.</exception>
    public void Validate()
    {
        if (!Enum.IsDefined(Kind))
        {
            throw new ArgumentException("Неизвестный вид связи секретной системы.", nameof(Kind));
        }

        if (TargetId.Length > 64)
        {
            throw new ArgumentException("Идентификатор связанного объекта длиннее 64 символов.", nameof(TargetId));
        }

        if (string.IsNullOrWhiteSpace(Description) || Description.Length > 300)
        {
            throw new ArgumentException("Описание связи обязательно и не длиннее 300 символов.", nameof(Description));
        }
    }
}

/// <summary>
/// Правило последствия разрушения, терраформинга или осквернения секретной системы.
/// </summary>
/// <remarks>
/// Magnitude — условная сила последствия 0..1000: для репутации это условные единицы, для
/// розыска — ступени внимания, для религии — градус возмущения. Точный пересчёт в мировые
/// величины делает интеграция, а не Phase 0.
/// </remarks>
public sealed record SecretConsequenceRule
{
    /// <summary>Максимальная сила последствия.</summary>
    public const int MaxMagnitude = 1000;

    /// <summary>Виды последствий (флаги).</summary>
    public required SecretConsequenceKind Kind { get; init; }

    /// <summary>Сила последствия 0..1000.</summary>
    public int Magnitude { get; init; }

    /// <summary>Текст последствия для журнала и новостей.</summary>
    public required string Text { get; init; }

    /// <summary>Проверяет инварианты правила; бросает исключение при нарушении.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Если сила вне диапазона.</exception>
    /// <exception cref="ArgumentException">Если виды не заданы или текст пуст.</exception>
    public void Validate()
    {
        if (Kind == SecretConsequenceKind.None)
        {
            throw new ArgumentException("Правило последствия должно описывать хотя бы один вид.", nameof(Kind));
        }

        if (Magnitude is < 0 or > MaxMagnitude)
        {
            throw new ArgumentOutOfRangeException(
                nameof(Magnitude),
                Magnitude,
                $"Сила последствия должна быть 0..{MaxMagnitude}.");
        }

        if (string.IsNullOrWhiteSpace(Text) || Text.Length > 300)
        {
            throw new ArgumentException("Текст последствия обязателен и не длиннее 300 символов.", nameof(Text));
        }
    }
}
