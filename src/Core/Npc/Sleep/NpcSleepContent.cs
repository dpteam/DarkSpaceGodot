using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Npc.Sleep;

/// <summary>Данные для TTS-адаптера (текст, голос, темп/высота, категория).</summary>
/// <param name="Text">Текст реплики для озвучки.</param>
/// <param name="SpeakerId">Идентификатор говорящего NPC.</param>
/// <param name="PitchScale">Множитель высоты голоса (сонный — ниже 1).</param>
/// <param name="RateScale">Множитель темпа (сонный — медленнее).</param>
/// <param name="Category">Категория озвучки (например, <c>npc_sleep</c>).</param>
public sealed record SleepTtsHook(string Text, string SpeakerId, float PitchScale, float RateScale, string Category);

/// <summary>Данные для Markov/речевого адаптера: контекст, тег и сид.</summary>
/// <param name="ContextKey">Ключ контекста (<c>npc_sleep_wake</c>, <c>npc_sleep_social</c>).</param>
/// <param name="Tag">Тег настроения/исхода (например, <c>grumpy_woken</c>).</param>
/// <param name="Tone">Предлагаемый тон: 0 — сонный, 1 — ворчливый, 2 — спокойный.</param>
/// <param name="Seed">Детерминированный сид для генерации реплики.</param>
public sealed record SleepMarkovHook(string ContextKey, string Tag, int Tone, ulong Seed);

/// <summary>Запись дневника о сне/пробуждении (данные для будущего адаптера дневника).</summary>
/// <param name="Title">Заголовок записи.</param>
/// <param name="Text">Текст записи.</param>
/// <param name="WeightPermille">Вес/интересность для отбора в дневник (‰).</param>
public sealed record SleepDiaryEntry(string Title, string Text, int WeightPermille);

/// <summary>Заготовка для СМИ/ленты новостей станции.</summary>
/// <param name="Headline">Заголовок.</param>
/// <param name="Body">Короткий текст.</param>
/// <param name="OutletTag">Тег рубрики/издания.</param>
public sealed record SleepMediaHook(string Headline, string Body, string OutletTag);

/// <summary>Заготовка достижения (разблокируется адаптером достижений по событию).</summary>
/// <param name="Id">Стабильный идентификатор достижения.</param>
/// <param name="Title">Название.</param>
/// <param name="Hint">Условие/подсказка.</param>
public sealed record SleepAchievementHook(string Id, string Title, string Hint);

/// <summary>Визуальное состояние спящего NPC для представления (поза, Zzz, храп).</summary>
/// <param name="IsLying">Лежит/сидит в сонной позе.</param>
/// <param name="PoseId">Идентификатор позы (для процедурной анимации).</param>
/// <param name="ZzzVisible">Показывать ли иконку Zzz.</param>
/// <param name="ZzzSymbol">Символ/размер иконки: <c>z</c>, <c>Z</c> или <c>Zz</c>.</param>
/// <param name="ZzzPhase01">Фаза всплытия/пульсации иконки 0…1.</param>
/// <param name="ZzzHeightScale">Высота подъёма иконки (0.6…1.4).</param>
/// <param name="SnoreAmplitude01">Амплитуда дыхания/храпа 0…1.</param>
/// <param name="SnorePhase01">Фаза дыхания 0…1.</param>
/// <param name="MoodGlyph">Короткий глиф настроения после пробуждения (например, <c>zZ</c>, <c>&gt;_&lt;</c>, <c>…</c>).</param>
public readonly record struct SleepVisualState(
    bool IsLying,
    string PoseId,
    bool ZzzVisible,
    string ZzzSymbol,
    float ZzzPhase01,
    float ZzzHeightScale,
    float SnoreAmplitude01,
    float SnorePhase01,
    string MoodGlyph);

/// <summary>Решение LOD/стриминга для спящего NPC в бесшовном мире.</summary>
/// <param name="Level">Уровень детализации.</param>
/// <param name="ShouldStream">Нужно ли держать представление/якорь в памяти.</param>
/// <param name="ShouldSimulate">Нужно ли обновлять позу/храп на этом кадре (полный LOD).</param>
/// <param name="ZzzCardScale">Масштаб карточки-иконки Zzz (0 — скрыта).</param>
/// <param name="DistanceMeters">Входная дистанция, метры.</param>
public readonly record struct SleepLodDecision(
    SleepLodLevel Level,
    bool ShouldStream,
    bool ShouldSimulate,
    float ZzzCardScale,
    float DistanceMeters);

