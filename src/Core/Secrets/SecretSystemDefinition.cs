using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Secrets;

/// <summary>
/// Полное описание секретной системы: адрес в иерархии, тела, лут, награды, события, миссии,
/// связи с миром и правила разрушения/терраформирования.
/// </summary>
/// <remarks>
/// <para>
/// Определение — неизменяемые данные каталога <see cref="SecretSystemCatalog"/>. Оно не знает
/// о состоянии игрока и о мировом сиде: координаты вычисляются лениво методом
/// <see cref="Location"/> из слота секрета, поэтому один каталог обслуживает любые миры.
/// </para>
/// <para>
/// Порядок списков стабилен и влияет на детерминированный лут: вставлять элементы в середину
/// можно только с увеличением <see cref="SecretSystemSeeds.ContentVersion"/>.
/// </para>
/// </remarks>
public sealed record SecretSystemDefinition
{
    /// <summary>Максимальное число тел в системе.</summary>
    public const int MaxBodies = 16;

    /// <summary>Максимальное число позиций лута.</summary>
    public const int MaxLoot = 16;

    /// <summary>Максимальное число наград.</summary>
    public const int MaxRewards = 16;

    /// <summary>Максимальное число событий.</summary>
    public const int MaxEvents = 8;

    /// <summary>Максимальное число миссий.</summary>
    public const int MaxMissions = 8;

    /// <summary>Максимальное число связей с миром.</summary>
    public const int MaxTies = 8;

    /// <summary>Максимальное число достижений.</summary>
    public const int MaxAchievements = 8;

    /// <summary>Стабильный машиночитаемый идентификатор (<c>solar-system</c>).</summary>
    public required string Id { get; init; }

    /// <summary>Вид секретной системы.</summary>
    public required SecretSystemKind Kind { get; init; }

    /// <summary>Название системы на русском.</summary>
    public required string Title { get; init; }

    /// <summary>Подзаголовок для карты и журнала.</summary>
    public required string Subtitle { get; init; }

    /// <summary>Имя звезды системы.</summary>
    public required string StarName { get; init; }

    /// <summary>Спектральный класс звезды.</summary>
    public SpectralClass StarClass { get; init; } = SpectralClass.G;

    /// <summary>Слот секрета в резервном диапазоне систем, 0..63.</summary>
    public required int SecretSlot { get; init; }

    /// <summary>Какие каналы не видят систему.</summary>
    public SecretConcealment Concealment { get; init; } = SecretConcealment.All;

    /// <summary>Правило входа.</summary>
    public required SecretAccessRule Access { get; init; }

    /// <summary>Уровень опасности системы 0..5.</summary>
    public int DangerLevel { get; init; }

    /// <summary>Заготовка: система описана, но контент будет расширен на следующих фазах.</summary>
    public bool IsPlaceholder { get; init; }

    /// <summary>Лорное описание системы.</summary>
    public required string LoreText { get; init; }

    /// <summary>Как система проявляется: слух, сигнал, странность в данных.</summary>
    public required string ApproachHint { get; init; }

    /// <summary>Тела системы (звезда, планеты, храмы, сады, стражи).</summary>
    public required IReadOnlyList<SecretBodyDefinition> Bodies { get; init; }

    /// <summary>Уникальный лут системы.</summary>
    public required IReadOnlyList<SecretLootDefinition> Loot { get; init; }

    /// <summary>Награды системы и достижения.</summary>
    public required IReadOnlyList<SecretRewardDefinition> Rewards { get; init; }

    /// <summary>Особые события системы.</summary>
    public required IReadOnlyList<SecretEventDefinition> Events { get; init; }

    /// <summary>Миссии системы.</summary>
    public required IReadOnlyList<SecretMissionDefinition> Missions { get; init; }

    /// <summary>Связи с Храмом, «Тихим грузом», сектантами, переводчиками и законом.</summary>
    public required IReadOnlyList<SecretTieDefinition> Ties { get; init; }

    /// <summary>Достижения системы.</summary>
    public required IReadOnlyList<SecretAchievementDefinition> Achievements { get; init; }

    /// <summary>Последствия разрушения тел.</summary>
    public required IReadOnlyList<SecretConsequenceRule> DestructionConsequences { get; init; }

    /// <summary>Последствия терраформинга тел.</summary>
    public required IReadOnlyList<SecretConsequenceRule> TerraformConsequences { get; init; }

