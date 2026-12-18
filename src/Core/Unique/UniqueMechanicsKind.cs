using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Unique;

/// <summary>Вид необычной механики Dark Space (Phase 1: три игровых среза).</summary>
public enum UniqueMechanicKind
{
    /// <summary>Гравитационный слингшот у тела (идея U-FLY-02 «Орбитальный серфинг»).</summary>
    GravitySlingshot = 0,

    /// <summary>Эхо-локация подземных полостей (идея U-PLN-05 «Эхо-зонд»).</summary>
    EchoLocation = 1,

    /// <summary>Торговая интуиция — прогноз движения цены (идея U-ECO-08 «Прогноз на продажу»).</summary>
    TradeIntuition = 2,
}

/// <summary>Итог прохождения среза необычной механики.</summary>
public enum UniqueMechanicOutcome
{
    /// <summary>Сессия ещё не завершена (в JSON результата недопустимо).</summary>
    InProgress = 0,

    /// <summary>Успех: цель достигнута без критического риска.</summary>
    Success = 1,

    /// <summary>Частичный успех: результат есть, но с потерей или риском.</summary>
    Partial = 2,

    /// <summary>Провал: цель не достигнута или срез прерван.</summary>
    Fail = 3,
}

/// <summary>Тип самодраного визуала панели (движковых типов нет, чтобы модель была тестируемой).</summary>
public enum UniquePanelVisual
{
    /// <summary>Без иллюстрации — только текст и шкала.</summary>
    None = 0,

    /// <summary>Гиперболическая траектория пролёта и вектор выхода.</summary>
    SlingshotArc = 1,

    /// <summary>Сетка эхо-карты с раскрытыми и скрытыми ячейками.</summary>
    EchoGrid = 2,

    /// <summary>График цены с нулевой/стартовой линией.</summary>
    TradeChart = 3,
}

/// <summary>Эмоциональный тон панели (цветовая рамка и подписи).</summary>
public enum UniquePanelTone
{
    /// <summary>Нейтральный/информационный.</summary>
    Neutral = 0,

    /// <summary>Хороший исход.</summary>
    Good = 1,

    /// <summary>Предупреждение.</summary>
    Warn = 2,

    /// <summary>Плохой исход.</summary>
    Bad = 3,
}

/// <summary>Описание среза необычной механики для каталога и панели.</summary>
public sealed class UniqueMechanicInfo
{
    /// <summary>Вид механики.</summary>
    public UniqueMechanicKind Kind { get; init; }

    /// <summary>Стабильный идентификатор (kebab-case, для сейвов и логов).</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Идентификатор идеи из <c>docs/unique-mechanics-ideas.md</c>.</summary>
    public string IdeaId { get; init; } = string.Empty;

    /// <summary>Название механики для панели.</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>Одна строка «что это» для заголовка панели.</summary>
    public string Subtitle { get; init; } = string.Empty;

    /// <summary>Крючок/лорная строка (не является обязательным текстом).</summary>
    public string Hook { get; init; } = string.Empty;
}

/// <summary>
/// Каталог трёх Phase 1 срезов необычных механик с их стабильными идентификаторами,
/// идеями-источниками и подписями для панели.
/// </summary>
public static class UniqueMechanicsCatalog
{
    private static readonly UniqueMechanicInfo[] Entries =
    {
        new()
        {
            Kind = UniqueMechanicKind.GravitySlingshot,
            Id = "gravity-slingshot",
            IdeaId = "U-FLY-02",
            Title = "ГРАВИТАЦИОННЫЙ СЕРФИНГ",
            Subtitle = "пролёт у тела: бесплатный Δv за счёт Ньютона",
            Hook = "Бесплатный разгон. Всего-то и нужно — довериться Ньютону.",
        },
        new()
        {
            Kind = UniqueMechanicKind.EchoLocation,
            Id = "echo-location",
            IdeaId = "U-PLN-05",
            Title = "ЭХО-ЛОКАЦИЯ",
            Subtitle = "пинг по грунту: полости, металл и лишний шум",
            Hook = "Топни. Если ответило дважды — под тобой кто-то есть. Или что-то.",
        },
        new()
        {
            Kind = UniqueMechanicKind.TradeIntuition,
            Id = "trade-intuition",
            IdeaId = "U-ECO-08",
            Title = "ТОРГОВАЯ ИНТУИЦИЯ",
            Subtitle = "прогноз движения цены: слухи против математики",
            Hook = "Ты продал бурю дважды. Один раз как предупреждение, второй — как развлечение.",
        },
    };

    /// <summary>Все виды механик в стабильном порядке.</summary>
    public static IReadOnlyList<UniqueMechanicKind> Kinds { get; } = new[]
    {
        UniqueMechanicKind.GravitySlingshot,
        UniqueMechanicKind.EchoLocation,
        UniqueMechanicKind.TradeIntuition,
    };

    /// <summary>Возвращает описание вида механики.</summary>
    /// <param name="kind">Вид механики; неизвестное значение заменяется слингшотом.</param>
    public static UniqueMechanicInfo Get(UniqueMechanicKind kind)
        => Entries[NormalizeIndex(kind)];

    /// <summary>Пытается получить описание по стабильному идентификатору.</summary>
    /// <param name="id">Идентификатор в kebab-case.</param>
    /// <param name="info">Найденное описание.</param>
    public static bool TryGet(string? id, out UniqueMechanicInfo info)
    {
        if (!string.IsNullOrWhiteSpace(id))
        {
            foreach (UniqueMechanicInfo entry in Entries)
            {
                if (string.Equals(entry.Id, id, StringComparison.Ordinal))
                {
                    info = entry;
                    return true;
                }
            }
        }

        info = Entries[0];
        return false;
    }

    /// <summary>Приводит неизвестное значение перечисления к первому известному виду.</summary>
    /// <param name="kind">Вид механики.</param>
    public static UniqueMechanicKind Normalize(UniqueMechanicKind kind)
        => Enum.IsDefined(kind) ? kind : UniqueMechanicKind.GravitySlingshot;

    internal static int NormalizeIndex(UniqueMechanicKind kind)
    {
        UniqueMechanicKind normalized = Normalize(kind);
        for (int i = 0; i < Kinds.Count; i++)
        {
            if (Kinds[i] == normalized)
            {
                return i;
            }
        }

        return 0;
    }
}
