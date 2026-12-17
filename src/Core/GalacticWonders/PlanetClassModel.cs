using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using DarkSpace.Core.Atmosphere;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.GalacticWonders;

/// <summary>Неизменяемое описание категории планеты в духе Spore.</summary>
/// <param name="Id">Стабильный ASCII-идентификатор категории.</param>
/// <param name="Name">Отображаемое имя.</param>
/// <param name="Description">Краткое описание для карты/журнала.</param>
/// <param name="Tier">Категория T0–T3 или особая.</param>
/// <param name="Subtype">Подтип категории.</param>
/// <param name="Biome">Соответствующий тип планеты проекта.</param>
/// <param name="AtmosphereKind">Тип атмосферы.</param>
/// <param name="MinTemperatureC">Минимальная температура, °C.</param>
/// <param name="MaxTemperatureC">Максимальная температура, °C.</param>
/// <param name="EcosystemLevel">Уровень экосистемы 0..3.</param>
/// <param name="Habitability">Базовая обитаемость 0..100.</param>
/// <param name="CanColonize">Можно ли колонизировать без терраформирования.</param>
/// <param name="CanTerraform">Можно ли терраформировать.</param>
/// <param name="IsLandable">Разрешена ли посадка.</param>
/// <param name="HasSpice">Есть ли ресурс-пряность.</param>
/// <param name="LootTier">Уровень лута 0..3.</param>
/// <param name="Weight">Вес выбора внутри своей группы.</param>
/// <param name="RequiresHost">Требуется ли планета-хозяин (спутник).</param>
/// <param name="DiesWithHost">Гибнет ли вместе с хозяином.</param>
/// <param name="IsHomeworld">Родная планета: бесплатный ремонт/зарядка, инструменты без скидок.</param>
/// <param name="IsCube">Кубическая планета.</param>
/// <param name="IsFairyTale">Сказочная планета.</param>
/// <param name="IsSaveGameEcho">«Сохранённая игра» — отголосок другого мира.</param>
/// <param name="IsAdventure">Планета-приключение.</param>
/// <param name="IsEarth">Земля из секретной Солнечной системы.</param>
/// <param name="IsGasGiant">Газовый гигант (неколонизируемый).</param>
/// <param name="IsSpiceless">Планета без пряности.</param>
/// <param name="HasStageSign">Есть ли знак этапа развития.</param>
/// <param name="ProvidesFreeRepair">Бесплатный ремонт на родной планете.</param>
/// <param name="ProvidesFreeRecharge">Бесплатная зарядка на родной планете.</param>
/// <param name="ToolsNoDiscount">Инструменты на родной планете продаются без скидок.</param>
/// <param name="ProtectFromTerraform">Запрещено терраформировать (Земля/ключевые тела).</param>
public sealed record PlanetClassDefinition(
    string Id,
    string Name,
    string Description,
    PlanetTier Tier,
    PlanetClassSubtype Subtype,
    PlanetType Biome,
    PlanetAtmosphereKind AtmosphereKind,
    double MinTemperatureC,
    double MaxTemperatureC,
    int EcosystemLevel,
    int Habitability,
    bool CanColonize,
    bool CanTerraform,
    bool IsLandable,
    bool HasSpice,
    int LootTier,
    int Weight,
    bool RequiresHost = false,
    bool DiesWithHost = false,
    bool IsHomeworld = false,
    bool IsCube = false,
    bool IsFairyTale = false,
    bool IsSaveGameEcho = false,
    bool IsAdventure = false,
    bool IsEarth = false,
    bool IsGasGiant = false,
    bool IsSpiceless = false,
    bool HasStageSign = true,
    bool ProvidesFreeRepair = false,
    bool ProvidesFreeRecharge = false,
    bool ToolsNoDiscount = false,
    bool ProtectFromTerraform = false)
{
    /// <summary>Является ли категория особой.</summary>
    public bool IsSpecial => Tier == PlanetTier.Special;

    /// <summary>Требуется ли терраформирование перед колонизацией.</summary>
    public bool RequiresTerraformToColonize => !CanColonize && CanTerraform;
}