/// <summary>
/// Контент-данные модуля сна: сонные/ворчливые/смешные реплики, реакции соседей,
/// шаблоны дневника/СМИ/тостов/достижений, визуальные параметры и LOD-политика.
/// </summary>
/// <remarks>
/// Все шаблоны — данные, без Godot и без ассетов; выбор детерминирован сидами
/// <see cref="SleepSeeds"/>. Тексты не содержат оскорблений и призывов к агрессии:
/// недовольство выражается ворчанием и снижением цен/качества сервиса.
/// </remarks>
public static class NpcSleepContent
{
    /// <summary>Дистанция полного LOD для спящего NPC в помещении, метры.</summary>
    public const float FullLodDistanceMeters = 10.0f;

    /// <summary>Дистанция упрощённого LOD (только Zzz/метка), метры.</summary>
    public const float CheapLodDistanceMeters = 26.0f;

    /// <summary>Дистанция полного выгружения представления спящего, метры.</summary>
    public const float CullDistanceMeters = 42.0f;

    /// <summary>Дистанция полного LOD для LowSpec, метры.</summary>
    public const float LowSpecFullLodDistanceMeters = 5.0f;

    /// <summary>Дистанция упрощённого LOD для LowSpec, метры.</summary>
    public const float LowSpecCheapLodDistanceMeters = 14.0f;

    /// <summary>Дистанция выгрузки для LowSpec, метры.</summary>
    public const float LowSpecCullDistanceMeters = 24.0f;

    /// <summary>Идентификатор достижения за первое пробуждение любого спящего.</summary>
    public const string FirstWakeAchievementId = "npc_sleep_first_wake";

    /// <summary>Идентификатор достижения за первое пробуждение криком.</summary>
    public const string ShoutWakeAchievementId = "npc_sleep_shout_wake";

    /// <summary>Идентификатор достижения за извинение перед разбуженным.</summary>
    public const string ApologyAchievementId = "npc_sleep_apology";

    /// <summary>Идентификатор достижения за цепочку пробуждения соседей.</summary>
    public const string NeighborChainAchievementId = "npc_sleep_neighbor_chain";

    /// <summary>Каталог достижений модуля (данные для адаптера достижений).</summary>
    public static IReadOnlyList<SleepAchievementHook> Achievements { get; } = new[]
    {
        new SleepAchievementHook(FirstWakeAchievementId, "Подъём!", "Разбудите любого спящего NPC."),
        new SleepAchievementHook(ShoutWakeAchievementId, "Тихий час окончен", "Разбудите спящего NPC криком в микрофон (или кнопкой «Крик»)."),
        new SleepAchievementHook(ApologyAchievementId, "Простите, я не хотел", "Извинитесь перед разбуженным NPC или угостите его."),
        new SleepAchievementHook(NeighborChainAchievementId, "Эхо по койкам", "Разбудите соседа громким криком или сиреной."),
    };

    private static readonly Dictionary<SleepSocialAction, SleepAchievementHook> SocialAchievements = new()
    {
        [SleepSocialAction.Apology] = new SleepAchievementHook(ApologyAchievementId, "Простите, я не хотел", "Извинитесь перед разбуженным NPC или угостите его."),
        [SleepSocialAction.Treat] = new SleepAchievementHook(ApologyAchievementId, "Простите, я не хотел", "Извинитесь перед разбуженным NPC или угостите его."),
    };

    private static readonly string[] SleepyLines =
    {
        "М-м-м… ещё пять минуточек…",
        "А? Станция уже открыта?..",
        "Я только глаза закрыл…",
        "Кто-то сказал «завтрак»?..",
        "Ш-ш-ш… тише, тут спят…",
        "Мне снился тёплый реактор…",
    };

    private static readonly string[] GrumpyLines =
    {
        "Какого чёрта?! Я почти досмотрел сон!",
        "Ну спасибо. Теперь весь день как со станции после смены.",
        "Ты вообще знаешь, что такое тихий час?",
        "Ладно. Но кофе ты мне теперь должен.",
        "Я запомнил. У меня всё записано.",
        "Серьёзно? Из-за тебя я теперь злой, как несмазанная турбина.",
        "В следующий раз буди вежливее. Или не буди.",
    };

