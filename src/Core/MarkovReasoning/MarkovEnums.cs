namespace DarkSpace.Core.MarkovReasoning;

/// <summary>Тип мысли/реплики NPC: тематический корпус, из которого строится цепь Маркова.</summary>
/// <remarks>
/// Значения стабильны и входят в JSON-сохранение: новые типы добавляются только в конец
/// перечисления, чтобы старые сейвы читались без миграции.
/// </remarks>
public enum MarkovThoughtKind
{
    /// <summary>Бытовые мысли: смена, паёк, очередь, койка.</summary>
    Everyday = 0,

    /// <summary>Работа: реактор, гидравлика, стыковка, регламент.</summary>
    Work = 1,

    /// <summary>Вера: Великий Архитектор, обряд, храм, реликвия.</summary>
    Faith = 2,

    /// <summary>Слухи: кто что слышал и кому это выгодно.</summary>
    Rumor = 3,

    /// <summary>Новости: сводки, Галнет, рынок, сектор.</summary>
    News = 4,

    /// <summary>Страх: тени, шум, сирена, вакуум.</summary>
    Fear = 5,

    /// <summary>Радость: праздник, музыка, удачная смена.</summary>
    Joy = 6,

    /// <summary>Агрессия: обида, долг, ссора, угроза.</summary>
    Aggression = 7,

    /// <summary>Торговля: цена, товар, караван, пошлина.</summary>
    Trade = 8,

    /// <summary>Война: фронт, патруль, рейд, приказ.</summary>
    War = 9,

    /// <summary>Любовь: письмо, взгляд, обещание, память.</summary>
    Love = 10,

    /// <summary>Философия: пустота, смысл, время, машина.</summary>
    Philosophy = 11,

    /// <summary>Сплетни: кто с кем, кто кому и за сколько.</summary>
    Gossip = 12,

    /// <summary>Сны: странные образы и обрывки памяти.</summary>
    Dream = 13,

    /// <summary>Пьяные мысли: бар, стакан, «ещё по одной».</summary>
    Drunk = 14,

    /// <summary>Пропаганда: долг, порядок, враг, граница.</summary>
    Propaganda = 15,

    /// <summary>Детские мысли: мама, игрушка, двор, сказка.</summary>
    Children = 16,

    /// <summary>Племенные мысли: огонь, охота, предок, тотем.</summary>
    Tribal = 17,

    /// <summary>Машинные мысли: протокол, контур, датчик, цикл.</summary>
    Machine = 18,

    /// <summary>Скорбь: имя, память, список, тишина.</summary>
    Grief = 19,
}

/// <summary>Стиль корпуса: как строятся фразы (длина, частицы, ритм).</summary>
public enum MarkovCorpusStyle
{
    /// <summary>Рубленые короткие фразы.</summary>
    Terse = 0,

    /// <summary>Обычная разговорная речь.</summary>
    Plain = 1,

    /// <summary>Формальный/канцелярский стиль.</summary>
    Formal = 2,

    /// <summary>Поэтичный, с образами и паузами.</summary>
    Poetic = 3,

    /// <summary>Сленг и грубая уличная речь.</summary>
    Slangy = 4,

    /// <summary>Архаичный/ритуальный стиль.</summary>
    Archaic = 5,

    /// <summary>Технический стиль: показания, допуски, протоколы.</summary>
    Technical = 6,

    /// <summary>Пророческий стиль: знамения и «сказано».</summary>
    Prophetic = 7,

    /// <summary>Детский стиль: простые фразы и восклицания.</summary>
    Childish = 8,

    /// <summary>Военный стиль: приказы и сводки.</summary>
    Military = 9,
}

/// <summary>Тон мысли/реплики для подбора реплик и будущей озвучки.</summary>
public enum MarkovTone
{
    /// <summary>Нейтральный.</summary>
    Neutral = 0,

    /// <summary>Тёплый.</summary>
    Warm = 1,

    /// <summary>Сухой.</summary>
    Dry = 2,

    /// <summary>Агрессивный.</summary>
    Aggressive = 3,

    /// <summary>Испуганный.</summary>
    Fearful = 4,

