namespace DarkSpace.Core.Language;

/// <summary>Коды ошибок модуля процедурных инопланетных языков.</summary>
public enum AlienErrorCode
{
    /// <summary>Ошибки нет.</summary>
    None = 0,

    /// <summary>Некорректный параметр вызова.</summary>
    InvalidParameter = 1,

    /// <summary>Фонология задана некорректно или не проходит валидацию.</summary>
    InvalidPhonology = 2,

    /// <summary>Слог не соответствует допустимым формам языка.</summary>
    InvalidSyllable = 3,

    /// <summary>Слово не соответствует фонологии языка.</summary>
    InvalidWord = 4,

    /// <summary>Символ не поддерживается письменностью.</summary>
    UnsupportedCharacter = 5,

    /// <summary>Глиф задан некорректно (пустой путь, битые координаты).</summary>
    InvalidGlyph = 6,

    /// <summary>Путь глифа содержит недопустимую команду.</summary>
    InvalidPath = 7,

    /// <summary>Атлас не вмещает все глифы при заданных параметрах.</summary>
    AtlasOverflow = 8,

    /// <summary>Версия схемы сохранения не поддерживается.</summary>
    InvalidSchema = 9,

    /// <summary>Данные сохранения повреждены.</summary>
    CorruptData = 10,

    /// <summary>Глиф с таким ключом не найден.</summary>
    UnknownGlyph = 11,

    /// <summary>Пустой текст нельзя транскрибировать или озвучить.</summary>
    EmptyText = 12,

    /// <summary>Текст не удаётся преобразовать в последовательность фонем.</summary>
    NotSpeakable = 13,

    /// <summary>Язык не найден в состоянии.</summary>
    UnknownLanguage = 14,
}

/// <summary>Назначения stateless-сидов языкового модуля.</summary>
public enum AlienSeedPurpose : ulong
{
    /// <summary>Идентификатор языка (производный от расы).</summary>
    LanguageId = 1,

    /// <summary>Выбор архетипа при генерации только по сиду.</summary>
    ArchetypePick = 2,

    /// <summary>Состав согласных.</summary>
    ConsonantPick = 3,

    /// <summary>Состав гласных.</summary>
    VowelPick = 4,

    /// <summary>Набор слоговых форм.</summary>
    SyllableShapePick = 5,

    /// <summary>Допустимые кластеры согласных.</summary>
    ClusterPick = 6,

    /// <summary>Тональная система и ударение.</summary>
    ProsodyPick = 7,

    /// <summary>Порядок слов и грамматические стратегии.</summary>
    GrammarPick = 8,

    /// <summary>Падежные маркеры.</summary>
    CaseMarkerPick = 9,

    /// <summary>Артикли и частицы.</summary>
    ParticlePick = 10,

    /// <summary>Корни лексикона.</summary>
    RootPick = 11,

    /// <summary>Правила словообразования.</summary>
    DerivationPick = 12,

    /// <summary>Имена рас, кораблей, станций, поселений, богов и предметов.</summary>
    NamePick = 13,

    /// <summary>Фразы и реплики.</summary>
    PhrasePick = 14,

    /// <summary>Стиль и направление письменности.</summary>
    ScriptStylePick = 15,

    /// <summary>Варианты начертаний.</summary>
    ScriptVariantPick = 16,

    /// <summary>Формы глифов.</summary>
    GlyphShapePick = 17,

    /// <summary>Слоговые глифы.</summary>
    GlyphSyllablePick = 18,

    /// <summary>Параметры голоса.</summary>
    VoicePick = 19,

    /// <summary>Характер и артикуляция голоса.</summary>
    VoiceCharacterPick = 20,

    /// <summary>Просодия фразы (ударения и паузы).</summary>
    UtterancePick = 21,

    /// <summary>Оценка слова переводчиком (покрытие зависит от класса переводчика).</summary>
    TranslatorPick = 22,

    /// <summary>Прогресс изучения слова учеником.</summary>
    LearningPick = 23,

    /// <summary>Выбор в книге фраз (стабильные ключи и порядок).</summary>
    PhrasebookPick = 24,
}

/// <summary>Класс фонемы.</summary>
public enum AlienPhonemeKind
{
    /// <summary>Гласный.</summary>
    Vowel = 0,

    /// <summary>Взрывной согласный.</summary>
    Plosive = 1,

    /// <summary>Фрикативный согласный.</summary>
    Fricative = 2,

    /// <summary>Аффриката.</summary>
    Affricate = 3,

    /// <summary>Носовой согласный.</summary>
    Nasal = 4,

    /// <summary>Плавный согласный.</summary>
    Liquid = 5,

    /// <summary>Аппроксимант.</summary>
    Approximant = 6,

    /// <summary>Дрожащий согласный.</summary>
    Trill = 7,

    /// <summary>Щелчок (клик).</summary>
    Click = 8,

    /// <summary>Пауза (служебный токен озвучки, не фонема).</summary>
    Pause = 9,
}

