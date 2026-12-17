namespace DarkSpace.Core.Horror;

/// <summary>Вид жуткого существа или расы из каталога хоррора.</summary>
public enum HorrorRaceKind
{
    /// <summary>Шёпотники: говорят чужими голосами на границе слышимости.</summary>
    Whisperer = 0,

    /// <summary>Сталкер: асимметричное существо, которое всегда оказывается сбоку.</summary>
    Stalker = 1,

    /// <summary>Подменыш: носит чужое лицо и копирует повадки.</summary>
    Mimic = 2,

    /// <summary>Роящаяся стая: много мелких тел с единым разумом.</summary>
    Swarm = 3,

    /// <summary>Паразит: живёт внутри носителя и ждёт своего часа.</summary>
    Parasite = 4,

    /// <summary>Культ-каннибалы: поют, режут и считают это причастием.</summary>
    CannibalCult = 5,

    /// <summary>Дети пустоты: существа, родившиеся вне освещённого мира.</summary>
    VoidChild = 6,

    /// <summary>Полый святой: религиозный ужас, пародирующий обряды.</summary>
    HollowSaint = 7,

    /// <summary>Счётчик: коллекционирует части тел и ведёт учёт.</summary>
    Tallyman = 8,

    /// <summary>Пожиратель фонарей: охотится на источники света.</summary>
    LanternEater = 9,
}

/// <summary>Уровень угрозы расы; влияет на вес выбора и предупреждения.</summary>
public enum HorrorThreat
{
    /// <summary>Мелкая угроза: страшно, но редко смертельно.</summary>
    Minor = 0,

    /// <summary>Серьёзная угроза: увечья и плен вероятны.</summary>
    Serious = 1,

    /// <summary>Тяжёлая угроза: без контрмер почти не выжить.</summary>
    Severe = 2,

    /// <summary>Апокалиптическая угроза: легенды о ней пересказывают шёпотом.</summary>
    Apocalyptic = 3,
}

/// <summary>Тип места, где может проявиться хоррорная раса.</summary>
public enum HorrorSiteKind
{
    /// <summary>Открытая поверхность планеты.</summary>
    PlanetSurface = 0,

    /// <summary>Пещеры и подземные полости.</summary>
    Cave = 1,

    /// <summary>Заброшенные руины и мёртвые поселения.</summary>
    Ruins = 2,

    /// <summary>Дрейфующий корабль или обломки на орбите.</summary>
    DriftingShip = 3,

    /// <summary>Аномальный сигнал неизвестного происхождения.</summary>
    AnomalousSignal = 4,
}

/// <summary>Биом тела, к которому привязана хоррорная встреча.</summary>
public enum HorrorBiome
{
    /// <summary>Океанический мир.</summary>
    Oceanic = 0,

    /// <summary>Джунгли.</summary>
    Jungle = 1,

    /// <summary>Вулканический мир.</summary>
    Volcanic = 2,

    /// <summary>Пустыня.</summary>
    Desert = 3,

    /// <summary>Ледяной мир.</summary>
    Ice = 4,

    /// <summary>Каменистый или бесплодный мир.</summary>
    Rocky = 5,

    /// <summary>Экзотический мир с чуждой флорой.</summary>
    Exotic = 6,

    /// <summary>Токсичный мир.</summary>
    Toxic = 7,

    /// <summary>Радиоактивный мир.</summary>
    Radioactive = 8,

    /// <summary>Пустота: космос, дрейфующие обломки, аномалии.</summary>
    Void = 9,
}

/// <summary>
/// Флаги черт расы: внешность, поведение и ключевые страхи.
/// </summary>
[Flags]
public enum HorrorTraits
{
    /// <summary>Черт нет.</summary>
    None = 0,

    /// <summary>Асимметричное тело и лишние конечности.</summary>
    Asymmetric = 1 << 0,

    /// <summary>Взгляд в глаза означает контакт, которого лучше избегать.</summary>
    NeverLookInEyes = 1 << 1,

    /// <summary>Общается шёпотом на границе слуха.</summary>
    Whispers = 1 << 2,

    /// <summary>Подражает облику и голосу жертвы.</summary>
    Mimicry = 1 << 3,

    /// <summary>Действует стаей с единым намерением.</summary>
    Swarm = 1 << 4,

    /// <summary>Паразитирует на носителе.</summary>
    Parasite = 1 << 5,

    /// <summary>Ритуальный каннибализм как форма культа.</summary>
    CannibalCult = 1 << 6,

