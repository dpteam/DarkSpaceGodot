using System;
using System.IO;

namespace DarkSpace.Core.Animation;

/// <summary>
/// Определение анимации: набор именованных последовательностей и переходов между ними.
/// </summary>
/// <remarks>
/// <para>
/// Определение — неизменяемые данные (record), которые можно безопасно кешировать и передавать
/// между подсистемами. Оно не зависит от Godot и не хранит состояние: состояние живёт в
/// <see cref="AnimationDriver"/>, поэтому одно определение может обслуживать сколько угодно
/// объектов бесшовного мира (дверей, лифтов, шлюзов, орудий).
/// </para>
/// <para>
/// Имена последовательностей сравниваются ординально (<see cref="StringComparer.Ordinal"/>):
/// это исключает культурные различия и делает поведение одинаковым на всех машинах.
/// Порядок последовательностей сохраняется, как в конфиге, — от него зависит только вывод
/// <see cref="AnimationDefinitionJson.ToJson"/>.
/// </para>
/// </remarks>
public sealed record AnimationDefinition
{
    /// <summary>Текущая версия схемы данных анимации.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Версия схемы, из которой пришло определение.</summary>
    public int SchemaVersion { get; init; } = CurrentSchemaVersion;

    /// <summary>Имя определения (для диагностики, не обязано быть уникальным).</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Последовательности в порядке объявления.</summary>
    public IReadOnlyList<AnimationSequence> Sequences { get; init; } = Array.Empty<AnimationSequence>();

    /// <summary>Пустое определение (без последовательностей).</summary>
    public static AnimationDefinition Empty => new();

    /// <summary>Ищет последовательность по имени.</summary>
    /// <param name="name">Имя последовательности.</param>
    /// <returns>Найденная последовательность или <see langword="null"/>.</returns>
    public AnimationSequence? FindSequence(string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return null;
        }

        for (int i = 0; i < Sequences.Count; i++)
        {
            if (string.Equals(Sequences[i].Name, name, StringComparison.Ordinal))
            {
                return Sequences[i];
            }
        }

        return null;
    }

    /// <summary>Возвращает последовательность по имени или падает с понятной ошибкой.</summary>
    /// <param name="name">Имя последовательности.</param>
    /// <returns>Найденная последовательность.</returns>
    /// <exception cref="InvalidDataException">Последовательности с таким именем нет.</exception>
    public AnimationSequence RequireSequence(string name)
    {
        return FindSequence(name)
            ?? throw new InvalidDataException($"Анимация «{Name}» не содержит последовательности «{name}».");
    }

    /// <summary>Проверяет определение целиком: кадры, длительности, переходы и их цели.</summary>
    /// <exception cref="InvalidDataException">Определение некорректно; сообщение указывает место ошибки.</exception>
    public void Validate()
    {
        if (SchemaVersion < 0 || SchemaVersion > CurrentSchemaVersion)
        {
            throw new InvalidDataException(
                $"Несовместимая версия схемы анимации: {SchemaVersion} (поддерживается 0..{CurrentSchemaVersion}).");
        }

        if (Sequences.Count == 0)
        {
            throw new InvalidDataException($"Анимация «{Name}» не содержит ни одной последовательности.");
        }

        // Дубликаты ищутся вручную, чтобы не зависеть от порядка обхода словаря.
        for (int i = 0; i < Sequences.Count; i++)
        {
            AnimationSequence sequence = Sequences[i];
            sequence.Validate($"Анимация «{Name}»");

            for (int j = 0; j < i; j++)
            {
                if (string.Equals(Sequences[j].Name, sequence.Name, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidDataException(
                        $"Анимация «{Name}»: повторяющееся имя последовательности «{sequence.Name}».");
                }
            }
        }

        for (int i = 0; i < Sequences.Count; i++)
        {
            AnimationSequence sequence = Sequences[i];
            for (int t = 0; t < sequence.Transitions.Count; t++)
            {
                AnimationTransition transition = sequence.Transitions[t];
                AnimationSequence target = FindSequence(transition.Target)
                    ?? throw new InvalidDataException(
                        $"Анимация «{Name}», последовательность «{sequence.Name}», переход {t}: " +
                        $"неизвестная цель «{transition.Target}».");

                if (transition.StartFrame >= target.FrameCount)
                {
                    throw new InvalidDataException(
                        $"Анимация «{Name}», последовательность «{sequence.Name}», переход {t}: " +
                        $"стартовый кадр {transition.StartFrame} вне диапазона цели «{target.Name}» " +
                        $"(0..{target.FrameCount - 1}).");
                }
            }

            // Дочерние переходы ссылаются на последовательности того же определения.
            for (int f = 0; f < sequence.Frames.Count; f++)
            {
                AnimationFrame frame = sequence.Frames[f];
                if (frame.Kind != AnimationFrameKind.ChildTransition)
                {
                    continue;
                }

                AnimationSequence child = FindSequence(frame.Target)
                    ?? throw new InvalidDataException(
                        $"Анимация «{Name}», последовательность «{sequence.Name}», кадр {f}: " +
                        $"неизвестная дочерняя последовательность «{frame.Target}».");

                if (frame.StartFrame >= child.FrameCount)
                {
                    throw new InvalidDataException(
                        $"Анимация «{Name}», последовательность «{sequence.Name}», кадр {f}: " +
                        $"стартовый кадр {frame.StartFrame} вне диапазона ребёнка «{child.Name}» " +
                        $"(0..{child.FrameCount - 1}).");
                }
            }
        }
    }
}