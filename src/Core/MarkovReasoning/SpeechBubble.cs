using System;
using System.Collections.Generic;

namespace DarkSpace.Core.MarkovReasoning;

/// <summary>Настройки текстовых облачков над головами NPC.</summary>
public sealed class SpeechBubbleSettings
{
    /// <summary>Дистанция полного текста, м.</summary>
    public float FullDistanceMeters { get; set; } = 6f;

    /// <summary>Дистанция бледного укороченного текста, м.</summary>
    public float DimmedDistanceMeters { get; set; } = 14f;

    /// <summary>Дистанция, после которой остаётся только «…», м.</summary>
    public float EllipsisDistanceMeters { get; set; } = 26f;

    /// <summary>Максимум облачков на экране.</summary>
    public int MaxBubbles { get; set; } = 6;

    /// <summary>Максимум символов полного текста.</summary>
    public int FullMaxChars { get; set; } = 72;

    /// <summary>Максимум символов бледного текста.</summary>
    public int DimmedMaxChars { get; set; } = 34;

    /// <summary>Минимальный приоритет облачка.</summary>
    public int MinPriority { get; set; } = 60;

    /// <summary>Скрывать облачка в бою.</summary>
    public bool HideInCombat { get; set; } = true;

    /// <summary>Скрывать облачка на паузе.</summary>
    public bool HideWhenPaused { get; set; } = true;

    /// <summary>Скрывать облачка при открытом модальном окне.</summary>
    public bool HideInModal { get; set; } = true;

    /// <summary>Скрывать облачка при смерти/без сознания игрока.</summary>
    public bool HideWhenPlayerDead { get; set; } = true;

    /// <summary>Непрозрачность бледного текста (0…1000).</summary>
    public int DimmedOpacityPermille { get; set; } = 600;

    /// <summary>Непрозрачность «…» (0…1000).</summary>
    public int EllipsisOpacityPermille { get; set; } = 320;

    /// <summary>Порог понимания языка (0…1000), ниже — нужен перевод.</summary>
    public int UnderstandingThreshold { get; set; } = 350;

    /// <summary>Создаёт настройки по умолчанию.</summary>
    public static SpeechBubbleSettings Default => new();

    /// <summary>Приводит настройки в допустимые диапазоны.</summary>
    public void Normalize()
    {
        FullDistanceMeters = Math.Clamp(FullDistanceMeters, 0.5f, 200f);
        DimmedDistanceMeters = Math.Clamp(DimmedDistanceMeters, FullDistanceMeters, 400f);
        EllipsisDistanceMeters = Math.Clamp(EllipsisDistanceMeters, DimmedDistanceMeters, 800f);
        MaxBubbles = Math.Clamp(MaxBubbles, 0, 48);
        FullMaxChars = Math.Clamp(FullMaxChars, 8, 160);
        DimmedMaxChars = Math.Clamp(DimmedMaxChars, 4, FullMaxChars);
        MinPriority = Math.Clamp(MinPriority, 0, 1000);
        DimmedOpacityPermille = Math.Clamp(DimmedOpacityPermille, 0, 1000);
        EllipsisOpacityPermille = Math.Clamp(EllipsisOpacityPermille, 0, 1000);
        UnderstandingThreshold = Math.Clamp(UnderstandingThreshold, 0, 1000);
    }
}

/// <summary>Источник облачка: кто, что и где говорит.</summary>
public sealed class SpeechBubbleSource
{
    /// <summary>Идентификатор говорящего.</summary>
    public ulong SpeakerId { get; set; }

    /// <summary>Имя говорящего для подписи.</summary>
    public string SpeakerName { get; set; } = string.Empty;

    /// <summary>Текст реплики (язык оригинала).</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>Готовый перевод (если есть); <see langword="null"/> — перевода нет.</summary>
    public string? Translation { get; set; }

    /// <summary>Тема реплики.</summary>
    public ConversationTopic Topic { get; set; }

    /// <summary>Тег языка оригинала.</summary>
    public string LanguageTag { get; set; } = "ru";

    /// <summary>Тон реплики.</summary>
    public MarkovTone Tone { get; set; }

    /// <summary>Позиция говорящего в мире.</summary>
    public AudioPoint Position { get; set; }

    /// <summary>Приоритет 0…1000 (важность реплики).</summary>
    public int Priority { get; set; } = 500;