    private static readonly string[] ShoutWakeLines =
    {
        "ДА ЧТО Ж ТЫ ОРЁШЬ?! Я ЖЕ НЕ ГЛУХОЙ, Я СПЯЩИЙ!",
        "А-а-а!.. Тьфу ты. Напугал до полусмерти.",
        "Слышу-слышу! Микрофон у тебя громкий, как сирена.",
        "Я проснулся! Молодец! А теперь иди и дай людям поспать.",
    };

    private static readonly string[] RefusalLines =
    {
        "Нет… ещё пять минут…",
        "Не-а. Не в этой жизни.",
        "Отстань, я в отпуске…",
        "М-м-м… попробуй попозже…",
    };

    private static readonly string[] NotSleepingLines =
    {
        "Я и так не сплю. Чего тебе?",
        "Будить некого — я бодрствую.",
        "Смотри-ка, глаза открыты. Уже давно.",
    };

    private static readonly string[] CooldownLines =
    {
        "Секунду, дай хотя бы в себя прийти…",
        "Только что же будили. Не части.",
        "Погоди маленько, я ещё не решил, спать я или нет.",
    };

    private static readonly string[] TooQuietLines =
    {
        "Что-то шепчешь? Я не расслышал.",
        "Потише шёпот — я крепко сплю.",
        "Это был крик? Мой храп громче.",
    };

    private static readonly string[] LimitLines =
    {
        "Всё, лимит пробуждений на сегодня исчерпан. Дай поспать.",
        "Хватит. Я сегодня уже достаточно настрадался.",
    };

    private static readonly string[] ApologyLines =
    {
        "Ладно уж… но больше так не делай.",
        "Извинения приняты. Почти.",
        "М-м… прощаю. Но осадок остался.",
    };

    private static readonly string[] TreatLines =
    {
        "О, булочка!.. Ладно, мир.",
        "Кофе? Ну всё, ты прощён.",
        "Тёплый чай… я почти не ворчу.",
    };

    private static readonly string[] LetSleepLines =
    {
        "Вот это уже разговор. Ухожу обратно в сон.",
        "Спасибо. И не буди больше.",
        "Наконец-то. Спокойной смены.",
    };

    private static readonly string[] NeighborLines =
    {
        "Да что ж вы так орёте?! Тут вообще-то спят!",
        "Хватит шуметь! Я тоже, между прочим, спал!",
        "Кто кричал? Я теперь тоже не выспался.",
        "Ну всё, тихий час отменяется…",
    };

    private static readonly string[] PetLines =
    {
        "Мяу!.. (недовольно поднимает ухо)",
        "Гав! (коротко и без энтузиазма)",
        "Мр-р-р… (переворачивается на другой бок)",
    };

    private static readonly string[] GuardLines =
    {
        "Охрана на связи: тихий час — это святое.",
        "Патруль принял сигнал. Нарушителю — выговор.",
        "Записал в журнал: «шум у скамейки во время сна».",
    };

    private static readonly string[] DiaryTitles =
    {
        "Сон прерван",
        "Тихий час",
        "Пробуждение",
    };

    private static readonly string[] MediaHeadlines =
    {
        "На станции нарушили тихий час",
        "Спящий пассажир подал голос",
        "Крик в зале ожидания: реакция очевидцев",
    };

