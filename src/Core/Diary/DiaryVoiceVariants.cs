using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Diary;

/// <summary>Вид реплики голоса дневника.</summary>
public enum DiaryVoiceSlot
{
    /// <summary>Приветствие при открытии панели или сводки.</summary>
    Greeting = 0,

    /// <summary>Подпись в конце записи/сводки.</summary>
    Farewell = 1,

    /// <summary>Короткая шутка о вахте/корабле/космосе.</summary>
    Quip = 2,

    /// <summary>Подсказка для пустого дневника.</summary>
    EmptyHint = 3,
}

/// <summary>
/// Дополнительные голосовые варианты дневника: приветствия, подписи, шутки вахты и
/// подсказки пустого экрана для каждого из шести тонов.
/// </summary>
/// <remarks>
/// <para>
/// Это не дублирование <see cref="DiaryNarrator"/>: рассказчик пишет тексты автозаписей по
/// событиям, а голос добавляет короткие реплики вокруг списка/сводки и позволяет переключать
/// тон по кругу. Варианты выбираются детерминированно от <c>(worldSeed, слот, секунда, тон)</c>
/// через <see cref="DiarySeeds"/>; один и тот же мир и момент дают одну и ту же фразу.
/// </para>
/// <para>
/// Шутки направлены на ситуацию, вахту, корабль, Архитектора, пиратов и рассказчика, а не на
/// реальных людей и группы. Все строки проходят <see cref="DiarySafety"/>.
/// </para>
/// </remarks>
public static class DiaryVoice
{
    private static readonly DiaryTone[] Tones =
    {
        DiaryTone.DryLog,
        DiaryTone.TiredPilot,
        DiaryTone.Tabloid,
        DiaryTone.Propaganda,
        DiaryTone.Architect,
        DiaryTone.Pirate,
    };

    private static readonly string[] DryLogGreetings =
    {
        "Бортжурнал открыт. Эмоции отключены за ненадобностью.",
        "Запись начата. Всё, что ниже, считается фактом.",
        "Журнал на связи. Комментировать не обязано.",
        "Вахта зафиксирована. Продолжаем по регламенту.",
    };

    private static readonly string[] DryLogFarewells =
    {
        "Конец записи. Спорить с журналом бессмысленно.",
        "Запись закрыта. Следующая — по расписанию.",
        "Журнал сохраняет молчание и делает вид, что так и задумано.",
        "На этом факты заканчиваются. Мнения не принимаются.",
    };

    private static readonly string[] DryLogQuips =
    {
        "Вакуум не жалуется — и мы не будем.",
        "Корабль гудит ровно, значит, ещё не всё потеряно.",
        "Архитектор наблюдает. Мы делаем вид, что не замечаем.",
        "Пираты где-то рядом. Это тоже часть расписания.",
    };

    private static readonly string[] DryLogEmptyHints =
    {
        "Журнал пуст. Это временно и почти прилично.",
        "Ни одной записи. Начните с факта — он не обидится.",
        "Пусто. Даже Архитектору пока нечего комментировать.",
        "Записей нет. Тишина в журнале — тоже данные.",
    };

    private static readonly string[] TiredPilotGreetings =
    {
        "Смена продолжается. Кофе кончился ещё до открытия журнала.",
        "Открываю дневник. Надеюсь, сегодня без сенсаций.",
        "Ещё одна страница в вакууме. Погнали.",
        "Пилот на связи, хотя это вопрос спорный.",
    };

    private static readonly string[] TiredPilotFarewells =
    {
        "Всё, закрываю. Где-то там мой отдых, точно помню.",
        "Запись окончена. План — дожить до следующей.",
        "Хватит на сегодня. Вакуум подождёт, он терпеливый.",
        "Конец страницы. Кружка пуста, надежда держится.",
    };

    private static readonly string[] TiredPilotQuips =
    {
        "Кажется, вакуум уже смеётся первым.",
        "Ещё одна вахта, ещё одна кружка, ещё одна причина не спать.",
        "Корабль держится. Я тоже, в основном.",
        "Когда-нибудь я это перечитаю и посмеюсь. Наверное.",
    };

