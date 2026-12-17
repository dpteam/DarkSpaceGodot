using System;
using System.Collections.Generic;
using System.Globalization;

namespace DarkSpace.Core.Secrets;

/// <summary>
/// Итог детерминированного броска лута и наград на конкретном теле секретной системы.
/// </summary>
public sealed record SecretRewardRoll
{
    /// <summary>Идентификатор секретной системы.</summary>
    public required string SecretId { get; init; }

    /// <summary>Индекс тела или −1 для системы в целом.</summary>
    public int BodyIndex { get; init; }

    /// <summary>Номер визита, влияющий на бросок.</summary>
    public int VisitIndex { get; init; }

    /// <summary>Стабильный хеш броска (для журнала и отладки).</summary>
    public ulong RollHash { get; init; }

    /// <summary>Выпавшие находки.</summary>
    public required IReadOnlyList<SecretLootDefinition> Loot { get; init; }

    /// <summary>Доступные награды для этого тела и системы.</summary>
    public required IReadOnlyList<SecretRewardDefinition> Rewards { get; init; }

    /// <summary>Идентификаторы достижений из выпавших наград.</summary>
    public required IReadOnlyList<string> AchievementIds { get; init; }

    /// <summary>Суммарные кредиты: стоимость находок и денежные награды.</summary>
    public int Credits { get; init; }
}

/// <summary>
/// Детерминированный лут и награды секретных систем.
/// </summary>
/// <remarks>
/// <para>
/// Бросок зависит от <c>(worldSeed, id секрета, индекс тела, номер визита)</c>, каталога лута и
/// порядка элементов в каталоге. Системный ГПСЧ, часы и культура не используются.
/// </para>
/// <para>
/// Модуль ничего не выдаёт в мир: он лишь отвечает, что именно лежит на теле в этот визит.
/// Учёт уже забранного (уникальные находки) — задача состояния и следующей фазы интеграции.
/// </para>
/// </remarks>
public static class SecretRewardResolver
{
    /// <summary>Максимум находок за один визит на тело.</summary>
    public const int MaxPicksPerVisit = 2;

    /// <summary>
    /// Бросает лут и награды для тела.
    /// </summary>
    /// <param name="definition">Определение секретной системы.</param>
    /// <param name="bodyIndex">Индекс тела 0..63 или −1 для системы в целом.</param>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="visitIndex">Номер визита (0 — первый).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="definition"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если индекс тела вне диапазона.</exception>
    public static SecretRewardRoll Roll(
        SecretSystemDefinition definition,
        int bodyIndex,
        ulong worldSeed,
        int visitIndex)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (bodyIndex is < -1 or > SecretBodyDefinition.MaxBodyIndex)
        {
            throw new ArgumentOutOfRangeException(
                nameof(bodyIndex),
                bodyIndex,
                $"Индекс тела должен быть −1..{SecretBodyDefinition.MaxBodyIndex}.");
        }

        var pool = new List<SecretLootDefinition>(definition.Loot.Count);
        string? bodyId = bodyIndex >= 0 ? definition.Body(bodyIndex)?.Id : null;
        for (int i = 0; i < definition.Loot.Count; i++)
        {
            SecretLootDefinition loot = definition.Loot[i];
            bool systemWide = loot.SourceBodyId.Length == 0;
            bool matchesBody = bodyId != null && string.Equals(loot.SourceBodyId, bodyId, StringComparison.Ordinal);
            if (systemWide || matchesBody)
            {
                pool.Add(loot);
            }
        }

        ulong root = SecretSystemSeeds.Root(worldSeed);
        ulong key = SecretSystemSeeds.PackText(definition.Id);
        int slot = ((bodyIndex + 1) * 97) + Math.Max(0, visitIndex);
        ulong rollHash = SecretSystemSeeds.For(root, key, SecretSystemSeeds.PurposeLootRoll, slot);

        var picked = new List<SecretLootDefinition>(MaxPicksPerVisit);
        if (pool.Count > 0)
        {
            int picks = 1 + (int)((rollHash >> 8) % (ulong)MaxPicksPerVisit);
            if (picks > pool.Count)
            {
                picks = pool.Count;
            }

            var order = BuildHashOrder(root, key, pool.Count, visitIndex);
            for (int i = 0; i < picks; i++)
            {
                picked.Add(pool[order[i]]);
            }
        }

        var rewards = new List<SecretRewardDefinition>(definition.Rewards.Count);
        var achievements = new List<string>(4);
        long credits = 0L;
        for (int i = 0; i < definition.Rewards.Count; i++)
        {
            SecretRewardDefinition reward = definition.Rewards[i];
            if (reward.BodyIndex >= 0 && reward.BodyIndex != bodyIndex)
            {
                continue;
            }

            rewards.Add(reward);
            credits += reward.Credits;
            if (reward.Kind == SecretRewardKind.Achievement && reward.AchievementId.Length > 0)
            {
                achievements.Add(reward.AchievementId);
            }
        }

