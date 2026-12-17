using System;
using System.Collections.Generic;
using System.IO;

namespace DarkSpace.Core.Professions;

/// <summary>
/// Рантайм-состояние профессии: выбор, опыт, уровни навыков и сбросы.
/// </summary>
/// <remarks>
/// <para>
/// Класс не зависит от игрового движка, сети и системных часов: игровое время передаётся явно.
/// Уровень профессии вычисляется из опыта, а не хранится отдельно, поэтому сейв нельзя
/// «подкрутить» несогласованными полями.
/// </para>
/// <para>
/// Песочница отключает начисление опыта через <see cref="ProfessionProgression.IsProgressionEnabled"/>.
/// Смена и сброс профессии обнуляют опыт и навыки, но сохраняют счётчики для аналитики.
/// </para>
/// </remarks>
public sealed class ProfessionState
{
    private const int MaxGameSecond = 1_000_000_000;
    private const int MaxCounters = 1_000_000;

    private readonly Dictionary<ProfessionSkillKind, long> _skillExperience = [];

    private ProfessionState()
    {
    }

    /// <summary>Выбранная профессия; <see langword="null"/> — профессия ещё не выбрана.</summary>
    public ProfessionKind? Profession { get; private set; }

    /// <summary>Накопленный опыт профессии.</summary>
    public long Experience { get; private set; }

    /// <summary>Уровень профессии 1..20 (1, если профессия не выбрана).</summary>
    public int Level => ProfessionProgression.LevelFromExperience(Experience);

    /// <summary>Игровая секунда выбора текущей профессии.</summary>
    public int SelectedAtSecond { get; private set; }

    /// <summary>Сколько раз прогрессия сбрасывалась.</summary>
    public int Resets { get; private set; }

    /// <summary>Сколько раз игрок менял профессию.</summary>
    public int ProfessionChanges { get; private set; }

    /// <summary>Выбрана ли профессия.</summary>
    public bool HasProfession => Profession.HasValue;

    /// <summary>Определение выбранной профессии или <see langword="null"/>.</summary>
    public ProfessionDefinition? Definition => Profession is { } kind ? ProfessionCatalog.Get(kind) : null;

    /// <summary>Создаёт пустое состояние без выбранной профессии.</summary>
    public static ProfessionState CreateEmpty() => new();

    /// <summary>Создаёт состояние с выбранной профессией и нулевым опытом.</summary>
    /// <param name="kind">Профессия.</param>
    /// <param name="gameSecond">Игровая секунда выбора.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если профессия отсутствует в каталоге.</exception>
    public static ProfessionState Create(ProfessionKind kind, int gameSecond = 0)
    {
        ProfessionState state = new();
        state.SelectInternal(kind, gameSecond);
        return state;
    }

    /// <summary>Пытается выбрать профессию, не бросая исключений.</summary>
    /// <param name="kind">Профессия.</param>
    /// <param name="gameSecond">Игровая секунда выбора.</param>
    /// <param name="error">Код ошибки.</param>
    public bool TrySelect(ProfessionKind kind, int gameSecond, out ProfessionErrorCode error)
    {
        if (!ProfessionCatalog.Contains(kind))
        {
            error = ProfessionErrorCode.UnknownProfession;
            return false;
        }

        SelectInternal(kind, gameSecond);
        error = ProfessionErrorCode.None;
        return true;
    }

    /// <summary>Меняет профессию, сбрасывая опыт и навыки.</summary>
    /// <param name="kind">Новая профессия.</param>
    /// <param name="gameSecond">Игровая секунда смены.</param>
    /// <param name="error">Код ошибки.</param>
    /// <returns><see langword="true"/>, если профессия установлена.</returns>
    public bool SwitchProfession(ProfessionKind kind, int gameSecond, out ProfessionErrorCode error)
    {
        if (!ProfessionCatalog.Contains(kind))
        {
            error = ProfessionErrorCode.UnknownProfession;
            return false;
        }

        if (Profession == kind)
        {
            error = ProfessionErrorCode.None;
            return true;
        }

        bool hadProfession = Profession.HasValue;
        SelectInternal(kind, gameSecond);
        if (hadProfession)
        {
            ProfessionChanges = ClampCounter(ProfessionChanges + 1);
        }

        error = ProfessionErrorCode.None;
        return true;
    }

    /// <summary>Возвращает опыт навыка (0, если навык не входит в профессию).</summary>
    /// <param name="skill">Навык.</param>
    public long GetSkillExperience(ProfessionSkillKind skill)
        => _skillExperience.TryGetValue(skill, out long value) ? value : 0;