    /// <summary>Вычисляет адрес системы в иерархии мира по мировому сиду.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    public SecretSystemLocation Location(ulong worldSeed)
        => SecretSystemLocation.Resolve(SecretSystemSeeds.Root(worldSeed), SecretSlot);

    /// <summary>Находит тело по индексу.</summary>
    /// <param name="index">Индекс тела.</param>
    /// <returns>Тело или <see langword="null"/>.</returns>
    public SecretBodyDefinition? Body(int index)
    {
        IReadOnlyList<SecretBodyDefinition> bodies = Bodies;
        for (int i = 0; i < bodies.Count; i++)
        {
            if (bodies[i].Index == index)
            {
                return bodies[i];
            }
        }

        return null;
    }

    /// <summary>Находит тело по идентификатору.</summary>
    /// <param name="bodyId">Идентификатор тела.</param>
    /// <returns>Тело или <see langword="null"/>.</returns>
    public SecretBodyDefinition? BodyById(string? bodyId)
    {
        if (string.IsNullOrWhiteSpace(bodyId))
        {
            return null;
        }

        IReadOnlyList<SecretBodyDefinition> bodies = Bodies;
        for (int i = 0; i < bodies.Count; i++)
        {
            if (string.Equals(bodies[i].Id, bodyId, StringComparison.Ordinal))
            {
                return bodies[i];
            }
        }

        return null;
    }

    /// <summary>Находит находку по идентификатору.</summary>
    /// <param name="lootId">Идентификатор находки.</param>
    /// <returns>Находка или <see langword="null"/>.</returns>
    public SecretLootDefinition? LootById(string? lootId)
    {
        if (string.IsNullOrWhiteSpace(lootId))
        {
            return null;
        }

        IReadOnlyList<SecretLootDefinition> loot = Loot;
        for (int i = 0; i < loot.Count; i++)
        {
            if (string.Equals(loot[i].Id, lootId, StringComparison.Ordinal))
            {
                return loot[i];
            }
        }

        return null;
    }

    /// <summary>Находит событие по идентификатору.</summary>
    /// <param name="eventId">Идентификатор события.</param>
    /// <returns>Событие или <see langword="null"/>.</returns>
    public SecretEventDefinition? EventById(string? eventId)
    {
        if (string.IsNullOrWhiteSpace(eventId))
        {
            return null;
        }

        IReadOnlyList<SecretEventDefinition> events = Events;
        for (int i = 0; i < events.Count; i++)
        {
            if (string.Equals(events[i].Id, eventId, StringComparison.Ordinal))
            {
                return events[i];
            }
        }

        return null;
    }

    /// <summary>Находит достижение по идентификатору.</summary>
    /// <param name="achievementId">Идентификатор достижения.</param>
    /// <returns>Достижение или <see langword="null"/>.</returns>
    public SecretAchievementDefinition? AchievementById(string? achievementId)
    {
        if (string.IsNullOrWhiteSpace(achievementId))
        {
            return null;
        }

        IReadOnlyList<SecretAchievementDefinition> achievements = Achievements;
        for (int i = 0; i < achievements.Count; i++)
        {
            if (string.Equals(achievements[i].Id, achievementId, StringComparison.Ordinal))
            {
                return achievements[i];
            }
        }

        return null;
    }

    /// <summary>Проверяет инварианты описания и все вложенные списки.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Если слот, опасность или размеры списков вне диапазона.</exception>
    /// <exception cref="ArgumentException">Если строки пусты, идентификаторы дублируются или ссылки битые.</exception>
    public void Validate()
    {
        RequireText(Id, nameof(Id), 64);
        RequireText(Title, nameof(Title), 64);
        RequireText(Subtitle, nameof(Subtitle), 64);
        RequireText(StarName, nameof(StarName), 64);
        RequireText(LoreText, nameof(LoreText), 600);
        RequireText(ApproachHint, nameof(ApproachHint), 300);

        if (!Enum.IsDefined(Kind))
        {
            throw new ArgumentException("Неизвестный вид секретной системы.", nameof(Kind));
        }

        if (!Enum.IsDefined(StarClass))
        {
            throw new ArgumentException("Неизвестный спектральный класс звезды.", nameof(StarClass));
        }

        if (SecretSlot is < 0 or >= SecretSystemLocation.MaxSecretSlots)
        {
            throw new ArgumentOutOfRangeException(
                nameof(SecretSlot),
                SecretSlot,
                $"Слот секрета должен быть 0..{SecretSystemLocation.MaxSecretSlots - 1}.");
        }

        if (DangerLevel is < 0 or > 5)
        {
            throw new ArgumentOutOfRangeException(nameof(DangerLevel), DangerLevel, "Опасность должна быть 0..5.");
        }

        if ((Concealment & ~SecretConcealment.All) != 0)
        {
            throw new ArgumentException("Неизвестные каналы скрытости.", nameof(Concealment));
        }

        if (Access == null)
        {
            throw new ArgumentException("У секретной системы должно быть правило входа.", nameof(Access));
        }

        Access.Validate();

        RequireList(Bodies, nameof(Bodies), 1, MaxBodies);
        RequireList(Loot, nameof(Loot), 1, MaxLoot);
        RequireList(Rewards, nameof(Rewards), 1, MaxRewards);
        RequireList(Events, nameof(Events), 1, MaxEvents);
        RequireList(Missions, nameof(Missions), 1, MaxMissions);
        RequireList(Ties, nameof(Ties), 1, MaxTies);
        RequireList(Achievements, nameof(Achievements), 1, MaxAchievements);
        RequireList(DestructionConsequences, nameof(DestructionConsequences), 1, MaxEvents);
        RequireList(TerraformConsequences, nameof(TerraformConsequences), 1, MaxEvents);

        ValidateBodies();
        ValidateLoot();
        ValidateRewards();
        ValidateEventsAndMissions();
        ValidateTiesAndConsequences();
        ValidateAchievements();
    }

