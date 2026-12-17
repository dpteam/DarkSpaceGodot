using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Economy.Currencies;

/// <summary>
/// Каталог валют мира: базовые валюты (кредиты, реликвии, тёмные кристаллы, Архикоин)
/// и детерминированно сгенерированные локальные валюты фракций, станций и миров.
/// </summary>
/// <remarks>
/// Каталог — чистые данные без привязки к симуляции и UI. Генерация локальных валют
/// зависит только от мирового сида и <see cref="CurrencySeeds.ContentVersion"/>:
/// одинаковый сид всегда даёт одинаковые коды, названия, символы, точность и базовые стоимости.
/// </remarks>
public sealed class CurrencyCatalog
{
    /// <summary>Код кредитов — основной валюты.</summary>
    public const string CreditsCode = "CRD";

    /// <summary>Код реликвий.</summary>
    public const string RelicsCode = "RLC";

    /// <summary>Код тёмных кристаллов.</summary>
    public const string DarkCrystalsCode = "DRK";

    /// <summary>Код Архикоина.</summary>
    public const string ArchicoinCode = "ARC";

    private const int FactionCurrencyCount = 4;
    private const int StationCurrencyCount = 8;
    private const int LocalCurrencyCount = 4;
    private const int MaxCodeAttempts = 256;

    private static readonly string[] NameRoots =
    {
        "Баблосы",
        "Золотусы",
        "Пустотные марки",
        "Заречные гроши",
        "Клановые зубы",
        "Ржавые монеты",
        "Квантовые ассигнации",
        "Орбитальные центы",
        "Пыльные песо",
        "Эфирные драхмы",
        "Лунные соли",
        "Хранительские свечки",
        "Синдикатские фишки",
        "Кредитные талоны",
        "Тёмные жетоны",
        "Звёздные облигации",
        "Гелиевые купоны",
        "Титановые слитки",
        "Кобальтовые знаки",
        "Астероидные самородки",
        "Туманные расписки",
        "Кристальные векселя",
        "Пиратские дублоны",
        "Пограничные шиллинги",
        "Станционные марки",
        "Имперские печати",
        "Купеческие боны",
        "Шахтёрские жетоны",
        "Дальние рупии",
        "Компасные франки",
        "Нейтронные кроны",
        "Плазменные гинеи",
    };

    private static readonly string[] SymbolPalette =
    {
        "¤",
        "¢",
        "£",
        "¥",
        "₡",
        "₮",
        "₩",
        "₱",
        "৳",
        "₪",
        "⧫",
        "◈",
        "✦",
    };

    private readonly List<CurrencyDefinition> _currencies = new();
    private readonly Dictionary<string, CurrencyDefinition> _byCode = new(StringComparer.Ordinal);

    /// <summary>Все валюты каталога в порядке добавления.</summary>
    public IReadOnlyList<CurrencyDefinition> Currencies => _currencies;

    /// <summary>Число валют в каталоге.</summary>
    public int Count => _currencies.Count;

    /// <summary>Добавляет валюту в каталог, нормализуя её и отклоняя дубликаты и плохие коды.</summary>
    /// <param name="definition">Определение валюты.</param>
    /// <returns>Добавленное определение.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="definition"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Если код некорректен или уже занят, либо каталог переполнен.</exception>
    public CurrencyDefinition Add(CurrencyDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        definition.Normalize();
        if (!CurrencyDefinition.IsValidCode(definition.Code))
        {
            throw new ArgumentException("Код валюты должен состоять из 2–8 латинских букв или цифр.", nameof(definition));
        }

        if (_byCode.ContainsKey(definition.Code))
        {
            throw new ArgumentException("Валюта с таким кодом уже есть в каталоге.", nameof(definition));
        }

        if (_currencies.Count >= CurrencyLimits.MaxCatalogCurrencies)
        {
            throw new ArgumentException("Каталог валют переполнен.", nameof(definition));
        }

        _currencies.Add(definition);
        _byCode.Add(definition.Code, definition);
        return definition;
    }

    /// <summary>Находит валюту по коду (регистр и пробелы не важны) или возвращает <see langword="null"/>.</summary>
    /// <param name="code">Код валюты.</param>
    public CurrencyDefinition? Find(string? code)
    {
        string normalized = CurrencyDefinition.NormalizeCode(code);
        if (normalized.Length == 0)
        {
            return null;
        }

        return _byCode.TryGetValue(normalized, out CurrencyDefinition? definition) ? definition : null;
    }

    /// <summary>Пытается найти валюту по коду.</summary>
    /// <param name="code">Код валюты.</param>
    /// <param name="definition">Найденное определение или <see langword="null"/>.</param>
    public bool TryFind(string? code, out CurrencyDefinition? definition)
    {
        definition = Find(code);
        return definition is not null;
    }

    /// <summary>Создаёт глубокую копию каталога.</summary>
    public CurrencyCatalog Clone()
    {
        var copy = new CurrencyCatalog();
        for (int i = 0; i < _currencies.Count; i++)
        {
            copy.Add(_currencies[i].Clone());
        }

        return copy;
    }

