using System;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Npc;

namespace DarkSpace.Core.Interaction;

/// <summary>Тон и громкость голоса игрока.</summary>
/// <remarks>
/// Значения нормализуются в конструкторе: громкость 0…1, высота −1…+1, темп 0.5…2.
/// Стиль задаёт базовую семантику (шёпот/крик/смех/рычание/спокойно), а громкость
/// уточняет её. Это чистые данные без зависимости от микрофона и движка.
/// </remarks>
public sealed class VoiceTone
{
    /// <summary>Громкость 0…1.</summary>
    public double Volume01 { get; }

    /// <summary>Высота/тон −1…+1 (0 — обычный).</summary>
    public double Pitch { get; }

    /// <summary>Темп речи 0.5…2 (1 — обычный).</summary>
    public double Tempo { get; }

    /// <summary>Стиль голоса.</summary>
    public VoiceStyle Style { get; }

    /// <summary>Считается ли голос криком.</summary>
    public bool IsShout => Style == VoiceStyle.Shout || Volume01 >= 0.85;

    /// <summary>Считается ли голос шёпотом.</summary>
    public bool IsWhisper => Style == VoiceStyle.Whisper || Volume01 <= 0.2;

    /// <summary>Создаёт нормализованный тон голоса.</summary>
    /// <param name="volume01">Громкость 0…1.</param>
    /// <param name="pitch">Высота −1…+1.</param>
    /// <param name="tempo">Темп 0.5…2.</param>
    /// <param name="style">Стиль; неизвестный заменяется спокойным.</param>
    public VoiceTone(
        double volume01 = 0.6,
        double pitch = 0.0,
        double tempo = 1.0,
        VoiceStyle style = VoiceStyle.Calm)
    {
        Volume01 = InteractionJson.Clamp(volume01, 0.0, 1.0);
        Pitch = InteractionJson.Clamp(pitch, -1.0, 1.0);
        Tempo = InteractionJson.Clamp(tempo, 0.5, 2.0);
        Style = Enum.IsDefined(style) ? style : VoiceStyle.Calm;
    }

    /// <summary>Спокойная речь средней громкости.</summary>
    public static VoiceTone Calm => new(0.55, 0.0, 1.0, VoiceStyle.Calm);

    /// <summary>Шёпот.</summary>
    public static VoiceTone Whisper => new(0.15, -0.1, 0.85, VoiceStyle.Whisper);

    /// <summary>Крик.</summary>
    public static VoiceTone Shout => new(1.0, 0.2, 1.15, VoiceStyle.Shout);

    /// <summary>Смех.</summary>
    public static VoiceTone Laugh => new(0.7, 0.15, 1.1, VoiceStyle.Laugh);

    /// <summary>Рычание.</summary>
    public static VoiceTone Growl => new(0.75, -0.6, 0.8, VoiceStyle.Growl);
}

/// <summary>Детерминированная модель слуха NPC.</summary>
/// <remarks>
/// Учитывает стиль/громкость, дистанцию, окклюзию, стены, вакуум, шлем, радио, HRTF,
/// фоновый шум и разборчивость языка. Возвращает данные для реакции NPC и будущего микшера;
/// звук не синтезируется.
/// </remarks>
public static class NpcHearingModel
{
    private const double RefDistanceMeters = 1.0;

