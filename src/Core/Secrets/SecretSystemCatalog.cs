using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Secrets;

/// <summary>
/// Каталог секретных систем Phase 0: «Солнечная система», «Рай» Архитектора и заготовки
/// для будущих скрытых миров.
/// </summary>
/// <remarks>
/// <para>
/// Каталог — единственный источник тел, лута, наград, событий, миссий, связей и правил
/// разрушения/терраформирования. Порядок списков стабилен и влияет на детерминированный лут,
/// поэтому вставка в середину требует увеличения <see cref="SecretSystemSeeds.ContentVersion"/>.
/// </para>
/// <para>
/// Все определения проходят <see cref="SecretSystemDefinition.Validate"/> при статической
/// инициализации: битый каталог падает на первом обращении, а не в бою.
/// </para>
/// </remarks>
public static class SecretSystemCatalog
{
    private static readonly SecretSystemDefinition[] Definitions = ValidateAll(new SecretSystemDefinition[]
    {
        BuildSolarSystem(),
        BuildArchitectParadise(),
        BuildGalacticCoreVoice(),
        BuildArchitectForge(),
        BuildSeedVault(),
        BuildGhostFleet(),
    });

    private static readonly Dictionary<string, SecretSystemDefinition> ByIdLookup = BuildLookup();
    private static readonly List<SecretSystemDefinition> PlaceholderList = BuildPlaceholders();

    /// <summary>Все секретные системы в стабильном порядке.</summary>
    public static IReadOnlyList<SecretSystemDefinition> All { get; } = Definitions;

    /// <summary>Количество секретных систем в каталоге.</summary>
    public static int Count => Definitions.Length;

    /// <summary>«Солнечная система» — скрытая колыбель человечества.</summary>
    public static SecretSystemDefinition SolarSystem { get; } = ById("solar-system")!;

    /// <summary>Скрытая система Архитектора «Рай».</summary>
    public static SecretSystemDefinition ArchitectParadise { get; } = ById("architect-paradise")!;

    /// <summary>Заготовки секретов, контент которых расширяется на следующих фазах.</summary>
    public static IReadOnlyList<SecretSystemDefinition> Placeholders => PlaceholderList;

    /// <summary>Находит систему по идентификатору.</summary>
    /// <param name="id">Идентификатор секрета.</param>
    /// <returns>Определение или <see langword="null"/>.</returns>
    public static SecretSystemDefinition? ById(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        return ByIdLookup.TryGetValue(id, out SecretSystemDefinition? definition) ? definition : null;
    }

    /// <summary>Находит систему по виду.</summary>
    /// <param name="kind">Вид секретной системы.</param>
    /// <returns>Первое совпадение или <see langword="null"/>.</returns>
    public static SecretSystemDefinition? ByKind(SecretSystemKind kind)
    {
        for (int i = 0; i < Definitions.Length; i++)
        {
            if (Definitions[i].Kind == kind)
            {
                return Definitions[i];
            }
        }

        return null;
    }

    /// <summary>Возвращает системы указанного вида.</summary>
    /// <param name="kind">Вид секретной системы.</param>
    public static IReadOnlyList<SecretSystemDefinition> AllOfKind(SecretSystemKind kind)
    {
        var result = new List<SecretSystemDefinition>(2);
        for (int i = 0; i < Definitions.Length; i++)
        {
            if (Definitions[i].Kind == kind)
            {
                result.Add(Definitions[i]);
            }
        }

        return result;
    }

    /// <summary>Проверяет, что слоты секретов уникальны и лежат в резервном диапазоне.</summary>
    /// <param name="errors">Список найденных ошибок.</param>
    /// <returns><see langword="true"/>, если слоты корректны.</returns>
    public static bool ValidateSlots(List<string> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);
        int before = errors.Count;
        var slots = new HashSet<int>();
        for (int i = 0; i < Definitions.Length; i++)
        {
            SecretSystemDefinition definition = Definitions[i];
            if (!slots.Add(definition.SecretSlot))
            {
                errors.Add($"Слот {definition.SecretSlot} занят дважды ({definition.Id}).");
            }

            SecretSystemLocation location = definition.Location(197457255UL);
            if (location.SecretSlot != definition.SecretSlot)
            {
                errors.Add($"Слот {definition.Id} не совпал с адресом системы.");
            }
        }