    /// <summary>Громкость речи 0…2000 (влияет на приоритет).</summary>
    public int LoudnessPermille { get; set; } = 1000;

    /// <summary>Понимание языка слушателем 0…1000.</summary>
    public int Understanding { get; set; } = 1000;

    /// <summary>Сколько секунд показывать облачко.</summary>
    public int DurationSeconds { get; set; } = 6;

    /// <summary>Важная реплика: не скрывается порогом приоритета.</summary>
    public bool IsImportant { get; set; }

    /// <summary>Нормализует источник.</summary>
    public void Normalize()
    {
        SpeakerName = MarkovText.Limit(SpeakerName, 32);
        Text = MarkovText.Normalize(Text);
        Translation = string.IsNullOrWhiteSpace(Translation) ? null : MarkovText.Normalize(Translation);
        LanguageTag = MarkovText.Limit(LanguageTag, 24);
        if (!Enum.IsDefined(Topic))
        {
            Topic = ConversationTopic.SmallTalk;
        }

        if (!Enum.IsDefined(Tone))
        {
            Tone = MarkovTone.Neutral;
        }

        Priority = Math.Clamp(Priority, 0, 1000);
        LoudnessPermille = Math.Clamp(LoudnessPermille, 0, 2000);
        Understanding = Math.Clamp(Understanding, 0, 1000);
        DurationSeconds = Math.Clamp(DurationSeconds, 1, 60);
    }
}

/// <summary>Контекст отображения облачков: камера/слушатель и состояние интерфейса.</summary>
public sealed class SpeechBubbleContext
{
    /// <summary>Позиция слушателя/камеры.</summary>
    public AudioPoint ListenerPosition { get; set; }

    /// <summary>Поворот слушателя (рад, 0 — вперёд по +Z).</summary>
    public float ListenerYawRad { get; set; }

    /// <summary>Идёт бой.</summary>
    public bool InCombat { get; set; }

    /// <summary>Игра на паузе.</summary>
    public bool Paused { get; set; }

    /// <summary>Открыто модальное окно/диалог.</summary>
    public bool ModalOpen { get; set; }

    /// <summary>Игрок мёртв или без сознания.</summary>
    public bool PlayerDead { get; set; }

    /// <summary>Активен переводчик (понимание не проверяется).</summary>
    public bool TranslatorActive { get; set; }

    /// <summary>Переопределение лимита облачков; 0 — из настроек.</summary>
    public int MaxBubblesOverride { get; set; }

    /// <summary>Нормализует контекст.</summary>
    public void Normalize()
    {
        ListenerYawRad = AudioPoint.NormalizeRadians(ListenerYawRad);
        MaxBubblesOverride = Math.Clamp(MaxBubblesOverride, 0, 48);
    }
}

/// <summary>Готовое к отображению облачко (данные, без UI-узлов).</summary>
public sealed class SpeechBubble
{
    /// <summary>Идентификатор говорящего.</summary>
    public ulong SpeakerId { get; set; }

    /// <summary>Имя говорящего.</summary>
    public string SpeakerName { get; set; } = string.Empty;

    /// <summary>Полный текст оригинала.</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>Текст для отображения (укороченный/«…»).</summary>
    public string DisplayText { get; set; } = string.Empty;

    /// <summary>Перевод для отображения (если есть).</summary>
    public string? DisplayTranslation { get; set; }

    /// <summary>Уровень детализации.</summary>
    public BubbleLod Lod { get; set; }

    /// <summary>Непрозрачность 0…1000.</summary>
    public int OpacityPermille { get; set; }

    /// <summary>Дистанция до говорящего, м.</summary>
    public float DistanceMeters { get; set; }

    /// <summary>Направление на говорящего от слушателя, рад [−π; π].</summary>
    public float BearingRad { get; set; }

    /// <summary>Итоговый приоритет.</summary>
    public int Priority { get; set; }

    /// <summary>Тема реплики.</summary>
    public ConversationTopic Topic { get; set; }

    /// <summary>Тег языка оригинала.</summary>
    public string LanguageTag { get; set; } = "ru";

    /// <summary>Тон реплики.</summary>
    public MarkovTone Tone { get; set; }

    /// <summary>Понимает ли слушатель текст.</summary>
    public bool Understood { get; set; }

    /// <summary>Показан ли перевод.</summary>
    public bool Translated { get; set; }