    /// <summary>Оценивает, насколько хорошо NPC слышит и понимает голос.</summary>
    /// <param name="tone">Тон голоса.</param>
    /// <param name="context">Акустический контекст.</param>
    /// <returns>Слышимость, разборчивость и параметры тракта.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="tone"/> или <paramref name="context"/> равны <see langword="null"/>.</exception>
    public static NpcHearingResult Evaluate(VoiceTone tone, NpcHearingContext context)
    {
        ArgumentNullException.ThrowIfNull(tone);
        ArgumentNullException.ThrowIfNull(context);
        double distance = context.DistanceMeters;
        if (!double.IsFinite(distance) || distance < 0.0)
        {
            distance = 0.0;
        }

        double range = BaseRange(tone.Style) * (0.55 + (0.9 * tone.Volume01));
        double reference = Math.Max(0.5, range / 3.0);
        double distanceGain = 1.0 / (1.0 + ((distance / reference) * (distance / reference)));
        distanceGain = InteractionJson.Clamp(distanceGain, 0.0, 1.0);

        double occlusion = InteractionJson.Clamp(context.Occlusion01, 0.0, 1.0)
            + (Math.Max(0, context.Walls) * 0.18);
        occlusion = InteractionJson.Clamp(occlusion, 0.0, 1.0);
        double occlusionGain = 1.0 - (0.85 * occlusion);

        SoundRoute route;
        float routeGain;
        if (context.Radio)
        {
            route = SoundRoute.Radio;
            routeGain = 0.95f;
        }
        else if (context.IsVacuum)
        {
            route = SoundRoute.HullStructural;
            // В вакууме без шлема/радио звук не доходит: корпус передаёт колебания только
            // при контакте со скафандром или слуховым модулем.
            routeGain = context.SpeakerHelmet || context.ListenerHelmet ? 0.42f * 0.75f : 0f;
        }
        else
        {
            route = SoundRoute.Airborne;
            routeGain = AcousticEnvironment.StationInterior.Resolve(SoundRoute.Airborne).Gain;
        }

        double helmet = (context.SpeakerHelmet ? 0.72 : 1.0) * (context.ListenerHelmet ? 0.88 : 1.0);
        double gain = routeGain * distanceGain * occlusionGain * helmet;
        gain = InteractionJson.Clamp(gain, 0.0, 4.0);

        HrtfParams hrtf = HrtfSpatializer.Compute(
            context.AzimuthRad,
            context.ElevationRad,
            (float)distance,
            (float)RefDistanceMeters,
            context.HrtfEnabled ? HrtfSettings.Headphones : HrtfSettings.Bypass);
        double clarity = gain
            * InteractionJson.Clamp(context.LanguageComprehensionPermille / 1000.0, 0.0, 1.0)
            * InteractionJson.Clamp(context.ListenerHearing01, 0.0, 1.0)
            * (1.0 - (0.4 * InteractionJson.Clamp(context.AmbientNoise01, 0.0, 1.0)))
            * StyleClarity(tone.Style);
        clarity = InteractionJson.Clamp(clarity, 0.0, 1.0);
        bool audible = gain >= 0.02 && clarity >= 0.02;

        return new NpcHearingResult
        {
            Audible = audible,
            Clarity01 = clarity,
            EffectiveVolume01 = InteractionJson.Clamp(tone.Volume01 * gain, 0.0, 1.0),
            RangeMeters = range,
            DistanceGain01 = distanceGain,
            OcclusionGain01 = occlusionGain,
            Route = route,
            HrtfDistanceGain01 = hrtf.DistanceGain,
            AirCutoffHz = hrtf.AirCutoffHz,
            Summary = audible ? "голос слышен" : "голос не слышен",
        };
    }

    private static double BaseRange(VoiceStyle style) => style switch
    {
        VoiceStyle.Whisper => 4.0,
        VoiceStyle.Shout => 55.0,
        VoiceStyle.Laugh => 30.0,
        VoiceStyle.Growl => 12.0,
        _ => 18.0,
    };

    private static double StyleClarity(VoiceStyle style) => style switch
    {
        VoiceStyle.Shout => 1.1,
        VoiceStyle.Whisper => 0.7,
        VoiceStyle.Growl => 0.85,
        VoiceStyle.Laugh => 0.95,
        _ => 1.0,
    };
}

