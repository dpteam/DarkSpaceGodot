using System;
using System.Collections.Generic;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Chat;

/// <summary>Запись, которую одиночный сервис чата просит добавить в модель.</summary>
/// <param name="Channel">Канал.</param>
/// <param name="Kind">Тип записи.</param>
/// <param name="Text">Текст.</param>
public readonly record struct ChatSpawn(ChatChannel Channel, ChatMessageKind Kind, string Text);

/// <summary>
/// Одиночный локальный чат: детерминированные новости Галнета/«Вестника» и ответы бортового ИИ.
/// </summary>
/// <remarks>
/// Не использует системный ГПСЧ, системные часы и культуру. Вся последовательность
/// зависит от <c>worldSeed</c> и внутреннего номера события, поэтому одинаковый рейс всегда
/// получает одинаковые выпуски новостей и ответы «Вестника».
/// </remarks>
public sealed class ChatSinglePlayerService
{
    /// <summary>Первая периодическая сводка после старта рейса, секунды модельного времени.</summary>
    public const double FirstFeedSeconds = 18.0;

    /// <summary>Интервал периодических сводок/новостей, секунды модельного времени.</summary>
    public const double FeedIntervalSeconds = 40.0;

    private static readonly string[] NewsTemplates =
    {
        "Галнет: грузопоток в секторе вырос на 4% — перевозчики просят ещё один отпуск Архитектора.",
        "Вестник: станция сообщает о задержке рейсов. Причина — «плановое просветление» расписания.",
        "Галнет: цена топлива стабильна. Стабильность подтверждена счётом за заправку.",
        "Вестник: пилоты жалуются на пустые контракты. Канцелярия отвечает: в шаблоне так задумано.",
        "Галнет: учёные нашли планету без атмосферы. Жителям планеты не понравилось.",
        "Вестник: «Тихий груз» замечен в трёх системах. Груз молчит, но уже дороже.",
        "Галнет: служба спасения напоминает — SOS работает даже без подписки.",
        "Вестник: Архитектор снова в бессрочном отпуске. Тикеты приняты, ответа не будет.",
        "Галнет: буфет «Усталый штурман» ввёл скидку на кофе. Скидка равна нулю, зато вежливо.",
        "Вестник: Сектанты снова ищут «знак» в астероидном поясе. Поиск оплачен вашим страхом.",
        "Галнет: метеорный поток признан «незначительным». Остатки корпуса с этим не согласны.",
        "Вестник: в дальних системах заметили корабль-призрак. Он требует не помощь, а тишину.",
    };

    private static readonly string[] AiTemplates =
    {
        "Вестник на связи. Курс стабилен, если не считать моего чувства юмора.",
        "Совет бортового ИИ: сначала скан, потом стыковка. Наоборот тоже можно, но дороже.",
        "Топливо кончается не внезапно — внезапно кончается план. Проверьте бак.",
        "Мой лог чист. Это подозрительно. Я бы проверил соседний отсек.",
        "Если контракт кажется простым, перечитайте срок. Если срок кажется большим, перечитайте контракт.",
        "Архитектор не отвечает на молитвы. Я отвечаю, но тоже с задержкой.",
        "Рекомендую держать курс на станцию. Там хоть кто-то вымоет иллюминатор.",
        "Тревога без причины — тоже тревога. Но не тратьте её на каждый астероид.",
        "Я записал вашу реплику в архив. Архив обещал не смеяться.",
        "Бортовой ИИ напоминает: красный индикатор — это не приглашение к экспериментам.",
        "Сканеры работают штатно. Это лучшая новость за смену, не разбавляйте.",
        "Если вам одиноко в космосе — напишите в чат. Тут я и ещё пара мнений.",
    };

    private readonly ulong _seed;
    private long _serial;
    private double _nextFeedAt;

    /// <summary>Создаёт одиночный сервис чата для мирового сида.</summary>
    /// <param name="worldSeed">Мировой сид рейса.</param>
    /// <param name="startSimTime">Модельное время старта (обычно 0).</param>
    public ChatSinglePlayerService(ulong worldSeed, double startSimTime = 0.0)
    {
        _seed = SeedHelper.Combine(worldSeed, "text-chat-single");
        double start = double.IsFinite(startSimTime) && startSimTime > 0.0 ? startSimTime : 0.0;
        _nextFeedAt = start + FirstFeedSeconds;
    }

    /// <summary>Модельное время следующей периодической сводки, секунды.</summary>
    public double NextFeedAt => _nextFeedAt;