    /// <summary>Текст был укорочен.</summary>
    public bool Truncated { get; set; }

    /// <summary>Длительность показа, секунд.</summary>
    public int DurationSeconds { get; set; }
}

/// <summary>План облачков: видимые, скрытые и общая причина подавления.</summary>
public sealed class SpeechBubblePlan
{
    /// <summary>Видимые облачка в порядке приоритета.</summary>
    public List<SpeechBubble> Bubbles { get; set; } = new();

    /// <summary>Сколько источников скрыто.</summary>
    public int HiddenCount { get; set; }

    /// <summary>Общая причина подавления (если облачка скрыты целиком).</summary>
    public BubbleSuppressionReason Suppression { get; set; }
}

/// <summary>
/// Модель текстовых облачков: LOD по дистанции, «…» вместо далёкого текста,
/// приоритеты, лимиты на экран и скрытие в бою/паузе/модалках.
/// </summary>
/// <remarks>
/// Модель — чистые данные и математика без UI и типов движка. Понимание языка влияет
/// только на отображение: оригинал сохраняется в <see cref="SpeechBubble.Text"/>,
/// перевод — в <see cref="SpeechBubble.DisplayTranslation"/>.
/// </remarks>
public static class SpeechBubbleModel
{
    private const string EllipsisText = "…";

    /// <summary>Строит план облачков для набора источников.</summary>
    /// <param name="sources">Источники реплик.</param>
    /// <param name="context">Контекст отображения.</param>
    /// <param name="settings">Настройки; <see langword="null"/> — по умолчанию.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="sources"/> или <paramref name="context"/> равны <see langword="null"/>.</exception>
    public static SpeechBubblePlan Plan(
        IReadOnlyList<SpeechBubbleSource> sources,
        SpeechBubbleContext context,
        SpeechBubbleSettings? settings = null)
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(context);
        SpeechBubbleSettings safeSettings = settings ?? SpeechBubbleSettings.Default;
        safeSettings.Normalize();
        context.Normalize();

        var plan = new SpeechBubblePlan();
        BubbleSuppressionReason global = ResolveGlobalSuppression(context, safeSettings);
        if (global != BubbleSuppressionReason.None)
        {
            plan.Suppression = global;
            plan.HiddenCount = sources.Count;
            return plan;
        }

        var candidates = new List<SpeechBubble>(sources.Count);
        int hidden = 0;
        for (int i = 0; i < sources.Count; i++)
        {
            SpeechBubbleSource? source = sources[i];
            if (source is null)
            {
                continue;
            }

            source.Normalize();
            if (source.Text.Length == 0)
            {
                hidden++;
                continue;
            }

            float distance = (float)AudioPoint.Distance(context.ListenerPosition, source.Position);
            BubbleLod lod = ResolveLod(distance, safeSettings);
            if (lod == BubbleLod.Hidden)
            {
                hidden++;
                continue;
            }

            bool understood = context.TranslatorActive
                || source.Understanding >= safeSettings.UnderstandingThreshold;
            string? translation = source.Translation;
            bool translated = false;
            if (!understood && translation is null && context.TranslatorActive)
            {
                translation = source.Text;
            }

            if (!understood && translation is null)
            {
                // Без перевода чужой текст не читается: остаётся только маркер языка.
                translated = false;
            }
            else if (translation is not null)
            {
                translated = true;
            }

            int priority = ComputePriority(source, distance, safeSettings);
            if (priority < safeSettings.MinPriority && !source.IsImportant)
            {
                hidden++;
                continue;
            }

            var bubble = new SpeechBubble
            {
                SpeakerId = source.SpeakerId,
                SpeakerName = source.SpeakerName,
                Text = source.Text,
                Topic = source.Topic,
                LanguageTag = source.LanguageTag,
                Tone = source.Tone,
                Lod = lod,
                OpacityPermille = ResolveOpacity(lod, safeSettings),
                DistanceMeters = distance,
                BearingRad = AudioPoint.BearingRadians(context.ListenerPosition, context.ListenerYawRad, source.Position),
                Priority = priority,
                Understood = understood,
                Translated = translated,
                DurationSeconds = source.DurationSeconds,
            };

            if (lod == BubbleLod.Ellipsis)
            {
                bubble.DisplayText = EllipsisText;
                bubble.DisplayTranslation = null;
                bubble.Truncated = true;
            }
            else
            {
                int maxChars = lod == BubbleLod.Full ? safeSettings.FullMaxChars : safeSettings.DimmedMaxChars;
                bool readable = understood || translated;
                bubble.DisplayText = readable ? MarkovText.Shorten(source.Text, maxChars) : EllipsisText;
                bubble.Truncated = bubble.DisplayText.Length < source.Text.Length;
                if (translated && translation is not null)
                {
                    bubble.DisplayTranslation = MarkovText.Shorten(translation, maxChars);
                }
            }

            candidates.Add(bubble);
        }