    /// <summary>Рождено вне освещённого мира.</summary>
    VoidBorn = 1 << 7,

    /// <summary>Считает жертвы и части тел, ведёт учёт.</summary>
    CountsVictims = 1 << 8,

    /// <summary>Идёт на свет, как на приманку.</summary>
    LightHunter = 1 << 9,

    /// <summary>Боится реликвий и освящённых предметов.</summary>
    RelicFearing = 1 << 10,

    /// <summary>Иерархия с вожаком во главе.</summary>
    AlphaLed = 1 << 11,

    /// <summary>Играет с добычей вместо быстрого убийства.</summary>
    PlaysWithPrey = 1 << 12,

    /// <summary>Идёт по запаху и почти не теряет след.</summary>
    StalksByScent = 1 << 13,

    /// <summary>Копирует голоса знакомых жертвы.</summary>
    CopiesVoices = 1 << 14,
}

/// <summary>Раздражитель, на который раса реагирует предсказуемым образом.</summary>
public enum HorrorStimulus
{
    /// <summary>Свет: фонарь, прожектор, сигнальная лампа.</summary>
    Light = 0,

    /// <summary>Открытый огонь и тепло.</summary>
    Fire = 1,

    /// <summary>Шум: выстрелы, сирена, громкий шаг.</summary>
    Noise = 2,

    /// <summary>Запах: кровь, топливо, парфюм, маскировка.</summary>
    Scent = 3,

    /// <summary>Религиозный символ (крест, знак Ордена).</summary>
    Cross = 4,

    /// <summary>Реликвия или артефакт.</summary>
    Relic = 5,

    /// <summary>Укрытие и отсутствие прямой видимости.</summary>
    Cover = 6,
}

/// <summary>Тип реакции расы на раздражитель.</summary>
public enum HorrorReaction
{
    /// <summary>Нейтрально: реакция слабая.</summary>
    Neutral = 0,

    /// <summary>Отступает или теряет интерес.</summary>
    Repelled = 1,

    /// <summary>Притягивается, как на приманку.</summary>
    Attracted = 2,

    /// <summary>Приходит в ярость и становится опаснее.</summary>
    Enraged = 3,

    /// <summary>Испытывает ужас и на время теряет волю.</summary>
    Terrified = 4,

    /// <summary>Игнорирует раздражитель полностью.</summary>
    Ignored = 5,
}

/// <summary>Стадия эскалации хоррорной встречи.</summary>
public enum HorrorEncounterStage
{
    /// <summary>Следы: что-то было здесь раньше и, возможно, ещё здесь.</summary>
    Tracks = 0,

    /// <summary>Шёпот: звуки и голоса на границе восприятия.</summary>
    Whisper = 1,

    /// <summary>Засада: существо уже рядом и ждёт ошибки.</summary>
    Ambush = 2,

    /// <summary>Погоня: бегство или бой, третьего не дано.</summary>
    Chase = 3,

    /// <summary>Плен: жертву тащат в логово.</summary>
    Captivity = 4,
}

/// <summary>Итог хоррорной встречи с точки зрения игрока.</summary>
public enum HorrorEncounterVerdict
{
    /// <summary>Ещё не разрешено.</summary>
    Pending = 0,

    /// <summary>Игрок ушёл или оторвался.</summary>
    Escaped = 1,

    /// <summary>Игрока вытащили союзники или патруль.</summary>
    Rescued = 2,

    /// <summary>Откупился (возможно, с условиями).</summary>
    Ransomed = 3,

    /// <summary>Отбился и добыл трофей.</summary>
    Fought = 4,

    /// <summary>Взят в плен.</summary>
    Captured = 5,

    /// <summary>Погиб (только при включённой летальности и после попыток).</summary>
    Killed = 6,

    /// <summary>Эвакуирован как fail-forward: жив, но потерял снаряжение.</summary>
    Evacuated = 7,

    /// <summary>Обойдён: встреча рассеялась без контакта.</summary>
    Avoided = 8,
}

/// <summary>Действие игрока во время плена.</summary>
public enum HorrorCaptivityAction
{
    /// <summary>Наблюдать и запоминать слабые места.</summary>
    Observe = 0,

    /// <summary>Попытаться сбежать.</summary>
    Escape = 1,

    /// <summary>Предложить выкуп.</summary>
    Ransom = 2,

    /// <summary>Ждать вмешательства союзников.</summary>
    Rescue = 3,

