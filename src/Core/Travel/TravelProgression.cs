using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.UniverseMap;

namespace DarkSpace.Core.Travel;

/// <summary>Одно условие открытия следующей технологии путешествий.</summary>
/// <param name="Key">Машинный ключ условия.</param>
/// <param name="Title">Название на русском языке.</param>
/// <param name="Current">Текущее значение.</param>
/// <param name="Required">Требуемое значение.</param>
public sealed record TravelUnlockRequirement(string Key, string Title, int Current, int Required)
{
    /// <summary>Условие выполнено.</summary>
    public bool IsMet => Current >= Required;

    /// <summary>Человекочитаемая строка «название: текущее/требуемое».</summary>
    public string Text => Title + ": " + Current.ToString(CultureInfo.InvariantCulture) + "/"
        + Required.ToString(CultureInfo.InvariantCulture);
}

/// <summary>Состояние разблокировки технологий путешествий по прогрессу.</summary>
/// <param name="UnlockedTech">Максимально изученная технология.</param>
/// <param name="NextTech">Следующая технология или <see langword="null"/>, если всё изучено.</param>
/// <param name="Requirements">Условия следующего анлока (пусто на максимуме).</param>
/// <param name="Message">Готовая строка для карты/журнала.</param>
public sealed record TravelUnlockStatus(
    JumpTech UnlockedTech,
    JumpTech? NextTech,
    IReadOnlyList<TravelUnlockRequirement> Requirements,
    string Message)
{
    /// <summary>Все доступные технологии уже изучены.</summary>
    public bool IsMax => NextTech is null;

    /// <summary>Доля выполнения следующего анлока [0; 1].</summary>
    public double ProgressFraction
    {
        get
        {
            if (NextTech is null || Requirements.Count == 0)
            {
                return 1.0;
            }

            double sum = 0.0;
            for (int i = 0; i < Requirements.Count; i++)
            {
                TravelUnlockRequirement requirement = Requirements[i];
                double ratio = requirement.Required <= 0
                    ? 1.0
                    : Math.Clamp((double)requirement.Current / requirement.Required, 0.0, 1.0);
                sum += ratio;
            }

            return sum / Requirements.Count;
        }
    }
}

/// <summary>
/// Правила прогресса путешествий: пороги открытия «частичного обмана скорости света» и
/// «Взлома физики», тексты условий и запись прыжков.
/// </summary>
/// <remarks>
/// Пороги намеренно заданы в одном месте и не зависят от платформы/культуры. Любое изменение
/// порогов — это изменение баланса, а не детерминизма: формулы остаются чистыми и
/// воспроизводимыми по входному <see cref="TravelProgress"/>.
/// </remarks>
public static class TravelProgression
{
    /// <summary>Прыжков для «частичного обмана скорости света» (первый дальний рейс).</summary>
    public const int LightCheatJumps = 2;

    /// <summary>Посещённых систем для «частичного обмана скорости света».</summary>
    public const int LightCheatSystems = 2;

    /// <summary>Прыжков для «Взлома физики» (поздний анлок).</summary>
    public const int PhysicsHackJumps = 4;

    /// <summary>Посещённых систем для «Взлома физики».</summary>
    public const int PhysicsHackSystems = 5;

    /// <summary>Очков исследований для «Взлома физики».</summary>
    public const int PhysicsHackResearch = 3;

    /// <summary>Возвращает максимально изученную технологию по показателям прогресса.</summary>
    /// <param name="progress">Прогресс путешествий.</param>
    /// <returns>Изученная технология (не ниже <see cref="JumpTech.Standard"/>).</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="progress"/> равен <see langword="null"/>.</exception>
    public static JumpTech UnlockedTech(TravelProgress progress)
    {
        ArgumentNullException.ThrowIfNull(progress);
        JumpTech tech = JumpTech.Standard;
        if (progress.CompletedJumps >= LightCheatJumps && progress.SystemsVisited >= LightCheatSystems)
        {
            tech = JumpTech.PartialLightCheat;
        }

        if (tech >= JumpTech.PartialLightCheat
            && progress.CompletedJumps >= PhysicsHackJumps
            && progress.SystemsVisited >= PhysicsHackSystems
            && progress.ResearchPoints >= PhysicsHackResearch)
        {
            tech = JumpTech.PhysicsHack;
        }

        return tech;
    }