    /// <summary>Возвращает текущий уровень навыка с учётом стартового уровня профессии.</summary>
    /// <param name="skill">Навык.</param>
    public int GetSkillLevel(ProfessionSkillKind skill)
    {
        if (Definition is not { } definition)
        {
            return 0;
        }

        int starting = definition.GetStartingSkillLevel(skill);
        if (starting <= 0)
        {
            return 0;
        }

        return ProfessionProgression.SkillLevelFromExperience(starting, GetSkillExperience(skill));
    }

    /// <summary>Открытые на текущем уровне перки в порядке каталога.</summary>
    public IReadOnlyList<string> UnlockedPerks
    {
        get
        {
            if (Definition is not { } definition)
            {
                return Array.Empty<string>();
            }

            var result = new List<string>();
            int level = Level;
            for (int i = 0; i < definition.Perks.Count; i++)
            {
                if (definition.Perks[i].RequiredLevel <= level)
                {
                    result.Add(definition.Perks[i].Id);
                }
            }

            return result;
        }
    }

    /// <summary>Начисляет опыт профессии с учётом сложности и режима.</summary>
    /// <param name="rawAmount">Сырой опыт (больше нуля).</param>
    /// <param name="context">Сложность и режим игры.</param>
    /// <param name="result">Результат начисления.</param>
    /// <returns><see langword="true"/>, если опыт принят (в песочнице добавляется ноль).</returns>
    public bool TryAddExperience(long rawAmount, ProfessionContext context, out ProfessionExperienceResult result)
    {
        if (rawAmount <= 0 || Definition is not { } definition)
        {
            result = Rejected(rawAmount);
            return false;
        }

        long cap = ProfessionProgression.TotalExperienceForLevel(ProfessionCatalog.MaxLevel);
        int oldLevel = Level;
        double multiplier = ProfessionProgression.ExperienceMultiplier(definition, context);
        long added = ProfessionProgression.ScaleExperience(rawAmount, multiplier);
        long remaining = Math.Max(0, cap - Experience);
        long actualAdded = Math.Min(added, remaining);
        Experience += actualAdded;
        int newLevel = Level;
        var unlocked = new List<string>();
        if (newLevel > oldLevel)
        {
            for (int i = 0; i < definition.Perks.Count; i++)
            {
                ProfessionPerk perk = definition.Perks[i];
                if (perk.RequiredLevel > oldLevel && perk.RequiredLevel <= newLevel)
                {
                    unlocked.Add(perk.Id);
                }
            }
        }

        result = new ProfessionExperienceResult(
            true,
            actualAdded,
            oldLevel,
            newLevel,
            Experience,
            unlocked,
            Experience >= cap);
        return true;
    }

    /// <summary>Начисляет опыт профессии с эталонным контекстом.</summary>
    /// <param name="rawAmount">Сырой опыт.</param>
    /// <param name="result">Результат начисления.</param>
    public bool TryAddExperience(long rawAmount, out ProfessionExperienceResult result)
        => TryAddExperience(rawAmount, ProfessionContext.Default, out result);

    /// <summary>Начисляет опыт отдельного навыка профессии.</summary>
    /// <param name="skill">Навык.</param>
    /// <param name="rawAmount">Сырой опыт (больше нуля).</param>
    /// <param name="context">Сложность и режим игры.</param>
    /// <param name="levelsGained">Сколько уровней навыка прибавилось.</param>
    /// <returns><see langword="true"/>, если опыт принят.</returns>
    public bool TryAddSkillExperience(
        ProfessionSkillKind skill,
        long rawAmount,
        ProfessionContext context,
        out int levelsGained)
    {
        levelsGained = 0;
        if (rawAmount <= 0 || Definition is not { } definition || !_skillExperience.ContainsKey(skill))
        {
            return false;
        }

        int oldLevel = GetSkillLevel(skill);
        double multiplier = ProfessionProgression.ExperienceMultiplier(definition, context);
        long added = ProfessionProgression.ScaleExperience(rawAmount, multiplier);
        long current = _skillExperience[skill];
        long maxExperience = (long)(ProfessionCatalog.MaxSkillLevel - definition.GetStartingSkillLevel(skill))
            * ProfessionProgression.SkillExperiencePerLevel;
        long next = Math.Clamp(current + added, 0, Math.Max(0, maxExperience));
        _skillExperience[skill] = next;
        levelsGained = Math.Max(0, GetSkillLevel(skill) - oldLevel);
        return true;
    }