        for (int i = 0; i < picked.Count; i++)
        {
            credits += picked[i].MaxCount * (long)picked[i].ValueCredits;
        }

        return new SecretRewardRoll
        {
            SecretId = definition.Id,
            BodyIndex = bodyIndex,
            VisitIndex = Math.Max(0, visitIndex),
            RollHash = rollHash,
            Loot = picked,
            Rewards = rewards,
            AchievementIds = achievements,
            Credits = (int)Math.Clamp(credits, 0L, int.MaxValue),
        };
    }

    /// <summary>Бросает лут и награды для системы в целом (без привязки к телу).</summary>
    /// <param name="definition">Определение секретной системы.</param>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="visitIndex">Номер визита.</param>
    public static SecretRewardRoll RollSystem(SecretSystemDefinition definition, ulong worldSeed, int visitIndex)
        => Roll(definition, -1, worldSeed, visitIndex);

    /// <summary>Строка журнала о находках и наградах.</summary>
    /// <param name="roll">Результат броска.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="roll"/> равен <see langword="null"/>.</exception>
    public static string FormatRoll(SecretRewardRoll roll)
    {
        ArgumentNullException.ThrowIfNull(roll);
        string loot = roll.Loot.Count == 0 ? "без находок" : ConcatenateLoot(roll.Loot);
        return roll.SecretId + ": " + loot + " · " + SecretSystemText.FormatCredits(roll.Credits);
    }

    private static string ConcatenateLoot(IReadOnlyList<SecretLootDefinition> loot)
    {
        var parts = new List<string>(loot.Count);
        for (int i = 0; i < loot.Count; i++)
        {
            parts.Add(loot[i].Name);
        }

        return string.Join(", ", parts);
    }

    private static int[] BuildHashOrder(ulong root, ulong key, int count, int visitIndex)
    {
        var hashes = new ulong[count];
        var order = new int[count];
        for (int i = 0; i < count; i++)
        {
            hashes[i] = SecretSystemSeeds.For(
                root,
                key + (ulong)(uint)i,
                SecretSystemSeeds.PurposeLootPick,
                visitIndex + (i * 31));
            order[i] = i;
        }

        // Сортировка вставками: детерминированно, без зависимости от нестабильных сортировок.
        for (int i = 1; i < count; i++)
        {
            int current = order[i];
            int j = i - 1;
            while (j >= 0 && Compare(hashes, order[j], current) > 0)
            {
                order[j + 1] = order[j];
                j--;
            }

            order[j + 1] = current;
        }

        return order;
    }

    private static int Compare(ulong[] hashes, int left, int right)
    {
        int byHash = hashes[left].CompareTo(hashes[right]);
        return byHash != 0 ? byHash : left.CompareTo(right);
    }
}

/// <summary>
/// Итог правила разрушения, терраформинга или осквернения тела секретной системы.
/// </summary>
public sealed record SecretConsequenceOutcome
{
    /// <summary>Действие разрешено.</summary>
    public bool Allowed { get; init; }

    /// <summary>Тело, к которому отнесено действие.</summary>
    public required SecretBodyDefinition Body { get; init; }

    /// <summary>Объединённые виды последствий.</summary>
    public SecretConsequenceKind Kinds { get; init; }

    /// <summary>Суммарная сила последствий.</summary>
    public int TotalMagnitude { get; init; }

    /// <summary>Сработавшие правила последствий.</summary>
    public required IReadOnlyList<SecretConsequenceRule> Rules { get; init; }

    /// <summary>Текст итога для журнала.</summary>
    public required string Summary { get; init; }
}

/// <summary>
/// Правила разрушения, терраформинга и осквернения тел секретных систем.
/// </summary>
/// <remarks>
/// Модуль описывает разрешённость действия и последствия, но не применяет их к миру:
/// репутация, розыск, гнев Храма и потеря лута станут эффектами следующей фазы.
/// </remarks>
public static class SecretConsequenceResolver
{
    /// <summary>Максимальная суммарная сила последствий в итоге.</summary>
    public const int MaxTotalMagnitude = 10_000;

    /// <summary>Проверяет разрушение тела.</summary>
    /// <param name="definition">Определение секретной системы.</param>
    /// <param name="bodyIndex">Индекс тела.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="definition"/> равен
    /// <see langword="null"/>.</exception>
    public static SecretConsequenceOutcome Destroy(SecretSystemDefinition definition, int bodyIndex)
        => Evaluate(
            definition,
            bodyIndex,
            SecretBodyProtection.CannotDestroy,
            definition.DestructionConsequences,
            "разрушено");

