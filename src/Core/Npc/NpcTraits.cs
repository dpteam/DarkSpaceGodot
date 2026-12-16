using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Npc;

/// <summary>
/// Набор черт характера NPC (10 шкал 0…100) с производными оценками личности.
/// </summary>
/// <remarks>
/// Класс сериализуется в JSON через <see cref="Values"/>: значение вне диапазона 0…100
/// клампится, недостающие элементы заполняются нейтральными 50. Производные оценки —
/// арифметика над шкалами, без ГПСЧ и культуры.
/// </remarks>
public sealed class NpcTraits
{
    /// <summary>Число шкал характера.</summary>
    public const int Count = 10;

    /// <summary>Нейтральное значение шкалы.</summary>
    public const int NeutralValue = 50;

    private readonly int[] _values = new int[Count];

    /// <summary>Создаёт нейтральный набор черт (все шкалы 50) — удобно для десериализации.</summary>
    public NpcTraits()
    {
        for (int i = 0; i < _values.Length; i++)
        {
            _values[i] = NeutralValue;
        }
    }

    /// <summary>Создаёт набор черт из массива/списка значений (лишние отбрасываются, недостающие — 50).</summary>
    /// <param name="values">Значения шкал в порядке <see cref="NpcTrait"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="values"/> равен <see langword="null"/>.</exception>
    public NpcTraits(IReadOnlyList<int> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        for (int i = 0; i < _values.Length; i++)
        {
            _values[i] = i < values.Count ? Math.Clamp(values[i], 0, 100) : NeutralValue;
        }
    }

    /// <summary>Значения шкал (копия). Присвоение клампит диапазон 0…100 и выравнивает длину.</summary>
    public int[] Values
    {
        get => (int[])_values.Clone();
        set
        {
            if (value is null)
            {
                for (int i = 0; i < _values.Length; i++)
                {
                    _values[i] = NeutralValue;
                }

                return;
            }

            for (int i = 0; i < _values.Length; i++)
            {
                _values[i] = i < value.Length ? Math.Clamp(value[i], 0, 100) : NeutralValue;
            }
        }
    }

    /// <summary>Возвращает или задаёт значение шкалы.</summary>
    /// <param name="trait">Черта характера.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если черта неизвестна.</exception>
    public int this[NpcTrait trait]
    {
        get => Get(trait);
        set => Set(trait, value);
    }

    /// <summary>Возвращает значение шкалы.</summary>
    /// <param name="trait">Черта характера.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если черта неизвестна.</exception>
    public int Get(NpcTrait trait) => _values[Validate(trait)];

    /// <summary>Задаёт значение шкалы с клэмпом 0…100.</summary>
    /// <param name="trait">Черта характера.</param>
    /// <param name="value">Значение.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если черта неизвестна.</exception>
    public void Set(NpcTrait trait, int value) => _values[Validate(trait)] = Math.Clamp(value, 0, 100);

    /// <summary>Возвращает копию набора.</summary>
    public NpcTraits Clone() => new(_values);

    /// <summary>Приводит все шкалы к диапазону 0…100.</summary>
    public void Normalize()
    {
        for (int i = 0; i < _values.Length; i++)
        {
            _values[i] = Math.Clamp(_values[i], 0, 100);
        }
    }

    /// <summary>Самая выраженная черта (при равенстве — первая по порядку перечисления).</summary>
    public NpcTrait Dominant => FindExtreme(highest: true, skip: null);

    /// <summary>Вторая по выраженности черта.</summary>
    public NpcTrait Secondary => FindExtreme(highest: true, skip: Dominant);

    /// <summary>Самая слабая черта.</summary>
    public NpcTrait Weakest => FindExtreme(highest: false, skip: null);

    /// <summary>Волатильность: агрессия + любопытство + отсутствие дисциплины / 3.</summary>
    public int Volatility => (Get(NpcTrait.Aggression) + Get(NpcTrait.Curiosity) + (100 - Get(NpcTrait.Discipline))) / 3;

    /// <summary>Общительность: юмор + любопытство + открытость + лояльность / 4.</summary>
    public int Sociability =>
        (Get(NpcTrait.Humor) + Get(NpcTrait.Curiosity) + (100 - Get(NpcTrait.Xenophobia)) + Get(NpcTrait.Loyalty)) / 4;

    /// <summary>Набожность: вера + дисциплина + лояльность / 3.</summary>
    public int Devotion => (Get(NpcTrait.Piety) + Get(NpcTrait.Discipline) + Get(NpcTrait.Loyalty)) / 3;

    /// <summary>Прагматизм: жадность + отсутствие веры + дисциплина / 3.</summary>
    public int Pragmatism => (Get(NpcTrait.Greed) + (100 - Get(NpcTrait.Piety)) + Get(NpcTrait.Discipline)) / 3;

    /// <summary>Смелость: агрессия + амбиции + отсутствие осторожности / 3.</summary>
    public int Boldness => (Get(NpcTrait.Aggression) + Get(NpcTrait.Ambition) + (100 - Get(NpcTrait.Caution))) / 3;

    /// <summary>Возвращает короткое описание трёх ведущих черт для биографии/UI.</summary>
    public string Describe()
    {
        NpcTrait first = Dominant;
        NpcTrait second = Secondary;
        NpcTrait third = FindExtreme(highest: true, skip: second, skip2: first);
        return string.Create(
            System.Globalization.CultureInfo.InvariantCulture,
            $"{DescribeTrait(first)}, {DescribeTrait(second)}, {DescribeTrait(third)}");
    }

    /// <summary>Возвращает прилагательное для черты.</summary>
    /// <param name="trait">Черта характера.</param>
    public static string DescribeTrait(NpcTrait trait) => trait switch
    {
        NpcTrait.Aggression => "вспыльчивый",
        NpcTrait.Curiosity => "любопытный",
        NpcTrait.Greed => "жадный",
        NpcTrait.Piety => "набожный",
        NpcTrait.Discipline => "дисциплинированный",
        NpcTrait.Humor => "язвительный",
        NpcTrait.Loyalty => "верный",
        NpcTrait.Caution => "осторожный",
        NpcTrait.Xenophobia => "недоверчивый к чужим",
        NpcTrait.Ambition => "амбициозный",
        _ => "обычный",
    };

    private NpcTrait FindExtreme(bool highest, NpcTrait? skip, NpcTrait? skip2 = null)
    {
        int bestIndex = -1;
        int bestValue = 0;
        for (int i = 0; i < _values.Length; i++)
        {
            var trait = (NpcTrait)i;
            if (skip.HasValue && skip.Value == trait)
            {
                continue;
            }

            if (skip2.HasValue && skip2.Value == trait)
            {
                continue;
            }

            int value = _values[i];
            if (bestIndex < 0 || (highest ? value > bestValue : value < bestValue))
            {
                bestIndex = i;
                bestValue = value;
            }
        }

        return bestIndex < 0 ? NpcTrait.Aggression : (NpcTrait)bestIndex;
    }

    private static int Validate(NpcTrait trait)
    {
        int index = (int)trait;
        if (index < 0 || index >= Count)
        {
            throw new ArgumentOutOfRangeException(nameof(trait), trait, "Неизвестная черта характера.");
        }

        return index;
    }
}