    private static readonly string[] TiredPilotEmptyHints =
    {
        "Пока пусто. Запишите хоть что-нибудь — потом будет смешно.",
        "Ни строчки. Даже уставший пилот что-то да черкнёт.",
        "Тут тихо. Заварите чай и начните с плана на смену.",
        "Пустой дневник. Это единственное место, где нет аврала.",
    };

    private static readonly string[] TabloidGreetings =
    {
        "СЕНСАЦИЯ! Дневник открыт, и мы уже всё придумали!",
        "ЭКСКЛЮЗИВ! Всё, что вы сейчас прочитаете, — правда*. (*возможно)",
        "ШОК! Пилот снова ведёт записи!",
        "МОЛНИЯ! Бортжурнал вышел в эфир без цензуры!",
    };

    private static readonly string[] TabloidFarewells =
    {
        "Следите за развитием! Мы тоже, но позже.",
        "Подробности будут! Обещаем, что-нибудь придумаем.",
        "Редакция уходит на вахту. Не переключайтесь!",
        "Тираж закрыт! Очевидцев так и не нашли.",
    };

    private static readonly string[] TabloidQuips =
    {
        "Очевидцы молчат, но мы уже знаем, что они в шоке!",
        "Источник новости — мы сами, и это лучший источник!",
        "Космос в панике! Ну, по крайней мере, мы так написали!",
        "Пираты в ярости! Или в восторге! Решим завтра!",
    };

    private static readonly string[] TabloidEmptyHints =
    {
        "ПУСТО! Но это же сенсация: пилот ничего не записал!",
        "Ни одной заметки! Редакция требует срочных подробностей!",
        "Дневник пуст! Читатели ждут, а мы — вдохновения!",
        "Тишина! Но мы уже готовим три заголовка про неё!",
    };

    private static readonly string[] PropagandaGreetings =
    {
        "Личный журнал открыт. Дисциплина — наше всё.",
        "Вахта зафиксирована. Работаем дальше.",
        "Бортжурнал готов к трудовым подвигам.",
        "С гордостью сообщаем: журнал открыт в установленном порядке.",
    };

    private static readonly string[] PropagandaFarewells =
    {
        "Запись закрыта. План исполнен в срок.",
        "Гордимся в установленном порядке. Работаем дальше.",
        "Конец строки. Архитектор видит усердие.",
        "Журнал закрыт. Критиков нет — критиков нет.",
    };

    private static readonly string[] PropagandaQuips =
    {
        "Вакуум — союзник дисциплины: он не отвлекает.",
        "Архитектор наблюдает. Это повышает бдительность.",
        "Пираты — пережиток неорганизованности.",
        "Каждая запись — маленький вклад в большую летопись.",
    };

    private static readonly string[] PropagandaEmptyHints =
    {
        "Журнал пуст. Исправим в установленном порядке.",
        "Записей нет. Начните с плана — план всегда пригодится.",
        "Пустую страницу заполнит дисциплина.",
        "Отсутствие записей — временное. Работаем дальше.",
    };

    private static readonly string[] ArchitectGreetings =
    {
        "Мы открыли вашу летопись. Не благодарите.",
        "Наблюдаем. Вы всё ещё считаете это важным.",
        "Журнал смертного открыт. Мы запомним пару строк.",
        "Мы здесь. Продолжайте, смертный.",
    };

    private static readonly string[] ArchitectFarewells =
    {
        "Мы подождём. Это ничего не меняет.",
        "Запись окончена. Так было и так будет.",
        "Мы сохранили ваши слова. На всякий случай.",
        "Интересно, но не слишком. До следующей страницы.",
    };

    private static readonly string[] ArchitectQuips =
    {
        "Смертные пишут летописи. Мы предпочитаем читать.",
        "Ваш корабль меньше нашей мысли о нём.",
        "Пираты тоже смертны. Это их главное достижение.",
        "Историю творят мелкие существа, пока мы смотрим.",
    };