    /// <summary>Благоговейный.</summary>
    Reverent = 5,

    /// <summary>Насмешливый.</summary>
    Wry = 6,

    /// <summary>Пьяный.</summary>
    Drunk = 7,

    /// <summary>Нежный.</summary>
    Tender = 8,
}

/// <summary>Тема разговора NPC друг с другом.</summary>
public enum ConversationTopic
{
    /// <summary>Ни о чём: погода, смена, мелкие новости.</summary>
    SmallTalk = 0,

    /// <summary>Работа и смены.</summary>
    Work = 1,

    /// <summary>Торговля и цены.</summary>
    Trade = 2,

    /// <summary>Новости сектора.</summary>
    News = 3,

    /// <summary>Слухи и непроверенные истории.</summary>
    Rumor = 4,

    /// <summary>Вера и обряды.</summary>
    Faith = 5,

    /// <summary>Война и фронт.</summary>
    War = 6,

    /// <summary>Политика и власть.</summary>
    Politics = 7,

    /// <summary>Семья и дом.</summary>
    Family = 8,

    /// <summary>Любовь и отношения.</summary>
    Love = 9,

    /// <summary>Сплетни о знакомых.</summary>
    Gossip = 10,

    /// <summary>Философия и смысл.</summary>
    Philosophy = 11,

    /// <summary>Погода и условия на поверхности.</summary>
    Weather = 12,

    /// <summary>Корабли, рейсы и грузы.</summary>
    Ship = 13,

    /// <summary>Страх и тревога.</summary>
    Fear = 14,

    /// <summary>Набор в экипаж, клан или партию.</summary>
    Recruitment = 15,
}

/// <summary>Итог разговора NPC (как данные, без изменения мира).</summary>
public enum ConversationOutcome
{
    /// <summary>Дружеская беседа.</summary>
    Friendly = 0,

    /// <summary>Нейтральный обмен репликами.</summary>
    Neutral = 1,

    /// <summary>Напряжённый разговор.</summary>
    Tense = 2,

    /// <summary>Открытая враждебность.</summary>
    Hostile = 3,

    /// <summary>Неловкое молчание (язык, вера, характер).</summary>
    Awkward = 4,

    /// <summary>Романтическая нота.</summary>
    Romantic = 5,

    /// <summary>Сделка состоялась (намерение, без транзакции).</summary>
    TradeAgreed = 6,

    /// <summary>Обмен новостями/слухами.</summary>
    Informative = 7,
}

/// <summary>Вид эффекта разговора (передаётся миру как данные, не применяется здесь).</summary>
public enum ConversationEffectKind
{
    /// <summary>Слух расходится дальше.</summary>
    RumorSpread = 0,

    /// <summary>Участники обменялись новостью.</summary>
    NewsShare = 1,

    /// <summary>Сдвиг настроения участника.</summary>
    MoodShift = 2,

    /// <summary>Сдвиг отношений между участниками.</summary>
    RelationShift = 3,

    /// <summary>Намерение торговать/обменять.</summary>
    TradeIntent = 4,

    /// <summary>Риск конфликта/драки.</summary>
    ConflictRisk = 5,

    /// <summary>Сигнал A-Life (например, «здесь неспокойно»).</summary>
    ALifeSignal = 6,

    /// <summary>Сдвиг доверия.</summary>
    TrustShift = 7,
}

/// <summary>Место разговора: влияет на темы, громкость и видимость облачков.</summary>
public enum SpeechPlaceKind
{
    /// <summary>Хаб/привокзальная площадь станции.</summary>
    StationHub = 0,

    /// <summary>Улица города или купола.</summary>
    Street = 1,

    /// <summary>Внутри корабля.</summary>
    ShipInterior = 2,

    /// <summary>Поверхность планеты.</summary>
    Surface = 3,

    /// <summary>Рынок.</summary>
    Market = 4,

    /// <summary>Храм.</summary>
    Temple = 5,

    /// <summary>Бар.</summary>
    Bar = 6,

    /// <summary>Док/ангар.</summary>
    Dock = 7,
}