    private void ValidateBodies()
    {
        var indices = new HashSet<int>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < Bodies.Count; i++)
        {
            SecretBodyDefinition body = Bodies[i];
            if (body == null)
            {
                throw new ArgumentException($"Пустое тело #{i} в системе {Id}.", nameof(Bodies));
            }

            body.Validate();
            if (!indices.Add(body.Index))
            {
                throw new ArgumentException($"Дубликат индекса тела {body.Index} в системе {Id}.", nameof(Bodies));
            }

            if (!ids.Add(body.Id))
            {
                throw new ArgumentException($"Дубликат идентификатора тела {body.Id} в системе {Id}.", nameof(Bodies));
            }
        }

        if (Bodies.Count > 0 && Bodies[0].Kind != SecretBodyKind.Star)
        {
            throw new ArgumentException("Первым телом секретной системы должна быть звезда.", nameof(Bodies));
        }

        bool hasKeyBody = false;
        for (int i = 0; i < Bodies.Count; i++)
        {
            hasKeyBody |= Bodies[i].IsKeyBody;
        }

        if (!hasKeyBody)
        {
            throw new ArgumentException("В секретной системе должно быть хотя бы одно ключевое тело.", nameof(Bodies));
        }
    }

    private void ValidateLoot()
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < Loot.Count; i++)
        {
            SecretLootDefinition loot = Loot[i];
            if (loot == null)
            {
                throw new ArgumentException($"Пустая находка #{i} в системе {Id}.", nameof(Loot));
            }

            loot.Validate();
            if (!ids.Add(loot.Id))
            {
                throw new ArgumentException($"Дубликат находки {loot.Id} в системе {Id}.", nameof(Loot));
            }

            if (loot.SourceBodyId.Length > 0 && BodyById(loot.SourceBodyId) == null)
            {
                throw new ArgumentException(
                    $"Находка {loot.Id} ссылается на несуществующее тело {loot.SourceBodyId}.",
                    nameof(Loot));
            }
        }
    }

    private void ValidateRewards()
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < Rewards.Count; i++)
        {
            SecretRewardDefinition reward = Rewards[i];
            if (reward == null)
            {
                throw new ArgumentException($"Пустая награда #{i} в системе {Id}.", nameof(Rewards));
            }

            reward.Validate();
            if (!ids.Add(reward.Id))
            {
                throw new ArgumentException($"Дубликат награды {reward.Id} в системе {Id}.", nameof(Rewards));
            }

            if (reward.LootId.Length > 0 && LootById(reward.LootId) == null)
            {
                throw new ArgumentException(
                    $"Награда {reward.Id} ссылается на несуществующую находку {reward.LootId}.",
                    nameof(Rewards));
            }

            if (reward.AchievementId.Length > 0 && AchievementById(reward.AchievementId) == null)
            {
                throw new ArgumentException(
                    $"Награда {reward.Id} ссылается на несуществующее достижение {reward.AchievementId}.",
                    nameof(Rewards));
            }

            if (reward.BodyIndex >= 0 && Body(reward.BodyIndex) == null)
            {
                throw new ArgumentException(
                    $"Награда {reward.Id} ссылается на несуществующее тело {reward.BodyIndex}.",
                    nameof(Rewards));
            }
        }
    }

    private void ValidateEventsAndMissions()
    {
        var eventIds = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < Events.Count; i++)
        {
            SecretEventDefinition item = Events[i];
            if (item == null)
            {
                throw new ArgumentException($"Пустое событие #{i} в системе {Id}.", nameof(Events));
            }

            item.Validate();
            if (!eventIds.Add(item.Id))
            {
                throw new ArgumentException($"Дубликат события {item.Id} в системе {Id}.", nameof(Events));
            }

            if (item.BodyIndex >= 0 && Body(item.BodyIndex) == null)
            {
                throw new ArgumentException(
                    $"Событие {item.Id} ссылается на несуществующее тело {item.BodyIndex}.",
                    nameof(Events));
            }
        }

        var missionIds = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < Missions.Count; i++)
        {
            SecretMissionDefinition mission = Missions[i];
            if (mission == null)
            {
                throw new ArgumentException($"Пустая миссия #{i} в системе {Id}.", nameof(Missions));
            }

            mission.Validate();
            if (!missionIds.Add(mission.Id))
            {
                throw new ArgumentException($"Дубликат миссии {mission.Id} в системе {Id}.", nameof(Missions));
            }

            if (mission.BodyIndex >= 0 && Body(mission.BodyIndex) == null)
            {
                throw new ArgumentException(
                    $"Миссия {mission.Id} ссылается на несуществующее тело {mission.BodyIndex}.",
                    nameof(Missions));
            }
        }
    }

    private void ValidateTiesAndConsequences()
    {
        for (int i = 0; i < Ties.Count; i++)
        {
            SecretTieDefinition tie = Ties[i];
            if (tie == null)
            {
                throw new ArgumentException($"Пустая связь #{i} в системе {Id}.", nameof(Ties));
            }

            tie.Validate();
        }

        for (int i = 0; i < DestructionConsequences.Count; i++)
        {
            SecretConsequenceRule? rule = DestructionConsequences[i];
            if (rule == null)
            {
                throw new ArgumentException(
                    $"Пустое последствие разрушения #{i} в системе {Id}.",
                    nameof(DestructionConsequences));
            }

            rule.Validate();
        }

        for (int i = 0; i < TerraformConsequences.Count; i++)
        {
            SecretConsequenceRule? rule = TerraformConsequences[i];
            if (rule == null)
            {
                throw new ArgumentException(
                    $"Пустое последствие терраформинга #{i} в системе {Id}.",
                    nameof(TerraformConsequences));
            }

            rule.Validate();
        }

        // Если у тел объявлены последствия, в системе должно быть хотя бы одно правило для них.
        for (int i = 0; i < Bodies.Count; i++)
        {
            SecretBodyDefinition body = Bodies[i];
            if ((body.Protection & SecretBodyProtection.DestructionConsequence) != 0
                && DestructionConsequences.Count == 0)
            {
                throw new ArgumentException(
                    $"Тело {body.Id} требует последствий разрушения, но их список пуст.",
                    nameof(DestructionConsequences));
            }

            if ((body.Protection & SecretBodyProtection.TerraformConsequence) != 0
                && TerraformConsequences.Count == 0)
            {
                throw new ArgumentException(
                    $"Тело {body.Id} требует последствий терраформинга, но их список пуст.",
                    nameof(TerraformConsequences));
            }
        }
    }

    private void ValidateAchievements()
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < Achievements.Count; i++)
        {
            SecretAchievementDefinition achievement = Achievements[i];
            if (achievement == null)
            {
                throw new ArgumentException($"Пустое достижение #{i} в системе {Id}.", nameof(Achievements));
            }

            achievement.Validate();
            if (!ids.Add(achievement.Id))
            {
                throw new ArgumentException(
                    $"Дубликат достижения {achievement.Id} в системе {Id}.",
                    nameof(Achievements));
            }
        }
    }

    private static void RequireText(string? value, string parameterName, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > maxLength)
        {
            throw new ArgumentException(
                $"Поле «{parameterName}» обязательно и не длиннее {maxLength} символов.",
                parameterName);
        }
    }

    private static void RequireList<T>(IReadOnlyList<T>? list, string parameterName, int min, int max)
    {
        if (list == null || list.Count < min || list.Count > max)
        {
            throw new ArgumentOutOfRangeException(
                parameterName,
                list?.Count ?? 0,
                $"Список «{parameterName}» должен содержать {min}..{max} элементов.");
        }
    }
}