/// <summary>Тональная система языка.</summary>
public enum AlienToneSystem
{
    /// <summary>Тонов нет.</summary>
    None = 0,

    /// <summary>Регистровые тона (высокий/низкий).</summary>
    Register = 1,

    /// <summary>Контурные тона (восходящий/нисходящий/ломаный).</summary>
    Contour = 2,

    /// <summary>Речитатив/пение.</summary>
    Chant = 3,
}

/// <summary>Система ударения.</summary>
public enum AlienStressSystem
{
    /// <summary>Ударения нет.</summary>
    None = 0,

    /// <summary>Начальный слог.</summary>
    Initial = 1,

    /// <summary>Предпоследний слог.</summary>
    Penultimate = 2,

    /// <summary>Последний слог.</summary>
    Final = 3,

    /// <summary>По весу слога (долгий/закрытый).</summary>
    WeightBased = 4,

    /// <summary>Музыкальное ударение (повышение тона).</summary>
    PitchAccent = 5,
}

/// <summary>Порядок слов в предложении.</summary>
public enum AlienWordOrder
{
    /// <summary>Подлежащее — сказуемое — дополнение.</summary>
    SubjectVerbObject = 0,

    /// <summary>Подлежащее — дополнение — сказуемое.</summary>
    SubjectObjectVerb = 1,

    /// <summary>Сказуемое — подлежащее — дополнение.</summary>
    VerbSubjectObject = 2,

    /// <summary>Сказуемое — дополнение — подлежащее.</summary>
    VerbObjectSubject = 3,

    /// <summary>Дополнение — подлежащее — сказуемое.</summary>
    ObjectSubjectVerb = 4,

    /// <summary>Дополнение — сказуемое — подлежащее.</summary>
    ObjectVerbSubject = 5,
}

/// <summary>Падежная система языка.</summary>
public enum AlienCaseSystem
{
    /// <summary>Падежей нет, роли задаются порядком слов.</summary>
    None = 0,

    /// <summary>Номинатив-аккузатив.</summary>
    NominativeAccusative = 1,

    /// <summary>Эргатив-абсолютив.</summary>
    ErgativeAbsolutive = 2,

    /// <summary>Актив-статив.</summary>
    ActiveStative = 3,

    /// <summary>Цепочка суффиксов.</summary>
    SuffixChain = 4,
}

/// <summary>Стратегия вопроса.</summary>
public enum AlienQuestionStrategy
{
    /// <summary>Вопросительная частица.</summary>
    Particle = 0,

    /// <summary>Только интонация.</summary>
    Intonation = 1,

    /// <summary>Инверсия порядка слов.</summary>
    Inversion = 2,

    /// <summary>Частица и инверсия.</summary>
    ParticleAndInversion = 3,
}

/// <summary>Стратегия отрицания.</summary>
public enum AlienNegationStrategy
{
    /// <summary>Отрицательная частица.</summary>
    Particle = 0,

    /// <summary>Отрицательный префикс.</summary>
    Prefix = 1,

    /// <summary>Отрицательный суффикс.</summary>
    Suffix = 2,

    /// <summary>Двойное отрицание.</summary>
    DoubleParticle = 3,
}

/// <summary>Стратегия выражения времени.</summary>
public enum AlienTenseStrategy
{
    /// <summary>Временная частица.</summary>
    Particle = 0,

    /// <summary>Временной суффикс.</summary>
    Suffix = 1,

    /// <summary>Вспомогательный глагол.</summary>
    Auxiliary = 2,

    /// <summary>Время из контекста.</summary>
    Context = 3,
}

/// <summary>Порядок прилагательного относительно существительного.</summary>
public enum AlienAdjectiveOrder
{
    /// <summary>Перед существительным.</summary>
    Before = 0,

    /// <summary>После существительного.</summary>
    After = 1,
}

/// <summary>Часть речи корня.</summary>
public enum AlienWordClass
{
    /// <summary>Существительное.</summary>
    Noun = 0,

    /// <summary>Глагол.</summary>
    Verb = 1,

    /// <summary>Прилагательное.</summary>
    Adjective = 2,

    /// <summary>Наречие.</summary>
    Adverb = 3,

    /// <summary>Частица.</summary>
    Particle = 4,
}

/// <summary>Вид словообразования.</summary>
public enum AlienDerivationKind
{
    /// <summary>Деятель.</summary>
    Agent = 0,

    /// <summary>Место.</summary>
    Place = 1,

    /// <summary>Инструмент.</summary>
    Tool = 2,

    /// <summary>Абстракция.</summary>
    Abstract = 3,

    /// <summary>Уменьшительное.</summary>
    Diminutive = 4,

    /// <summary>Увеличительное.</summary>
    Augmentative = 5,

    /// <summary>Множественное число.</summary>
    Plural = 6,

    /// <summary>Прилагательное от существительного.</summary>
    Adjective = 7,

    /// <summary>Собирательное.</summary>
    Collective = 8,

