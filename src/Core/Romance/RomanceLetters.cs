using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Romance;

/// <summary>Тон письма.</summary>
public enum RomanceLetterTone
{
    /// <summary>Тёплый.</summary>
    Warm = 0,

    /// <summary>Игривый.</summary>
    Playful = 1,

    /// <summary>Формальный.</summary>
    Formal = 2,

    /// <summary>Поэтический.</summary>
    Poetic = 3,

    /// <summary>Извиняющийся.</summary>
    Apologetic = 4,
}

/// <summary>Запрос на письмо или сообщение.</summary>
public sealed class RomanceLetterRequest
{
    /// <summary>Отношения.</summary>
    public RomanceRelationship Relationship { get; init; } = new();

    /// <summary>Профиль адресата.</summary>
    public RomanceProfile Target { get; init; } = new();

    /// <summary>Вид письма.</summary>
    public RomanceLetterKind Kind { get; init; }

    /// <summary>Имя отправителя.</summary>
    public string SenderName { get; init; } = "пилот";

    /// <summary>Игровая секунда.</summary>
    public long Second { get; init; }
}

/// <summary>Готовое письмо.</summary>
public sealed class RomanceLetter
{
    /// <summary>Вид.</summary>
    public RomanceLetterKind Kind { get; set; }

    /// <summary>Заголовок.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Текст (без откровенного).</summary>
    public string Body { get; set; } = string.Empty;

    /// <summary>Тон.</summary>
    public RomanceLetterTone Tone { get; set; }

    /// <summary>Сид письма.</summary>
    public ulong Seed { get; set; }

    /// <summary>Игровая секунда.</summary>
    public long Second { get; set; }

    /// <summary>Копия письма.</summary>
    public RomanceLetter Clone() => new()
    {
        Kind = Kind,
        Title = Title,
        Body = Body,
        Tone = Tone,
        Seed = Seed,
        Second = Second,
    };

    /// <summary>Нормализует письмо и обрезает текст.</summary>
    public void Normalize()
    {
        if (!RomanceJson.IsDefined(Kind))
        {
            Kind = RomanceLetterKind.LoveLetter;
        }

        if (!RomanceJson.IsDefined(Tone))
        {
            Tone = RomanceLetterTone.Warm;
        }

        Title = RomanceJson.NormalizeText(Title, 64);
        Body = RomanceJson.NormalizeText(Body, RomanceJson.MaxTextLength);
        Second = Math.Max(0L, Second);
    }
}

/// <summary>Детерминированный автор писем и сообщений.</summary>
/// <remarks>
/// Тексты — безопасные романтичные шаблоны без откровенных сцен. Выбор шаблона
/// зависит от вида, веры, стадии и сида отношений.
/// </remarks>
public static class RomanceLetterWriter
{
    /// <summary>Создаёт письмо.</summary>
    /// <param name="request">Запрос.</param>
    /// <returns>Готовое письмо.</returns>
    /// <exception cref="ArgumentNullException">Если запрос или его части равны <see langword="null"/>.</exception>
    public static RomanceLetter Write(RomanceLetterRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Relationship);
        ArgumentNullException.ThrowIfNull(request.Target);
        RomanceProfile target = request.Target;
        target.Normalize();
        RomanceRelationship relationship = request.Relationship;
        relationship.Normalize();
        ulong seed = RomanceSeeds.For(
            relationship.Seed == 0UL ? 1UL : relationship.Seed,
            RomanceSeedPurpose.Letter,
            RomanceSeeds.Pair(relationship.OwnerId, relationship.TargetId),
            request.Second,
            (int)request.Kind);
        int variant = RomanceSeeds.Range(seed, 0, 3);
        string sender = RomanceJson.NormalizeText(request.SenderName, 32);
        if (sender.Length == 0)
        {
            sender = "пилот";
        }

