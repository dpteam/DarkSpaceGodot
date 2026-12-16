using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Pets;

/// <summary>Правило источника получения питомца (данные: веса редкостей, цена).</summary>
public sealed class PetSourceDefinition
{
    private readonly int[] _rarityWeights;
    private readonly IReadOnlyList<int> _readOnlyWeights;

    /// <summary>Вид источника.</summary>
    public PetSourceKind Kind { get; }

    /// <summary>Название источника для интерфейса.</summary>
    public string Title { get; }

    /// <summary>Краткое описание источника.</summary>
    public string Description { get; }

    /// <summary>Веса редкостей в порядке <see cref="PetRarity"/> (Common…Legendary).</summary>
    public IReadOnlyList<int> RarityWeights => _readOnlyWeights;

    /// <summary>Покупается ли питомец за кредиты (иначе цена 0).</summary>
    public bool CanBuy { get; }

    /// <summary>Создаёт правило источника.</summary>
    /// <param name="kind">Вид источника.</param>
    /// <param name="title">Название.</param>
    /// <param name="description">Описание.</param>
    /// <param name="rarityWeights">4 неотрицательных веса редкостей.</param>
    /// <param name="canBuy">Флаг покупки за кредиты.</param>
    public PetSourceDefinition(
        PetSourceKind kind,
        string title,
        string description,
        int[] rarityWeights,
        bool canBuy)
    {
        Kind = kind;
        Title = title ?? string.Empty;
        Description = description ?? string.Empty;
        _rarityWeights = rarityWeights is null ? Array.Empty<int>() : (int[])rarityWeights.Clone();
        _readOnlyWeights = Array.AsReadOnly(_rarityWeights);
        CanBuy = canBuy;
    }

    /// <summary>Возвращает вес редкости (0 для неизвестной редкости).</summary>
    /// <param name="rarity">Редкость.</param>
    public int WeightOf(PetRarity rarity)
    {
        int index = (int)rarity;
        return index < 0 || index >= _rarityWeights.Length ? 0 : _rarityWeights[index];
    }

    /// <summary>Проверяет корректность правила источника.</summary>
    /// <exception cref="InvalidOperationException">Если данные источника некорректны.</exception>
    public void Validate()
    {
        if (!Enum.IsDefined(Kind))
        {
            throw new InvalidOperationException("Неизвестный вид источника питомца.");
        }

        if (string.IsNullOrWhiteSpace(Title) || string.IsNullOrWhiteSpace(Description))
        {
            throw new InvalidOperationException($"Источник «{Kind}»: не заполнены название/описание.");
        }

        if (_rarityWeights.Length != 4)
        {
            throw new InvalidOperationException($"Источник «{Kind}»: нужно 4 веса редкостей.");
        }

        int total = 0;
        foreach (int weight in _rarityWeights)
        {
            if (weight < 0)
            {
                throw new InvalidOperationException($"Источник «{Kind}»: вес редкости не может быть отрицательным.");
            }

            total += weight;
        }

        if (total <= 0)
        {
            throw new InvalidOperationException($"Источник «{Kind}»: сумма весов должна быть положительной.");
        }
    }
}

/// <summary>
/// Каталог пресетов боевых питомцев Phase 0: 13 базовых видов (включая Decoy Cat, Ducky Dino,
/// Croco Vile и обычного компаньона Nap Capybara) и 3 эволюционные формы.
/// </summary>
/// <remarks>
/// <para>
/// Все данные — статические и неизменяемые; каталог не зависит от состояния мира, культуры или времени.
/// Ключи — строчные ASCII-слаги; поиск <see cref="Find"/> регистронезависим и не бросает исключений.
/// </para>
/// <para>
/// Базовые виды участвуют в генерации получения; эволюционные формы имеют <see cref="PetDefinition.EvolvesFrom"/>
/// и получаются только через <see cref="PetCollectionState.TryEvolve"/>.
/// </para>
/// </remarks>
public static class PetCatalog
{
    /// <summary>Версия каталога (входит в JSON коллекции и производные сиды).</summary>
    public const int CatalogVersion = 1;

    /// <summary>Ключ пресета Decoy Cat.</summary>
    public const string DecoyCatId = "decoy-cat";

    /// <summary>Ключ пресета Ducky Dino.</summary>
    public const string DuckyDinoId = "ducky-dino";

    /// <summary>Ключ пресета Croco Vile.</summary>
    public const string CrocoVileId = "croco-vile";

    /// <summary>Ключ пресета Ember Ferret.</summary>
    public const string EmberFerretId = "ember-ferret";

    /// <summary>Ключ пресета Static Moth.</summary>
    public const string StaticMothId = "static-moth";

    /// <summary>Ключ пресета Moss Tortoise.</summary>
    public const string MossTortoiseId = "moss-tortoise";

    /// <summary>Ключ пресета Void Pup.</summary>
    public const string VoidPupId = "void-pup";

    /// <summary>Ключ пресета Rust Penguin.</summary>
    public const string RustPenguinId = "rust-penguin";