/// <summary>Экземпляр категории планеты с детерминированными параметрами.</summary>
public sealed record PlanetClass
{
    /// <summary>Стабильный детерминированный идентификатор экземпляра.</summary>
    public ulong Id { get; init; }

    /// <summary>Сид экземпляра.</summary>
    public ulong Seed { get; init; }

    /// <summary>Идентификатор определения из <see cref="PlanetClassCatalog"/>.</summary>
    public string DefinitionId { get; init; } = string.Empty;

    /// <summary>Категория T0–T3/особая.</summary>
    public PlanetTier Tier { get; init; }

    /// <summary>Подтип категории.</summary>
    public PlanetClassSubtype Subtype { get; init; }

    /// <summary>Тип планеты проекта (биом).</summary>
    public PlanetType Biome { get; init; }

    /// <summary>Тип атмосферы.</summary>
    public PlanetAtmosphereKind AtmosphereKind { get; init; }

    /// <summary>Детерминированный состав атмосферы (нормированный).</summary>
    public AtmosphereComposition Atmosphere { get; init; } = AtmosphereComposition.Empty;

    /// <summary>Давление атмосферы, кПа.</summary>
    public double PressureKPa { get; init; }

    /// <summary>Средняя температура поверхности, °C.</summary>
    public double TemperatureC { get; init; }

    /// <summary>Обитаемость 0..100.</summary>
    public int Habitability { get; init; }

    /// <summary>Вид сказочной планеты (для <see cref="PlanetClassSubtype.FairyTale"/>).</summary>
    public FairyTaleKind? FairyKind { get; init; }

    /// <summary>Палитра газового гиганта (для <see cref="PlanetClassSubtype.GasGiant"/>).</summary>
    public GasGiantPalette? GiantPalette { get; init; }

    /// <summary>Индекс планеты-хозяина для спутника (-1 — нет хозяина).</summary>
    public int HostBodyIndex { get; init; } = -1;

    /// <summary>Обнаружена ли планета.</summary>
    public bool Discovered { get; init; }

    /// <summary>Терраформирована ли планета.</summary>
    public bool Terraformed { get; init; }

    /// <summary>Определение категории.</summary>
    /// <exception cref="KeyNotFoundException">Если идентификатор отсутствует в каталоге.</exception>
    public PlanetClassDefinition Definition => PlanetClassCatalog.Get(DefinitionId);

    /// <summary>Можно ли колонизировать сейчас (сразу или после терраформирования).</summary>
    public bool CanColonizeNow => Definition.CanColonize || (Terraformed && Definition.Tier == PlanetTier.T0);

    /// <summary>Можно ли терраформировать (с учётом защищённых планет).</summary>
    public bool CanTerraformNow => Definition.CanTerraform && !Definition.ProtectFromTerraform;

    /// <summary>Разрешена ли посадка.</summary>
    public bool IsLandable => Definition.IsLandable;

    /// <summary>Есть ли пряность.</summary>
    public bool HasSpice => Definition.HasSpice;

    /// <summary>Уровень лута 0..3.</summary>
    public int LootTier => Definition.LootTier;

    /// <summary>Является ли планета спутником.</summary>
    public bool IsMoon => Definition.RequiresHost;

    /// <summary>Гибнет ли планета вместе с хозяином.</summary>
    public bool DiesWithHost => Definition.DiesWithHost;

    /// <summary>Относительная площадь поверхности: спутник — малая, газовый гигант — 0 (нет суши).</summary>
    public double SurfaceAreaFactor => Definition.RequiresHost
        ? 0.05
        : Definition.IsGasGiant ? 0.0 : 1.0;

    /// <summary>Родная планета с бесплатным ремонтом/зарядкой.</summary>
    public bool IsHomeworld => Definition.IsHomeworld;

    /// <summary>Кубическая планета.</summary>
    public bool IsCube => Definition.IsCube;