    /// <summary>Проверяет терраформинг тела.</summary>
    /// <param name="definition">Определение секретной системы.</param>
    /// <param name="bodyIndex">Индекс тела.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="definition"/> равен
    /// <see langword="null"/>.</exception>
    public static SecretConsequenceOutcome Terraform(SecretSystemDefinition definition, int bodyIndex)
        => Evaluate(
            definition,
            bodyIndex,
            SecretBodyProtection.CannotTerraform,
            definition.TerraformConsequences,
            "терраформировано");

    /// <summary>
    /// Проверяет осквернение тела без разрушения: грабёж храма, вынос реликвии, вырубка сада.
    /// </summary>
    /// <param name="definition">Определение секретной системы.</param>
    /// <param name="bodyIndex">Индекс тела.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="definition"/> равен
    /// <see langword="null"/>.</exception>
    public static SecretConsequenceOutcome Desecrate(SecretSystemDefinition definition, int bodyIndex)
    {
        ArgumentNullException.ThrowIfNull(definition);
        SecretBodyDefinition? body = definition.Body(bodyIndex);
        if (body == null)
        {
            return MissingBody(definition, bodyIndex);
        }

        if (!body.IsSacred)
        {
            return new SecretConsequenceOutcome
            {
                Allowed = true,
                Body = body,
                Kinds = SecretConsequenceKind.None,
                TotalMagnitude = 0,
                Rules = Array.Empty<SecretConsequenceRule>(),
                Summary = body.Name + ": тело не священно, последствий нет.",
            };
        }

        return BuildOutcome(body, definition.DestructionConsequences, allowed: true, "осквернено");
    }

    private static SecretConsequenceOutcome Evaluate(
        SecretSystemDefinition definition,
        int bodyIndex,
        SecretBodyProtection forbidFlag,
        IReadOnlyList<SecretConsequenceRule> rules,
        string pastTense)
    {
        ArgumentNullException.ThrowIfNull(definition);
        SecretBodyDefinition? body = definition.Body(bodyIndex);
        if (body == null)
        {
            return MissingBody(definition, bodyIndex);
        }

        if ((body.Protection & forbidFlag) != 0)
        {
            return new SecretConsequenceOutcome
            {
                Allowed = false,
                Body = body,
                Kinds = SecretConsequenceKind.None,
                TotalMagnitude = 0,
                Rules = Array.Empty<SecretConsequenceRule>(),
                Summary = body.Name + ": действие запрещено правилами системы ("
                    + SecretSystemText.ProtectionLabel(body.Protection) + ").",
            };
        }

        bool consequential = (body.Protection & SecretBodyProtection.DestructionConsequence) != 0
            || (body.Protection & SecretBodyProtection.TerraformConsequence) != 0
            || body.IsSacred;
        return BuildOutcome(body, consequential ? rules : Array.Empty<SecretConsequenceRule>(), allowed: true, pastTense);
    }

    private static SecretConsequenceOutcome BuildOutcome(
        SecretBodyDefinition body,
        IReadOnlyList<SecretConsequenceRule> rules,
        bool allowed,
        string pastTense)
    {
        SecretConsequenceKind kinds = SecretConsequenceKind.None;
        long total = 0L;
        for (int i = 0; i < rules.Count; i++)
        {
            kinds |= rules[i].Kind;
            total += rules[i].Magnitude;
        }

        int magnitude = (int)Math.Clamp(total, 0L, MaxTotalMagnitude);
        string summary = rules.Count == 0
            ? body.Name + ": " + pastTense + " без последствий."
            : body.Name + ": " + pastTense + " — " + SecretSystemText.ConsequenceLabel(kinds)
                + " (" + magnitude.ToString(CultureInfo.InvariantCulture) + ").";

        return new SecretConsequenceOutcome
        {
            Allowed = allowed,
            Body = body,
            Kinds = kinds,
            TotalMagnitude = magnitude,
            Rules = rules,
            Summary = summary,
        };
    }

    private static SecretConsequenceOutcome MissingBody(SecretSystemDefinition definition, int bodyIndex)
    {
        return new SecretConsequenceOutcome
        {
            Allowed = false,
            Body = new SecretBodyDefinition
            {
                Index = Math.Clamp(bodyIndex, 0, SecretBodyDefinition.MaxBodyIndex),
                Id = "missing",
                Name = "неизвестное тело",
                Kind = SecretBodyKind.Planet,
                Description = "Тело не найдено в системе " + definition.Id + ".",
                ScannerLine = "Сканер не видит тела.",
            },
            Kinds = SecretConsequenceKind.None,
            TotalMagnitude = 0,
            Rules = Array.Empty<SecretConsequenceRule>(),
            Summary = definition.Id + ": тела с индексом " + bodyIndex.ToString(CultureInfo.InvariantCulture)
                + " нет.",
        };
    }
}