    /// <summary>Ключ пресета Echo Owl.</summary>
    public const string EchoOwlId = "echo-owl";

    /// <summary>Ключ пресета Sugar Slime.</summary>
    public const string SugarSlimeId = "sugar-slime";

    /// <summary>Ключ пресета Cargo Crab.</summary>
    public const string CargoCrabId = "cargo-crab";

    /// <summary>Ключ пресета Mimic Gecko.</summary>
    public const string MimicGeckoId = "mimic-gecko";

    /// <summary>Ключ пресета Nap Capybara (обычный компаньон без особой способности).</summary>
    public const string NapCapybaraId = "nap-capybara";

    /// <summary>Ключ эволюционной формы Ducky Rex (из Ducky Dino).</summary>
    public const string DuckyRexId = "ducky-rex";

    /// <summary>Ключ эволюционной формы Void Hound (из Void Pup).</summary>
    public const string VoidHoundId = "void-hound";

    /// <summary>Ключ эволюционной формы Moss Elder (из Moss Tortoise).</summary>
    public const string MossElderId = "moss-elder";

    private static readonly PetDefinition[] AllDefinitions =
    {
        new PetDefinition(
            DecoyCatId,
            "Decoy Cat",
            "Кот-приманка",
            "Хитрый кот, который отвлекает врагов ложной целью и переключает их внимание на себя.",
            PetArchetype.Decoy,
            PetRarity.Uncommon,
            PetSize.Small,
            new PetAppearance("feline", "striped", 0.32, 0.55, 0.22, "#F2A65A", "#3B2F2F", "#7CFC9E", 1.1, 4, 0, true, false, "meow"),
            new PetStats(MaxHealth: 58, Damage: 5, MoveSpeed: 4.8, AttackRange: 1.8, Armor: 0.05, AttackCooldownSeconds: 0.9, SpecialCooldownSeconds: 12, AggroRange: 8),
            new PetAbilityDefinition(
                "decoy-cat-scratch",
                "Царапка",
                "Быстрый удар когтями по ближайшему врагу.",
                1.8,
                0,
                new PetAbilityEffectDefinition(PetEffectKind.Damage, PetEffectTarget.Hostile, 5, 0)),
            new PetAbilityDefinition(
                "decoy-cat-phantom",
                "Фантом-двойник",
                "Создаёт ложную цель: враги в радиусе переключаются на приманку.",
                7,
                7,
                new PetAbilityEffectDefinition(PetEffectKind.Taunt, PetEffectTarget.AllHostiles, 1, 5)),
            new[] { PetTrait.Playful, PetTrait.Skittish, PetTrait.Jealous },
            new[] { "combat", "decoy", "companion" },
            "Садится на пульт и делает вид, что это её корабль.",
            new[] { "Мяу. Это была не я.", "Тень мелькнула — враг отвлёкся." }),
        new PetDefinition(
            DuckyDinoId,
            "Ducky Dino",
            "Утёнок-динозавр",
            "Крошечный динозавр с утиным кряком: таранит обидчика и замедляет его писком.",
            PetArchetype.Brawler,
            PetRarity.Common,
            PetSize.Tiny,
            new PetAppearance("dino", "spotted", 0.35, 0.50, 0.25, "#FFD23F", "#FF8C42", "#3BCEAC", 1.3, 2, 3, true, false, "quack"),
            new PetStats(MaxHealth: 62, Damage: 7, MoveSpeed: 4.4, AttackRange: 1.6, Armor: 0.05, AttackCooldownSeconds: 0.85, SpecialCooldownSeconds: 8, AggroRange: 7),
            new PetAbilityDefinition(
                "ducky-dino-peck",
                "Кряк-клевок",
                "Короткий, но звонкий удар клювом.",
                1.6,
                0,
                new PetAbilityEffectDefinition(PetEffectKind.Damage, PetEffectTarget.Hostile, 7, 0)),
            new PetAbilityDefinition(
                "ducky-dino-tackle",
                "Таран-кряк",
                "Рывок-таран с оглушающим кряком: враг замедляется.",
                3.5,
                0,
                new PetAbilityEffectDefinition(PetEffectKind.Damage, PetEffectTarget.Hostile, 15, 0),
                new PetAbilityEffectDefinition(PetEffectKind.Slow, PetEffectTarget.Hostile, 0.25, 2)),
            new[] { PetTrait.Playful, PetTrait.Aggressive },
            new[] { "combat", "brawler", "companion" },
            "Крякает ровно в тот момент, когда всё почти получилось.",
            new[] { "КРЯ!", "Разбегается и бодает." },
            evolutionKey: DuckyRexId,
            evolutionLevel: 5),
        new PetDefinition(
            CrocoVileId,
            "Croco Vile",
            "Крокодил-злюка",
            "Ворчливый крокодил с мёртвой хваткой и ужасным оскалом: кусает и пугает врагов.",
            PetArchetype.Brawler,
            PetRarity.Rare,
            PetSize.Medium,
            new PetAppearance("crocodile", "scales", 0.55, 1.50, 0.50, "#4E7A3A", "#263B1E", "#D9C35B", 0.8, 4, 8, true, false, "hisssnap"),
            new PetStats(MaxHealth: 120, Damage: 11, MoveSpeed: 3.8, AttackRange: 2.0, Armor: 0.20, AttackCooldownSeconds: 1.05, SpecialCooldownSeconds: 11, AggroRange: 9),
            new PetAbilityDefinition(
                "croco-vile-bite",
                "Укус",
                "Тяжёлый укус мощными челюстями.",
                2.0,
                0,
                new PetAbilityEffectDefinition(PetEffectKind.Damage, PetEffectTarget.Hostile, 11, 0)),
            new PetAbilityDefinition(
                "croco-vile-grip",
                "Смертельная хватка",
                "Захватывает цель и пугает всех врагов рядом.",
                2.4,
                4.5,
                new PetAbilityEffectDefinition(PetEffectKind.Damage, PetEffectTarget.Hostile, 20, 0),
                new PetAbilityEffectDefinition(PetEffectKind.Fear, PetEffectTarget.AllHostiles, 1, 3)),
            new[] { PetTrait.Aggressive, PetTrait.Grumpy },
            new[] { "combat", "brawler", "fear" },
            "Ворчит на всех, кто не приносит рыбу.",
            new[] { "Хрусть.", "Ворчит и щёлкает зубами." }),
        new PetDefinition(
            EmberFerretId,
            "Ember Ferret",
            "Огненный хорёк",
            "Юркий хорёк-разведчик: помечает цель и оставляет за ней огненный зигзаг.",
            PetArchetype.Scout,
            PetRarity.Uncommon,
            PetSize.Small,
            new PetAppearance("mustelid", "striped", 0.22, 0.65, 0.20, "#E4572E", "#FFC914", "#2E282A", 1.2, 4, 0, true, false, "chitter"),
            new PetStats(MaxHealth: 52, Damage: 6, MoveSpeed: 5.4, AttackRange: 1.7, Armor: 0.04, AttackCooldownSeconds: 0.75, SpecialCooldownSeconds: 7, AggroRange: 9),
            new PetAbilityDefinition(
                "ember-ferret-bite",
                "Укус",
                "Быстрый укус в движении.",
                1.7,
                0,
                new PetAbilityEffectDefinition(PetEffectKind.Damage, PetEffectTarget.Hostile, 6, 0)),
            new PetAbilityDefinition(
                "ember-ferret-zigzag",
                "Огненный зигзаг",
                "Прочерчивает огненный след и оставляет на цели метку уязвимости.",
                2.5,
                0,
                new PetAbilityEffectDefinition(PetEffectKind.Damage, PetEffectTarget.Hostile, 11, 0),
                new PetAbilityEffectDefinition(PetEffectKind.Mark, PetEffectTarget.Hostile, 0.15, 6)),
            new[] { PetTrait.Playful, PetTrait.Aggressive },
            new[] { "combat", "scout", "mark" },
            "Прячет искры в усах и делает вид, что не при чём.",
            new[] { "Ш-ш-ших!", "Оставляет за собой искры." }),
        new PetDefinition(
            StaticMothId,
            "Static Moth",
            "Статический мотылёк",
            "Мотылёк-поддержка: разряжает статику и замедляет врагов в поле вокруг себя.",
            PetArchetype.Support,
            PetRarity.Uncommon,
            PetSize.Tiny,
            new PetAppearance("moth", "dusty", 0.18, 0.32, 0.40, "#9B7EDE", "#E8E9F3", "#FFE66D", 1.4, 6, 0, false, true, "bzzzt"),
            new PetStats(MaxHealth: 46, Damage: 4, MoveSpeed: 5.0, AttackRange: 4.2, Armor: 0.03, AttackCooldownSeconds: 0.8, SpecialCooldownSeconds: 9, AggroRange: 8),
            new PetAbilityDefinition(
                "static-moth-spark",
                "Разряд",
                "Дистанционный электрический разряд.",
                4.2,
                0,
                new PetAbilityEffectDefinition(PetEffectKind.Damage, PetEffectTarget.Hostile, 4, 0)),
            new PetAbilityDefinition(
                "static-moth-field",
                "Статическое поле",
                "Электризует пространство и замедляет всех врагов рядом.",
                4.5,
                4.5,
                new PetAbilityEffectDefinition(PetEffectKind.Slow, PetEffectTarget.AllHostiles, 0.40, 3)),
            new[] { PetTrait.Skittish, PetTrait.Playful },
            new[] { "combat", "support", "slow" },
            "Летит на свет, но предпочитает лампы с напряжением.",
            new[] { "Бз-з-з-з...", "Вокруг воздух пахнет грозой." }),
        new PetDefinition(
            MossTortoiseId,
            "Moss Tortoise",
            "Мшистая черепаха",
            "Медленная и упрямая черепаха-танк: прикрывает хозяина мшистым панцирем.",
            PetArchetype.Tank,
            PetRarity.Uncommon,
            PetSize.Medium,
            new PetAppearance("tortoise", "mossy", 0.55, 0.95, 0.65, "#5B8C5A", "#3D5A3A", "#A7C957", 0.7, 4, 4, true, false, "hmmm"),
            new PetStats(MaxHealth: 180, Damage: 6, MoveSpeed: 2.2, AttackRange: 1.8, Armor: 0.45, AttackCooldownSeconds: 1.4, SpecialCooldownSeconds: 14, AggroRange: 6),
            new PetAbilityDefinition(
                "moss-tortoise-push",
                "Толчок",
                "Медленный, но весомый толчок панцирем.",
                1.8,
                0,
                new PetAbilityEffectDefinition(PetEffectKind.Damage, PetEffectTarget.Hostile, 6, 0)),
            new PetAbilityDefinition(
                "moss-tortoise-shell",
                "Мшистый панцирь",
                "Накладывает на хозяина прочный щит из мха и коры.",
                6,
                0,
                new PetAbilityEffectDefinition(PetEffectKind.Shield, PetEffectTarget.Owner, 30, 6)),
            new[] { PetTrait.Lazy, PetTrait.Grumpy },
            new[] { "combat", "tank", "shield" },
            "Обрастает мхом быстрее, чем злится. А злится она долго.",
            new[] { "Х-м-м-м.", "Медленно моргает и не двигается." },
            evolutionKey: MossElderId,
            evolutionLevel: 5),
        new PetDefinition(
            VoidPupId,
            "Void Pup",
            "Щенок пустоты",
            "Преданный щенок из тёмного угла: защищает хозяина щитом и воем отгоняет врагов.",
            PetArchetype.Guardian,
            PetRarity.Common,
            PetSize.Small,
            new PetAppearance("canine", "void", 0.40, 0.70, 0.30, "#2B2D42", "#8D99AE", "#7B2CBF", 1.2, 4, 0, true, false, "woof"),
            new PetStats(MaxHealth: 80, Damage: 7, MoveSpeed: 4.9, AttackRange: 1.7, Armor: 0.10, AttackCooldownSeconds: 0.9, SpecialCooldownSeconds: 10, AggroRange: 9),
            new PetAbilityDefinition(
                "void-pup-bite",
                "Укус пустоты",
                "Кусает так, будто за спиной — целая стая тени.",
                1.7,
                0,
                new PetAbilityEffectDefinition(PetEffectKind.Damage, PetEffectTarget.Hostile, 7, 0)),
            new PetAbilityDefinition(
                "void-pup-howl",
                "Вой в пустоту",
                "Щит хозяину и пугающий вой для врагов рядом.",
                5.0,
                4.0,
                new PetAbilityEffectDefinition(PetEffectKind.Shield, PetEffectTarget.Owner, 12, 5),
                new PetAbilityEffectDefinition(PetEffectKind.Fear, PetEffectTarget.AllHostiles, 1, 2)),
            new[] { PetTrait.Aggressive, PetTrait.Playful },
            new[] { "combat", "guardian", "shield" },
            "Гоняется за собственным хвостом, но хвост иногда исчезает.",
            new[] { "Гав-гав!", "Смотрит в пустоту и тихо рычит." },
            evolutionKey: VoidHoundId,
            evolutionLevel: 5),
        new PetDefinition(
            RustPenguinId,
            "Rust Penguin",
            "Ржавый пингвин",
            "Ленивый пингвин с металлическим отливом: скользит по полу и подмораживает врагов.",
            PetArchetype.Support,
            PetRarity.Common,
            PetSize.Small,
            new PetAppearance("penguin", "rustpatches", 0.45, 0.40, 0.30, "#4A5568", "#E2E8F0", "#F6AD55", 1.0, 2, 0, true, false, "squeak"),
            new PetStats(MaxHealth: 68, Damage: 5, MoveSpeed: 3.6, AttackRange: 1.6, Armor: 0.18, AttackCooldownSeconds: 1.0, SpecialCooldownSeconds: 9, AggroRange: 6),
            new PetAbilityDefinition(
                "rust-penguin-peck",
                "Щелчок клювом",
                "Обидный щелчок металлическим клювом.",
                1.6,
                0,
                new PetAbilityEffectDefinition(PetEffectKind.Damage, PetEffectTarget.Hostile, 5, 0)),
            new PetAbilityDefinition(
                "rust-penguin-slide",
                "Морозный слайд",
                "Проезжает по полу, оставляя ледяную корку и замедляя врагов.",
                4.0,
                4.0,
                new PetAbilityEffectDefinition(PetEffectKind.Slow, PetEffectTarget.AllHostiles, 0.35, 2.5)),
            new[] { PetTrait.Lazy, PetTrait.Grumpy },
            new[] { "companion", "support", "slow" },
            "Требует, чтобы его носили на руках. Иногда соглашается идти сам.",
            new[] { "Скрип-скрип.", "Скользит по полу, не вставая." }),
        new PetDefinition(
            EchoOwlId,
            "Echo Owl",
            "Сова-эхо",
            "Редкая легендарная сова-разведчица: слышит всё и метит врагов в большом радиусе.",
            PetArchetype.Scout,
            PetRarity.Legendary,
            PetSize.Small,
            new PetAppearance("owl", "feathered", 0.35, 0.35, 0.30, "#6D597A", "#B0A8B9", "#F2CC8F", 1.8, 2, 0, true, true, "hoo"),
            new PetStats(MaxHealth: 70, Damage: 6, MoveSpeed: 5.2, AttackRange: 4.0, Armor: 0.08, AttackCooldownSeconds: 0.95, SpecialCooldownSeconds: 10, AggroRange: 12),
            new PetAbilityDefinition(
                "echo-owl-echo",
                "Эхо-удар",
                "Дальний звуковой удар по цели.",
                4.0,
                0,
                new PetAbilityEffectDefinition(PetEffectKind.Damage, PetEffectTarget.Hostile, 6, 0)),
            new PetAbilityDefinition(
                "echo-owl-locate",
                "Эхолокация",
                "Метит всех врагов в радиусе, делая их заметнее и уязвимее.",
                8.0,
                8.0,
                new PetAbilityEffectDefinition(PetEffectKind.Mark, PetEffectTarget.AllHostiles, 0.20, 8)),
            new[] { PetTrait.Skittish, PetTrait.Grumpy },
            new[] { "combat", "scout", "mark" },
            "Знает, кто мяукал в соседнем отсеке. И когда.",
            new[] { "У-у-у.", "Поворачивает голову почти без шеи." }),
        new PetDefinition(
            SugarSlimeId,
            "Sugar Slime",
            "Сахарный слизень",
            "Сладкий маленький целитель: лечит хозяина и себя, но обожает поесть.",
            PetArchetype.Healer,
            PetRarity.Uncommon,
            PetSize.Tiny,
            new PetAppearance("slime", "glossy", 0.30, 0.30, 0.30, "#F7A8D8", "#C084FC", "#FDE68A", 1.5, 0, 0, false, false, "blorp"),
            new PetStats(MaxHealth: 60, Damage: 4, MoveSpeed: 3.4, AttackRange: 2.2, Armor: 0.02, AttackCooldownSeconds: 1.1, SpecialCooldownSeconds: 10, AggroRange: 5),
            new PetAbilityDefinition(
                "sugar-slime-spit",
                "Липкий плевок",
                "Плевок сахарным сиропом по врагу.",
                2.2,
                0,
                new PetAbilityEffectDefinition(PetEffectKind.Damage, PetEffectTarget.Hostile, 4, 0)),
            new PetAbilityDefinition(
                "sugar-slime-syrup",
                "Сладкий сироп",
                "Лечит хозяина и себя сладкой тягучей массой.",
                5.0,
                0,
                new PetAbilityEffectDefinition(PetEffectKind.Heal, PetEffectTarget.Owner, 18, 0),
                new PetAbilityEffectDefinition(PetEffectKind.Heal, PetEffectTarget.Self, 12, 0)),
            new[] { PetTrait.Gluttonous, PetTrait.Playful, PetTrait.Jealous },
            new[] { "healer", "support", "companion" },
            "Украдкой ест сахар из камбуза и притворяется лужей.",
            new[] { "Блорп!", "Тянется к любому блестящему." }),
        new PetDefinition(
            CargoCrabId,
            "Cargo Crab",
            "Грузовой краб",
            "Бронированный краб-охранник: таскает мелочи и накрывает хозяина грузовым щитом.",
            PetArchetype.Guardian,
            PetRarity.Common,
            PetSize.Medium,
            new PetAppearance("crab", "barnacles", 0.45, 0.60, 0.55, "#C1440E", "#3A2D28", "#F4A261", 0.9, 6, 2, false, false, "clack"),
            new PetStats(MaxHealth: 110, Damage: 6, MoveSpeed: 3.2, AttackRange: 1.8, Armor: 0.35, AttackCooldownSeconds: 1.2, SpecialCooldownSeconds: 12, AggroRange: 7),
            new PetAbilityDefinition(
                "cargo-crab-claw",
                "Клешня",
                "Зажим клешнёй.",
                1.8,
                0,
                new PetAbilityEffectDefinition(PetEffectKind.Damage, PetEffectTarget.Hostile, 6, 0)),
            new PetAbilityDefinition(
                "cargo-crab-crate",
                "Грузовой щит",
                "Прикрывает хозяина крышкой грузового контейнера.",
                5.0,
                0,
                new PetAbilityEffectDefinition(PetEffectKind.Shield, PetEffectTarget.Owner, 22, 5)),
            new[] { PetTrait.Grumpy, PetTrait.Lazy },
            new[] { "combat", "guardian", "shield" },
            "Считает все вещи в трюме своими и пересчитывает их по ночам.",
            new[] { "Клац-клац.", "Пятится боком, не выпуская добычу." }),
        new PetDefinition(
            MimicGeckoId,
            "Mimic Gecko",
            "Геккон-мимик",
            "Редкий трюкач: сливается с обстановкой и создаёт иллюзорного двойника.",
            PetArchetype.Trickster,
            PetRarity.Rare,
            PetSize.Tiny,
            new PetAppearance("gecko", "shifting", 0.16, 0.50, 0.16, "#34D399", "#FDE68A", "#8B5CF6", 1.6, 4, 0, true, false, "chirp"),
            new PetStats(MaxHealth: 50, Damage: 5, MoveSpeed: 5.6, AttackRange: 1.8, Armor: 0.04, AttackCooldownSeconds: 0.8, SpecialCooldownSeconds: 11, AggroRange: 8),
            new PetAbilityDefinition(
                "mimic-gecko-tail",
                "Хвост-хлыст",
                "Резкий удар хвостом наотмашь.",
                1.8,
                0,
                new PetAbilityEffectDefinition(PetEffectKind.Damage, PetEffectTarget.Hostile, 5, 0)),
            new PetAbilityDefinition(
                "mimic-gecko-mirage",
                "Иллюзорный двойник",
                "Меняет цвет и оставляет на месте иллюзорную копию, отвлекая врагов.",
                5.0,
                5.0,
                new PetAbilityEffectDefinition(PetEffectKind.Taunt, PetEffectTarget.AllHostiles, 1, 3.5)),
            new[] { PetTrait.Playful, PetTrait.Skittish, PetTrait.Jealous },
            new[] { "combat", "trickster", "decoy" },
            "Прячется в каждом ящике и обижается, когда его находят.",
            new[] { "Чирик!", "Меняет оттенок под цвет стены." }),
        new PetDefinition(
            NapCapybaraId,
            "Nap Capybara",
            "Сонная капибара",
            "Спокойный обычный компаньон без боевых способностей: греет душу и ест всё подряд.",
            PetArchetype.Support,
            PetRarity.Common,
            PetSize.Medium,
            new PetAppearance("capybara", "plain", 0.55, 0.90, 0.45, "#A67C52", "#6B4F35", "#D9C2A7", 0.8, 4, 0, false, false, "huff"),
            new PetStats(MaxHealth: 95, Damage: 2, MoveSpeed: 2.8, AttackRange: 1.6, Armor: 0.15, AttackCooldownSeconds: 1.5, SpecialCooldownSeconds: 0, AggroRange: 3),
            new PetAbilityDefinition(
                "nap-capybara-boop",
                "Ленивый тычок",
                "Едва заметный тычок носом.",
                1.6,
                0,
                new PetAbilityEffectDefinition(PetEffectKind.Damage, PetEffectTarget.Hostile, 2, 0)),
            null,
            new[] { PetTrait.Lazy, PetTrait.Grumpy, PetTrait.Gluttonous },
            new[] { "companion", "noncombat", "calm" },
            "Считает, что трюм — это спа.",
            new[] { "Х-р-р-р...", "Медленно жуёт и смотрит в стену." }),
        new PetDefinition(
            DuckyRexId,
            "Ducky Rex",
            "Утёнок-тираннозавр",
            "Эволюция Ducky Dino: громкий таран и кряк, от которого дрожат переборки.",
            PetArchetype.Brawler,
            PetRarity.Rare,
            PetSize.Medium,
            new PetAppearance("dino", "spotted", 1.20, 1.80, 0.80, "#FFD23F", "#FF8C42", "#D7263D", 1.1, 2, 7, true, false, "roarquack"),
            new PetStats(MaxHealth: 130, Damage: 15, MoveSpeed: 4.2, AttackRange: 2.2, Armor: 0.18, AttackCooldownSeconds: 0.95, SpecialCooldownSeconds: 8, AggroRange: 10),
            new PetAbilityDefinition(
                "ducky-rex-bite",
                "Коронный кряк",
                "Мощный укус с оглушительным кряком.",
                2.2,
                0,
                new PetAbilityEffectDefinition(PetEffectKind.Damage, PetEffectTarget.Hostile, 15, 0)),
            new PetAbilityDefinition(
                "ducky-rex-catastrophe",
                "Кряк-катастрофа",
                "Сокрушительный таран и замедление всех врагов вокруг.",
                3.5,
                4.0,
                new PetAbilityEffectDefinition(PetEffectKind.Damage, PetEffectTarget.Hostile, 26, 0),
                new PetAbilityEffectDefinition(PetEffectKind.Slow, PetEffectTarget.AllHostiles, 0.30, 2)),
            new[] { PetTrait.Aggressive, PetTrait.Playful },
            new[] { "combat", "brawler", "evolved" },
            "Крякает басом. Соседи по отсеку больше не спорят.",
            new[] { "КРЯ-А-А!", "Топает так, что дрожит палуба." },
            evolvesFrom: DuckyDinoId),
        new PetDefinition(
            VoidHoundId,
            "Void Hound",
            "Гончая пустоты",
            "Эволюция Void Pup: надёжный щит хозяину и жуткий вой для врагов.",
            PetArchetype.Guardian,
            PetRarity.Rare,
            PetSize.Medium,
            new PetAppearance("canine", "void", 0.75, 1.25, 0.55, "#1B1B2F", "#5C677D", "#9D4EDD", 1.0, 4, 0, true, false, "howl"),
            new PetStats(MaxHealth: 150, Damage: 14, MoveSpeed: 5.0, AttackRange: 2.0, Armor: 0.18, AttackCooldownSeconds: 0.85, SpecialCooldownSeconds: 10, AggroRange: 11),
            new PetAbilityDefinition(
                "void-hound-rend",
                "Разрыв пустоты",
                "Глубокий укус, оставляющий тёмный след.",
                2.0,
                0,
                new PetAbilityEffectDefinition(PetEffectKind.Damage, PetEffectTarget.Hostile, 14, 0)),
            new PetAbilityDefinition(
                "void-hound-abyss",
                "Гончая бездны",
                "Крепкий щит хозяину и вой, вселяющий страх.",
                5.0,
                5.0,
                new PetAbilityEffectDefinition(PetEffectKind.Shield, PetEffectTarget.Owner, 24, 5),
                new PetAbilityEffectDefinition(PetEffectKind.Fear, PetEffectTarget.AllHostiles, 1, 2.5)),
            new[] { PetTrait.Aggressive, PetTrait.Playful },
            new[] { "combat", "guardian", "evolved" },
            "Больше не гоняется за хвостом — теперь он охраняет ваш.",
            new[] { "Ау-у-у!", "Бесшумно возникает из тени." },
            evolvesFrom: VoidPupId),
        new PetDefinition(
            MossElderId,
            "Moss Elder",
            "Старейшина-черепаха",
            "Эволюция Moss Tortoise: древний панцирь-бастион с могучим щитом.",
            PetArchetype.Tank,
            PetRarity.Rare,
            PetSize.Large,
            new PetAppearance("tortoise", "mossy", 1.00, 1.70, 1.30, "#4C7A4A", "#2F4A2E", "#B5D99C", 0.6, 4, 8, true, false, "rumble"),
            new PetStats(MaxHealth: 320, Damage: 10, MoveSpeed: 2.0, AttackRange: 2.2, Armor: 0.55, AttackCooldownSeconds: 1.6, SpecialCooldownSeconds: 14, AggroRange: 7),
            new PetAbilityDefinition(
                "moss-elder-push",
                "Древний толчок",
                "Сокрушительный удар панцирем.",
                2.2,
                0,
                new PetAbilityEffectDefinition(PetEffectKind.Damage, PetEffectTarget.Hostile, 10, 0)),
            new PetAbilityDefinition(
                "moss-elder-bastion",
                "Лесной бастион",
                "Накрывает хозяина и себя мощными щитами из мха и коры.",
                6.0,
                0,
                new PetAbilityEffectDefinition(PetEffectKind.Shield, PetEffectTarget.Owner, 48, 7),
                new PetAbilityEffectDefinition(PetEffectKind.Shield, PetEffectTarget.Self, 40, 7)),
            new[] { PetTrait.Lazy, PetTrait.Grumpy },
            new[] { "combat", "tank", "evolved" },
            "Помнит ещё первые рейсы «Прихода» и старше некоторых станций.",
            new[] { "Гу-у-у-д.", "Мох на панцире стал гуще." },
            evolvesFrom: MossTortoiseId),
    };

