using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.PlanetsExtra;

/// <summary>
/// Каталог типов поселений, культур, языков, соцсетей и реакций местных.
/// </summary>
/// <remarks>
/// <para>
/// Каталог статический и не зависит от сида. Реакции заданы для каждого типа (2–4 реплики) с ролью
/// говорящего, тоном и подсказкой репутации; генератор выбирает подходящий тип реакции по
/// технологическому уровню, культуре и экономике поселения.
/// </para>
/// <para>
/// Процедурные словари (слоги языка, основы и суффиксы соцсетей, назначения соцсетей) используются
/// генератором как источник детерминированной комбинаторики.
/// </para>
/// </remarks>
public static class SettlementCatalog
{
    private static readonly PlanetType[] TemperateLivingBiomes =
    [
        PlanetType.Oceanic, PlanetType.Jungle, PlanetType.Desert, PlanetType.Rocky,
    ];

    private static readonly PlanetType[] ExtremeBiomes =
    [
        PlanetType.Ice, PlanetType.Toxic, PlanetType.Radioactive, PlanetType.Volcanic,
        PlanetType.Desert, PlanetType.Rocky,
    ];

    private static readonly SettlementKindDefinition[] KindDefinitions =
    [
        new SettlementKindDefinition
        {
            Id = "tribal_camp",
            DisplayName = "Племя",
            Kind = SettlementKind.Tribal,
            CompatibleBiomes = TemperateLivingBiomes,
            RequiresLife = true,
            MinTechLevel = SettlementTechLevel.Stone,
            MaxTechLevel = SettlementTechLevel.Bronze,
            MinPopulation = 80,
            MaxPopulation = 20_000,
            Cultures = [SettlementCulture.Clan, SettlementCulture.Nomadic, SettlementCulture.Theocracy],
            Weight = 22,
            NamePatterns = ["Стойбище {0}", "Племя {0}", "Род {0}"],
            Descriptions =
            [
                "Круг хижин у воды, кострище и частокол: чужаков замечают издалека.",
                "Стойбище кочевников: шатры из шкур, сторожевая вышка из костей.",
                "Деревня охотников с тотемом у входа и настороженными взглядами.",
            ],
        },
        new SettlementKindDefinition
        {
            Id = "modern_city",
            DisplayName = "Современный город",
            Kind = SettlementKind.ModernCity,
            CompatibleBiomes = TemperateLivingBiomes,
            RequiresLife = true,
            MinTechLevel = SettlementTechLevel.Industrial,
            MaxTechLevel = SettlementTechLevel.Information,
            MinPopulation = 250_000,
            MaxPopulation = 32_000_000,
            Cultures = [SettlementCulture.Guild, SettlementCulture.Corporate, SettlementCulture.Theocracy, SettlementCulture.Caste],
            Weight = 18,
            NamePatterns = ["Город {0}", "{0}-Сити", "Мегаполис {0}"],
            Descriptions =
            [
                "Плотная застройка, заводские трубы и пробки на кольцевой.",
                "Город с небоскрёбами и старым портом: спутники связи ещё работают.",
                "Современные кварталы сменяются промзоной, а за ней начинается пустошь.",
            ],
        },
        new SettlementKindDefinition
        {
            Id = "spacer_megacity",
            DisplayName = "Мегаполис космического уровня",
            Kind = SettlementKind.SpacerMegacity,
            MinTechLevel = SettlementTechLevel.Interplanetary,
            MaxTechLevel = SettlementTechLevel.Stellar,
            MinPopulation = 60_000_000,
            MaxPopulation = 45_000_000_000,
            Cultures = [SettlementCulture.Corporate, SettlementCulture.Collective, SettlementCulture.Caste, SettlementCulture.Guild],
            Weight = 11,
            NamePatterns = ["{0}-Прайм", "Мегаполис {0}", "Улей {0}"],
            Descriptions =
            [
                "Многоярусный город: верхние уровни в облаках, нижние — в вечной тени.",
                "Космопорт, орбитальный лифт и очереди на вылет в соседние системы.",
                "Мегаполис закрыт куполом не от холода, а от собственного смога.",
            ],
        },
        new SettlementKindDefinition
        {
            Id = "dome_habitat",
            DisplayName = "Купольное поселение",
            Kind = SettlementKind.DomeHabitat,
            CompatibleBiomes = ExtremeBiomes,
            MinTechLevel = SettlementTechLevel.Information,
            MaxTechLevel = SettlementTechLevel.Interplanetary,
            MinPopulation = 4_000,
            MaxPopulation = 6_000_000,
            Cultures = [SettlementCulture.Corporate, SettlementCulture.Collective, SettlementCulture.Guild, SettlementCulture.Nomadic],
            Weight = 15,
            NamePatterns = ["Купол {0}", "Поселение {0}", "Колония {0}"],
            Descriptions =
            [
                "Светящиеся купола на голом грунте: внутри сады, снаружи — смерть.",
                "Шлюз, оранжерея и батарея куполов, соединённых переходами.",
                "Поселение держится на аварийном генераторе и упрямстве колонистов.",
            ],
        },
        new SettlementKindDefinition
        {
            Id = "floating_city",
            DisplayName = "Летающий город",
            Kind = SettlementKind.FloatingCity,
            RequiresGasGiant = true,
            MinTechLevel = SettlementTechLevel.Stellar,
            MaxTechLevel = SettlementTechLevel.Architect,
            MinPopulation = 1_000_000,
            MaxPopulation = 800_000_000,
            Cultures = [SettlementCulture.Collective, SettlementCulture.Guild, SettlementCulture.Theocracy, SettlementCulture.Caste, SettlementCulture.Corporate],
            Weight = 5,
            NamePatterns = ["Парящий {0}", "Город {0} в облаках", "Арка {0}"],
            Descriptions =
            [
                "Город парит в верхних слоях атмосферы, удерживаемый антигравитационными арками.",
                "Платформы держатся на переплетении энергетических мостов, как соты.",
                "Здесь не спрашивают, где твёрдая земля: её заменяет расчёт Архитектора.",
            ],
        },
        new SettlementKindDefinition
        {
            Id = "orbital_colony",
            DisplayName = "Орбитальная колония",
            Kind = SettlementKind.OrbitalColony,
            IsOrbital = true,
            MinTechLevel = SettlementTechLevel.Interplanetary,
            MaxTechLevel = SettlementTechLevel.Architect,
            MinPopulation = 12_000,
            MaxPopulation = 2_500_000_000,
            Cultures = [SettlementCulture.Corporate, SettlementCulture.Collective, SettlementCulture.Guild],
            Weight = 12,
            NamePatterns = ["Орбиталь {0}", "Кольцо {0}", "Станция {0}"],
            Descriptions =
            [
                "Вращающееся кольцо на орбите: искусственная тяжесть и вечный график смен.",
                "Колония-бублик с доками для грузовиков и жилыми ярусами внутри.",
                "Орбитальная станция, где каждая стыковка — праздник.",
            ],
        },
        new SettlementKindDefinition
        {
            Id = "asteroid_colony",
            DisplayName = "Астероидная колония",
            Kind = SettlementKind.AsteroidColony,
            RequiresAsteroidBelt = true,
            IsOrbital = true,
            MinTechLevel = SettlementTechLevel.Information,
            MaxTechLevel = SettlementTechLevel.Interplanetary,
            MinPopulation = 400,
            MaxPopulation = 25_000_000,
            Cultures = [SettlementCulture.Nomadic, SettlementCulture.Guild, SettlementCulture.Corporate],
            Weight = 9,
            NamePatterns = ["Прииск {0}", "Астероид {0}", "Выработка {0}"],
            Descriptions =
            [
                "Шахтёрская станция, вгрызшаяся в астероид: внутри — жильё, снаружи — буры.",
                "Колония-вагонетка держится на честном слове и на тросах.",
                "Поселение в теле астероида: люки, антенны и вечный гул насосов.",
            ],
        },
        new SettlementKindDefinition
        {
            Id = "ruined_settlement",
            DisplayName = "Руины поселения",
            Kind = SettlementKind.RuinedSettlement,
            IsRuin = true,
            MinTechLevel = SettlementTechLevel.Industrial,
            MaxTechLevel = SettlementTechLevel.Stellar,
            MinPopulation = 0,
            MaxPopulation = 0,
            Cultures =
            [
                SettlementCulture.Clan, SettlementCulture.Guild, SettlementCulture.Theocracy, SettlementCulture.Corporate,
                SettlementCulture.Collective, SettlementCulture.Caste, SettlementCulture.Nomadic,
            ],
            Weight = 8,
            NamePatterns = ["Руины {0}", "Мёртвый город {0}", "Пепелище {0}"],
            Descriptions =
            [
                "Покинутый город: целые кварталы, тишина и сигнал бедствия в эфире.",
                "Руины поселения с ещё работающими маяками на окраинах.",
                "Город-призрак: двери открыты, свет есть, людей нет.",
            ],
        },
    ];