        return errors.Count == before;
    }

    private static Dictionary<string, SecretSystemDefinition> BuildLookup()
    {
        var lookup = new Dictionary<string, SecretSystemDefinition>(Definitions.Length, StringComparer.Ordinal);
        for (int i = 0; i < Definitions.Length; i++)
        {
            lookup.Add(Definitions[i].Id, Definitions[i]);
        }

        return lookup;
    }

    private static List<SecretSystemDefinition> BuildPlaceholders()
    {
        var result = new List<SecretSystemDefinition>(4);
        for (int i = 0; i < Definitions.Length; i++)
        {
            if (Definitions[i].IsPlaceholder)
            {
                result.Add(Definitions[i]);
            }
        }

        return result;
    }

    private static SecretSystemDefinition[] ValidateAll(SecretSystemDefinition[] definitions)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var kinds = new HashSet<SecretSystemKind>();
        for (int i = 0; i < definitions.Length; i++)
        {
            SecretSystemDefinition definition = definitions[i];
            definition.Validate();
            if (!ids.Add(definition.Id))
            {
                throw new ArgumentException($"Дубликат идентификатора секрета: {definition.Id}.");
            }

            if (!kinds.Add(definition.Kind))
            {
                throw new ArgumentException($"Дубликат вида секрета: {definition.Kind}.");
            }
        }

        return definitions;
    }

    private static SecretSystemDefinition BuildSolarSystem()
    {
        return new SecretSystemDefinition
        {
            Id = "solar-system",
            Kind = SecretSystemKind.SolarSystem,
            Title = "Солнечная система",
            Subtitle = "Скрытая колыбель человечества",
            StarName = "Солнце",
            StarClass = SpectralClass.G,
            SecretSlot = 0,
            Concealment = SecretConcealment.All,
            DangerLevel = 3,
            Access = new SecretAccessRule
            {
                RequiredGates = SecretAccessGateKind.Rumors | SecretAccessGateKind.Coordinates,
                RequiredRumors = 3,
                AllowCheatFlag = true,
                OneShot = false,
            },
            LoreText = "Солнце, вокруг которого когда-то считали годы, и девять миров, о которых "
                + "спорят все расы сразу. Одни зовут систему музеем, другие — могилой, третьи — "
                + "долгом, который никто не вернул. Карт нет: есть слухи и старые обиды.",
            ApproachHint = "Ищите не звезду, а тишину вокруг неё: в эфире нет ни рекламы, ни стражи.",
            Bodies = new SecretBodyDefinition[]
            {
                new()
                {
                    Index = 0,
                    Id = "sun",
                    Name = "Солнце",
                    Kind = SecretBodyKind.Star,
                    Protection = SecretBodyProtection.CannotDestroy | SecretBodyProtection.Sacred,
                    DangerLevel = 5,
                    Description = "Жёлтый карлик, вокруг которого всё ещё вращаются чужие расчёты. "
                        + "Разрушить его — значит стереть страницу, на которой написано «мы были здесь».",
                    ScannerLine = "Спокойная звезда класса G. Слишком спокойная для своего возраста.",
                },
                new()
                {
                    Index = 1,
                    Id = "mercury",
                    Name = "Меркурий",
                    Kind = SecretBodyKind.Planet,
                    Protection = SecretBodyProtection.CannotTerraform
                        | SecretBodyProtection.DestructionConsequence,
                    OrbitAu = 0.39,
                    DangerLevel = 2,
                    Description = "Выжженный камень без атмосферы. Здесь стояли первые ретрансляторы, "
                        + "и один из них до сих пор повторяет позывной каждые семь минут.",
                    ScannerLine = "Каменистый шар, следы древних антенн, слабый повторяющийся сигнал.",
                },
                new()
                {
                    Index = 2,
                    Id = "venus",
                    Name = "Венера",
                    Kind = SecretBodyKind.Planet,
                    Protection = SecretBodyProtection.DestructionConsequence
                        | SecretBodyProtection.TerraformConsequence,
                    OrbitAu = 0.72,
                    DangerLevel = 3,
                    Description = "Мир парникового ада, который когда-то считали сестрой колыбели. "
                        + "Терраформинг возможен, но местные архивы утверждают, что первую попытку уже делали.",
                    ScannerLine = "Плотная кислотная атмосфера, высокая температура, металлический блеск.",
                },
                new()
                {
                    Index = 3,
                    Id = "earth",
                    Name = "Земля",
                    Kind = SecretBodyKind.Planet,
                    Protection = SecretBodyProtection.CannotDestroy
                        | SecretBodyProtection.CannotTerraform
                        | SecretBodyProtection.Sacred,
                    OrbitAu = 1.0,
                    DangerLevel = 1,
                    IsKeyBody = true,
                    Description = "Голубой шар, который человечество покинуло раньше, чем научилось "
                        + "его беречь. Атмосфера держится, города молчат, орбитальный мусор давно "
                        + "сгорел. Храм зовёт её реликвией, сектанты — ложью, а пилоты — домом.",
                    ScannerLine = "Обитаемая планета. Сигналов нет. Орбита чистая, как после уборки.",
                },
                new()
                {
                    Index = 4,
                    Id = "moon",
                    Name = "Луна",
                    Kind = SecretBodyKind.Moon,
                    Protection = SecretBodyProtection.CannotDestroy,
                    OrbitAu = 1.0,
                    DangerLevel = 1,
                    Description = "Спутник, на котором человечество училось ходить в скафандрах. "
                        + "Под пылью — первые стоянки и первая плита с именами, которую никто не забрал.",
                    ScannerLine = "Спутник с реликтовыми стоянками. В тени читаются старые отметки.",
                },
                new()
                {
                    Index = 5,
                    Id = "mars",
                    Name = "Марс",
                    Kind = SecretBodyKind.Planet,
                    Protection = SecretBodyProtection.DestructionConsequence
                        | SecretBodyProtection.TerraformConsequence,
                    OrbitAu = 1.52,
                    DangerLevel = 2,
                    Description = "Красная пыль и ржавые каналы. Терраформинг здесь разрешён "
                        + "и почти неизбежен: человечество всегда хотело соседа, похожего на себя.",
                    ScannerLine = "Холодная пустыня. Древние русла, пылевые бури, следы бурения.",
                },
                new()
                {
                    Index = 6,
                    Id = "asteroid-belt",
                    Name = "Пояс астероидов",
                    Kind = SecretBodyKind.AsteroidBelt,
                    Protection = SecretBodyProtection.CannotDestroy,
                    OrbitAu = 2.7,
                    DangerLevel = 3,
                    Description = "Каменная река между внутренними и внешними мирами. Здесь прячут "
                        + "то, что не хотят показывать: обломки, контрабанду и одного очень терпеливого "
                        + "наблюдателя.",
                    ScannerLine = "Плотный пояс. Множество целей, несколько искусственных.",
                },
                new()
                {
                    Index = 7,
                    Id = "jupiter",
                    Name = "Юпитер",
                    Kind = SecretBodyKind.GasGiant,
                    Protection = SecretBodyProtection.CannotTerraform
                        | SecretBodyProtection.DestructionConsequence,
                    OrbitAu = 5.2,
                    DangerLevel = 4,
                    Description = "Гигант с бурями размером с миры. Его спутники — отдельная "
                        + "система внутри системы, и не все из них пусты.",
                    ScannerLine = "Газовый гигант. Мощное магнитное поле, радиационные пояса.",
                },
                new()
                {
                    Index = 8,
                    Id = "saturn",
                    Name = "Сатурн",
                    Kind = SecretBodyKind.GasGiant,
                    Protection = SecretBodyProtection.CannotTerraform
                        | SecretBodyProtection.DestructionConsequence,
                    OrbitAu = 9.58,
                    DangerLevel = 3,
                    Description = "Кольца из льда и камня, которые человечество любило рисовать "
                        + "чаще, чем посещать. В кольцах до сих пор ловятся старые зонды.",
                    ScannerLine = "Газовый гигант с выраженными кольцами. Множество мелких целей.",
                },
                new()
                {
                    Index = 9,
                    Id = "uranus",
                    Name = "Уран",
                    Kind = SecretBodyKind.Planet,
                    Protection = SecretBodyProtection.DestructionConsequence,
                    OrbitAu = 19.2,
                    DangerLevel = 2,
                    Description = "Ледяной мир на боку. Здесь никто не строил империй, зато "
                        + "оставили каталог дальних объектов, который до сих пор точен.",
                    ScannerLine = "Ледяной гигант, сильный наклон оси, слабые радиопомехи.",
                },
                new()
                {
                    Index = 10,
                    Id = "neptune",
                    Name = "Нептун",
                    Kind = SecretBodyKind.Planet,
                    Protection = SecretBodyProtection.DestructionConsequence,
                    OrbitAu = 30.05,
                    DangerLevel = 2,
                    Description = "Последний крупный мир перед пустотой. Отсюда уходили корабли, "
                        + "которых никто не встречал на обратном пути.",
                    ScannerLine = "Ледяной гигант. Сильные ветры, редкие сигналы на границе обзора.",
                },
                new()
                {
                    Index = 11,
                    Id = "pluto",
                    Name = "Плутон",
                    Kind = SecretBodyKind.DwarfPlanet,
                    OrbitAu = 39.5,
                    DangerLevel = 1,
                    Description = "Каменная льдинка на краю. На плите у полюса выбито слово, "
                        + "которого нет ни в одном словаре переводчиков.",
                    ScannerLine = "Карликовая планета. Ледяная поверхность, одна искусственная отметка.",
                },
            },
            Loot = new SecretLootDefinition[]
            {
                new()
                {
                    Id = "solar-crown",
                    Name = "Солнечный венец",
                    Kind = SecretLootKind.Relic,
                    ValueCredits = 40_000,
                    IsUnique = true,
                    SourceBodyId = "sun",
                    Description = "Корона из сплава, который не плавится у звезды. Храм считает её "
                        + "подлинной, сектанты — подделкой, а ювелиры — поводом для драки.",
                },
                new()
                {
                    Id = "earth-seed",
                    Name = "Семя Земли",
                    Kind = SecretLootKind.Artifact,
                    ValueCredits = 25_000,
                    IsUnique = true,
                    SourceBodyId = "earth",
                    Description = "Капсула с генетическим архивом колыбели. Открывать её без "
                        + "разрешения Храма — плохая идея; не открывать — ещё хуже.",
                },
                new()
                {
                    Id = "lunar-salt",
                    Name = "Лунная соль",
                    Kind = SecretLootKind.Resource,
                    ValueCredits = 1_200,
                    MaxCount = 5,
                    SourceBodyId = "moon",
                    Description = "Соль из древних стоянок. Годится в пищу, в медицину и в обряды "
                        + "поминовения — отсюда и цена.",
                },
                new()
                {
                    Id = "venus-glass",
                    Name = "Венерианское стекло",
                    Kind = SecretLootKind.Resource,
                    ValueCredits = 1_500,
                    MaxCount = 3,
                    SourceBodyId = "venus",
                    Description = "Прозрачные капли, выплавленные атмосферой. Твёрже корабельной "
                        + "брони и дороже, чем выглядит.",
                },
                new()
                {
                    Id = "martian-blueprint",
                    Name = "Марсианский чертёж",
                    Kind = SecretLootKind.Data,
                    ValueCredits = 9_000,
                    IsUnique = true,
                    SourceBodyId = "mars",
                    Description = "Схема терраформинга, подписанная теми, кто так и не дождался "
                        + "результата. Половина страниц — расчёт, половина — извинения.",
                },
                new()
                {
                    Id = "belt-iron",
                    Name = "Поясной лом",
                    Kind = SecretLootKind.Resource,
                    ValueCredits = 400,
                    MaxCount = 8,
                    SourceBodyId = "asteroid-belt",
                    Description = "Обломки старых станций и рудных барж. Сортировать долго, "
                        + "продавать быстро, спрашивать о происхождении — бесполезно.",
                },
            },
            Rewards = new SecretRewardDefinition[]
            {
                new()
                {
                    Id = "solar-manifest",
                    Kind = SecretRewardKind.Achievement,
                    Title = "Явное предначертание",
                    Description = "Вернуться в колыбель и признать её своей, а не чужой.",
                    AchievementId = "secret-sol-manifest-destiny",
                    BodyIndex = 3,
                },
                new()
                {
                    Id = "solar-humanity",
                    Kind = SecretRewardKind.Achievement,
                    Title = "О человечество!",
                    Description = "Переделать Марс под себя — и услышать, как Храм считает до трёх.",
                    AchievementId = "secret-sol-oh-humanity",
                    BodyIndex = 5,
                },
                new()
                {
                    Id = "solar-seed",
                    Kind = SecretRewardKind.Artifact,
                    Title = "Архив колыбели",
                    Description = "Семя Земли в герметичной капсуле.",
                    LootId = "earth-seed",
                    BodyIndex = 3,
                },
                new()
                {
                    Id = "solar-crown-reward",
                    Kind = SecretRewardKind.Relic,
                    Title = "Венец Солнца",
                    Description = "Реликвия, за которую Храм готов торговаться.",
                    LootId = "solar-crown",
                    BodyIndex = 0,
                },
                new()
                {
                    Id = "solar-thread",
                    Kind = SecretRewardKind.Coordinates,
                    Title = "Нить к Раю",
                    Description = "Обрывок маршрута, ведущего к системе Архитектора.",
                    BodyIndex = 2,
                },
                new()
                {
                    Id = "solar-credits",
                    Kind = SecretRewardKind.Credits,
                    Title = "Плата за молчание",
                    Description = "Кредиты от тех, кто предпочёл не знать, что колыбель нашлась.",
                    Credits = 12_000,
                },
                new()
                {
                    Id = "solar-lore",
                    Kind = SecretRewardKind.Lore,
                    Title = "Запись о доме",
                    Description = "Фрагмент бортового журнала первых колонистов.",
                    BodyIndex = 4,
                },
            },
            Events = new SecretEventDefinition[]
            {
                new()
                {
                    Id = "solar-homecoming",
                    Kind = SecretEventKind.Homecoming,
                    Title = "Возвращение домой",
                    Text = "Трап опускается на траву, которой не должно быть. В наушниках — "
                        + "тишина, в которой отчётливо слышно, как кто-то очень старый говорит: «Ну наконец-то».",
                    OneShot = true,
                    BodyIndex = 3,
                    RewardId = "solar-lore",
                },
                new()
                {
                    Id = "solar-eclipse",
                    Kind = SecretEventKind.EclipseVigil,
                    Title = "Затмение над колыбелью",
                    Text = "Луна закрывает Солнце ровно на семь минут. Все приборы показывают "
                        + "одно и то же число, которого нет в календаре.",
                    OneShot = true,
                    BodyIndex = 0,
                    RewardId = "solar-credits",
                },
                new()
                {
                    Id = "solar-belt-echo",
                    Kind = SecretEventKind.Transmission,
                    Title = "Эхо в поясе",
                    Text = "Из обломков приходит позывной на языке, который переводчики называют "
                        + "«слишком человеческим».",
                    OneShot = false,
                    BodyIndex = 6,
                    RewardId = "solar-credits",
                },
            },
            Missions = new SecretMissionDefinition[]
            {
                new()
                {
                    Id = "solar-return-home",
                    Title = "Ступить на Землю",
                    Description = "Спуститься на поверхность колыбели и вернуться, не тронув "
                        + "ничего, кроме собственной памяти.",
                    BodyIndex = 3,
                    AchievementId = "secret-sol-manifest-destiny",
                },
                new()
                {
                    Id = "solar-red-dust",
                    Title = "Красная пыль в сад",
                    Description = "Запустить терраформинг Марса и пережить последствия.",
                    BodyIndex = 5,
                    AchievementId = "secret-sol-oh-humanity",
                },
                new()
                {
                    Id = "solar-belt-prospect",
                    Title = "Разведка пояса",
                    Description = "Собрать пояной лом и не задеть искусственные объекты.",
                    BodyIndex = 6,
                    IsRepeatable = true,
                },
            },
            Ties = new SecretTieDefinition[]
            {
                new()
                {
                    Kind = SecretTieKind.Temple,
                    TargetId = "architect-cult",
                    Description = "Храм зовёт Солнце реликвией и требует отчёта о каждом визите.",
                },
                new()
                {
                    Kind = SecretTieKind.QuietCargo,
                    TargetId = "quiet-cargo",
                    Description = "«Тихий груз» на Земле считается утраченным, а его опись — целой.",
                },
                new()
                {
                    Kind = SecretTieKind.Sectants,
                    TargetId = "sectants",
                    Description = "Сектанты считают колыбель ложью и стреляют по тем, кто это оспаривает.",
                },
                new()
                {
                    Kind = SecretTieKind.Translators,
                    TargetId = "translators",
                    Description = "Переводчики скупают марсианские чертежи: там язык, которого нет в словарях.",
                },
                new()
                {
                    Kind = SecretTieKind.Religion,
                    TargetId = "religion",
                    Description = "Вера в колыбель делит религии сильнее, чем любые войны.",
                },
                new()
                {
                    Kind = SecretTieKind.Law,
                    TargetId = "law",
                    Description = "Разрушение тел Солнечной системы приравнено к преступлению против всех.",
                },
                new()
                {
                    Kind = SecretTieKind.Architect,
                    TargetId = "architect",
                    Description = "На плите Плутона выбито слово, которое Архитектор, по слухам, произносил.",
                },
            },
            Achievements = new SecretAchievementDefinition[]
            {
                new()
                {
                    Id = "secret-sol-manifest-destiny",
                    Title = "Явное предначертание",
                    Description = "Человечество вернулось туда, откуда ушло, и не стало притворяться гостем.",
                    Criterion = "Ступить на Землю в Солнечной системе.",
                },
                new()
                {
                    Id = "secret-sol-oh-humanity",
                    Title = "О человечество!",
                    Description = "Соседний мир переделан под нужды вида, который обещал быть аккуратнее.",
                    Criterion = "Терраформировать Марс.",
                },
                new()
                {
                    Id = "secret-sol-keepers-oath",
                    Title = "Клятва хранителя",
                    Description = "Ни одного разрушенного тела в колыбели — редкая сдержанность.",
                    Criterion = "Посетить все тела Солнечной системы, ничего не разрушив.",
                },
            },
            DestructionConsequences = new SecretConsequenceRule[]
            {
                new()
                {
                    Kind = SecretConsequenceKind.ReligionOutrage | SecretConsequenceKind.Wanted,
                    Magnitude = 60,
                    Text = "Храм объявляет траур и требует имя того, кто поднял руку на колыбель.",
                },
                new()
                {
                    Kind = SecretConsequenceKind.ReputationLoss | SecretConsequenceKind.RaceHostility,
                    Magnitude = 45,
                    Text = "Расы, которые считали человечество мифом, перестают отвечать на вызовы.",
                },
                new()
                {
                    Kind = SecretConsequenceKind.Achievement,
                    Magnitude = 100,
                    Text = "В личном деле появляется отметка, которую не отмывают репутацией.",
                },
                new()
                {
                    Kind = SecretConsequenceKind.SystemDestroyed,
                    Magnitude = 1000,
                    Text = "Если погаснет Солнце, системы больше не будет — только запись о ней.",
                },
            },
            TerraformConsequences = new SecretConsequenceRule[]
            {
                new()
                {
                    Kind = SecretConsequenceKind.SystemTerraformed | SecretConsequenceKind.RaceHostility,
                    Magnitude = 30,
                    Text = "Мир меняется: одним это сад, другим — осквернение чужого дома.",
                },
                new()
                {
                    Kind = SecretConsequenceKind.ReligionOutrage,
                    Magnitude = 25,
                    Text = "Храм требует покаяния и описи изменённых тел.",
                },
                new()
                {
                    Kind = SecretConsequenceKind.Lore,
                    Magnitude = 10,
                    Text = "В архивах находится вторая половина марсианского чертежа.",
                },
            },
        };
    }

    private static SecretSystemDefinition BuildArchitectParadise()
    {
        return new SecretSystemDefinition
        {
            Id = "architect-paradise",
            Kind = SecretSystemKind.ArchitectParadise,
            Title = "Рай Архитектора",
            Subtitle = "Скрытый мир покоя, храмов и садов",
            StarName = "Тихий Свет",
            StarClass = SpectralClass.F,
            SecretSlot = 1,
            Concealment = SecretConcealment.All,
            DangerLevel = 4,
            Access = new SecretAccessRule
            {
                RequiredGates = SecretAccessGateKind.Quest
                    | SecretAccessGateKind.Item
                    | SecretAccessGateKind.Rank,
                RequiredQuestId = "quiet-cargo-pilgrimage",
                RequiredItemId = "quiet-candle",
                RequiredRank = 3,
                AllowCheatFlag = true,
                OneShot = true,
            },
            LoreText = "Система, где всё построено так, будто войн никогда не было. Храмы стоят "
                + "без гарнизонов, сады цветут без садовников, а стражи не спят и не стреляют первыми. "
                + "Архитектор оставил здесь покой — и очень строгие правила, как его не портить.",
            ApproachHint = "Ищите место, где эфир не шумит, а дышит: там нет ни рекламы, ни молитв.",
            Bodies = new SecretBodyDefinition[]
            {
                new()
                {
                    Index = 0,
                    Id = "quiet-light",
                    Name = "Тихий Свет",
                    Kind = SecretBodyKind.Star,
                    Protection = SecretBodyProtection.CannotDestroy | SecretBodyProtection.Sacred,
                    DangerLevel = 4,
                    Description = "Звезда, свет которой не режет глаза. Приборы фиксируют её "
                        + "спокойно, будто им велели не волноваться.",
                    ScannerLine = "Звезда класса F. Спектр ровный, шумов почти нет.",
                },
                new()
                {
                    Index = 1,
                    Id = "gate-of-rest",
                    Name = "Врата Покоя",
                    Kind = SecretBodyKind.Gate,
                    Protection = SecretBodyProtection.CannotDestroy | SecretBodyProtection.Sacred,
                    OrbitAu = 0.4,
                    DangerLevel = 3,
                    IsKeyBody = true,
                    Description = "Кольцо из светлого камня, внутри которого нет ничего, кроме "
                        + "приглашения войти. Врата не открываются силой — только согласием.",
                    ScannerLine = "Искусственное кольцо. Внутренняя область не отражает сигнал.",
                },
                new()
                {
                    Index = 2,
                    Id = "last-drawing-temple",
                    Name = "Храм Последнего Чертёжа",
                    Kind = SecretBodyKind.Temple,
                    Protection = SecretBodyProtection.CannotDestroy
                        | SecretBodyProtection.CannotTerraform
                        | SecretBodyProtection.Sacred,
                    OrbitAu = 0.9,
                    DangerLevel = 2,
                    IsKeyBody = true,
                    Description = "Главный храм системы. Внутри — чертёж, который нельзя скопировать, "
                        + "но можно прочитать один раз. Храм помнит всех, кто пытался его унести.",
                    ScannerLine = "Крупное сооружение. Внутри читается один мощный источник данных.",
                },
                new()
                {
                    Index = 3,
                    Id = "first-morning-garden",
                    Name = "Сад Первого Утра",
                    Kind = SecretBodyKind.Garden,
                    Protection = SecretBodyProtection.CannotDestroy | SecretBodyProtection.Sacred,
                    OrbitAu = 1.1,
                    DangerLevel = 1,
                    Description = "Сад, который цветёт по расписанию, известному только ему. "
                        + "Сорванный цветок не вянет — он ждёт, когда его положат обратно.",
                    ScannerLine = "Планета-сад. Биосигнатуры высокие, угроз нет.",
                },
                new()
                {
                    Index = 4,
                    Id = "choir-of-guardians",
                    Name = "Хор Стражей",
                    Kind = SecretBodyKind.Guardian,
                    Protection = SecretBodyProtection.CannotDestroy | SecretBodyProtection.Sacred,
                    OrbitAu = 1.6,
                    DangerLevel = 5,
                    Description = "Стражи не отвечают на вопросы, пока не услышат правильный. "
                        + "Испытание входа — не бой, а признание: зачем ты пришёл в рай.",
                    ScannerLine = "Группа объектов. Вооружены, но не агрессивны до первого слова.",
                },
                new()
                {
                    Index = 5,
                    Id = "quiet-cargo",
                    Name = "Тихий Груз",
                    Kind = SecretBodyKind.Archive,
                    Protection = SecretBodyProtection.CannotDestroy | SecretBodyProtection.Sacred,
                    OrbitAu = 1.3,
                    DangerLevel = 2,
                    IsKeyBody = true,
                    Description = "То, что Храм называет святыней, а таможня — неучтённым грузом. "
                        + "Ящик без замка, который никто не решается открыть дважды.",
                    ScannerLine = "Контейнер/архив. Внутри один предмет и очень много молчания.",
                },
                new()
                {
                    Index = 6,
                    Id = "translators-archive",
                    Name = "Архив Переводчиков",
                    Kind = SecretBodyKind.Archive,
                    Protection = SecretBodyProtection.CannotTerraform
                        | SecretBodyProtection.DestructionConsequence,
                    OrbitAu = 1.9,
                    DangerLevel = 2,
                    Description = "Библиотека, где хранятся языки, на которых больше никто не "
                        + "говорит. Переводчики считают её своим настоящим домом.",
                    ScannerLine = "Архив. Тысячи носителей, низкий энергетический след.",
                },
            },
            Loot = new SecretLootDefinition[]
            {
                new()
                {
                    Id = "quiet-cargo-relic",
                    Name = "Тихий Груз",
                    Kind = SecretLootKind.Relic,
                    ValueCredits = 60_000,
                    IsUnique = true,
                    SourceBodyId = "quiet-cargo",
                    Description = "Предмет, который нельзя описать, не соврав. Храм платит за "
                        + "возвращение, сектанты — за уничтожение, переводчики — за молчание.",
                },
                new()
                {
                    Id = "grace-tool",
                    Name = "Инструмент благодати",
                    Kind = SecretLootKind.Tool,
                    ValueCredits = 35_000,
                    IsUnique = true,
                    SourceBodyId = "last-drawing-temple",
                    Description = "Инструмент, который чинит не металл, а трещины в договорах. "
                        + "Работает один раз и только на том, кто не врёт.",
                },
                new()
                {
                    Id = "first-morning-seed",
                    Name = "Семя первого утра",
                    Kind = SecretLootKind.Artifact,
                    ValueCredits = 50_000,
                    IsUnique = true,
                    SourceBodyId = "first-morning-garden",
                    Description = "Семя, которое прорастает в любом грунте, кроме мёртвого. "
                        + "Садовники спорят, считается ли это милосердием.",
                },
                new()
                {
                    Id = "translator-key",
                    Name = "Ключ переводчиков",
                    Kind = SecretLootKind.Data,
                    ValueCredits = 20_000,
                    IsUnique = true,
                    SourceBodyId = "translators-archive",
                    Description = "Словарь языка Архитектора. Двадцать страниц, из них девятнадцать — "
                        + "предупреждения.",
                },
                new()
                {
                    Id = "guardian-lens",
                    Name = "Линза стража",
                    Kind = SecretLootKind.Tool,
                    ValueCredits = 15_000,
                    MaxCount = 2,
                    SourceBodyId = "choir-of-guardians",
                    Description = "Оптика, которая видит намерение раньше, чем оружие. Вежливым "
                        + "показывает выход, грубым — стену.",
                },
            },
            Rewards = new SecretRewardDefinition[]
            {
                new()
                {
                    Id = "paradise-revelation",
                    Kind = SecretRewardKind.Achievement,
                    Title = "Откровение Архитектора",
                    Description = "Услышать то, что Архитектор оставил вместо ответа.",
                    AchievementId = "secret-par-revelation",
                    BodyIndex = 2,
                },
                new()
                {
                    Id = "paradise-grace",
                    Kind = SecretRewardKind.Tool,
                    Title = "Благодать",
                    Description = "Инструмент, который чинит договоры.",
                    LootId = "grace-tool",
                    BodyIndex = 2,
                },
                new()
                {
                    Id = "paradise-cargo",
                    Kind = SecretRewardKind.Relic,
                    Title = "Тихий Груз",
                    Description = "Реликвия, из-за которой спорят три силы.",
                    LootId = "quiet-cargo-relic",
                    BodyIndex = 5,
                },
                new()
                {
                    Id = "paradise-seed",
                    Kind = SecretRewardKind.Artifact,
                    Title = "Семя первого утра",
                    Description = "Артефакт сада, который не должен был дожить до наших дней.",
                    LootId = "first-morning-seed",
                    BodyIndex = 3,
                },
                new()
                {
                    Id = "paradise-lore",
                    Kind = SecretRewardKind.Lore,
                    Title = "Чертёж без копий",
                    Description = "Один взгляд на чертёж, который нельзя пересказать.",
                    BodyIndex = 2,
                },
                new()
                {
                    Id = "paradise-credits",
                    Kind = SecretRewardKind.Credits,
                    Title = "Дар на дорогу",
                    Description = "Кредиты, оставленные у врат для тех, кто уходит без добычи.",
                    Credits = 25_000,
                },
                new()
                {
                    Id = "paradise-thread",
                    Kind = SecretRewardKind.Coordinates,
                    Title = "Тропа к колыбели",
                    Description = "Обрывок маршрута к Солнечной системе.",
                    BodyIndex = 6,
                },
            },
            Events = new SecretEventDefinition[]
            {
                new()
                {
                    Id = "paradise-audience",
                    Kind = SecretEventKind.ArchitectRevelation,
                    Title = "Откровение Архитектора",
                    Text = "Чертёж складывается в фразу: «Я строил не для вас. Но вы всё равно "
                        + "пришли — значит, стройте дальше». Дальше — тишина и очень вежливый страж.",
                    OneShot = true,
                    BodyIndex = 2,
                    RewardId = "paradise-revelation",
                },
                new()
                {
                    Id = "paradise-trial",
                    Kind = SecretEventKind.GuardianTrial,
                    Title = "Испытание стражей",
                    Text = "Стражи спрашивают одно: что ты оставишь здесь, если тебе позволят "
                        + "взять всё. Ответ записывают, но не проверяют.",
                    OneShot = true,
                    BodyIndex = 4,
                    RewardId = "paradise-grace",
                },
                new()
                {
                    Id = "paradise-judgement",
                    Kind = SecretEventKind.TempleJudgement,
                    Title = "Суд Храма",
                    Text = "Храм перечисляет твои долги вслух. Список короткий, но читают его "
                        + "очень долго, чтобы ты успел подумать.",
                    OneShot = true,
                    BodyIndex = 2,
                    RewardId = "paradise-lore",
                },
                new()
                {
                    Id = "paradise-bloom",
                    Kind = SecretEventKind.GardenBloom,
                    Title = "Цветение сада",
                    Text = "Сад раскрывается весь сразу — на одну минуту. В эту минуту можно "
                        + "взять одно семя, и сад не заметит.",
                    OneShot = true,
                    BodyIndex = 3,
                    RewardId = "paradise-seed",
                },
            },
            Missions = new SecretMissionDefinition[]
            {
                new()
                {
                    Id = "paradise-pilgrimage",
                    Title = "Паломничество к чертежу",
                    Description = "Пройти врата, выдержать испытание и прочитать чертёж один раз.",
                    BodyIndex = 2,
                    AchievementId = "secret-par-revelation",
                },
                new()
                {
                    Id = "paradise-cargo-carry",
                    Title = "Тихий груз",
                    Description = "Донести реликвию до врат, не открыв её и не продав по дороге.",
                    BodyIndex = 5,
                },
                new()
                {
                    Id = "paradise-translate",
                    Title = "Слово Архитектора",
                    Description = "Сверить ключ переводчиков с архивом и не сойти с ума от "
                        + "девятнадцати предупреждений.",
                    BodyIndex = 6,
                },
            },
            Ties = new SecretTieDefinition[]
            {
                new()
                {
                    Kind = SecretTieKind.Temple,
                    TargetId = "architect-cult",
                    Description = "Храм считает «Рай» своей святыней и не признаёт чужих прав на вход.",
                },
                new()
                {
                    Kind = SecretTieKind.QuietCargo,
                    TargetId = "quiet-cargo",
                    Description = "«Тихий груз» здесь не груз, а часть убранства — и предмет спора.",
                },
                new()
                {
                    Kind = SecretTieKind.Sectants,
                    TargetId = "sectants",
                    Description = "Сектанты считают рай оскорблением и приходят с оружием.",
                },
                new()
                {
                    Kind = SecretTieKind.Translators,
                    TargetId = "translators",
                    Description = "Переводчики охраняют архив и торгуются за каждый знак.",
                },
                new()
                {
                    Kind = SecretTieKind.Religion,
                    TargetId = "religion",
                    Description = "Посещение «Рая» меняет отношение верующих: от благоговения до анафемы.",
                },
                new()
                {
                    Kind = SecretTieKind.Law,
                    TargetId = "law",
                    Description = "Осквернение храма объявляется преступлением против всех рас.",
                },
                new()
                {
                    Kind = SecretTieKind.Architect,
                    TargetId = "architect",
                    Description = "Чертёж в храме подписан рукой, которую Архитектор никогда не показывал.",
                },
            },
            Achievements = new SecretAchievementDefinition[]
            {
                new()
                {
                    Id = "secret-par-revelation",
                    Title = "Откровение Архитектора",
                    Description = "Прочитать чертёж и понять, что он был не для тебя.",
                    Criterion = "Пройти испытание стражей и прочитать чертёж в «Раю».",
                },
                new()
                {
                    Id = "secret-par-custodian",
                    Title = "Хранитель покоя",
                    Description = "Не оставить в «Раю» ни одного следа, кроме собственных шагов.",
                    Criterion = "Посетить «Рай», ничего не разрушив и не осквернив.",
                },
            },
            DestructionConsequences = new SecretConsequenceRule[]
            {
                new()
                {
                    Kind = SecretConsequenceKind.ReligionOutrage
                        | SecretConsequenceKind.Wanted
                        | SecretConsequenceKind.FactionWar,
                    Magnitude = 90,
                    Text = "Храм объявляет анафему: отныне каждый приход знает имя осквернителя.",
                },
                new()
                {
                    Kind = SecretConsequenceKind.RaceHostility | SecretConsequenceKind.FactionWar,
                    Magnitude = 70,
                    Text = "Сектанты выходят на охоту, и это единственное, в чём они согласны с Храмом.",
                },
                new()
                {
                    Kind = SecretConsequenceKind.LossOfLoot,
                    Magnitude = 50,
                    Text = "Дары исчезают: стражи забирают то, что не смогли защитить.",
                },
                new()
                {
                    Kind = SecretConsequenceKind.SystemDestroyed | SecretConsequenceKind.Lore,
                    Magnitude = 500,
                    Text = "Покой разрушен навсегда; в архивах остаётся только описание сада.",
                },
            },
            TerraformConsequences = new SecretConsequenceRule[]
            {
                new()
                {
                    Kind = SecretConsequenceKind.SystemTerraformed | SecretConsequenceKind.ReligionOutrage,
                    Magnitude = 40,
                    Text = "Сад вянет по расписанию, которого больше нет; Храм считает это приговором.",
                },
                new()
                {
                    Kind = SecretConsequenceKind.RaceHostility,
                    Magnitude = 30,
                    Text = "Стражи больше не спят: покой не терраформируют, его охраняют.",
                },
            },
        };
    }

    private static SecretSystemDefinition BuildGalacticCoreVoice()
    {
        return new SecretSystemDefinition
        {
            Id = "galactic-core-voice",
            Kind = SecretSystemKind.GalacticCoreVoice,
            Title = "Голос в центре галактики",
            Subtitle = "Заготовка: разговор у ядра",
            StarName = "Ядро",
            StarClass = SpectralClass.B,
            SecretSlot = 2,
            Concealment = SecretConcealment.All,
            DangerLevel = 5,
            IsPlaceholder = true,
            Access = new SecretAccessRule
            {
                RequiredGates = SecretAccessGateKind.Coordinates,
                AllowCheatFlag = true,
                OneShot = true,
            },
            LoreText = "Один разговор, который нельзя повторить. Ядро галактики отвечает тем, "
                + "кто дошёл, но никогда не отвечает дважды одним и тем же голосом.",
            ApproachHint = "Фон краснеет к центру; в этом красном кто-то очень долго молчит.",
            Bodies = new SecretBodyDefinition[]
            {
                new()
                {
                    Index = 0,
                    Id = "core",
                    Name = "Ядро",
                    Kind = SecretBodyKind.Star,
                    Protection = SecretBodyProtection.CannotDestroy | SecretBodyProtection.Sacred,
                    DangerLevel = 5,
                    IsKeyBody = true,
                    Description = "Свет, который не греет, и гул гравитации, который слышно кожей.",
                    ScannerLine = "Плотное ядро. Приборы показывают больше, чем существует.",
                },
                new()
                {
                    Index = 1,
                    Id = "listener",
                    Name = "Слушатель",
                    Kind = SecretBodyKind.Guardian,
                    Protection = SecretBodyProtection.CannotDestroy,
                    OrbitAu = 0.2,
                    DangerLevel = 4,
                    Description = "Одинокая платформа без экипажа. Отвечает на вопросы, но не задаёт их.",
                    ScannerLine = "Искусственный объект. Активен, вооружения не видно.",
                },
            },
            Loot = new SecretLootDefinition[]
            {
                new()
                {
                    Id = "core-answer",
                    Name = "Ответ ядра",
                    Kind = SecretLootKind.Data,
                    ValueCredits = 30_000,
                    IsUnique = true,
                    SourceBodyId = "listener",
                    Description = "Запись голоса, который знает твой маршрут лучше тебя.",
                },
            },
            Rewards = new SecretRewardDefinition[]
            {
                new()
                {
                    Id = "core-word",
                    Kind = SecretRewardKind.Achievement,
                    Title = "Слово из Ядра",
                    Description = "Услышать ответ и не суметь его пересказать.",
                    AchievementId = "secret-core-word",
                    BodyIndex = 1,
                },
                new()
                {
                    Id = "core-lore",
                    Kind = SecretRewardKind.Lore,
                    Title = "Красная тишина",
                    Description = "Фрагмент разговора, который начинается со слова «однажды».",
                },
            },
            Events = new SecretEventDefinition[]
            {
                new()
                {
                    Id = "core-conversation",
                    Kind = SecretEventKind.GalacticCoreConversation,
                    Title = "Разговор в центре",
                    Text = "Голос спрашивает, зачем ты пришёл так далеко, и ждёт ответа, "
                        + "которого у тебя нет.",
                    OneShot = true,
                    BodyIndex = 1,
                    RewardId = "core-word",
                },
            },
            Missions = new SecretMissionDefinition[]
            {
                new()
                {
                    Id = "core-reach",
                    Title = "Дойти до ядра",
                    Description = "Добраться до центра галактики и ответить на вопрос.",
                    BodyIndex = 0,
                    AchievementId = "secret-core-word",
                },
            },
            Ties = new SecretTieDefinition[]
            {
                new()
                {
                    Kind = SecretTieKind.Sectants,
                    TargetId = "sectants",
                    Description = "Сектанты охраняют подходы и считают разговор своей монополией.",
                },
                new()
                {
                    Kind = SecretTieKind.Architect,
                    TargetId = "architect",
                    Description = "В голосе ядра иногда слышат интонации Архитектора.",
                },
            },
            Achievements = new SecretAchievementDefinition[]
            {
                new()
                {
                    Id = "secret-core-word",
                    Title = "Слово из Ядра",
                    Description = "Единственный разговор, который нельзя повторить.",
                    Criterion = "Поговорить с ядром галактики.",
                },
            },
            DestructionConsequences = new SecretConsequenceRule[]
            {
                new()
                {
                    Kind = SecretConsequenceKind.ReligionOutrage | SecretConsequenceKind.FactionWar,
                    Magnitude = 100,
                    Text = "Ядро не разрушить, но попытка считается объявлением войны всем.",
                },
            },
            TerraformConsequences = new SecretConsequenceRule[]
            {
                new()
                {
                    Kind = SecretConsequenceKind.Lore,
                    Magnitude = 5,
                    Text = "Ядро не терраформируют: оно само меняет тех, кто пытается.",
                },
            },
        };
    }

    private static SecretSystemDefinition BuildArchitectForge()
    {
        return new SecretSystemDefinition
        {
            Id = "architect-forge",
            Kind = SecretSystemKind.ArchitectForge,
            Title = "Кузня Архитектора",
            Subtitle = "Заготовка: мастерская и инструменты",
            StarName = "Горн",
            StarClass = SpectralClass.A,
            SecretSlot = 3,
            Concealment = SecretConcealment.Map | SecretConcealment.Scanner | SecretConcealment.Charts,
            DangerLevel = 4,
            IsPlaceholder = true,
            Access = new SecretAccessRule
            {
                RequiredGates = SecretAccessGateKind.Item | SecretAccessGateKind.Rank,
                RequiredItemId = "forge-key",
                RequiredRank = 5,
                AllowCheatFlag = true,
                OneShot = false,
                CooldownSeconds = 86_400L,
            },
            LoreText = "Мастерская, где Архитектор чинил миры и, судя по описи, не всё починил. "
                + "Инструменты разложены по местам, будто хозяин вышел на минуту.",
            ApproachHint = "В спектре звезды есть линия, которой не бывает у природных звёзд.",
            Bodies = new SecretBodyDefinition[]
            {
                new()
                {
                    Index = 0,
                    Id = "forge-star",
                    Name = "Горн",
                    Kind = SecretBodyKind.Star,
                    Protection = SecretBodyProtection.CannotDestroy,
                    DangerLevel = 4,
                    Description = "Звезда с искусственной линией в спектре. Светит ровно, как лампа.",
                    ScannerLine = "Звезда класса A. В спектре посторонняя линия.",
                },
                new()
                {
                    Index = 1,
                    Id = "forge-hall",
                    Name = "Мастерская",
                    Kind = SecretBodyKind.Archive,
                    Protection = SecretBodyProtection.CannotTerraform
                        | SecretBodyProtection.DestructionConsequence,
                    OrbitAu = 0.8,
                    DangerLevel = 3,
                    IsKeyBody = true,
                    Description = "Зал с инструментами, которые не ржавеют. На стене — список "
                        + "незаконченных работ без единой даты.",
                    ScannerLine = "Искусственная структура. Тепловой след, движение внутри.",
                },
            },
            Loot = new SecretLootDefinition[]
            {
                new()
                {
                    Id = "architect-wrench",
                    Name = "Ключ Архитектора",
                    Kind = SecretLootKind.Tool,
                    ValueCredits = 45_000,
                    IsUnique = true,
                    SourceBodyId = "forge-hall",
                    Description = "Инструмент, который подходит к любому замку, кроме тех, "
                        + "что заперты изнутри.",
                },
            },
            Rewards = new SecretRewardDefinition[]
            {
                new()
                {
                    Id = "forge-spark",
                    Kind = SecretRewardKind.Achievement,
                    Title = "Искра Архитектора",
                    Description = "Взять инструмент и не сломать мастерскую.",
                    AchievementId = "secret-forge-spark",
                    BodyIndex = 1,
                },
                new()
                {
                    Id = "forge-credits",
                    Kind = SecretRewardKind.Credits,
                    Title = "Оплата ремонта",
                    Description = "Кредиты, оставленные в ящике с надписью «потом».",
                    Credits = 18_000,
                },
            },
            Events = new SecretEventDefinition[]
            {
                new()
                {
                    Id = "forge-hum",
                    Kind = SecretEventKind.Transmission,
                    Title = "Гул мастерской",
                    Text = "Инструменты начинают гудеть в унисон, будто мастер вернулся и "
                        + "не одобряет беспорядок.",
                    OneShot = false,
                    BodyIndex = 1,
                    RewardId = "forge-credits",
                },
            },
            Missions = new SecretMissionDefinition[]
            {
                new()
                {
                    Id = "forge-repair",
                    Title = "Незаконченная работа",
                    Description = "Дочитать опись и закрыть одну строку из списка.",
                    BodyIndex = 1,
                    AchievementId = "secret-forge-spark",
                },
            },
            Ties = new SecretTieDefinition[]
            {
                new()
                {
                    Kind = SecretTieKind.Architect,
                    TargetId = "architect",
                    Description = "Мастерская подписана тем же именем, что и храм в «Раю».",
                },
                new()
                {
                    Kind = SecretTieKind.Law,
                    TargetId = "law",
                    Description = "Вынос инструментов приравнен к краже собственности Архитектора.",
                },
            },
            Achievements = new SecretAchievementDefinition[]
            {
                new()
                {
                    Id = "secret-forge-spark",
                    Title = "Искра Архитектора",
                    Description = "Прикоснуться к инструменту, которым чинили миры.",
                    Criterion = "Взять инструмент в Кузне Архитектора.",
                },
            },
            DestructionConsequences = new SecretConsequenceRule[]
            {
                new()
                {
                    Kind = SecretConsequenceKind.ReputationLoss | SecretConsequenceKind.LossOfLoot,
                    Magnitude = 60,
                    Text = "Инструменты гаснут: мастерская закрывается для того, кто ломал.",
                },
            },
            TerraformConsequences = new SecretConsequenceRule[]
            {
                new()
                {
                    Kind = SecretConsequenceKind.LossOfLoot,
                    Magnitude = 30,
                    Text = "Изменённая мастерская перестаёт узнавать гостя.",
                },
            },
        };
    }

    private static SecretSystemDefinition BuildSeedVault()
    {
        return new SecretSystemDefinition
        {
            Id = "seed-vault",
            Kind = SecretSystemKind.SeedVault,
            Title = "Хранилище семян",
            Subtitle = "Заготовка: генетические архивы погибших миров",
            StarName = "Сторож",
            StarClass = SpectralClass.K,
            SecretSlot = 4,
            Concealment = SecretConcealment.All,
            DangerLevel = 2,
            IsPlaceholder = true,
            Access = new SecretAccessRule
            {
                RequiredGates = SecretAccessGateKind.Rumors | SecretAccessGateKind.Coordinates,
                RequiredRumors = 5,
                AllowCheatFlag = true,
                OneShot = false,
            },
            LoreText = "Склад семян миров, которых больше нет. Каждый ящик подписан и каждый "
                + "ящик пуст ровно настолько, насколько нужно для надежды.",
            ApproachHint = "Слухи называют его «амбаром на краю»: там пахнет землёй в вакууме.",
            Bodies = new SecretBodyDefinition[]
            {
                new()
                {
                    Index = 0,
                    Id = "vault-star",
                    Name = "Сторож",
                    Kind = SecretBodyKind.Star,
                    Protection = SecretBodyProtection.CannotDestroy,
                    DangerLevel = 2,
                    Description = "Оранжевый карлик, вокруг которого ничего не летает, кроме склада.",
                    ScannerLine = "Звезда класса K. Один искусственный объект на орбите.",
                },
                new()
                {
                    Index = 1,
                    Id = "vault-hall",
                    Name = "Амбар",
                    Kind = SecretBodyKind.Archive,
                    Protection = SecretBodyProtection.CannotTerraform
                        | SecretBodyProtection.DestructionConsequence,
                    OrbitAu = 0.6,
                    DangerLevel = 2,
                    IsKeyBody = true,
                    Description = "Хранилище с климат-контролем и списком миров, у которых "
                        + "больше нет названий.",
                    ScannerLine = "Склад. Тысячи контейнеров, низкая температура.",
                },
            },
            Loot = new SecretLootDefinition[]
            {
                new()
                {
                    Id = "vault-seed",
                    Name = "Семя погибшего мира",
                    Kind = SecretLootKind.Artifact,
                    ValueCredits = 22_000,
                    IsUnique = true,
                    SourceBodyId = "vault-hall",
                    Description = "Семя, у которого нет планеты. Пока нет.",
                },
            },
            Rewards = new SecretRewardDefinition[]
            {
                new()
                {
                    Id = "vault-keeper",
                    Kind = SecretRewardKind.Achievement,
                    Title = "Смотритель амбара",
                    Description = "Взять одно семя и оставить остальные.",
                    AchievementId = "secret-vault-keeper",
                    BodyIndex = 1,
                },
                new()
                {
                    Id = "vault-lore",
                    Kind = SecretRewardKind.Lore,
                    Title = "Опись миров",
                    Description = "Список названий, которые больше нигде не встречаются.",
                },
            },
            Events = new SecretEventDefinition[]
            {
                new()
                {
                    Id = "vault-inventory",
                    Kind = SecretEventKind.Transmission,
                    Title = "Инвентаризация",
                    Text = "Склад сам пересчитывает ящики и один раз ошибается в свою пользу.",
                    OneShot = true,
                    BodyIndex = 1,
                    RewardId = "vault-lore",
                },
            },
            Missions = new SecretMissionDefinition[]
            {
                new()
                {
                    Id = "vault-one-seed",
                    Title = "Одно семя",
                    Description = "Выбрать одно семя и не пожалеть о выборе.",
                    BodyIndex = 1,
                    AchievementId = "secret-vault-keeper",
                },
            },
            Ties = new SecretTieDefinition[]
            {
                new()
                {
                    Kind = SecretTieKind.Temple,
                    TargetId = "architect-cult",
                    Description = "Храм считает хранилище доказательством, что миры можно вернуть.",
                },
                new()
                {
                    Kind = SecretTieKind.Translators,
                    TargetId = "translators",
                    Description = "Переводчики ищут в описи названия, которых нет в словарях.",
                },
            },
            Achievements = new SecretAchievementDefinition[]
            {
                new()
                {
                    Id = "secret-vault-keeper",
                    Title = "Смотритель амбара",
                    Description = "Один мир можно начать с одного семени.",
                    Criterion = "Забрать семя из Хранилища.",
                },
            },
            DestructionConsequences = new SecretConsequenceRule[]
            {
                new()
                {
                    Kind = SecretConsequenceKind.ReligionOutrage | SecretConsequenceKind.LossOfLoot,
                    Magnitude = 70,
                    Text = "Склад закрывается: Храм объявляет траур по мирам, которых и так нет.",
                },
            },
            TerraformConsequences = new SecretConsequenceRule[]
            {
                new()
                {
                    Kind = SecretConsequenceKind.LossOfLoot,
                    Magnitude = 20,
                    Text = "Климат-контроль сбит, часть ящиков больше не откроется.",
                },
            },
        };
    }

    private static SecretSystemDefinition BuildGhostFleet()
    {
        return new SecretSystemDefinition
        {
            Id = "ghost-fleet",
            Kind = SecretSystemKind.GhostFleet,
            Title = "Флот-призрак",
            Subtitle = "Заготовка: дрейфующие корабли без экипажа",
            StarName = "Немая",
            StarClass = SpectralClass.M,
            SecretSlot = 5,
            Concealment = SecretConcealment.Map | SecretConcealment.Scanner,
            DangerLevel = 3,
            IsPlaceholder = true,
            Access = new SecretAccessRule
            {
                RequiredGates = SecretAccessGateKind.Rumors,
                RequiredRumors = 2,
                AllowCheatFlag = true,
                OneShot = false,
            },
            LoreText = "Корабли, которые идут строем без экипажа и без приказов. Каждый раз, "
                + "когда их считают, число немного другое.",
            ApproachHint = "В эфире повторяется один и тот же позывной с разными именами.",
            Bodies = new SecretBodyDefinition[]
            {
                new()
                {
                    Index = 0,
                    Id = "mute-star",
                    Name = "Немая",
                    Kind = SecretBodyKind.Star,
                    Protection = SecretBodyProtection.CannotDestroy,
                    DangerLevel = 3,
                    Description = "Красный карлик, который не даёт вспышек. Даже звёзды здесь "
                        + "предпочитают молчать.",
                    ScannerLine = "Звезда класса M. Активность ниже нормы.",
                },
                new()
                {
                    Index = 1,
                    Id = "ship-graveyard",
                    Name = "Кладбище кораблей",
                    Kind = SecretBodyKind.AsteroidBelt,
                    Protection = SecretBodyProtection.CannotDestroy,
                    OrbitAu = 0.9,
                    DangerLevel = 3,
                    IsKeyBody = true,
                    Description = "Обломки, которые держат строй. Ни одного тела, ни одной "
                        + "записи о наборе экипажа.",
                    ScannerLine = "Пояс обломков. Несколько целей отвечают на запрос.",
                },
                new()
                {
                    Index = 2,
                    Id = "escort",
                    Name = "Автоматический конвой",
                    Kind = SecretBodyKind.Guardian,
                    Protection = SecretBodyProtection.CannotDestroy,
                    OrbitAu = 1.1,
                    DangerLevel = 5,
                    Description = "Конвой, который охраняет то, чего уже нет. Стреляет только "
                        + "если подойти с включённым оружием.",
                    ScannerLine = "Боевые объекты. Активны, но не наводятся.",
                },
            },
            Loot = new SecretLootDefinition[]
            {
                new()
                {
                    Id = "fleet-log",
                    Name = "Судовой журнал без даты",
                    Kind = SecretLootKind.Data,
                    ValueCredits = 12_000,
                    IsUnique = true,
                    SourceBodyId = "ship-graveyard",
                    Description = "Журнал, где каждый день записан как «сегодня», и ни одного имени.",
                },
            },
            Rewards = new SecretRewardDefinition[]
            {
                new()
                {
                    Id = "fleet-witness",
                    Kind = SecretRewardKind.Achievement,
                    Title = "Свидетель флота",
                    Description = "Увидеть строй, который никто не отдавал.",
                    AchievementId = "secret-fleet-witness",
                    BodyIndex = 1,
                },
                new()
                {
                    Id = "fleet-credits",
                    Kind = SecretRewardKind.Credits,
                    Title = "Доля мародёра",
                    Description = "Кредиты из сейфа, который открылся сам.",
                    Credits = 8_000,
                },
            },
            Events = new SecretEventDefinition[]
            {
                new()
                {
                    Id = "fleet-roll-call",
                    Kind = SecretEventKind.Transmission,
                    Title = "Перекличка",
                    Text = "Флот называет имена. Одно из них совпадает с твоим — задолго до того, "
                        + "как ты родился.",
                    OneShot = true,
                    BodyIndex = 1,
                    RewardId = "fleet-witness",
                },
            },
            Missions = new SecretMissionDefinition[]
            {
                new()
                {
                    Id = "fleet-count",
                    Title = "Сосчитать корабли",
                    Description = "Сосчитать строй дважды и получить одинаковое число.",
                    BodyIndex = 1,
                    AchievementId = "secret-fleet-witness",
                },
            },
            Ties = new SecretTieDefinition[]
            {
                new()
                {
                    Kind = SecretTieKind.Architect,
                    TargetId = "architect",
                    Description = "На борту одного корабля — чертёж, подписанный Архитектором.",
                },
                new()
                {
                    Kind = SecretTieKind.Sectants,
                    TargetId = "sectants",
                    Description = "Сектанты считают флот своей потерянной экспедицией.",
                },
            },
            Achievements = new SecretAchievementDefinition[]
            {
                new()
                {
                    Id = "secret-fleet-witness",
                    Title = "Свидетель флота",
                    Description = "Строй без экипажа, который всё-таки кого-то ждёт.",
                    Criterion = "Услышать перекличку флота.",
                },
            },
            DestructionConsequences = new SecretConsequenceRule[]
            {
                new()
                {
                    Kind = SecretConsequenceKind.RaceHostility | SecretConsequenceKind.LossOfLoot,
                    Magnitude = 40,
                    Text = "Конвой отвечает: мародёрство здесь считают объявлением себя вне закона.",
                },
            },
            TerraformConsequences = new SecretConsequenceRule[]
            {
                new()
                {
                    Kind = SecretConsequenceKind.Lore,
                    Magnitude = 5,
                    Text = "Терраформировать нечего: обломки не отвечают на изменения.",
                },
            },
        };
    }
}