    private static readonly PetDefinition[] BaseOnlyDefinitions = BuildBaseDefinitions();
    private static readonly Dictionary<string, PetDefinition> DefinitionsByKey = BuildIndex();

    private static readonly PetSourceDefinition[] AllSources =
    {
        new PetSourceDefinition(
            PetSourceKind.Egg,
            "Яйцо/кладка",
            "Найденная в мире кладка: чаще обычные виды, редко — легендарный.",
            new[] { 55, 30, 13, 2 },
            false),
        new PetSourceDefinition(
            PetSourceKind.StrayFind,
            "Находка/потеряшка",
            "Потерявшийся питомец на планете или станции.",
            new[] { 60, 27, 11, 2 },
            false),
        new PetSourceDefinition(
            PetSourceKind.StationPurchase,
            "Покупка на станции",
            "Питомец из станционного питомника за кредиты; лучший шанс редких видов.",
            new[] { 35, 35, 22, 8 },
            true),
        new PetSourceDefinition(
            PetSourceKind.MissionReward,
            "Награда за задание",
            "Питомец, выданный как награда за контракт; высокий шанс редких и легендарных.",
            new[] { 25, 35, 28, 12 },
            false),
        new PetSourceDefinition(
            PetSourceKind.Rescue,
            "Спасение",
            "Питомец, спасённый из беды: благодарность повышает шанс необычных.",
            new[] { 40, 33, 20, 7 },
            false),
    };

