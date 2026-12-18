using System;
using System.Collections.Generic;
using System.Globalization;

namespace DarkSpace.Core.Quests;

/// <summary>
/// Приёмник применённых наград заданий. Реализация решает, куда деть «интенты»:
/// начислить кредиты, положить предметы в инвентарь, изменить репутацию.
/// </summary>
/// <remarks>
/// UI/хаб не мутирует состояние мира напрямую (правило «UI шлёт интенты, мир решает»):
/// <see cref="QuestRuntime"/> передаёт сюда уже посчитанные ядром данные, а слой игры
/// либо применяет их к живым системам, либо складывает в <see cref="QuestRewardBank"/>.
/// </remarks>
public interface IQuestRewardSink
{
    /// <summary>Применяет данные награды/последствий.</summary>
    /// <param name="reward">Данные из <see cref="QuestResult.Reward"/>.</param>
    void Apply(QuestRewardApplication reward);
}

/// <summary>
/// Банк наград заданий: копит применённые интенты (кредиты, предметы, репутация, розыск),
/// пока мир не готов их принять, и умеет отдать накопленные кредиты одним вызовом.
/// </summary>
/// <remarks>
/// <para>
/// Нужен там, где живой мир ещё не подключён: предрейсовый хаб, доковый оверлей, пауза.
/// Кредиты можно забрать в стартовый баланс рейса (<see cref="TakeCredits"/>), предметы и
/// репутация остаются как явные интенты до появления инвентарного/репутационного моста.
/// </para>
/// <para>
/// Банк не зависит от движка и детерминирован: порядок применения и суммы — из ядра.
/// </para>
/// </remarks>
public sealed class QuestRewardBank : IQuestRewardSink
{
    private readonly List<QuestItemStack> _items = new();
    private readonly List<QuestReputationDelta> _reputation = new();
    private readonly List<string> _flags = new();
    private readonly List<string> _unlocks = new();
    private readonly List<string> _headlines = new();
    private readonly List<string> _diary = new();

    /// <summary>Накопленные кредиты (может быть отрицательным — штрафы заданий).</summary>
    public int Credits { get; private set; }

    /// <summary>Накопленные предметы-интенты (слияние по id).</summary>
    public IReadOnlyList<QuestItemStack> Items => _items;

    /// <summary>Накопленные изменения репутации.</summary>
    public IReadOnlyList<QuestReputationDelta> Reputation => _reputation;

    /// <summary>Накопленное изменение отношения NPC.</summary>
    public int RelationDelta { get; private set; }

    /// <summary>Накопленное изменение розыска.</summary>
    public int WantedDelta { get; private set; }

    /// <summary>Накопленное изменение религиозной шкалы.</summary>
    public int ReligionDelta { get; private set; }

    /// <summary>Флаги мира/игрока из последствий.</summary>
    public IReadOnlyList<string> Flags => _flags;

    /// <summary>Разблокировки/рецепты/метки.</summary>
    public IReadOnlyList<string> Unlocks => _unlocks;

    /// <summary>Заголовки для СМИ (интенты).</summary>
    public IReadOnlyList<string> Headlines => _headlines;

    /// <summary>Записи дневника (интенты).</summary>
    public IReadOnlyList<string> DiaryEntries => _diary;

    /// <summary>Последний полученный подарок.</summary>
    public string GiftId { get; private set; } = string.Empty;

    /// <summary>Последнее полученное достижение.</summary>
    public string AchievementId { get; private set; } = string.Empty;

    /// <summary>Последний полученный титул.</summary>
    public string Title { get; private set; } = string.Empty;

    /// <summary>Счётчик применённых наград (для UI-ревизий).</summary>
    public int Revision { get; private set; }

    /// <summary>Банк пуст: ни кредитов, ни предметов, ни репутации.</summary>
    public bool IsEmpty => Credits == 0 && _items.Count == 0 && _reputation.Count == 0
        && RelationDelta == 0 && WantedDelta == 0 && ReligionDelta == 0
        && _flags.Count == 0 && _unlocks.Count == 0;

    /// <summary>Событие изменения банка.</summary>
    public event Action? Changed;