/// <summary>Связь голоса/тона с реакцией <see cref="NpcChatInteraction"/>.</summary>
/// <remarks>
/// Крик пугает, агрессирует и зовёт охрану; шёпот даёт скрытность; спокойная речь —
/// доверие; смех и рычание меняют эмоцию и тревогу. Все решения детерминированы от
/// стиля, профиля, контекста и сида мира.
/// </remarks>
public static class NpcVoiceReaction
{
    /// <summary>Оценивает реакцию NPC на голос игрока.</summary>
    /// <param name="profile">Профиль NPC.</param>
    /// <param name="tone">Тон голоса.</param>
    /// <param name="hearing">Результат <see cref="NpcHearingModel.Evaluate"/>.</param>
    /// <param name="context">Контекст разговора.</param>
    /// <returns>Голосовая реакция и вложенный текстовый ответ.</returns>
    /// <exception cref="ArgumentNullException">Если любой аргумент равен <see langword="null"/>.</exception>
    public static NpcVoiceReactionResult Evaluate(
        NpcProfile profile,
        VoiceTone tone,
        NpcHearingResult hearing,
        NpcChatContext context)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(tone);
        ArgumentNullException.ThrowIfNull(hearing);
        ArgumentNullException.ThrowIfNull(context);
        ulong root = InteractionSeeds.Root(context.WorldSeed != 0UL ? context.WorldSeed : profile.Seed);
        ulong key = profile.NpcId != 0UL ? profile.NpcId : profile.Seed != 0UL ? profile.Seed : 1UL;
        ulong hash = InteractionSeeds.For(
            root,
            InteractionSeedPurpose.VoiceReaction,
            key,
            context.Second,
            (int)tone.Style + (hearing.Audible ? 7 : 0));

        if (!hearing.Audible)
        {
            return new NpcVoiceReactionResult
            {
                Heard = false,
                Style = tone.Style,
                DecisionHash = hash,
                Summary = "NPC не расслышал",
            };
        }

        NpcChatIntent intent = tone.Style switch
        {
            VoiceStyle.Shout => NpcChatIntent.Threat,
            VoiceStyle.Growl => NpcChatIntent.Threat,
            VoiceStyle.Laugh => NpcChatIntent.Joke,
            VoiceStyle.Whisper => NpcChatIntent.Offer,
            _ => NpcChatIntent.Greeting,
        };
        NpcInteractionResult chat = NpcChatInteraction.Evaluate(profile, intent, context);
        int alert = 0;
        int fear = 0;
        int trust = 0;
        int stealth = 0;
        bool guards = chat.Effect.CallsGuards;
        switch (tone.Style)
        {
            case VoiceStyle.Shout:
                alert += 250;
                fear += 200;
                trust -= 100;
                guards |= context.Witnesses >= 2;
                if (context.Witnesses > 0 || context.HasCamera)
                {
                    chat.Effect.WantedDelta += 1;
                }

                break;
            case VoiceStyle.Growl:
                alert += 150;
                fear += 250;
                trust -= 80;
                break;
            case VoiceStyle.Laugh:
                trust += 80;
                fear -= 50;
                break;
            case VoiceStyle.Whisper:
                stealth = InteractionJson.Clamp((int)Math.Round(hearing.Clarity01 * 1000.0), 0, 1000);
                alert -= 100;
                if (hearing.Clarity01 >= 0.3)
                {
                    trust += 40;
                }

                break;
            default:
                trust += 50;
                break;
        }

        chat.Effect.AlertDelta += alert;
        chat.Effect.FearDelta += fear;
        chat.Effect.TrustDelta += trust;
        chat.Effect.CallsGuards |= guards;
        chat.Effect.Normalize();
        return new NpcVoiceReactionResult
        {
            Heard = true,
            Style = tone.Style,
            Chat = chat,
            AlertDelta = InteractionJson.Clamp(alert, -1000, 1000),
            FearDelta = InteractionJson.Clamp(fear, -1000, 1000),
            TrustDelta = InteractionJson.Clamp(trust, -1000, 1000),
            StealthPermille = stealth,
            GuardsCalled = guards,
            DecisionHash = hash,
            Summary = string.Create(
                System.Globalization.CultureInfo.InvariantCulture,
                $"голос {tone.Style} → {chat.ResponseKind}"),
        };
    }
}