    /// <summary>Выбирает основную реплику пробуждения по исходу, роли и способу.</summary>
    /// <param name="role">Роль NPC.</param>
    /// <param name="outcome">Исход пробуждения.</param>
    /// <param name="method">Способ.</param>
    /// <param name="root">Корневой сид.</param>
    /// <param name="npcKey">Ключ NPC.</param>
    /// <param name="placeSeed">Сид места.</param>
    /// <param name="slot">Слот.</param>
    /// <param name="gameSecond">Игровая секунда.</param>
    public static string WakeLine(
        SleepRole role,
        WakeOutcome outcome,
        WakeMethod method,
        ulong root,
        ulong npcKey,
        ulong placeSeed,
        long slot,
        long gameSecond)
    {
        string[] pool = outcome switch
        {
            WakeOutcome.GrumpyWoken => GrumpyLines,
            WakeOutcome.Woken => SleepyLines,
            WakeOutcome.Refused => RefusalLines,
            WakeOutcome.NotSleeping => NotSleepingLines,
            WakeOutcome.Cooldown => CooldownLines,
            WakeOutcome.TooQuiet => TooQuietLines,
            WakeOutcome.LimitReached => LimitLines,
            _ => SleepyLines,
        };

        if (method == WakeMethod.MicrophoneShout && outcome is WakeOutcome.GrumpyWoken or WakeOutcome.Woken
            && role is not SleepRole.Pet)
        {
            // Громкий крик получает отдельную «громкую» реплику, даже если NPC в целом не в бешенстве.
            ulong shoutHash = SleepSeeds.For(root, SleepSeedPurpose.WakeLine, npcKey, placeSeed, slot, gameSecond + 97);
            if (SleepSeeds.Permille(shoutHash) < 650)
            {
                pool = ShoutWakeLines;
            }
        }

        ulong hash = SleepSeeds.For(root, SleepSeedPurpose.WakeLine, npcKey, placeSeed, slot, gameSecond);
        string line = Pick(pool, hash);
        if (role == SleepRole.Pet && outcome is WakeOutcome.GrumpyWoken or WakeOutcome.Woken)
        {
            line = Pick(PetLines, hash ^ 0x55UL);
        }

        return line;
    }

    /// <summary>Выбирает вторую (уточняющую) реплику пробуждения или пустую строку.</summary>
    /// <param name="outcome">Исход.</param>
    /// <param name="root">Корневой сид.</param>
    /// <param name="npcKey">Ключ NPC.</param>
    /// <param name="placeSeed">Сид места.</param>
    /// <param name="slot">Слот.</param>
    /// <param name="gameSecond">Игровая секунда.</param>
    public static string FollowUpLine(
        WakeOutcome outcome,
        ulong root,
        ulong npcKey,
        ulong placeSeed,
        long slot,
        long gameSecond)
    {
        ulong hash = SleepSeeds.For(root, SleepSeedPurpose.WakeLine, npcKey, placeSeed, slot + 131, gameSecond);
        return outcome switch
        {
            WakeOutcome.GrumpyWoken when SleepSeeds.Permille(hash) < 600 => "И да, у меня сегодня ещё и смена.",
            WakeOutcome.Woken when SleepSeeds.Permille(hash) < 450 => "Ладно, я уже почти проснулся.",
            WakeOutcome.Refused when SleepSeeds.Permille(hash) < 500 => "…и не смотри так.",
            _ => string.Empty,
        };
    }

    /// <summary>Выбирает реплику соседа/охраны/питомца при цепочке пробуждения.</summary>
    /// <param name="role">Роль соседа.</param>
    /// <param name="root">Корневой сид.</param>
    /// <param name="npcKey">Ключ соседа.</param>
    /// <param name="placeSeed">Сид места.</param>
    /// <param name="slot">Слот.</param>
    /// <param name="gameSecond">Игровая секунда.</param>
    public static string NeighborLine(
        SleepRole role,
        ulong root,
        ulong npcKey,
        ulong placeSeed,
        long slot,
        long gameSecond)
    {
        ulong hash = SleepSeeds.For(root, SleepSeedPurpose.NeighborLine, npcKey, placeSeed, slot, gameSecond);
        if (role == SleepRole.Pet)
        {
            return Pick(PetLines, hash);
        }

        if (role == SleepRole.Guard)
        {
            return Pick(GuardLines, hash);
        }

        return Pick(NeighborLines, hash);
    }

    /// <summary>Выбирает реплику социального действия (извинение/угощение/дать поспать).</summary>
    /// <param name="action">Действие.</param>
    /// <param name="root">Корневой сид.</param>
    /// <param name="npcKey">Ключ NPC.</param>
    /// <param name="placeSeed">Сид места.</param>
    /// <param name="slot">Слот.</param>
    /// <param name="gameSecond">Игровая секунда.</param>
    public static string SocialLine(
        SleepSocialAction action,
        ulong root,
        ulong npcKey,
        ulong placeSeed,
        long slot,
        long gameSecond)
    {
        string[] pool = action switch
        {
            SleepSocialAction.Apology => ApologyLines,
            SleepSocialAction.Treat => TreatLines,
            SleepSocialAction.LetSleep => LetSleepLines,
            _ => ApologyLines,
        };
        ulong hash = SleepSeeds.For(root, SleepSeedPurpose.SocialLine, npcKey, placeSeed, slot, gameSecond);
        return Pick(pool, hash);
    }