        candidates.Sort(static (left, right) =>
        {
            int byPriority = right.Priority.CompareTo(left.Priority);
            if (byPriority != 0)
            {
                return byPriority;
            }

            int byDistance = left.DistanceMeters.CompareTo(right.DistanceMeters);
            return byDistance != 0 ? byDistance : left.SpeakerId.CompareTo(right.SpeakerId);
        });

        // Один говорящий — одно облачко: остальные его реплики считаются скрытыми.
        var seenSpeakers = new HashSet<ulong>();
        int limit = context.MaxBubblesOverride > 0
            ? Math.Min(context.MaxBubblesOverride, safeSettings.MaxBubbles)
            : safeSettings.MaxBubbles;
        for (int i = 0; i < candidates.Count; i++)
        {
            SpeechBubble bubble = candidates[i];
            if (!seenSpeakers.Add(bubble.SpeakerId))
            {
                hidden++;
                continue;
            }

            if (plan.Bubbles.Count >= limit)
            {
                hidden++;
                continue;
            }

            plan.Bubbles.Add(bubble);
        }

        plan.HiddenCount = hidden;
        plan.Suppression = plan.Bubbles.Count == 0 && hidden > 0
            ? BubbleSuppressionReason.ScreenLimit
            : BubbleSuppressionReason.None;
        return plan;
    }

    /// <summary>Определяет LOD по дистанции.</summary>
    /// <param name="distanceMeters">Дистанция, м.</param>
    /// <param name="settings">Настройки.</param>
    public static BubbleLod ResolveLod(float distanceMeters, SpeechBubbleSettings? settings = null)
    {
        SpeechBubbleSettings safeSettings = settings ?? SpeechBubbleSettings.Default;
        safeSettings.Normalize();
        float distance = float.IsFinite(distanceMeters) ? Math.Max(0f, distanceMeters) : float.MaxValue;
        if (distance <= safeSettings.FullDistanceMeters)
        {
            return BubbleLod.Full;
        }

        if (distance <= safeSettings.DimmedDistanceMeters)
        {
            return BubbleLod.Dimmed;
        }

        return distance <= safeSettings.EllipsisDistanceMeters ? BubbleLod.Ellipsis : BubbleLod.Hidden;
    }

    private static BubbleSuppressionReason ResolveGlobalSuppression(
        SpeechBubbleContext context,
        SpeechBubbleSettings settings)
    {
        if (context.PlayerDead && settings.HideWhenPlayerDead)
        {
            return BubbleSuppressionReason.PlayerDead;
        }

        if (context.ModalOpen && settings.HideInModal)
        {
            return BubbleSuppressionReason.Modal;
        }

        if (context.Paused && settings.HideWhenPaused)
        {
            return BubbleSuppressionReason.Paused;
        }

        if (context.InCombat && settings.HideInCombat)
        {
            return BubbleSuppressionReason.Combat;
        }

        return BubbleSuppressionReason.None;
    }

    private static int ComputePriority(
        SpeechBubbleSource source,
        float distance,
        SpeechBubbleSettings settings)
    {
        int proximity = (int)Math.Clamp(
            (settings.EllipsisDistanceMeters - distance) * 4f,
            0f,
            200f);
        int priority = source.Priority + proximity + (source.LoudnessPermille / 20);
        if (source.IsImportant)
        {
            priority += 200;
        }

        return Math.Clamp(priority, 0, 1000);
    }

    private static int ResolveOpacity(BubbleLod lod, SpeechBubbleSettings settings) => lod switch
    {
        BubbleLod.Full => 1000,
        BubbleLod.Dimmed => settings.DimmedOpacityPermille,
        BubbleLod.Ellipsis => settings.EllipsisOpacityPermille,
        _ => 0,
    };
}