    private static readonly Dictionary<PetSourceKind, PetSourceDefinition> SourcesByKind = BuildSourceIndex();

    private static readonly string[] Names =
    {
        "Батон", "Клякса", "Шуруп", "Морда", "Пуговка", "Кусь", "Кряк", "Тень",
        "Уголёк", "Плюх", "Шелест", "Гриб", "Пепел", "Соня", "Ржавчик", "Крошка",
        "Буря", "Ластик", "Шмель", "Титан", "Ноль", "Пирожок", "Скрежет", "Веник",
    };

    /// <summary>Все виды питомцев (базовые и эволюционные) в стабильном порядке каталога.</summary>
    public static IReadOnlyList<PetDefinition> Definitions { get; } = Array.AsReadOnly(AllDefinitions);

    /// <summary>Только базовые виды (доступны для получения из яиц/находок/наград).</summary>
    public static IReadOnlyList<PetDefinition> BaseDefinitions { get; } = Array.AsReadOnly(BaseOnlyDefinitions);

    /// <summary>Правила источников получения в порядке <see cref="PetSourceKind"/>.</summary>
    public static IReadOnlyList<PetSourceDefinition> SourceDefinitions { get; } = Array.AsReadOnly(AllSources);

    /// <summary>Пул детерминированных имён питомцев.</summary>
    public static IReadOnlyList<string> PetNames { get; } = Array.AsReadOnly(Names);