    /// <summary>
    /// Создаёт базовый каталог из четырёх основных валют: кредиты, реликвии,
    /// тёмные кристаллы и Архикоин.
    /// </summary>
    public static CurrencyCatalog CreateBase()
    {
        var catalog = new CurrencyCatalog();
        catalog.Add(new CurrencyDefinition
        {
            Code = CreditsCode,
            NumericId = 1,
            Name = "Кредиты",
            Symbol = "₡",
            Decimals = 2,
            Kind = CurrencyKind.Major,
            BaseCredits = 1m,
            AnnualInflationBps = 120,
            IsConvertibleToCredits = true,
            IsLegalTender = true,
            Description = "Основная валюта галактики: принимается почти везде, но курс всё равно гуляет.",
        });
        catalog.Add(new CurrencyDefinition
        {
            Code = RelicsCode,
            NumericId = 2,
            Name = "Реликвии",
            Symbol = "✦",
            Decimals = 0,
            Kind = CurrencyKind.Relic,
            IssuerFaction = FactionType.OrderOfKeepers,
            BaseCredits = 2500m,
            AnnualInflationBps = 250,
            IsConvertibleToCredits = true,
            IsLegalTender = true,
            Description = "Реликвии Ордена Хранителей: в религиозных мирах ценятся выше кредитов.",
        });
        catalog.Add(new CurrencyDefinition
        {
            Code = DarkCrystalsCode,
            NumericId = 3,
            Name = "Тёмные кристаллы",
            Symbol = "◈",
            Decimals = 0,
            Kind = CurrencyKind.Crystal,
            BaseCredits = 1200m,
            AnnualInflationBps = 180,
            IsConvertibleToCredits = true,
            IsLegalTender = true,
            Description = "Тёмные кристаллы опасных зон: пираты и технократы платят за них щедро.",
        });
        catalog.Add(new CurrencyDefinition
        {
            Code = ArchicoinCode,
            NumericId = 4,
            Name = "Архикоин",
            Symbol = "⧫",
            Decimals = 8,
            Kind = CurrencyKind.Crypto,
            BaseCredits = 25_000m,
            AnnualInflationBps = 1800,
            IsConvertibleToCredits = true,
            IsLegalTender = false,
            AcceptedBySectants = true,
            Description = "Криптовалюта Архитектора: волатильна, комиссионна и очень любима Сектантами.",
        });
        return catalog;
    }