    private static readonly string[] ArchitectEmptyHints =
    {
        "Страница пуста. Это лучше многого из того, что вы пишете.",
        "Записей нет. Мы уже успели этим заинтересоваться.",
        "Пусто. Начните с чего-нибудь, что мы сочтём забавным.",
        "Тишина в летописи смертного. Редкое зрелище.",
    };

    private static readonly string[] PirateGreetings =
    {
        "Бортжурнал открыт, свидетелей всё равно нет.",
        "Йо-хо! Пишем, пока никто не отобрал перо.",
        "Дневник на борту. Карманы шире, мысли наглее.",
        "Открываем без свидетелей и лишних вопросов.",
    };

    private static readonly string[] PirateFarewells =
    {
        "Запишемся — потом посмеёмся.",
        "Закрываем. Все живы, значит, день удался.",
        "Конец страницы. Продолжаем улыбаться и не оборачиваться.",
        "И это ещё не худшая сделка с дневником.",
    };

    private static readonly string[] PirateQuips =
    {
        "Держим порох сухим, а улыбки — наглыми.",
        "Архитектор смотрит? Пусть смотрит, билеты всё равно наши.",
        "Пират пирата в дневнике не выдаёт.",
        "Ставка сделана, отступать некуда — разве что красиво.",
    };

    private static readonly string[] PirateEmptyHints =
    {
        "Пустой дневник — как пустой трюм: есть куда насыпать.",
        "Ни строчки. Начни с добычи, что ли.",
        "Тут пока тихо. Даже пираты удивлены.",
        "Пусто. Запиши план, пока его не украли.",
    };

    /// <summary>Все тоны в порядке переключения.</summary>
    public static IReadOnlyList<DiaryTone> ToneOrder => Tones;

    /// <summary>Следующий тон по кругу.</summary>
    /// <param name="tone">Текущий тон.</param>
    /// <param name="delta">Сдвиг (может быть отрицательным).</param>
    public static DiaryTone CycleTone(DiaryTone tone, int delta = 1)
    {
        int index = 0;
        for (int i = 0; i < Tones.Length; i++)
        {
            if (Tones[i] == tone)
            {
                index = i;
                break;
            }
        }

        int count = Tones.Length;
        index = ((index + delta) % count + count) % count;
        return Tones[index];
    }

    /// <summary>Возвращает реплику голоса для тона и слота (детерминированно).</summary>
    /// <param name="tone">Тон дневника.</param>
    /// <param name="slot">Слот реплики.</param>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="gameSecond">Игровая секунда.</param>
    /// <param name="indexSalt">Дополнительный сдвиг (например, номер группы/главы).</param>
    public static string Line(DiaryTone tone, DiaryVoiceSlot slot, ulong worldSeed, long gameSecond, int indexSalt = 0)
    {
        IReadOnlyList<string> variants = Patterns(tone, slot);
        ulong root = DiarySeeds.Root(worldSeed);
        ulong seed = DiarySeeds.For(
            root,
            DiarySeedPurpose.VoiceVariant,
            (ulong)((int)slot + 1),
            Math.Max(0L, gameSecond),
            (int)(uint)tone + (indexSalt * 17));
        int index = DiarySeeds.Range(seed, 0, variants.Count);
        return DiarySafety.Sanitize(variants[index], DiaryEntry.MaxTitleLength);
    }

    /// <summary>Приветствие тона.</summary>
    /// <param name="tone">Тон.</param>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="gameSecond">Игровая секунда.</param>
    /// <param name="indexSalt">Дополнительный сдвиг.</param>
    public static string Greeting(DiaryTone tone, ulong worldSeed, long gameSecond, int indexSalt = 0)
        => Line(tone, DiaryVoiceSlot.Greeting, worldSeed, gameSecond, indexSalt);

    /// <summary>Подпись тона.</summary>
    /// <param name="tone">Тон.</param>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="gameSecond">Игровая секунда.</param>
    /// <param name="indexSalt">Дополнительный сдвиг.</param>
    public static string Farewell(DiaryTone tone, ulong worldSeed, long gameSecond, int indexSalt = 0)
        => Line(tone, DiaryVoiceSlot.Farewell, worldSeed, gameSecond, indexSalt);