/// <summary>Уровень детализации текстового облачка (LOD по дистанции).</summary>
public enum BubbleLod
{
    /// <summary>Полный чёткий текст.</summary>
    Full = 0,

    /// <summary>Бледный укороченный текст.</summary>
    Dimmed = 1,

    /// <summary>Только «…».</summary>
    Ellipsis = 2,

    /// <summary>Облачко скрыто.</summary>
    Hidden = 3,
}

/// <summary>Причина, по которой облачка скрыты или урезаны.</summary>
public enum BubbleSuppressionReason
{
    /// <summary>Подавления нет.</summary>
    None = 0,

    /// <summary>Бой: облачка выключены, чтобы не засорять экран.</summary>
    Combat = 1,

    /// <summary>Пауза.</summary>
    Paused = 2,

    /// <summary>Открыто модальное окно/диалог.</summary>
    Modal = 3,

    /// <summary>Игрок мёртв/без сознания.</summary>
    PlayerDead = 4,

    /// <summary>Все источники слишком далеко.</summary>
    Distance = 5,

    /// <summary>Лимит облачков на экране.</summary>
    ScreenLimit = 6,

    /// <summary>Приоритет ниже порога.</summary>
    LowPriority = 7,
}

/// <summary>Источник пополнения корпуса (событие мира, разговор, мутация).</summary>
public enum MarkovOrigin
{
    /// <summary>Базовый сид-корпус.</summary>
    Seed = 0,

    /// <summary>Мутация существующей фразы.</summary>
    Mutation = 1,

    /// <summary>Диалектное/сленговое смещение.</summary>
    Dialect = 2,

    /// <summary>Новости.</summary>
    News = 3,

    /// <summary>Война.</summary>
    War = 4,

    /// <summary>Религия.</summary>
    Religion = 5,

    /// <summary>Разговор NPC.</summary>
    Conversation = 6,

    /// <summary>Рынок/торговля.</summary>
    Market = 7,

    /// <summary>Бедствие.</summary>
    Disaster = 8,

    /// <summary>Праздник.</summary>
    Festival = 9,

    /// <summary>Пропаганда.</summary>
    Propaganda = 10,

    /// <summary>Слух.</summary>
    Rumor = 11,

    /// <summary>Сон.</summary>
    Dream = 12,

    /// <summary>Дорога/рейс.</summary>
    Travel = 13,
}

/// <summary>Разборчивость голоса на дистанции (для субтитров и приоритетов).</summary>
public enum AudioClarity
{
    /// <summary>Чётко слышно.</summary>
    Clear = 0,

    /// <summary>Глухо, но разобрать можно.</summary>
    Dull = 1,

    /// <summary>Сильно приглушено.</summary>
    Muffled = 2,

    /// <summary>Неразборчиво.</summary>
    Unintelligible = 3,

    /// <summary>Тишина.</summary>
    Silent = 4,
}

/// <summary>Громкость речи источника.</summary>
public enum SpeechVolume
{
    /// <summary>Шёпот.</summary>
    Whisper = 0,

    /// <summary>Тихо.</summary>
    Quiet = 1,

    /// <summary>Обычная речь.</summary>
    Normal = 2,

    /// <summary>Громко.</summary>
    Loud = 3,

    /// <summary>Крик.</summary>
    Shout = 4,
}

/// <summary>Проблемы качества сгенерированного текста (флаги для контроля бессмыслицы).</summary>
[Flags]
public enum MarkovTextIssue
{
    /// <summary>Проблем нет.</summary>
    None = 0,

    /// <summary>Слишком коротко.</summary>
    TooShort = 1,

    /// <summary>Слишком длинно.</summary>
    TooLong = 2,

    /// <summary>Повторяющиеся слова/триграммы.</summary>
    RepeatedWords = 4,

    /// <summary>Мало букв (мусор, цифры, символы).</summary>
    NoLetters = 8,

    /// <summary>Похоже на бессмыслицу (рваные токены, нет гласных).</summary>
    Gibberish = 16,

    /// <summary>Нет завершающей пунктуации.</summary>
    MissingEnd = 32,

    /// <summary>Текст уже звучал недавно.</summary>
    Duplicate = 64,
}