    /// <summary>Нормализует ключ вида (обрезка пробелов и нижний регистр, инвариантно к культуре).</summary>
    /// <param name="key">Исходный ключ (может быть <see langword="null"/>).</param>
    public static string NormalizeKey(string? key)
        => string.IsNullOrWhiteSpace(key) ? string.Empty : key.Trim().ToLowerInvariant();

    /// <summary>Находит вид питомца по ключу; неизвестный/пустой ключ возвращает <see langword="null"/>.</summary>
    /// <param name="key">Ключ вида (регистр и пробелы не важны).</param>
    public static PetDefinition? Find(string? key)
    {
        string normalized = NormalizeKey(key);
        return normalized.Length > 0 && DefinitionsByKey.TryGetValue(normalized, out PetDefinition? definition)
            ? definition
            : null;
    }

    /// <summary>Возвращает вид питомца по ключу или бросает исключение.</summary>
    /// <param name="key">Ключ вида.</param>
    /// <exception cref="KeyNotFoundException">Если ключ неизвестен каталогу.</exception>
    public static PetDefinition Get(string key)
        => Find(key) ?? throw new KeyNotFoundException($"Неизвестный вид питомца: «{key}».");

    /// <summary>Находит правило источника; неизвестный вид возвращает <see langword="null"/>.</summary>
    /// <param name="kind">Вид источника.</param>
    public static PetSourceDefinition? FindSource(PetSourceKind kind)
        => SourcesByKind.TryGetValue(kind, out PetSourceDefinition? source) ? source : null;