    /// <summary>Сказочная планета.</summary>
    public bool IsFairyTale => Definition.IsFairyTale;

    /// <summary>Отголосок другого мира.</summary>
    public bool IsSaveGameEcho => Definition.IsSaveGameEcho;

    /// <summary>Планета-приключение.</summary>
    public bool IsAdventure => Definition.IsAdventure;

    /// <summary>Земля.</summary>
    public bool IsEarth => Definition.IsEarth;

    /// <summary>Газовый гигант.</summary>
    public bool IsGasGiant => Definition.IsGasGiant;

    /// <summary>Планета без пряности.</summary>
    public bool IsSpiceless => Definition.IsSpiceless;

    /// <summary>Есть ли знак этапа развития.</summary>
    public bool HasStageSign => Definition.HasStageSign;

    /// <summary>Бесплатный ремонт.</summary>
    public bool ProvidesFreeRepair => Definition.ProvidesFreeRepair;

    /// <summary>Бесплатная зарядка.</summary>
    public bool ProvidesFreeRecharge => Definition.ProvidesFreeRecharge;

    /// <summary>Инструменты без скидок.</summary>
    public bool ToolsNoDiscount => Definition.ToolsNoDiscount;

    /// <summary>Помечает планету обнаруженной.</summary>
    public PlanetClass WithDiscovered() => this with { Discovered = true };

    /// <summary>Терраформирует планету, если это разрешено.</summary>
    /// <exception cref="InvalidOperationException">Если терраформирование запрещено.</exception>
    public PlanetClass Terraform()
    {
        if (!CanTerraformNow)
        {
            throw new InvalidOperationException($"Планета '{DefinitionId}' не подлежит терраформированию.");
        }

        return this with { Terraformed = true };
    }
}

/// <summary>Каталог категорий планет: T0-подтипы, T1–T3 и особые миры.</summary>
public static class PlanetClassCatalog
{
    /// <summary>Идентификатор ледяной T0-планеты.</summary>
    public const string IceId = "t0-ice";

    /// <summary>Идентификатор лавовой T0-планеты.</summary>
    public const string LavaId = "t0-lava";

    /// <summary>Идентификатор каменной T0-планеты.</summary>
    public const string RockyId = "t0-rocky";

    /// <summary>Идентификатор водяной T0-планеты.</summary>
    public const string WaterId = "t0-water";

    /// <summary>Идентификатор плутонической T0-планеты.</summary>
    public const string PlutonianId = "t0-plutonian";

    /// <summary>Идентификатор засушливой T0-планеты.</summary>
    public const string AridId = "t0-arid";

    /// <summary>Идентификатор кипящей T0-планеты.</summary>
    public const string BoilingId = "t0-boiling";

    /// <summary>Идентификатор тающей T0-планеты.</summary>
    public const string MeltingId = "t0-melting";

    /// <summary>Идентификатор микробной T1-планеты.</summary>
    public const string MicrobialId = "t1-microbial";

    /// <summary>Идентификатор T2-биосферы.</summary>
    public const string BiosphereId = "t2-biosphere";

    /// <summary>Идентификатор T3-цивилизованного мира.</summary>
    public const string CivilizedId = "t3-civilized";

    /// <summary>Идентификатор родной планеты.</summary>
    public const string HomeworldId = "special-homeworld";

    /// <summary>Идентификатор кубической планеты.</summary>
    public const string CubeId = "special-cube";

    /// <summary>Идентификатор сказочной планеты.</summary>
    public const string FairyTaleId = "special-fairy-tale";

    /// <summary>Идентификатор планеты без пряности.</summary>
    public const string SpicelessId = "special-spiceless";

    /// <summary>Идентификатор «сохранённой игры».</summary>
    public const string SaveGameEchoId = "special-save-game-echo";

    /// <summary>Идентификатор спутника.</summary>
    public const string MoonId = "special-moon";

    /// <summary>Идентификатор газового гиганта.</summary>
    public const string GasGiantId = "special-gas-giant";

