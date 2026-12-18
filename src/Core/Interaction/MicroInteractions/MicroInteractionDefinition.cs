using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Interaction.MicroInteractions;

/// <summary>
/// Описание одного микро-взаимодействия: стабильный id, контекст, триггер, частота, кулдаун,
/// радиус, тексты и данные награды.
/// </summary>
/// <remarks>
/// Каталог — правило мира, а не состояние: в сейв попадают только счётчики использования
/// (<see cref="MicroInteractionState"/>). Все поля иммутабельны после инициализации.
/// </remarks>
public sealed record MicroInteractionDefinition
{
    /// <summary>Стабильный строковый id (латиница, точка как разделитель).</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Контекст, в котором доступно действие.</summary>
    public MicroInteractionContext Context { get; init; }

    /// <summary>Способ активации.</summary>
    public MicroInteractionTriggerKind Trigger { get; init; }

    /// <summary>Частота повторения.</summary>
    public MicroInteractionFrequency Frequency { get; init; }

    /// <summary>Кулдаун между использованиями в игровых секундах (0 — без кулдауна).</summary>
    public int CooldownSeconds { get; init; }

    /// <summary>Радиус, в котором цель считается доступной, в метрах.</summary>
    public double UseRadiusMeters { get; init; } = 2.0;

    /// <summary>Короткое название объекта («Кофейный автомат»).</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>Текст действия для подсказки («Нажать „как в Архитекторе“»).</summary>
    public string ActionText { get; init; } = string.Empty;

    /// <summary>Результат выполнения для тоста.</summary>
    public string ResultText { get; init; } = string.Empty;

    /// <summary>Варианты атмосферной строки; выбор детерминирован сидом и номером использования.</summary>
    public IReadOnlyList<string> FlavorLines { get; init; } = Array.Empty<string>();

    /// <summary>Крошечная награда как данные.</summary>
    public MicroInteractionReward Reward { get; init; } = MicroInteractionReward.None;

    /// <summary>Проверяет корректность записи каталога.</summary>
    /// <param name="problems">Список проблем, в который добавляются найденные.</param>
    /// <returns><see langword="true"/>, если запись корректна.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="problems"/> равен <see langword="null"/>.</exception>
    public bool Validate(ICollection<string> problems)
    {
        ArgumentNullException.ThrowIfNull(problems);
        int before = problems.Count;

        if (string.IsNullOrWhiteSpace(Id) || Id.Length > MicroInteractionLimits.MaxIdLength)
        {
            problems.Add("id пуст или длиннее " + MicroInteractionLimits.MaxIdLength.ToString(System.Globalization.CultureInfo.InvariantCulture) + " символов");
        }

        if (string.IsNullOrWhiteSpace(Title))
        {
            problems.Add(Id + ": пустой Title");
        }

        if (string.IsNullOrWhiteSpace(ActionText))
        {
            problems.Add(Id + ": пустой ActionText");
        }

        if (string.IsNullOrWhiteSpace(ResultText))
        {
            problems.Add(Id + ": пустой ResultText");
        }

        if (FlavorLines is null || FlavorLines.Count == 0)
        {
            problems.Add(Id + ": нет FlavorLines");
        }
        else
        {
            for (int i = 0; i < FlavorLines.Count; i++)
            {
                if (string.IsNullOrWhiteSpace(FlavorLines[i]))
                {
                    problems.Add(Id + ": пустая FlavorLines[" + i.ToString(System.Globalization.CultureInfo.InvariantCulture) + "]");
                }
            }
        }

        if (CooldownSeconds < 0)
        {
            problems.Add(Id + ": отрицательный кулдаун");
        }

        if (!double.IsFinite(UseRadiusMeters) || UseRadiusMeters <= 0.0)
        {
            problems.Add(Id + ": радиус должен быть конечным и больше нуля");
        }

        if (!Enum.IsDefined(Context))
        {
            problems.Add(Id + ": неизвестный контекст");
        }

        if (!Enum.IsDefined(Trigger))
        {
            problems.Add(Id + ": неизвестный триггер");
        }

        if (!Enum.IsDefined(Frequency))
        {
            problems.Add(Id + ": неизвестная частота");
        }

        if (Reward is null)
        {
            problems.Add(Id + ": награда не задана");
        }
        else if (Reward.Kind != MicroRewardKind.None)
        {
            if (string.IsNullOrWhiteSpace(Reward.Id))
            {
                problems.Add(Id + ": у награды пустой Id");
            }

            if (Reward.Amount < 0)
            {
                problems.Add(Id + ": отрицательная величина награды");
            }
        }

        return problems.Count == before;
    }
}

/// <summary>Общие границы данных микро-взаимодействий.</summary>
public static class MicroInteractionLimits
{
    /// <summary>Максимальная длина идентификатора.</summary>
    public const int MaxIdLength = 64;

    /// <summary>Максимальная длина подписи/строки награды.</summary>
    public const int MaxTextLength = 200;

    /// <summary>Максимальное число записей состояния.</summary>
    public const int MaxEntries = 128;

    /// <summary>Максимальное число косметических элементов.</summary>
    public const int MaxCollectibles = 64;

    /// <summary>Максимальное число социальных флагов.</summary>
    public const int MaxSocialFlags = 64;

    /// <summary>Максимум очков настроения.</summary>
    public const int MaxMoodPoints = 999;
}