    private static readonly SettlementReactionDefinition[] ReactionDefinitions =
    [
        new SettlementReactionDefinition
        {
            Kind = SettlementReactionKind.Primitives,
            Disposition = SettlementDisposition.Fearful,
            ReputationDeltaHint = -10,
            Lines =
            [
                new SettlementReactionLine
                {
                    SpeakerRole = "вождь",
                    Tone = DialogueTone.Fearful,
                    Text = "Что вы за демоны?! Уходите, пока духи предков не увидели вас!",
                },
                new SettlementReactionLine
                {
                    SpeakerRole = "шаман",
                    Tone = DialogueTone.Reverent,
                    Text = "Небесный гость спустился в {1}! Готовьте дары, а не копья.",
                },
                new SettlementReactionLine
                {
                    SpeakerRole = "охотник",
                    Tone = DialogueTone.Curious,
                    Text = "Ты блестишь, как река. Тебя едят или ты ешь?",
                },
            ],
        },
        new SettlementReactionDefinition
        {
            Kind = SettlementReactionKind.AwedNatives,
            Disposition = SettlementDisposition.Curious,
            ReputationDeltaHint = 5,
            Lines =
            [
                new SettlementReactionLine
                {
                    SpeakerRole = "оператор",
                    Tone = DialogueTone.Curious,
                    Text = "Инопланетяне! Сфоткать и выложить в {0} — пока не все разобрали!",
                },
                new SettlementReactionLine
                {
                    SpeakerRole = "пресс-секретарь",
                    Tone = DialogueTone.Friendly,
                    Text = "Официально вас нет. Неофициально в {0} уже сорок тысяч репостов.",
                },
                new SettlementReactionLine
                {
                    SpeakerRole = "прохожий",
                    Tone = DialogueTone.Friendly,
                    Text = "Привет, землянин... если ты не землянин, извини, у нас тут с этим сложно.",
                },
                new SettlementReactionLine
                {
                    SpeakerRole = "блогер",
                    Tone = DialogueTone.Curious,
                    Text = "Стойте! Сделайте селфи для {0}, а потом уже спасайте галактику.",
                },
            ],
        },
        new SettlementReactionDefinition
        {
            Kind = SettlementReactionKind.MilitaryAlarm,
            Disposition = SettlementDisposition.Hostile,
            ReputationDeltaHint = -35,
            Lines =
            [
                new SettlementReactionLine
                {
                    SpeakerRole = "патрульный",
                    Tone = DialogueTone.Hostile,
                    Text = "Неопознанный контакт на орбите! Нас атакуют — в бой!",
                },
                new SettlementReactionLine
                {
                    SpeakerRole = "комендант",
                    Tone = DialogueTone.Wary,
                    Text = "Оружие убрать, руки на виду. Одно движение — и разговор закончится.",
                },
                new SettlementReactionLine
                {
                    SpeakerRole = "оператор ПВО",
                    Tone = DialogueTone.Wary,
                    Text = "Цель одна, огонь по готовности. Отставить! Сначала пусть объяснится.",
                },
            ],
        },
        new SettlementReactionDefinition
        {
            Kind = SettlementReactionKind.Traders,
            Disposition = SettlementDisposition.Friendly,
            ReputationDeltaHint = 10,
            Lines =
            [
                new SettlementReactionLine
                {
                    SpeakerRole = "скупщик",
                    Tone = DialogueTone.Greedy,
                    Text = "Чистый трюм, наличные? Тогда у нас есть разговор.",
                },
                new SettlementReactionLine
                {
                    SpeakerRole = "бармен",
                    Tone = DialogueTone.Friendly,
                    Text = "Твоё топливо стоит дешевле, если ты улыбаешься. Проверено.",
                },
                new SettlementReactionLine
                {
                    SpeakerRole = "караванщик",
                    Tone = DialogueTone.Greedy,
                    Text = "Сдаю товар в {1} и беру заказ на обратный путь. Интересует?",
                },
            ],
        },
        new SettlementReactionDefinition
        {
            Kind = SettlementReactionKind.Scientists,
            Disposition = SettlementDisposition.Curious,
            ReputationDeltaHint = 15,
            Lines =
            [
                new SettlementReactionLine
                {
                    SpeakerRole = "ксенобиолог",
                    Tone = DialogueTone.Curious,
                    Text = "Стойте! Не двигайтесь! Вы — первый образец... в хорошем смысле.",
                },
                new SettlementReactionLine
                {
                    SpeakerRole = "лаборант",
                    Tone = DialogueTone.Curious,
                    Text = "Ваши показатели опровергают три наших учебника. Можно повторить замер?",
                },
                new SettlementReactionLine
                {
                    SpeakerRole = "завлаб",
                    Tone = DialogueTone.Friendly,
                    Text = "Лаборатория {1} примет вас с распростёртыми объятиями. И с анализатором.",
                },
            ],
        },
        new SettlementReactionDefinition
        {
            Kind = SettlementReactionKind.Pilgrims,
            Disposition = SettlementDisposition.Wary,
            ReputationDeltaHint = 0,
            Lines =
            [
                new SettlementReactionLine
                {
                    SpeakerRole = "пилигрим",
                    Tone = DialogueTone.Reverent,
                    Text = "Свет пришёл с неба. Но Архитектор молчит... посидите с нами.",
                },
                new SettlementReactionLine
                {
                    SpeakerRole = "хранитель",
                    Tone = DialogueTone.Wary,
                    Text = "Мы ждали знака. Вы — знак? Или просто корабль?",
                },
                new SettlementReactionLine
                {
                    SpeakerRole = "послушник",
                    Tone = DialogueTone.Reverent,
                    Text = "В {1} верят, что чужаки приносят весть. Не разочаруйте.",
                },
            ],
        },
        new SettlementReactionDefinition
        {
            Kind = SettlementReactionKind.Smugglers,
            Disposition = SettlementDisposition.Wary,
            ReputationDeltaHint = -5,
            Lines =
            [
                new SettlementReactionLine
                {
                    SpeakerRole = "контрабандист",
                    Tone = DialogueTone.Greedy,
                    Text = "Тихий корабль, тихий трюм. Платишь — и мы тебя не видели.",
                },
                new SettlementReactionLine
                {
                    SpeakerRole = "главарь",
                    Tone = DialogueTone.Wary,
                    Text = "Нас здесь нет, а ты здесь ничего не продаёшь. Понял?",
                },
                new SettlementReactionLine
                {
                    SpeakerRole = "диспетчер",
                    Tone = DialogueTone.Greedy,
                    Text = "У {1} свои тарифы на молчание. Скидка за наличные.",
                },
            ],
        },
        new SettlementReactionDefinition
        {
            Kind = SettlementReactionKind.Bureaucrats,
            Disposition = SettlementDisposition.Wary,
            ReputationDeltaHint = -5,
            Lines =
            [
                new SettlementReactionLine
                {
                    SpeakerRole = "клерк",
                    Tone = DialogueTone.Wary,
                    Text = "Заполните форму семь-бэ на право быть инопланетянином. В двух экземплярах.",
                },
                new SettlementReactionLine
                {
                    SpeakerRole = "инспектор",
                    Tone = DialogueTone.Wary,
                    Text = "Ваш визит внесён в журнал. Затем — карантин, карантин и, если повезёт, карантин.",
                },
                new SettlementReactionLine
                {
                    SpeakerRole = "таможенник",
                    Tone = DialogueTone.Greedy,
                    Text = "Добро пожаловать в {1}. Пошлина за посадку — наличными или временем ожидания.",
                },
            ],
        },
    ];