    /// <summary>Строит запись дневника о пробуждении.</summary>
    /// <param name="outcome">Исход.</param>
    /// <param name="method">Способ.</param>
    /// <param name="npcName">Имя NPC.</param>
    /// <param name="placeName">Название станции/города.</param>
    /// <param name="root">Корневой сид.</param>
    /// <param name="npcKey">Ключ NPC.</param>
    /// <param name="placeSeed">Сид места.</param>
    /// <param name="slot">Слот.</param>
    /// <param name="gameSecond">Игровая секунда.</param>
    public static SleepDiaryEntry DiaryEntry(
        WakeOutcome outcome,
        WakeMethod method,
        string npcName,
        string placeName,
        ulong root,
        ulong npcKey,
        ulong placeSeed,
        long slot,
        long gameSecond)
    {
        ulong hash = SleepSeeds.For(root, SleepSeedPurpose.DiaryPick, npcKey, placeSeed, slot, gameSecond);
        string title = Pick(DiaryTitles, hash);
        string name = string.IsNullOrWhiteSpace(npcName) ? "NPC" : npcName.Trim();
        string place = string.IsNullOrWhiteSpace(placeName) ? "станции" : placeName.Trim();
        string text = outcome switch
        {
            WakeOutcome.GrumpyWoken => $"На {place}: {name} разбудили ({MethodLabel(method)}). Недоволен, ворчит.",
            WakeOutcome.Woken => $"На {place}: {name} проснулся ({MethodLabel(method)}).",
            WakeOutcome.Refused => $"На {place}: {name} отказался просыпаться ({MethodLabel(method)}).",
            WakeOutcome.TooQuiet => $"На {place}: попытка разбудить {name} вышла слишком тихой.",
            _ => $"На {place}: {name} — {MethodLabel(method)}.",
        };
        int weight = outcome == WakeOutcome.GrumpyWoken ? 450 : 200;
        return new SleepDiaryEntry(title, text, weight);
    }

    /// <summary>Строит заготовку новости/ленты СМИ о пробуждении.</summary>
    /// <param name="outcome">Исход.</param>
    /// <param name="method">Способ.</param>
    /// <param name="npcName">Имя NPC.</param>
    /// <param name="root">Корневой сид.</param>
    /// <param name="npcKey">Ключ NPC.</param>
    /// <param name="placeSeed">Сид места.</param>
    /// <param name="slot">Слот.</param>
    /// <param name="gameSecond">Игровая секунда.</param>
    public static SleepMediaHook MediaHook(
        WakeOutcome outcome,
        WakeMethod method,
        string npcName,
        ulong root,
        ulong npcKey,
        ulong placeSeed,
        long slot,
        long gameSecond)
    {
        ulong hash = SleepSeeds.For(root, SleepSeedPurpose.MediaPick, npcKey, placeSeed, slot, gameSecond);
        string headline = Pick(MediaHeadlines, hash);
        string name = string.IsNullOrWhiteSpace(npcName) ? "спящего" : npcName.Trim();
        string body = outcome == WakeOutcome.GrumpyWoken
            ? $"{name} разбудили способом «{MethodLabel(method)}». Очевидцы утверждают, что тихий час всё ещё существует."
            : $"{name} проснулся. Станция продолжает жить в обычном режиме.";
        return new SleepMediaHook(headline, body, "station_life");
    }

    /// <summary>Строит текст тоста/уведомления для HUD.</summary>
    /// <param name="outcome">Исход.</param>
    /// <param name="npcName">Имя NPC.</param>
    public static string Toast(WakeOutcome outcome, string? npcName)
    {
        string name = string.IsNullOrWhiteSpace(npcName) ? "NPC" : npcName.Trim();
        return outcome switch
        {
            WakeOutcome.Woken => $"{name} проснулся.",
            WakeOutcome.GrumpyWoken => $"{name} разбужен и недоволен.",
            WakeOutcome.Refused => $"{name} отказался просыпаться.",
            WakeOutcome.NotSleeping => $"{name} и так не спит.",
            WakeOutcome.Cooldown => $"{name} просит не частить.",
            WakeOutcome.TooQuiet => $"{name} не услышал: слишком тихо.",
            WakeOutcome.LimitReached => $"{name} больше не даст себя будить сегодня.",
            WakeOutcome.Invalid => "Некорректная попытка пробуждения.",
            _ => "Ничего не произошло.",
        };
    }