    /// <summary>Сбрасывает опыт и навыки текущей профессии.</summary>
    /// <param name="reason">Причина сброса (сохраняется только счётчиком).</param>
    /// <returns><see langword="true"/>, если профессия выбрана и сброс выполнен.</returns>
    public bool Reset(ProfessionResetReason reason)
    {
        if (Definition is not { } definition)
        {
            return false;
        }

        Experience = 0;
        _skillExperience.Clear();
        for (int i = 0; i < definition.Skills.Count; i++)
        {
            _skillExperience[definition.Skills[i].Skill] = 0;
        }

        Resets = ClampCounter(Resets + 1);
        _ = reason; // Причина нужна вызывающему для журнала; счётчик общий по требованиям Phase 0.
        return true;
    }

    /// <summary>Формирует DTO сохранения (списки отсортированы по строке).</summary>
    public ProfessionSaveState ToSaveState()
    {
        var skills = new List<ProfessionSkillSave>();
        foreach (KeyValuePair<ProfessionSkillKind, long> pair in _skillExperience)
        {
            skills.Add(new ProfessionSkillSave
            {
                Skill = pair.Key,
                Experience = Math.Max(0, pair.Value),
            });
        }

        skills.Sort(static (left, right) => string.CompareOrdinal(left.Skill.ToString(), right.Skill.ToString()));

        return new ProfessionSaveState
        {
            SchemaVersion = ProfessionJson.CurrentSchemaVersion,
            Profession = Profession,
            Experience = Math.Max(0, Experience),
            SelectedAtSecond = Math.Clamp(SelectedAtSecond, 0, MaxGameSecond),
            Resets = Math.Clamp(Resets, 0, MaxCounters),
            ProfessionChanges = Math.Clamp(ProfessionChanges, 0, MaxCounters),
            Skills = skills,
        };
    }

    /// <summary>Восстанавливает состояние из DTO сохранения со строгой проверкой.</summary>
    /// <param name="save">DTO сохранения.</param>
    /// <exception cref="ArgumentNullException">DTO равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Данные противоречивы или повреждены.</exception>
    public static ProfessionState FromSaveState(ProfessionSaveState save)
    {
        ArgumentNullException.ThrowIfNull(save);
        if (save.SchemaVersion != ProfessionJson.CurrentSchemaVersion)
        {
            throw new InvalidDataException(
                $"Неподдерживаемая версия схемы профессии: {save.SchemaVersion}.");
        }

        ProfessionState state = new();
        if (save.Profession is not { } kind)
        {
            return state;
        }

        if (!ProfessionCatalog.Contains(kind))
        {
            throw new InvalidDataException($"Неизвестная профессия: {kind}.");
        }

        state.Profession = kind;
        state.SelectedAtSecond = Math.Clamp(save.SelectedAtSecond, 0, MaxGameSecond);
        state.Resets = Math.Clamp(save.Resets, 0, MaxCounters);
        state.ProfessionChanges = Math.Clamp(save.ProfessionChanges, 0, MaxCounters);

        ProfessionDefinition definition = ProfessionCatalog.Get(kind);
        for (int i = 0; i < definition.Skills.Count; i++)
        {
            state._skillExperience[definition.Skills[i].Skill] = 0;
        }

        if (save.Skills is { } skills)
        {
            var seen = new HashSet<ProfessionSkillKind>();
            foreach (ProfessionSkillSave skill in skills)
            {
                if (!seen.Add(skill.Skill))
                {
                    throw new InvalidDataException($"Повторяющийся навык в сейве: {skill.Skill}.");
                }

                if (!state._skillExperience.ContainsKey(skill.Skill))
                {
                    throw new InvalidDataException($"Навык {skill.Skill} не входит в профессию {kind}.");
                }

                state._skillExperience[skill.Skill] = Math.Max(0, skill.Experience);
            }
        }

        long cap = ProfessionProgression.TotalExperienceForLevel(ProfessionCatalog.MaxLevel);
        state.Experience = Math.Clamp(save.Experience, 0, cap);
        return state;
    }

    private void SelectInternal(ProfessionKind kind, int gameSecond)
    {
        ProfessionDefinition definition = ProfessionCatalog.Get(kind);
        Profession = kind;
        Experience = 0;
        SelectedAtSecond = Math.Clamp(gameSecond, 0, MaxGameSecond);
        _skillExperience.Clear();
        for (int i = 0; i < definition.Skills.Count; i++)
        {
            _skillExperience[definition.Skills[i].Skill] = 0;
        }
    }

    private static int ClampCounter(int value) => Math.Clamp(value, 0, MaxCounters);

    private static ProfessionExperienceResult Rejected(long rawAmount) => new(
        false,
        Math.Max(0, rawAmount),
        1,
        1,
        0,
        Array.Empty<string>(),
        false);
}