    /// <summary>Отрицание/лишённость.</summary>
    Negative = 9,
}

/// <summary>Категория имени.</summary>
public enum AlienNameKind
{
    /// <summary>Название расы/народа.</summary>
    Race = 0,

    /// <summary>Личное имя.</summary>
    Person = 1,

    /// <summary>Имя корабля.</summary>
    Ship = 2,

    /// <summary>Имя станции.</summary>
    Station = 3,

    /// <summary>Имя поселения.</summary>
    Settlement = 4,

    /// <summary>Имя божества.</summary>
    God = 5,

    /// <summary>Имя предмета.</summary>
    Item = 6,

    /// <summary>Название языка.</summary>
    Language = 7,
}

/// <summary>Вид фразы.</summary>
public enum AlienPhraseKind
{
    /// <summary>Приветствие.</summary>
    Greeting = 0,

    /// <summary>Угроза.</summary>
    Threat = 1,

    /// <summary>Торговое предложение.</summary>
    Trade = 2,

    /// <summary>Вопрос.</summary>
    Question = 3,

    /// <summary>Благодарность.</summary>
    Thanks = 4,
}

/// <summary>Категория глифа.</summary>
public enum AlienGlyphKind
{
    /// <summary>Глиф фонемы.</summary>
    Phoneme = 0,

    /// <summary>Слоговой глиф.</summary>
    Syllable = 1,

    /// <summary>Буквенный глиф латинской транслитерации.</summary>
    Letter = 2,

    /// <summary>Знак препинания.</summary>
    Punctuation = 3,
}

/// <summary>Стиль начертания глифов.</summary>
public enum AlienGlyphStyle
{
    /// <summary>Минимальные штрихи.</summary>
    Strokes = 0,

    /// <summary>Руны: угловатые линии.</summary>
    Runic = 1,

    /// <summary>Клинопись: короткие клинья и точки.</summary>
    Cuneiform = 2,

    /// <summary>Поток: дуги и кривые.</summary>
    Flowing = 3,

    /// <summary>Геометрия: прямоугольники и треугольники.</summary>
    Geometric = 4,

    /// <summary>Точечная матрица.</summary>
    DotMatrix = 5,

    /// <summary>Проволочные дуги с перекладинами.</summary>
    ArcWire = 6,
}

/// <summary>Тип команды векторного пути глифа.</summary>
public enum AlienPathCommandKind
{
    /// <summary>Перейти к точке без рисования.</summary>
    MoveTo = 0,

    /// <summary>Линия к точке.</summary>
    LineTo = 1,

    /// <summary>Квадратичная кривая Безье.</summary>
    QuadTo = 2,

    /// <summary>Кубическая кривая Безье.</summary>
    CubicTo = 3,

    /// <summary>Точка (заполненный круг).</summary>
    Dot = 4,

    /// <summary>Замкнуть подпуть.</summary>
    Close = 5,
}

/// <summary>Направление письма.</summary>
public enum AlienScriptDirection
{
    /// <summary>Слева направо.</summary>
    LeftToRight = 0,

    /// <summary>Справа налево.</summary>
    RightToLeft = 1,

    /// <summary>Вертикально сверху вниз, столбцы справа налево.</summary>
    VerticalTopDown = 2,
}

/// <summary>Формат растрового глифа/атласа.</summary>
public enum AlienBitmapFormat
{
    /// <summary>8-битная альфа (0…255).</summary>
    Alpha8 = 0,

    /// <summary>1-бит: только 0 или 255.</summary>
    Binary = 1,
}

/// <summary>Характер голоса для формантного синтеза.</summary>
public enum AlienVoiceCharacter
{
    /// <summary>Нейтральный.</summary>
    Neutral = 0,

    /// <summary>Рычащий.</summary>
    Growl = 1,

    /// <summary>Шёпот.</summary>
    Whisper = 2,

    /// <summary>Певучий.</summary>
    Chant = 3,

    /// <summary>Жужжащий.</summary>
    Buzz = 4,

    /// <summary>Вибрирующий.</summary>
    Warble = 5,

    /// <summary>Щёлкающий.</summary>
    Click = 6,

    /// <summary>Гулкий/резонансный.</summary>
    Resonant = 7,
}

/// <summary>Тип артикуляции (форма «рта» и «горла» для синтеза).</summary>
public enum AlienVoiceArticulation
{
    /// <summary>Человекоподобная.</summary>
    Humanlike = 0,

    /// <summary>Широкая.</summary>
    Wide = 1,

    /// <summary>Узкая.</summary>
    Narrow = 2,

    /// <summary>Клюв.</summary>
    Beak = 3,

    /// <summary>Жвалы.</summary>
    Mandible = 4,

    /// <summary>Синтетическая.</summary>
    Synthetic = 5,

    /// <summary>Мембрана.</summary>
    Membrane = 6,

    /// <summary>Двойной тракт.</summary>
    Dual = 7,
}