    /// <summary>Подбирает достижение по событию (или <see langword="null"/>, если не положено).</summary>
    /// <param name="outcome">Исход.</param>
    /// <param name="method">Способ.</param>
    /// <param name="neighborChain">Была ли цепочка соседей.</param>
    /// <param name="totalWakes">Сколько раз этого NPC будили (для первого пробуждения криком — по факту способа).</param>
    public static SleepAchievementHook? AchievementFor(
        WakeOutcome outcome,
        WakeMethod method,
        bool neighborChain,
        int totalWakes)
    {
        if (outcome is not (WakeOutcome.Woken or WakeOutcome.GrumpyWoken))
        {
            return null;
        }

        if (neighborChain)
        {
            return Achievements[3];
        }

        if (method == WakeMethod.MicrophoneShout)
        {
            return Achievements[1];
        }

        return totalWakes <= 1 ? Achievements[0] : null;
    }

    /// <summary>Подбирает достижение за социальное действие (извинение/угощение).</summary>
    /// <param name="action">Социальное действие.</param>
    public static SleepAchievementHook? AchievementForSocial(SleepSocialAction action)
        => SocialAchievements.TryGetValue(action, out SleepAchievementHook? hook) ? hook : null;

    /// <summary>Строит TTS-хук для реплики (данные, без вызова движка).</summary>
    /// <param name="npcId">Идентификатор NPC.</param>
    /// <param name="text">Текст.</param>
    /// <param name="grumpy">Ворчливый ли тон.</param>
    /// <param name="sleepy">Сонный ли тон.</param>
    public static SleepTtsHook TtsHookFor(string npcId, string text, bool grumpy, bool sleepy)
    {
        float pitch = grumpy ? 1.04f : sleepy ? 0.9f : 1.0f;
        float rate = grumpy ? 1.02f : sleepy ? 0.86f : 0.95f;
        return new SleepTtsHook(text, npcId, pitch, rate, "npc_sleep");
    }

    /// <summary>Строит Markov-хук по исходу и способу.</summary>
    /// <param name="outcome">Исход.</param>
    /// <param name="method">Способ.</param>
    /// <param name="seed">Детерминированный сид.</param>
    public static SleepMarkovHook MarkovHookFor(WakeOutcome outcome, WakeMethod method, ulong seed)
    {
        int tone = outcome == WakeOutcome.GrumpyWoken ? 1 : outcome == WakeOutcome.Woken ? 0 : 2;
        return new SleepMarkovHook("npc_sleep_wake", $"{outcome.ToString().ToLowerInvariant()}_{method.ToString().ToLowerInvariant()}", tone, seed);
    }

    /// <summary>Вычисляет визуальное состояние спящего/разбуженного NPC.</summary>
    /// <param name="record">Запись NPC.</param>
    /// <param name="root">Корневой сид.</param>
    /// <param name="placeSeed">Сид места.</param>
    /// <param name="gameSecond">Игровая секунда.</param>
    public static SleepVisualState VisualFor(NpcSleepRecord record, ulong root, ulong placeSeed, long gameSecond)
    {
        if (record is null)
        {
            return new SleepVisualState(false, "idle", false, string.Empty, 0.0f, 1.0f, 0.0f, 0.0f, string.Empty);
        }

        bool asleep = record.State is NpcSleepStateKind.Sleeping or NpcSleepStateKind.ReturningToSleep;
        string poseId = asleep ? PoseFor(record.Location, record.Role) : record.State == NpcSleepStateKind.Grumpy ? "grumpy_stand" : "idle";
        if (!asleep)
        {
            string glyph = record.State switch
            {
                NpcSleepStateKind.Waking => "o_O",
                NpcSleepStateKind.Woken => "…",
                NpcSleepStateKind.Grumpy => ">_<",
                _ => string.Empty,
            };
            return new SleepVisualState(false, poseId, false, string.Empty, 0.0f, 1.0f, 0.0f, 0.0f, glyph);
        }

        ulong snoreHash = SleepSeeds.For(root, SleepSeedPurpose.SnorePattern, SleepSeeds.NpcKey(record.NpcId), placeSeed, record.Slot, gameSecond / 4);
        float period = 3.2f + (SleepSeeds.Permille(snoreHash) / 1000.0f * 1.6f);
        double localSeconds = gameSecond - record.SleepStartedAt;
        float phase = (float)(((localSeconds % period) + period) % period / period);
        float amplitude = 0.35f + (SleepSeeds.Permille(snoreHash) / 1000.0f * 0.5f);
        float sin = MathF.Sin(phase * MathF.PI * 2.0f);
        float snore = Math.Clamp(amplitude * (0.5f + 0.5f * sin), 0.0f, 1.0f);
        float zzzPhase = (float)(((gameSecond % 5) + 5) % 5 / 5.0);
        string symbol = zzzPhase < 0.34f ? "z" : zzzPhase < 0.67f ? "Z" : "Zz";
        float height = 0.6f + (zzzPhase * 0.8f);
        return new SleepVisualState(
            true,
            poseId,
            true,
            symbol,
            zzzPhase,
            height,
            snore,
            phase,
            "zZ");
    }