    /// <summary>Описывает изученное и следующее открытие с условиями и русским текстом.</summary>
    /// <param name="progress">Прогресс путешествий.</param>
    /// <returns>Состояние разблокировки.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="progress"/> равен <see langword="null"/>.</exception>
    public static TravelUnlockStatus Evaluate(TravelProgress progress)
    {
        ArgumentNullException.ThrowIfNull(progress);
        JumpTech unlocked = UnlockedTech(progress);
        JumpTech? next = unlocked switch
        {
            JumpTech.Standard => JumpTech.PartialLightCheat,
            JumpTech.PartialLightCheat => JumpTech.PhysicsHack,
            _ => null,
        };

        if (next is null)
        {
            return new TravelUnlockStatus(
                unlocked,
                null,
                Array.Empty<TravelUnlockRequirement>(),
                "изучено всё: «" + UniverseRouteRules.DescribeTech(unlocked) + "» · предел скорости света снят");
        }

        var requirements = new List<TravelUnlockRequirement>(3);
        if (next == JumpTech.PartialLightCheat)
        {
            requirements.Add(new TravelUnlockRequirement("jumps", "прыжки", progress.CompletedJumps, LightCheatJumps));
            requirements.Add(new TravelUnlockRequirement("systems", "системы", progress.SystemsVisited, LightCheatSystems));
        }
        else
        {
            requirements.Add(new TravelUnlockRequirement("jumps", "прыжки", progress.CompletedJumps, PhysicsHackJumps));
            requirements.Add(new TravelUnlockRequirement("systems", "системы", progress.SystemsVisited, PhysicsHackSystems));
            requirements.Add(new TravelUnlockRequirement("research", "исследования", progress.ResearchPoints, PhysicsHackResearch));
        }

        string message = "дальше: " + UniverseRouteRules.DescribeTech(next.Value) + " · ";
        for (int i = 0; i < requirements.Count; i++)
        {
            if (i > 0)
            {
                message += " · ";
            }

            message += requirements[i].Text;
        }

        return new TravelUnlockStatus(unlocked, next, requirements, message);
    }

    /// <summary>Проверяет, можно ли выбрать технологию (она уже изучена).</summary>
    /// <param name="progress">Прогресс путешествий.</param>
    /// <param name="tech">Желаемая технология.</param>
    /// <returns><see langword="true"/>, если технология доступна.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="progress"/> равен <see langword="null"/>.</exception>
    public static bool CanSelect(TravelProgress progress, JumpTech tech)
    {
        ArgumentNullException.ThrowIfNull(progress);
        return Enum.IsDefined(typeof(JumpTech), tech) && (int)tech <= (int)UnlockedTech(progress);
    }

    /// <summary>Выбирает технологию, если она изучена; иначе возвращает прогресс без изменений.</summary>
    /// <param name="progress">Прогресс путешествий.</param>
    /// <param name="tech">Желаемая технология.</param>
    /// <returns>Прогресс с выбранной технологией или исходный.</returns>
    public static TravelProgress Select(TravelProgress progress, JumpTech tech)
        => CanSelect(progress, tech) ? progress with { Tech = tech } : progress;

    /// <summary>Записывает завершённый прыжок и возвращает обновлённый прогресс.</summary>
    /// <param name="progress">Текущий прогресс.</param>
    /// <param name="jumps">Число прыжков.</param>
    /// <param name="distanceLy">Дистанция, св. лет.</param>
    /// <param name="newSystems">Сколько новых систем посещено.</param>
    /// <param name="researchPoints">Сколько очков исследований получено.</param>
    /// <returns>Обновлённый прогресс.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="progress"/> равен <see langword="null"/>.</exception>
    public static TravelProgress RecordJump(
        TravelProgress progress,
        int jumps,
        double distanceLy,
        int newSystems = 0,
        int researchPoints = 0)
    {
        ArgumentNullException.ThrowIfNull(progress);
        return progress.RecordJump(jumps, distanceLy, newSystems, researchPoints);
    }
}