    private static readonly string[] LanguageConsonants =
    [
        "к", "т", "р", "м", "н", "в", "с", "л", "ш", "х", "д", "з", "б", "г", "ж", "ч", "п", "ф",
    ];

    private static readonly string[] LanguageVowels = ["а", "о", "у", "э", "и", "ы", "я", "е", "ю"];

    private static readonly string[] LanguageEndings = ["", "н", "р", "ш", "к", "м", "ль", "тх", "ар"];

    private static readonly string[] GreetingTranslations =
    [
        "«Мир вашему дому, чужаки» (перевод приблизительный).",
        "«Мы не едим гостей» — вероятно, дружелюбное приветствие.",
        "«Смотрите, кто прилетел» — интонация спорная.",
        "«Оставьте оружие у порога» — обычай, а не угроза.",
    ];

    private static readonly string[] SocialNetworkStems =
    [
        "Глас", "Нить", "Рой", "Купол", "Виток", "Соты", "Шёпот", "Орбита", "Поток", "Эфир", "Кристалл", "Звено",
    ];

    private static readonly string[] SocialNetworkSuffixes = ["нет", "сеть", "лайн", "веб", "поток", "чарт"];

    private static readonly string[] SocialNetworkForces =
    [
        "{0}-{1}", "{0}-{1}", "{0}{1}", "«{0}-{1}»", "«{0}{1}»",
    ];