    /// <summary>Оценивает LOD и стриминг спящего NPC по дистанции и пресету LowSpec.</summary>
    /// <param name="distanceMeters">Дистанция от камеры/игрока до якоря NPC, метры.</param>
    /// <param name="lowSpec">Включён ли пресет LowSpec.</param>
    public static SleepLodDecision EvaluateLod(float distanceMeters, bool lowSpec)
    {
        if (!float.IsFinite(distanceMeters))
        {
            return new SleepLodDecision(SleepLodLevel.Culled, false, false, 0.0f, CullDistanceMeters);
        }

        float distance = Math.Max(0.0f, distanceMeters);
        float full = lowSpec ? LowSpecFullLodDistanceMeters : FullLodDistanceMeters;
        float cheap = lowSpec ? LowSpecCheapLodDistanceMeters : CheapLodDistanceMeters;
        float cull = lowSpec ? LowSpecCullDistanceMeters : CullDistanceMeters;
        if (distance > cull)
        {
            return new SleepLodDecision(SleepLodLevel.Culled, false, false, 0.0f, distance);
        }

        if (distance > cheap)
        {
            return new SleepLodDecision(SleepLodLevel.Cheap, true, false, 0.6f, distance);
        }

        if (distance > full)
        {
            float t = (distance - full) / Math.Max(0.001f, cheap - full);
            return new SleepLodDecision(SleepLodLevel.Full, true, true, 0.85f - (0.25f * t), distance);
        }

        return new SleepLodDecision(SleepLodLevel.Full, true, true, 1.0f, distance);
    }

    /// <summary>Возвращает стабильный путь якоря спящего NPC в иерархии бесшовного мира.</summary>
    /// <param name="stationOrCityId">Идентификатор станции/города.</param>
    /// <param name="npcId">Идентификатор NPC.</param>
    public static string AnchorPath(string stationOrCityId, string npcId)
    {
        string place = string.IsNullOrWhiteSpace(stationOrCityId) ? "place" : stationOrCityId.Trim();
        string npc = string.IsNullOrWhiteSpace(npcId) ? "npc" : npcId.Trim();
        return $"station/{place}/npc/{npc}/sleep";
    }

    private static string PoseFor(SleepLocationKind location, SleepRole role)
    {
        if (role == SleepRole.Pet)
        {
            return "sleep_curl";
        }

        return location switch
        {
            SleepLocationKind.Bench => "sleep_bench",
            SleepLocationKind.Bunk => "sleep_bunk",
            SleepLocationKind.Cabin => "sleep_cabin",
            SleepLocationKind.Post => "sleep_post",
            SleepLocationKind.Cot => "sleep_cot",
            _ => "sleep_quarters",
        };
    }

    private static string MethodLabel(WakeMethod method) => method switch
    {
        WakeMethod.Interactive => "вежливо потрясли за плечо",
        WakeMethod.MicrophoneShout => "крик в микрофон",
        WakeMethod.LoudNoise => "резкий шум",
        WakeMethod.Siren => "сирена",
        WakeMethod.Shove => "толчок",
        WakeMethod.NeighborChain => "разбудил сосед",
        _ => "неизвестно",
    };

    private static string Pick(string[] pool, ulong hash) => pool[SleepSeeds.Range(hash, 0, pool.Length)];
}
