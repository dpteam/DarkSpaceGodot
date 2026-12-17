namespace DarkSpace.Core.Npc.Sleep;

/// <summary>Роль NPC в расписании сна (влияет на окно сна, место и чувствительность к пробуждению).</summary>
public enum SleepRole
{
    /// <summary>Сменный работник станции/города.</summary>
    Worker = 0,

    /// <summary>Клерк/делопроизводитель.</summary>
    Clerk = 1,

    /// <summary>Монах/служитель культа.</summary>
    Monk = 2,

    /// <summary>Бармен/работник буфета.</summary>
    Bartender = 3,

    /// <summary>Инженер/техник.</summary>
    Engineer = 4,

    /// <summary>Пассажир/ожидающий рейс.</summary>
    Passenger = 5,

    /// <summary>Охрана/патруль.</summary>
    Guard = 6,

    /// <summary>Медик.</summary>
    Medic = 7,

    /// <summary>Пилот/курсант.</summary>
    Pilot = 8,

    /// <summary>Станционный питомец (кот/пёс-компаньон).</summary>
    Pet = 9,
}

/// <summary>Где NPC спит.</summary>
public enum SleepLocationKind
{
    /// <summary>Койка в кубрике.</summary>
    Bunk = 0,

    /// <summary>Каюта.</summary>
    Cabin = 1,

    /// <summary>Жилой отсек/квартира.</summary>
    Quarters = 2,

    /// <summary>На посту/в служебном помещении.</summary>
    Post = 3,

    /// <summary>На скамейке в зале ожидания.</summary>
    Bench = 4,

    /// <summary>Раскладушка/спальник.</summary>
    Cot = 5,
}

/// <summary>Состояние NPC в цикле сна и пробуждения.</summary>
public enum NpcSleepStateKind
{
    /// <summary>Бодрствует.</summary>
    Awake = 0,

    /// <summary>Спит.</summary>
    Sleeping = 1,

    /// <summary>Просыпается (короткая фаза сразу после пробуждения).</summary>
    Waking = 2,

    /// <summary>Разбужен, но ещё не ворчит (или уже успокоился).</summary>
    Woken = 3,

    /// <summary>Разбужен и недоволен (ворчит, цены/сервис чуть хуже).</summary>
    Grumpy = 4,

    /// <summary>Возвращается ко сну после извинения/угощения/просьбы дать поспать.</summary>
    ReturningToSleep = 5,
}

/// <summary>Способ пробуждения спящего NPC.</summary>
public enum WakeMethod
{
    /// <summary>Обычное интерактивное пробуждение (E/взаимодействие, аккуратный толчок).</summary>
    Interactive = 0,

    /// <summary>Крик в микрофон (громкость+длительность проверяются детектором).</summary>
    MicrophoneShout = 1,

    /// <summary>Резкий шум рядом (уронить что-то, хлопнуть дверью).</summary>
    LoudNoise = 2,

    /// <summary>Сирена/громкое объявление.</summary>
    Siren = 3,

    /// <summary>Толчок/тряхнуть за плечо.</summary>
    Shove = 4,

    /// <summary>Цепочка: разбудил соседний NPC или питомец.</summary>
    NeighborChain = 5,
}

/// <summary>Итог попытки разбудить NPC.</summary>
public enum WakeOutcome
{
    /// <summary>Разбудили спокойно.</summary>
    Woken = 0,

    /// <summary>Разбудили, но NPC недоволен.</summary>
    GrumpyWoken = 1,

    /// <summary>Отказался просыпаться (слишком глубокий сон/«ещё пять минут»).</summary>
    Refused = 2,

    /// <summary>NPC не спит — будить некого.</summary>
    NotSleeping = 3,

    /// <summary>Кулдаун после недавней попытки.</summary>
    Cooldown = 4,

    /// <summary>Слишком тихо/недостаточно громко или некорректный запрос.</summary>
    TooQuiet = 5,

    /// <summary>Превышен лимит пробуждений за сутки.</summary>
    LimitReached = 6,

    /// <summary>Некорректный запрос (неизвестный способ, отрицательное время и т.п.).</summary>
    Invalid = 7,
}

/// <summary>Степень недовольства NPC после пробуждения.</summary>
public enum GrumpinessBand
{
    /// <summary>Спокоен.</summary>
    Calm = 0,

    /// <summary>Слегка недоволен.</summary>
    SlightlyGrumpy = 1,

    /// <summary>Недоволен.</summary>
    Grumpy = 2,

    /// <summary>Очень недоволен (но без агрессии).</summary>
    VeryGrumpy = 3,
}

/// <summary>Социальное действие игрока после неудачного/грубого пробуждения.</summary>
public enum SleepSocialAction
{
    /// <summary>Извиниться.</summary>
    Apology = 0,

    /// <summary>Угостить (кофе/булочка/чай).</summary>
    Treat = 1,

    /// <summary>Дать поспать дальше (вернуть ко сну).</summary>
    LetSleep = 2,
}

/// <summary>Назначения stateless-сидов модуля сна NPC.</summary>
public enum SleepSeedPurpose : ulong
{
    /// <summary>Джиттер окна сна и длительности.</summary>
    ScheduleJitter = 1,

    /// <summary>Выбор реплики при пробуждении.</summary>
    WakeLine = 2,

    /// <summary>Выбор реакции соседа.</summary>
    NeighborLine = 3,

    /// <summary>Выбор записи дневника.</summary>
    DiaryPick = 4,

    /// <summary>Выбор заголовка СМИ.</summary>
    MediaPick = 5,

    /// <summary>Выбор тоста/уведомления.</summary>
    ToastPick = 6,

    /// <summary>Выбор реплики извинения/угощения.</summary>
    SocialLine = 7,

    /// <summary>Вариация храпа/дыхания.</summary>
    SnorePattern = 8,

    /// <summary>Вероятность отказа проснуться (глубокий сон).</summary>
    RefusalRoll = 9,

    /// <summary>Идентификатор состояния сна.</summary>
    StateIdentity = 10,

    /// <summary>Альтернативный «крик» без микрофона.</summary>
    FallbackShout = 11,

    /// <summary>Событие достижения/открытия.</summary>
    AchievementPick = 12,
}

/// <summary>Уровень детализации спящего NPC в бесшовном мире.</summary>
public enum SleepLodLevel
{
    /// <summary>Полная детализация: поза, храп, Zzz, реплики.</summary>
    Full = 0,

    /// <summary>Упрощённый вид: только иконка Zzz/метка.</summary>
    Cheap = 1,

    /// <summary>Скрыт/не стримится (далёкая станция или город).</summary>
    Culled = 2,
}