    /// <summary>Аварийная эвакуация: гарантированный, но дорогой выход.</summary>
    Evacuate = 4,
}

/// <summary>Итог действия в плену.</summary>
public enum HorrorCaptivityOutcomeKind
{
    /// <summary>Состояние не изменилось.</summary>
    Pending = 0,

    /// <summary>Продолжает оставаться в плену.</summary>
    StillCaptive = 1,

    /// <summary>Сбежал.</summary>
    Escaped = 2,

    /// <summary>Спасён союзниками.</summary>
    Rescued = 3,

    /// <summary>Отпущен за выкуп.</summary>
    Ransomed = 4,

    /// <summary>Эвакуирован с потерями.</summary>
    Evacuated = 5,

    /// <summary>Погиб (только при полной интенсивности и включённой летальности).</summary>
    Killed = 6,
}

/// <summary>Флаги травм, страха и потерь после встречи или плена.</summary>
[Flags]
public enum HorrorInjuries
{
    /// <summary>Травм нет.</summary>
    None = 0,

    /// <summary>Раны и ушибы.</summary>
    Wounds = 1 << 0,

    /// <summary>Переломы и повреждения конечностей.</summary>
    Fractures = 1 << 1,

    /// <summary>Стойкая травма страха (кошмары, паника).</summary>
    FearTrauma = 1 << 2,

    /// <summary>Зависимость от препаратов, которыми пичкали в плену.</summary>
    DrugDependence = 1 << 3,

    /// <summary>Потеря снаряжения.</summary>
    LostGear = 1 << 4,

    /// <summary>Потеря кредитов.</summary>
    LostCredits = 1 << 5,

    /// <summary>Метка: раса запомнила игрока и найдёт снова.</summary>
    Marked = 1 << 6,

    /// <summary>Заражение паразитом.</summary>
    ParasiteInfection = 1 << 7,
}

/// <summary>Вид контрмеры против хоррорных рас.</summary>
public enum HorrorCountermeasureKind
{
    /// <summary>Свет и прожекторы.</summary>
    Light = 0,

    /// <summary>Открытый огонь и термические заряды.</summary>
    Fire = 1,

    /// <summary>Шумовые приманки и сирены.</summary>
    Noise = 2,

    /// <summary>Маскировка запаха.</summary>
    Scent = 3,

    /// <summary>Религиозный символ.</summary>
    Cross = 4,

    /// <summary>Реликвия или артефакт.</summary>
    Relic = 5,

    /// <summary>Оружие и кинетическая защита.</summary>
    Weapon = 6,

    /// <summary>Переводчик/анализатор речи.</summary>
    Translator = 7,

    /// <summary>Укрытие и тишина.</summary>
    Cover = 8,

    /// <summary>Ритуал или обряд (в том числе сектантский).</summary>
    Ritual = 9,
}

/// <summary>Вид награды за хоррорную встречу.</summary>
public enum HorrorRewardKind
{
    /// <summary>Трофей для каюты или коллекции.</summary>
    Trophy = 0,

    /// <summary>Артефакт или реликвия.</summary>
    Artifact = 1,

    /// <summary>Научные данные и образцы.</summary>
    ResearchData = 2,

    /// <summary>Репутация у фракций (Орден, СМИ).</summary>
    Reputation = 3,

    /// <summary>Запись в кодекс и лор.</summary>
    Lore = 4,

    /// <summary>Кредиты и материальная выгода.</summary>
    Credits = 5,
}

/// <summary>Полоса страха, определяющая состояние игрока.</summary>
public enum HorrorFearBand
{
    /// <summary>Спокойствие.</summary>
    Calm = 0,

    /// <summary>Смутное беспокойство.</summary>
    Unease = 1,

    /// <summary>Тяжёлое предчувствие.</summary>
    Dread = 2,

    /// <summary>Паника: руки не слушаются.</summary>
    Panic = 3,

    /// <summary>Галлюцинации (только при полной интенсивности).</summary>
    Hallucination = 4,
}

/// <summary>Настройка интенсивности хоррора.</summary>
public enum HorrorIntensity
{
    /// <summary>Хоррор выключен: нет появлений, нет страха.</summary>
    Off = 0,

    /// <summary>Мягкий режим: медленная эскалация, слабый страх, без летальных исходов.</summary>
    Soft = 1,

    /// <summary>Полный режим: штатная эскалация, страх и (опционально) летальность.</summary>
    Full = 2,
}