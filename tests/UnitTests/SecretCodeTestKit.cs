using System.Collections.Generic;
using DarkSpace.Core.Cheats.SecretCodes;

namespace DarkSpace.Tests.Unit;

/// <summary>Минимальные фабрики определений/каталогов для тестов секретных кодов.</summary>
internal static class SecretCodeTestKit
{
    public static SecretCodeDefinition Sequence(string id, params SecretInputToken[] steps)
        => MakeSequence(id, 0.0, 1.0, 8.0, steps);

    public static SecretCodeDefinition Sequence(string id, double cooldown, params SecretInputToken[] steps)
        => MakeSequence(id, cooldown, 1.0, 8.0, steps);

    public static SecretCodeDefinition MakeSequence(
        string id,
        double cooldown,
        double maxGap,
        double overall,
        params SecretInputToken[] steps) => new()
    {
        Id = id,
        Title = "Code " + id,
        Description = "Description " + id,
        Hint = "Hint " + id,
        Kind = SecretCodeKind.Sequence,
        Steps = steps,
        Effect = EffectFor(id),
        MaxStepGapSeconds = maxGap,
        OverallWindowSeconds = overall,
        CooldownSeconds = cooldown,
    };

    public static SecretCodeDefinition Typed(string id, string word, double cooldown = 0.0)
    {
        var steps = new SecretInputToken[word.Length];
        for (int i = 0; i < word.Length; i++)
        {
            steps[i] = SecretInputTokens.ForLetter(word[i]);
        }

        return new SecretCodeDefinition
        {
            Id = id,
            Title = "Code " + id,
            Description = "Description " + id,
            Hint = "Hint " + id,
            Kind = SecretCodeKind.TypedWord,
            Steps = steps,
            Effect = EffectFor(id),
            MaxStepGapSeconds = 1.5,
            OverallWindowSeconds = 12.0,
            CooldownSeconds = cooldown,
        };
    }

    public static SecretCodeDefinition Hold(string id, SecretInputToken token, double holdSeconds, double cooldown = 0.0)
        => new()
        {
            Id = id,
            Title = "Code " + id,
            Description = "Description " + id,
            Hint = "Hint " + id,
            Kind = SecretCodeKind.Hold,
            Steps = new[] { token },
            Effect = EffectFor(id),
            HoldSeconds = holdSeconds,
            CooldownSeconds = cooldown,
        };

    public static SecretCodeDefinition Combo(string id, double window, double cooldown = 0.0, params SecretInputToken[] steps)
        => new()
        {
            Id = id,
            Title = "Code " + id,
            Description = "Description " + id,
            Hint = "Hint " + id,
            Kind = SecretCodeKind.Combo,
            Steps = steps,
            Effect = EffectFor(id),
            ComboWindowSeconds = window,
            CooldownSeconds = cooldown,
        };

    public static SecretCodeDefinition WithEffect(this SecretCodeDefinition definition, SecretEffectDefinition effect)
        => definition with { Effect = effect };

    public static SecretEffectDefinition EffectFor(string id)
        => new(SecretEffectKind.SecretMessage, "msg_" + id, "effect " + id);

    public static SecretCodeCatalog CatalogOf(params SecretCodeDefinition[] definitions) => new(definitions);

    public static SecretCodeDetection? Tap(
        SecretCodeDetector detector,
        SecretInputToken token,
        double gameSeconds)
    {
        SecretCodeDetection? detection = detector.Press(token, gameSeconds);
        detector.Release(token, gameSeconds);
        return detection;
    }

    public static List<SecretCodeDetection> PressAll(
        SecretCodeDetector detector,
        IReadOnlyList<SecretInputToken> tokens,
        double start = 0.0,
        double step = 0.1,
        bool releaseEach = true)
    {
        var detections = new List<SecretCodeDetection>();
        for (int i = 0; i < tokens.Count; i++)
        {
            double time = start + (i * step);
            SecretCodeDetection? detection = releaseEach
                ? Tap(detector, tokens[i], time)
                : detector.Press(tokens[i], time);
            if (detection is not null)
            {
                detections.Add(detection);
            }
        }

        return detections;
    }
}