    /// <summary>Возвращает правило источника или бросает исключение.</summary>
    /// <param name="kind">Вид источника.</param>
    /// <exception cref="KeyNotFoundException">Если источник не описан в каталоге.</exception>
    public static PetSourceDefinition GetSource(PetSourceKind kind)
        => FindSource(kind) ?? throw new KeyNotFoundException($"Неизвестный источник питомца: «{kind}».");

    /// <summary>Возвращает все виды указанной редкости в стабильном порядке каталога.</summary>
    /// <param name="rarity">Редкость.</param>
    /// <param name="baseOnly">Только базовые виды (без эволюционных форм).</param>
    public static IReadOnlyList<PetDefinition> DefinitionsOfRarity(PetRarity rarity, bool baseOnly = true)
    {
        IReadOnlyList<PetDefinition> source = baseOnly ? BaseDefinitions : Definitions;
        var result = new List<PetDefinition>();
        foreach (PetDefinition definition in source)
        {
            if (definition.Rarity == rarity)
            {
                result.Add(definition);
            }
        }

        return result;
    }

    private static PetDefinition[] BuildBaseDefinitions()
    {
        var list = new List<PetDefinition>();
        foreach (PetDefinition definition in AllDefinitions)
        {
            if (!definition.IsEvolutionForm)
            {
                list.Add(definition);
            }
        }

        return list.ToArray();
    }

    private static Dictionary<string, PetDefinition> BuildIndex()
    {
        var index = new Dictionary<string, PetDefinition>(StringComparer.Ordinal);
        foreach (PetDefinition definition in AllDefinitions)
        {
            if (!index.TryAdd(definition.Key, definition))
            {
                throw new InvalidOperationException($"Дублирующийся ключ питомца в каталоге: «{definition.Key}».");
            }
        }

        return index;
    }

    private static Dictionary<PetSourceKind, PetSourceDefinition> BuildSourceIndex()
    {
        var index = new Dictionary<PetSourceKind, PetSourceDefinition>();
        foreach (PetSourceDefinition source in AllSources)
        {
            if (!index.TryAdd(source.Kind, source))
            {
                throw new InvalidOperationException($"Дублирующийся источник питомца: «{source.Kind}».");
            }
        }

        return index;
    }
}