    /// <inheritdoc />
    public void Apply(QuestRewardApplication reward)
    {
        ArgumentNullException.ThrowIfNull(reward);
        Credits += reward.Credits;
        RelationDelta += reward.RelationDelta;
        WantedDelta += reward.WantedDelta;
        ReligionDelta += reward.ReligionDelta;
        if (!string.IsNullOrEmpty(reward.GiftId))
        {
            GiftId = reward.GiftId;
        }

        if (!string.IsNullOrEmpty(reward.AchievementId))
        {
            AchievementId = reward.AchievementId;
        }

        if (!string.IsNullOrEmpty(reward.Title))
        {
            Title = reward.Title;
        }

        for (int i = 0; i < reward.Items.Count; i++)
        {
            QuestItemStack stack = reward.Items[i];
            if (stack is null || string.IsNullOrEmpty(stack.ItemId))
            {
                continue;
            }

            AddItem(stack.ItemId, stack.Quantity);
        }

        for (int i = 0; i < reward.Reputation.Count; i++)
        {
            QuestReputationDelta delta = reward.Reputation[i];
            if (delta is null || delta.Amount == 0)
            {
                continue;
            }

            _reputation.Add(delta.Clone());
        }

        AddUnique(_flags, reward.Flags);
        if (!string.IsNullOrEmpty(reward.UnlockId))
        {
            AddUnique(_unlocks, new[] { reward.UnlockId });
        }

        if (!string.IsNullOrEmpty(reward.MediaHeadline))
        {
            AddUnique(_headlines, new[] { reward.MediaHeadline });
        }

        if (!string.IsNullOrEmpty(reward.DiaryEntry))
        {
            AddUnique(_diary, new[] { reward.DiaryEntry });
        }

        Revision++;
        Changed?.Invoke();
    }

    /// <summary>
    /// Забирает накопленные кредиты (например, в стартовый баланс рейса) и обнуляет их.
    /// Отрицательный остаток (штрафы) тоже забирается.
    /// </summary>
    /// <returns>Сумма кредитов до обнуления.</returns>
    public int TakeCredits()
    {
        int credits = Credits;
        Credits = 0;
        if (credits != 0)
        {
            Revision++;
            Changed?.Invoke();
        }

        return credits;
    }

    /// <summary>Полностью очищает банк (новая игра/выход в меню).</summary>
    public void Clear()
    {
        bool changed = !IsEmpty || GiftId.Length > 0 || AchievementId.Length > 0 || Title.Length > 0;
        Credits = 0;
        _items.Clear();
        _reputation.Clear();
        _flags.Clear();
        _unlocks.Clear();
        _headlines.Clear();
        _diary.Clear();
        RelationDelta = 0;
        WantedDelta = 0;
        ReligionDelta = 0;
        GiftId = string.Empty;
        AchievementId = string.Empty;
        Title = string.Empty;
        if (changed)
        {
            Revision++;
            Changed?.Invoke();
        }
    }

    /// <summary>Короткая строка банка для HUD (пустая, если банк пуст).</summary>
    public string BuildSummary()
    {
        if (IsEmpty)
        {
            return string.Empty;
        }

        var parts = new List<string>(4);
        if (Credits != 0)
        {
            parts.Add((Credits > 0 ? "+" : string.Empty) + Credits.ToString(CultureInfo.InvariantCulture) + " кр");
        }

        if (_items.Count > 0)
        {
            parts.Add("предметов " + _items.Count.ToString(CultureInfo.InvariantCulture));
        }

        if (_reputation.Count > 0)
        {
            int sum = 0;
            for (int i = 0; i < _reputation.Count; i++)
            {
                sum += _reputation[i].Amount;
            }

            parts.Add("репутация " + (sum > 0 ? "+" : string.Empty) + sum.ToString(CultureInfo.InvariantCulture));
        }

        if (WantedDelta != 0)
        {
            parts.Add("розыск " + (WantedDelta > 0 ? "+" : string.Empty) + WantedDelta.ToString(CultureInfo.InvariantCulture));
        }

        return "БАНК НАГРАД: " + string.Join(" · ", parts);
    }

    private void AddItem(string itemId, int quantity)
    {
        for (int i = 0; i < _items.Count; i++)
        {
            if (string.Equals(_items[i].ItemId, itemId, StringComparison.Ordinal))
            {
                _items[i].Quantity = QuestMath.Clamp(_items[i].Quantity + quantity, 1, 100000);
                return;
            }
        }

        _items.Add(new QuestItemStack { ItemId = itemId, Quantity = QuestMath.Clamp(quantity, 1, 100000) });
    }

    private static void AddUnique(List<string> target, IReadOnlyList<string> values)
    {
        if (values is null)
        {
            return;
        }

        for (int i = 0; i < values.Count; i++)
        {
            string value = values[i];
            if (!string.IsNullOrEmpty(value) && !target.Contains(value))
            {
                target.Add(value);
            }
        }
    }
}