        var letter = new RomanceLetter
        {
            Kind = request.Kind,
            Seed = seed,
            Second = Math.Max(0L, request.Second),
            Tone = ToneFor(request.Kind, target),
        };
        (letter.Title, letter.Body) = Compose(request.Kind, target, sender, variant);
        letter.Normalize();
        relationship.MarkAction(RomanceActionKind.Letter, request.Second);
        relationship.Stats.Apply(new RomanceStatDelta { Affection = 8, Attachment = 10 });
        relationship.RefreshStage();
        relationship.AddHistory(
            RomanceSource.Action,
            RomanceActionKind.Letter,
            request.Second,
            $"письмо: {letter.Title}");
        return letter;
    }

    /// <summary>Возвращает тон письма для вида и профиля.</summary>
    /// <param name="kind">Вид.</param>
    /// <param name="target">Профиль адресата.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="target"/> равен <see langword="null"/>.</exception>
    public static RomanceLetterTone ToneFor(RomanceLetterKind kind, RomanceProfile target)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (kind == RomanceLetterKind.Apology || kind == RomanceLetterKind.Breakup)
        {
            return RomanceLetterTone.Apologetic;
        }

        if (target.Faith == RomanceFaithKind.Keeper)
        {
            return RomanceLetterTone.Formal;
        }

        if (target.Faith == RomanceFaithKind.Tribal || target.Traits.Get(DarkSpace.Core.Npc.NpcTrait.Curiosity) >= 70)
        {
            return RomanceLetterTone.Poetic;
        }

        return target.Traits.Get(DarkSpace.Core.Npc.NpcTrait.Humor) >= 65
            ? RomanceLetterTone.Playful
            : RomanceLetterTone.Warm;
    }

    private static (string Title, string Body) Compose(
        RomanceLetterKind kind,
        RomanceProfile target,
        string sender,
        int variant)
    {
        string name = target.Name;
        switch (kind)
        {
            case RomanceLetterKind.Invitation:
                return ("Приглашение", variant switch
                {
                    0 => $"{name}, найдётся вечер для тихого разговора? Я знаю место, где небо ближе. — {sender}",
                    1 => $"{name}, оставлю за тобой выбор места. Главное — чтобы ты пришёл(ла). — {sender}",
                    _ => $"{name}, если звёзды позволят, встретимся на смотровой палубе. — {sender}",
                });
            case RomanceLetterKind.Apology:
                return ("Извинение", variant switch
                {
                    0 => $"{name}, я был(а) не прав(а). Не ищу оправданий — хочу исправить. — {sender}",
                    1 => $"{name}, мне жаль, что вышло так. Твоё слово для меня важнее моей гордости. — {sender}",
                    _ => $"{name}, прости за резкие слова. Я готов(а) слушать. — {sender}",
                });
            case RomanceLetterKind.Poem:
                return ("Строчки о тебе", variant switch
                {
                    0 => $"{name}, между нами — свет далёких звёзд и пауза, в которой хочется остаться. — {sender}",
                    1 => $"{name}, я считаю не дни, а встречи. Их всегда мало. — {sender}",
                    _ => $"{name}, пусть наши орбиты сойдутся ещё не раз. — {sender}",
                });
            case RomanceLetterKind.Breakup:
                return ("Прощальное письмо", variant switch
                {
                    0 => $"{name}, нам было хорошо, но дальше — разные дороги. Спасибо за всё. — {sender}",
                    1 => $"{name}, не хочу лжи: я больше не могу продолжать. Береги себя. — {sender}",
                    _ => $"{name}, забираю свои слова обратно и оставляю тебе место для новых. — {sender}",
                });
            default:
                return ("Любовное письмо", variant switch
                {
                    0 => $"{name}, я думаю о тебе между вахтами и после. Это не проходит. — {sender}",
                    1 => $"{name}, твой смех громче любого двигателя. Не пропадай. — {sender}",
                    _ => $"{name}, если это слишком рано — скажи. Но я хотел(а), чтобы ты знал(а). — {sender}",
                });
        }
    }
}