    /// <summary>Идентификатор планеты-приключения.</summary>
    public const string AdventureId = "special-adventure";

    /// <summary>Идентификатор Земли.</summary>
    public const string EarthId = "special-earth";

    /// <summary>Идентификатор планеты без знака этапа.</summary>
    public const string NoStageSignId = "special-no-stage-sign";

    private static readonly IReadOnlyList<PlanetClassDefinition> AllValue = Build();
    private static readonly IReadOnlyDictionary<string, PlanetClassDefinition> ByIdValue = BuildIndex();

    /// <summary>Все определения каталога в стабильном порядке.</summary>
    public static IReadOnlyList<PlanetClassDefinition> All => AllValue;

    /// <summary>Индекс определений по идентификатору (ordinal, только чтение).</summary>
    public static IReadOnlyDictionary<string, PlanetClassDefinition> ById => ByIdValue;

    /// <summary>Число категорий в каталоге.</summary>
    public static int Count => AllValue.Count;

    /// <summary>Находит определение по идентификатору или возвращает <see langword="null"/>.</summary>
    /// <param name="id">Идентификатор категории.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="id"/> равен <see langword="null"/>.</exception>
    public static PlanetClassDefinition? Find(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        return ByIdValue.TryGetValue(id, out PlanetClassDefinition? definition) ? definition : null;
    }

    /// <summary>Пытается найти определение по идентификатору.</summary>
    /// <param name="id">Идентификатор категории.</param>
    /// <param name="definition">Найденное определение или <see langword="null"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="id"/> равен <see langword="null"/>.</exception>
    public static bool TryGet(string id, out PlanetClassDefinition? definition)
    {
        ArgumentNullException.ThrowIfNull(id);
        return ByIdValue.TryGetValue(id, out definition);
    }

    /// <summary>Возвращает определение по идентификатору или бросает исключение.</summary>
    /// <param name="id">Идентификатор категории.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="id"/> равен <see langword="null"/>.</exception>
    /// <exception cref="KeyNotFoundException">Если идентификатор отсутствует в каталоге.</exception>
    public static PlanetClassDefinition Get(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        if (!ByIdValue.TryGetValue(id, out PlanetClassDefinition? definition) || definition is null)
        {
            throw new KeyNotFoundException($"Категория планеты '{id}' не найдена в каталоге.");
        }

        return definition;
    }

    /// <summary>Возвращает первое определение указанного подтипа (или <see langword="null"/>).</summary>
    /// <param name="subtype">Подтип категории.</param>
    public static PlanetClassDefinition? FindBySubtype(PlanetClassSubtype subtype)
    {
        foreach (PlanetClassDefinition definition in AllValue)
        {
            if (definition.Subtype == subtype)
            {
                return definition;
            }
        }

        return null;
    }

    /// <summary>Возвращает первую категорию, совместимую с биомом (или <see langword="null"/>).</summary>
    /// <param name="biome">Тип планеты проекта.</param>
    public static PlanetClassDefinition? ForBiome(PlanetType biome)
    {
        foreach (PlanetClassDefinition definition in AllValue)
        {
            if (definition.Biome == biome)
            {
                return definition;
            }
        }

        return null;
    }

    /// <summary>Возвращает все категории указанной группы (например, все T0-подтипы).</summary>
    /// <param name="tier">Категория.</param>
    public static IReadOnlyList<PlanetClassDefinition> ForTier(PlanetTier tier)
    {
        var result = new List<PlanetClassDefinition>();
        foreach (PlanetClassDefinition definition in AllValue)
        {
            if (definition.Tier == tier)
            {
                result.Add(definition);
            }
        }

        return new ReadOnlyCollection<PlanetClassDefinition>(result);
    }

    private static IReadOnlyDictionary<string, PlanetClassDefinition> BuildIndex()
    {
        var index = new Dictionary<string, PlanetClassDefinition>(AllValue.Count, StringComparer.Ordinal);
        foreach (PlanetClassDefinition definition in AllValue)
        {
            if (!index.TryAdd(definition.Id, definition))
            {
                throw new InvalidOperationException($"Дублирующийся идентификатор категории планеты: {definition.Id}.");
            }
        }

        return new ReadOnlyDictionary<string, PlanetClassDefinition>(index);
    }