    /// <summary>Короткая шутка о вахте/космосе.</summary>
    /// <param name="tone">Тон.</param>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="gameSecond">Игровая секунда.</param>
    /// <param name="indexSalt">Дополнительный сдвиг.</param>
    public static string Quip(DiaryTone tone, ulong worldSeed, long gameSecond, int indexSalt = 0)
        => Line(tone, DiaryVoiceSlot.Quip, worldSeed, gameSecond, indexSalt);

    /// <summary>Подсказка пустого дневника.</summary>
    /// <param name="tone">Тон.</param>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="gameSecond">Игровая секунда.</param>
    /// <param name="indexSalt">Дополнительный сдвиг.</param>
    public static string EmptyHint(DiaryTone tone, ulong worldSeed, long gameSecond, int indexSalt = 0)
        => Line(tone, DiaryVoiceSlot.EmptyHint, worldSeed, gameSecond, indexSalt);

    /// <summary>Строка шапки: «ТОН · приветствие».</summary>
    /// <param name="tone">Тон.</param>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="gameSecond">Игровая секунда.</param>
    public static string Header(DiaryTone tone, ulong worldSeed, long gameSecond)
        => DiaryText.ToneShortLabel(tone) + " · " + Greeting(tone, worldSeed, gameSecond);

    /// <summary>Возвращает шаблоны реплик тона и слота.</summary>
    /// <param name="tone">Тон.</param>
    /// <param name="slot">Слот реплики.</param>
    public static IReadOnlyList<string> Patterns(DiaryTone tone, DiaryVoiceSlot slot) => slot switch
    {
        DiaryVoiceSlot.Greeting => Greetings(tone),
        DiaryVoiceSlot.Farewell => Farewells(tone),
        DiaryVoiceSlot.Quip => Quips(tone),
        DiaryVoiceSlot.EmptyHint => EmptyHints(tone),
        _ => Greetings(tone),
    };

    /// <summary>Приветствия тона.</summary>
    /// <param name="tone">Тон.</param>
    public static IReadOnlyList<string> Greetings(DiaryTone tone) => tone switch
    {
        DiaryTone.TiredPilot => TiredPilotGreetings,
        DiaryTone.Tabloid => TabloidGreetings,
        DiaryTone.Propaganda => PropagandaGreetings,
        DiaryTone.Architect => ArchitectGreetings,
        DiaryTone.Pirate => PirateGreetings,
        _ => DryLogGreetings,
    };

    /// <summary>Подписи тона.</summary>
    /// <param name="tone">Тон.</param>
    public static IReadOnlyList<string> Farewells(DiaryTone tone) => tone switch
    {
        DiaryTone.TiredPilot => TiredPilotFarewells,
        DiaryTone.Tabloid => TabloidFarewells,
        DiaryTone.Propaganda => PropagandaFarewells,
        DiaryTone.Architect => ArchitectFarewells,
        DiaryTone.Pirate => PirateFarewells,
        _ => DryLogFarewells,
    };

    /// <summary>Шутки вахты тона.</summary>
    /// <param name="tone">Тон.</param>
    public static IReadOnlyList<string> Quips(DiaryTone tone) => tone switch
    {
        DiaryTone.TiredPilot => TiredPilotQuips,
        DiaryTone.Tabloid => TabloidQuips,
        DiaryTone.Propaganda => PropagandaQuips,
        DiaryTone.Architect => ArchitectQuips,
        DiaryTone.Pirate => PirateQuips,
        _ => DryLogQuips,
    };

    /// <summary>Подсказки пустого дневника для тона.</summary>
    /// <param name="tone">Тон.</param>
    public static IReadOnlyList<string> EmptyHints(DiaryTone tone) => tone switch
    {
        DiaryTone.TiredPilot => TiredPilotEmptyHints,
        DiaryTone.Tabloid => TabloidEmptyHints,
        DiaryTone.Propaganda => PropagandaEmptyHints,
        DiaryTone.Architect => ArchitectEmptyHints,
        DiaryTone.Pirate => PirateEmptyHints,
        _ => DryLogEmptyHints,
    };
}