    /// <summary>Приветственные строки при входе в полёт.</summary>
    public IReadOnlyList<ChatSpawn> Welcome()
    {
        return new[]
        {
            new ChatSpawn(ChatChannel.System, ChatMessageKind.System, "Бортовой чат активен. Y — открыть, /help — команды."),
            new ChatSpawn(ChatChannel.Onboard, ChatMessageKind.Ai, "«Вестник» на связи. Спросите /ai или запросите сводку /news."),
        };
    }

    /// <summary>
    /// Продвигает периодические сводки по модельному времени. За один вызов выдаёт не более
    /// одной записи, чтобы большой скачок времени не залил чат пачкой новостей.
    /// </summary>
    /// <param name="simTime">Текущее модельное время, секунды.</param>
    public IReadOnlyList<ChatSpawn> Tick(double simTime)
    {
        if (!double.IsFinite(simTime) || simTime < _nextFeedAt)
        {
            return Array.Empty<ChatSpawn>();
        }

        _nextFeedAt = simTime + FeedIntervalSeconds;
        ChatSpawn spawn = NextPeriodic();
        return new[] { spawn };
    }

    /// <summary>Выдаёт следующую новость Галнета (внеочередная <c>/news</c>).</summary>
    public ChatSpawn NextNews()
    {
        DeterministicRandom random = NextRandom("news");
        string text = NewsTemplates[random.NextInt(NewsTemplates.Length)];
        return new ChatSpawn(ChatChannel.Onboard, ChatMessageKind.News, text);
    }

    /// <summary>Отвечает на запрос к бортовому ИИ «Вестнику» детерминированно от сида и текста.</summary>
    /// <param name="prompt">Текст вопроса (может быть пустым).</param>
    public ChatSpawn AnswerAi(string? prompt)
    {
        string clean = ChatTextSanitizer.Sanitize(prompt);
        DeterministicRandom random = NextRandom("ai:" + clean);
        string text = AiTemplates[random.NextInt(AiTemplates.Length)];
        return new ChatSpawn(ChatChannel.Onboard, ChatMessageKind.Ai, text);
    }

    /// <summary>
    /// Реакция «Вестника» на реплику игрока в одиночном рейсе: отвечает только на приветствие,
    /// просьбу о помощи/обращение к «Вестнику» и вопросы, чтобы не засорять чат.
    /// </summary>
    /// <param name="text">Реплика игрока.</param>
    /// <param name="channel">Канал, в который писал игрок.</param>
    public IReadOnlyList<ChatSpawn> OnPlayerMessage(string? text, ChatChannel channel)
    {
        string clean = ChatTextSanitizer.Sanitize(text);
        if (clean.Length == 0)
        {
            return Array.Empty<ChatSpawn>();
        }

        string lower = clean.ToLowerInvariant();
        bool addressed = channel == ChatChannel.Onboard
            || lower.Contains("вестник", StringComparison.Ordinal)
            || lower.Contains("привет", StringComparison.Ordinal)
            || lower.Contains("помог", StringComparison.Ordinal)
            || lower.Contains("help", StringComparison.Ordinal)
            || lower.Contains("?", StringComparison.Ordinal);
        if (!addressed)
        {
            return Array.Empty<ChatSpawn>();
        }

        string reply;
        if (lower.Contains("помог", StringComparison.Ordinal))
        {
            reply = "Принято. Подсказка: H — путеводитель, G — стыковка, F — посадка. Если это не помогло — /news, там тоже хаос.";
        }
        else if (lower.Contains("привет", StringComparison.Ordinal))
        {
            reply = "Доброй вахты. Я «Вестник»: слежу за новостями и делаю вид, что всё под контролем.";
        }
        else
        {
            reply = AnswerAi(clean).Text;
        }

        return new[] { new ChatSpawn(ChatChannel.Onboard, ChatMessageKind.Ai, reply) };
    }

    private ChatSpawn NextPeriodic()
    {
        DeterministicRandom random = NextRandom("feed");
        // 2 из 3 сводок — новости Галнета, 1 из 3 — реплика ИИ, чтобы «Вестник» не молчал.
        if (random.NextInt(3) < 2)
        {
            return NextNews();
        }

        return AnswerAi("periodic");
    }

    private DeterministicRandom NextRandom(string tag)
    {
        long serial = _serial++;
        ulong mixed = SeedHelper.Combine(
            SeedHelper.Combine(_seed, tag),
            unchecked((ulong)serial),
            SeedHelper.FromString(tag));
        return new DeterministicRandom(mixed);
    }
}