    private static readonly string[] SocialNetworkPurposes =
    [
        "доска сплетен", "лента новостей", "форум выживших", "кружок по интересам",
        "архив слухов", "служба знакомств", "торговая витрина",
    ];

    /// <summary>Все типы поселений в порядке каталога.</summary>
    public static IReadOnlyList<SettlementKindDefinition> Kinds => KindDefinitions;

    /// <summary>Все реакции местных в порядке каталога.</summary>
    public static IReadOnlyList<SettlementReactionDefinition> Reactions => ReactionDefinitions;

    /// <summary>Согласные для генерации названий языка.</summary>
    public static IReadOnlyList<string> Consonants => LanguageConsonants;

    /// <summary>Гласные для генерации названий языка.</summary>
    public static IReadOnlyList<string> Vowels => LanguageVowels;

    /// <summary>Окончания для генерации названий языка.</summary>
    public static IReadOnlyList<string> Endings => LanguageEndings;

    /// <summary>Шаблоны переводов приветствий.</summary>
    public static IReadOnlyList<string> Greetings => GreetingTranslations;

    /// <summary>Основы названий локальных соцсетей.</summary>
    public static IReadOnlyList<string> SocialStems => SocialNetworkStems;

    /// <summary>Суффиксы названий локальных соцсетей.</summary>
    public static IReadOnlyList<string> SocialSuffixes => SocialNetworkSuffixes;