    private static IReadOnlyList<PlanetClassDefinition> Build()
    {
        var list = new List<PlanetClassDefinition>
        {
            new(IceId, "T0: ледяная планета", "Холодный мир с тонкой криоатмосферой; терраформирование возможно, но дорого.",
                PlanetTier.T0, PlanetClassSubtype.Ice, PlanetType.Ice, PlanetAtmosphereKind.Thin, -220, -40, 0, 5, false, true, true, true, 1, 1800),
            new(LavaId, "T0: лавовая планета", "Расплавленная кора и ядовитые испарения; посадка возможна только в броне.",
                PlanetTier.T0, PlanetClassSubtype.Lava, PlanetType.Volcanic, PlanetAtmosphereKind.Toxic, 300, 900, 0, 1, false, false, true, true, 1, 1100),
            new(RockyId, "T0: каменная планета", "Безжизненный камень с пылью; классический кандидат на терраформирование.",
                PlanetTier.T0, PlanetClassSubtype.Rocky, PlanetType.Rocky, PlanetAtmosphereKind.Thin, -80, 80, 0, 10, false, true, true, true, 1, 2200),
            new(WaterId, "T0: водяная планета", "Океан без жизни и без пляжей; после терраформирования станет жилым миром.",
                PlanetTier.T0, PlanetClassSubtype.Water, PlanetType.Oceanic, PlanetAtmosphereKind.Thin, -10, 60, 0, 15, false, true, true, true, 1, 900),
            new(PlutonianId, "T0: плутоническая планета", "Холодный каменный шар на краю системы; терраформирование невозможно.",
                PlanetTier.T0, PlanetClassSubtype.Plutonian, PlanetType.Ice, PlanetAtmosphereKind.None, -240, -120, 0, 1, false, false, true, false, 1, 900),
            new(AridId, "T0: засушливая планета", "Сухие ветры и пыль; вода есть только под корой.",
                PlanetTier.T0, PlanetClassSubtype.Arid, PlanetType.Desert, PlanetAtmosphereKind.Thin, 20, 140, 0, 8, false, true, true, true, 1, 1500),
            new(BoilingId, "T0: кипящая планета", "Парниковый ад с кислотными облаками; терраформирование запрещено.",
                PlanetTier.T0, PlanetClassSubtype.Boiling, PlanetType.Toxic, PlanetAtmosphereKind.Toxic, 150, 500, 0, 2, false, false, true, true, 1, 800),
            new(MeltingId, "T0: тающая планета", "Кора плавится быстрее, чем чинится корпус; только автоматические зонды.",
                PlanetTier.T0, PlanetClassSubtype.Melting, PlanetType.Volcanic, PlanetAtmosphereKind.Steam, 600, 1500, 0, 0, false, false, true, true, 1, 800),
            new(MicrobialId, "T1: микробная планета", "Простейшая жизнь в океанах и трещинах; колонизация возможна с фильтрами.",
                PlanetTier.T1, PlanetClassSubtype.Microbial, PlanetType.Oceanic, PlanetAtmosphereKind.Thin, 0, 40, 1, 30, true, false, true, true, 1, 1),
            new(BiosphereId, "T2: биосфера", "Растения и животные уже делят планету; людям остаётся треть.",
                PlanetTier.T2, PlanetClassSubtype.Biosphere, PlanetType.Jungle, PlanetAtmosphereKind.Breathable, 5, 45, 2, 65, true, false, true, true, 2, 1),
            new(CivilizedId, "T3: цивилизованный мир", "Полная экосистема и местная цивилизация; лучший рынок и худшие споры.",
                PlanetTier.T3, PlanetClassSubtype.Civilized, PlanetType.Jungle, PlanetAtmosphereKind.Breathable, 5, 40, 3, 90, true, false, true, true, 3, 1),
            new(HomeworldId, "Родная планета", "Дом: бесплатный ремонт и зарядка, инструменты без скидок.",
                PlanetTier.Special, PlanetClassSubtype.Homeworld, PlanetType.Oceanic, PlanetAtmosphereKind.Breathable, 10, 30, 3, 95, true, false, true, true, 3, 5,
                IsHomeworld: true, ProvidesFreeRepair: true, ProvidesFreeRecharge: true, ToolsNoDiscount: true),
            new(CubeId, "Кубическая планета", "Геометрия подозрительно правильная; местные законы физики согласованы не полностью.",
                PlanetTier.Special, PlanetClassSubtype.Cube, PlanetType.Exotic, PlanetAtmosphereKind.Thin, -20, 60, 0, 20, true, false, true, true, 2, 4,
                IsCube: true),
            new(FairyTaleId, "Сказочная планета", "Один из десяти невозможных миров; полезен, красив и слегка неправилен.",
                PlanetTier.Special, PlanetClassSubtype.FairyTale, PlanetType.Jungle, PlanetAtmosphereKind.Breathable, 0, 50, 2, 80, true, false, true, true, 3, 6,
                IsFairyTale: true),
            new(SpicelessId, "Планета без пряности", "Богата жизнью, но бедна главным ресурсом галактики.",
                PlanetTier.Special, PlanetClassSubtype.Spiceless, PlanetType.Desert, PlanetAtmosphereKind.Thin, 10, 90, 1, 40, true, false, true, false, 2, 12,
                IsSpiceless: true),
            new(SaveGameEchoId, "«Сохранённая игра»", "Отголосок другого мира: руины, данные и ощущение, что это уже было.",
                PlanetTier.Special, PlanetClassSubtype.SaveGameEcho, PlanetType.Rocky, PlanetAtmosphereKind.Thin, -50, 50, 1, 40, false, false, true, true, 3, 3,
                IsSaveGameEcho: true, HasStageSign: false),
            new(MoonId, "Спутник", "Малая площадь и большая зависимость: гибнет вместе с хозяином.",
                PlanetTier.Special, PlanetClassSubtype.Moon, PlanetType.Rocky, PlanetAtmosphereKind.None, -180, 40, 0, 5, true, false, true, false, 1, 20,
                RequiresHost: true, DiesWithHost: true),
            new(GasGiantId, "Газовый гигант", "Один из четырёх цветов; неколонизируем и непригоден для посадки.",
                PlanetTier.Special, PlanetClassSubtype.GasGiant, PlanetType.GasGiant, PlanetAtmosphereKind.Dense, -180, -20, 0, 0, false, false, false, false, 2, 30,
                IsGasGiant: true),
            new(AdventureId, "Планета-приключение", "Заменяет ближайшую неисследованную T0 и требует внимания, а не колонии.",
                PlanetTier.Special, PlanetClassSubtype.Adventure, PlanetType.Desert, PlanetAtmosphereKind.Thin, 0, 80, 0, 10, false, false, true, true, 2, 8,
                IsAdventure: true),
            new(EarthId, "Земля", "Секретная Солнечная система: голубая планета, которую нельзя терраформировать.",
                PlanetTier.Special, PlanetClassSubtype.Earth, PlanetType.Oceanic, PlanetAtmosphereKind.Breathable, 5, 30, 3, 100, true, false, true, false, 3, 1,
                IsEarth: true, ProvidesFreeRepair: true, ProvidesFreeRecharge: true, ProtectFromTerraform: true),
            new(NoStageSignId, "Планета без знака этапа", "Ни знака, ни подсказки: только камень, лёд и вопрос «а что дальше?».",
                PlanetTier.Special, PlanetClassSubtype.NoStageSign, PlanetType.Rocky, PlanetAtmosphereKind.Thin, -80, 80, 0, 12, false, true, true, true, 1, 11,
                HasStageSign: false),
        };
        return new ReadOnlyCollection<PlanetClassDefinition>(list);
    }
}