    /// <summary>
    /// Создаёт полный каталог мира: базовые валюты и детерминированные локальные валюты
    /// фракций, станций и поселений.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="contentVersion">Версия контента (по умолчанию текущая).</param>
    public static CurrencyCatalog CreateForWorld(ulong worldSeed, int contentVersion = CurrencySeeds.ContentVersion)
    {
        CurrencyCatalog catalog = CreateBase();
        ulong root = CurrencySeeds.Root(worldSeed, contentVersion);
        var usedNames = new HashSet<int>();
        var usedCodes = new HashSet<string>(StringComparer.Ordinal)
        {
            CreditsCode,
            RelicsCode,
            DarkCrystalsCode,
            ArchicoinCode,
        };

        for (int i = 0; i < FactionCurrencyCount; i++)
        {
            FactionType faction = (FactionType)i;
            ulong key = 1000UL + (ulong)i;
            var definition = new CurrencyDefinition
            {
                Code = UniqueCode(root, key, "F", usedCodes),
                NumericId = 100 + i,
                Name = PickName(root, key, usedNames),
                Symbol = PickSymbol(root, key),
                Decimals = CurrencySeeds.Range(
                    CurrencySeeds.For(root, CurrencySeedPurpose.LocalDecimals, key, 0, 0), 0, 2) == 0 ? 0 : 2,
                Kind = CurrencyKind.Faction,
                IssuerFaction = faction,
                IssuerSystem = CurrencySeeds.Range(
                    CurrencySeeds.For(root, CurrencySeedPurpose.LocalSystem, key, 0, 0), 0, 256),
                IsConvertibleToCredits = true,
                IsLegalTender = true,
                BaseCredits = CurrencySeeds.Range(
                    CurrencySeeds.For(root, CurrencySeedPurpose.LocalBaseValue, key, 0, 0), 40, 351) / 100m,
                AnnualInflationBps = CurrencySeeds.Range(
                    CurrencySeeds.For(root, CurrencySeedPurpose.LocalInflation, key, 0, 0), 150, 900),
                Description = "Валюта фракции «" + FactionTitle(faction) + "»: ходит в её системах и на границе.",
            };
            catalog.Add(definition);
        }

        for (int i = 0; i < StationCurrencyCount; i++)
        {
            ulong key = 2000UL + (ulong)i;
            ulong stationId = (ulong)(i + 1);
            bool convertible = CurrencySeeds.Permille(
                CurrencySeeds.For(root, CurrencySeedPurpose.LocalConvertible, key, 0, 0)) >= 200;
            FactionType owner = (FactionType)CurrencySeeds.Range(
                CurrencySeeds.For(root, CurrencySeedPurpose.LocalSystem, key, 1, 0), 0, 4);
            var definition = new CurrencyDefinition
            {
                Code = UniqueCode(root, key, "S", usedCodes),
                NumericId = 200 + i,
                Name = PickName(root, key, usedNames),
                Symbol = PickSymbol(root, key),
                Decimals = CurrencySeeds.Range(
                    CurrencySeeds.For(root, CurrencySeedPurpose.LocalDecimals, key, 0, 0), 0, 3) == 0 ? 2 : 0,
                Kind = CurrencyKind.Station,
                IssuerFaction = owner,
                IssuerSystem = CurrencySeeds.Range(
                    CurrencySeeds.For(root, CurrencySeedPurpose.LocalSystem, key, 0, 0), 0, 256),
                IssuerStation = stationId,
                IsConvertibleToCredits = convertible,
                IsLegalTender = true,
                BaseCredits = CurrencySeeds.Range(
                    CurrencySeeds.For(root, CurrencySeedPurpose.LocalBaseValue, key, 0, 0), 20, 501) / 100m,
                AnnualInflationBps = CurrencySeeds.Range(
                    CurrencySeeds.For(root, CurrencySeedPurpose.LocalInflation, key, 0, 0), 200, 1500),
                Description = convertible
                    ? "Станционная валюта: обменивается на кредиты в кассе станции."
                    : "Замкнутая станционная валюта: на кредиты не обменивается, только внутри станции.",
            };
            catalog.Add(definition);
        }

        for (int i = 0; i < LocalCurrencyCount; i++)
        {
            ulong key = 3000UL + (ulong)i;
            var definition = new CurrencyDefinition
            {
                Code = UniqueCode(root, key, "L", usedCodes),
                NumericId = 300 + i,
                Name = PickName(root, key, usedNames),
                Symbol = PickSymbol(root, key),
                Decimals = CurrencySeeds.Range(
                    CurrencySeeds.For(root, CurrencySeedPurpose.LocalDecimals, key, 0, 0), 0, 2) == 0 ? 0 : 2,
                Kind = CurrencyKind.Local,
                IssuerFaction = null,
                IssuerSystem = CurrencySeeds.Range(
                    CurrencySeeds.For(root, CurrencySeedPurpose.LocalSystem, key, 0, 0), 0, 256),
                IsConvertibleToCredits = true,
                IsLegalTender = true,
                BaseCredits = CurrencySeeds.Range(
                    CurrencySeeds.For(root, CurrencySeedPurpose.LocalBaseValue, key, 0, 0), 30, 401) / 100m,
                AnnualInflationBps = CurrencySeeds.Range(
                    CurrencySeeds.For(root, CurrencySeedPurpose.LocalInflation, key, 0, 0), 300, 1200),
                Description = "Местная валюта мира: свой курс, своя инфляция и свои менялы.",
            };
            catalog.Add(definition);
        }

        return catalog;
    }

    private static string UniqueCode(ulong root, ulong key, string prefix, HashSet<string> usedCodes)
    {
        for (int attempt = 0; attempt < MaxCodeAttempts; attempt++)
        {
            ulong hash = CurrencySeeds.For(root, CurrencySeedPurpose.LocalCode, key, 0, attempt);
            int value = (int)(hash % 46656UL); // 36^3
            string code = prefix + ToBase36(value, 3);
            if (CurrencyDefinition.IsValidCode(code) && usedCodes.Add(code))
            {
                return code;
            }
        }

        throw new InvalidOperationException("Не удалось подобрать уникальный код валюты.");
    }

    private static string ToBase36(int value, int width)
    {
        const string Alphabet = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ";
        var chars = new char[width];
        int current = value;
        for (int i = width - 1; i >= 0; i--)
        {
            chars[i] = Alphabet[current % 36];
            current /= 36;
        }

        return new string(chars);
    }

    private static string PickName(ulong root, ulong key, HashSet<int> usedNames)
    {
        int start = CurrencySeeds.Range(
            CurrencySeeds.For(root, CurrencySeedPurpose.LocalName, key, 0, 0), 0, NameRoots.Length);
        for (int offset = 0; offset < NameRoots.Length; offset++)
        {
            int index = (start + offset) % NameRoots.Length;
            if (usedNames.Add(index))
            {
                return NameRoots[index];
            }
        }

        return NameRoots[start] + " " + ((key % 97UL) + 1UL).ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    private static string PickSymbol(ulong root, ulong key)
    {
        int index = CurrencySeeds.Range(
            CurrencySeeds.For(root, CurrencySeedPurpose.LocalSymbol, key, 0, 0), 0, SymbolPalette.Length);
        return SymbolPalette[index];
    }

    /// <summary>Русское название фракции для описаний и UI.</summary>
    /// <param name="faction">Фракция.</param>
    public static string FactionTitle(FactionType faction) => faction switch
    {
        FactionType.EmpireOfDawn => "Империя Зари",
        FactionType.VoidSyndicate => "Синдикат Пустоты",
        FactionType.OrderOfKeepers => "Орден Хранителей",
        FactionType.FreeClans => "Свободные Кланы",
        _ => faction.ToString(),
    };
}