    /// <summary>Шаблоны оформления названия соцсети: <c>{0}</c> — основа, <c>{1}</c> — суффикс.</summary>
    public static IReadOnlyList<string> SocialFormats => SocialNetworkForces;

    /// <summary>Назначения локальных соцсетей.</summary>
    public static IReadOnlyList<string> SocialPurposes => SocialNetworkPurposes;

    /// <summary>Ищет тип поселения по идентификатору.</summary>
    /// <param name="id">Идентификатор из <see cref="SettlementKindDefinition.Id"/>.</param>
    /// <returns>Описание типа или <see langword="null"/>.</returns>
    public static SettlementKindDefinition? FindKind(string? id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return null;
        }

        for (int i = 0; i < KindDefinitions.Length; i++)
        {
            if (string.Equals(KindDefinitions[i].Id, id, StringComparison.Ordinal))
            {
                return KindDefinitions[i];
            }
        }

        return null;
    }

    /// <summary>Возвращает описание реакции по типу.</summary>
    /// <param name="kind">Тип реакции.</param>
    public static SettlementReactionDefinition GetReaction(SettlementReactionKind kind)
    {
        for (int i = 0; i < ReactionDefinitions.Length; i++)
        {
            if (ReactionDefinitions[i].Kind == kind)
            {
                return ReactionDefinitions[i];
            }
        }

        return ReactionDefinitions[0];
    }

    /// <summary>Отображаемое имя культуры.</summary>
    /// <param name="culture">Культурный уклад.</param>
    public static string CultureDisplayName(SettlementCulture culture) => culture switch
    {
        SettlementCulture.Clan => "Кланы",
        SettlementCulture.Guild => "Гильдии",
        SettlementCulture.Theocracy => "Теократия",
        SettlementCulture.Corporate => "Корпоративный уклад",
        SettlementCulture.Collective => "Коллектив",
        SettlementCulture.Caste => "Кастовая система",
        SettlementCulture.Nomadic => "Кочевники",
        _ => "Неизвестная культура",
    };
}