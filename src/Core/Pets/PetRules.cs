using System;

namespace DarkSpace.Core.Pets;

/// <summary>
/// Правила и константы поведения питомцев Phase 0 (чистые числа без привязки к движку).
/// </summary>
/// <remarks>
/// Значения подобраны для плейтеста и могут настраиваться без изменения API. Все формулы
/// детерминированы и не используют системные часы или платформенные генераторы.
/// </remarks>
public static class PetRules
{
    /// <summary>Максимальный шаг интегрирования за один вызов (больший dt клампится).</summary>
    public const double MaxStepDt = 0.5;

    /// <summary>Максимальное значение шкал потребностей (голод/усталость/настроение/привязанность).</summary>
    public const double MaxNeed = 100.0;

    /// <summary>Базовая дистанция следования для крошечного питомца, м.</summary>
    public const double TinyFollowDistance = 1.2;

    /// <summary>Базовая дистанция следования для маленького питомца, м.</summary>
    public const double SmallFollowDistance = 1.6;

    /// <summary>Базовая дистанция следования для среднего питомца, м.</summary>
    public const double MediumFollowDistance = 2.2;

    /// <summary>Базовая дистанция следования для крупного питомца, м.</summary>
    public const double LargeFollowDistance = 2.8;

    /// <summary>Надбавка к дистанции следования у ленивого питомца, м.</summary>
    public const double LazyFollowDistanceBonus = 0.6;

    /// <summary>Дистанция до хозяина, после которой питомец телепортируется к нему, м.</summary>
    public const double TeleportDistance = 18.0;

    /// <summary>Дистанция, после которой включается догоняющий множитель скорости, м.</summary>
    public const double CatchUpDistance = 8.0;

    /// <summary>Множитель скорости при сильном отставании от хозяина.</summary>
    public const double CatchUpSpeedMultiplier = 1.25;

    /// <summary>Радиус тела питомца для обхода препятствий, м.</summary>
    public const double BodyRadius = 0.35;

    /// <summary>Дополнительный зазор при обходе препятствий, м.</summary>
    public const double ObstacleClearance = 0.6;

    /// <summary>Дальность упреждающего объезда препятствий, м.</summary>
    public const double ObstacleLookahead = 1.2;

    /// <summary>Базовый порог здоровья для инстинкта бегства (доля от максимума).</summary>
    public const double FleeBaseThreshold = 0.25;

    /// <summary>Надбавка к порогу бегства у пугливого питомца.</summary>
    public const double SkittishFleeBonus = 0.15;

    /// <summary>Кулдаун повторного срабатывания бегства, с.</summary>
    public const double FleeCooldownSeconds = 12.0;

    /// <summary>Множитель скорости во время бегства к хозяину.</summary>
    public const double FleeSpeedMultiplier = 1.25;

    /// <summary>Минимальная привязанность для боевых команд (атака/способность).</summary>
    public const double LowAffectionThreshold = 20.0;

    /// <summary>Усталость, с которой питомец считается измотанным.</summary>
    public const double ExhaustedThreshold = 80.0;

    /// <summary>Голод, с которого питомец считается голодным.</summary>
    public const double HungryThreshold = 80.0;

    /// <summary>Усталость, с которой любая игра отклоняется.</summary>
    public const double PlayFatigueThreshold = 85.0;

    /// <summary>Усталость, с которой ленивый питомец отказывается играть.</summary>
    public const double LazyPlayFatigueThreshold = 50.0;

    /// <summary>Скорость роста голода, единиц в секунду.</summary>
    public const double HungerRatePerSecond = 0.4;

    /// <summary>Множитель голода у прожорливого питомца.</summary>
    public const double GluttonousHungerMultiplier = 1.5;

    /// <summary>Множитель голода в режиме <see cref="PetAiMode.Stay"/> (меньше двигается — меньше ест).</summary>
    public const double StayHungerMultiplier = 0.6;

    /// <summary>Множитель скорости голодного питомца.</summary>
    public const double HungrySpeedMultiplier = 0.9;

    /// <summary>Множитель урона голодного питомца.</summary>
    public const double HungryDamageMultiplier = 0.75;

    /// <summary>Множитель скорости измотанного питомца.</summary>
    public const double FatigueSpeedMultiplier = 0.75;

    /// <summary>Множитель урона измотанного питомца.</summary>
    public const double FatigueDamageMultiplier = 0.85;

    /// <summary>Множитель кулдауна базовой атаки измотанного питомца.</summary>
    public const double FatigueCooldownMultiplier = 1.25;

    /// <summary>Множитель урона агрессивного питомца.</summary>
    public const double AggressiveDamageMultiplier = 1.15;

    /// <summary>Множитель кулдауна базовой атаки агрессивного питомца.</summary>
    public const double AggressiveCooldownMultiplier = 0.85;

    /// <summary>Множитель радиуса агрессии агрессивного питомца.</summary>
    public const double AggressiveAggroMultiplier = 1.25;

    /// <summary>Множитель радиуса агрессии пугливого питомца.</summary>
    public const double SkittishAggroMultiplier = 0.8;

    /// <summary>Множитель скорости ленивого питомца.</summary>
    public const double LazySpeedMultiplier = 0.90;

    /// <summary>Множитель скорости игривого питомца.</summary>
    public const double PlayfulSpeedMultiplier = 1.08;

    /// <summary>Множитель привязанности у ворчливого питомца.</summary>
    public const double GrumpyAffectionMultiplier = 0.75;

    /// <summary>Множитель настроения от игры у игривого питомца.</summary>
    public const double PlayfulMoodMultiplier = 1.5;

    /// <summary>Множитель настроения от игры/еды у ворчливого питомца.</summary>
    public const double GrumpyMoodMultiplier = 0.75;

    /// <summary>Множитель настроения от еды у прожорливого питомца.</summary>
    public const double GluttonousFeedMoodMultiplier = 1.5;

    /// <summary>Штраф к желаемому настроению у ревнивого питомца при чужих питомцах рядом с хозяином.</summary>
    public const double JealousMoodPenalty = 12.0;

    /// <summary>Снижение голода за одно кормление.</summary>
    public const double FeedHungerRelief = 45.0;

    /// <summary>Прибавка настроения за кормление.</summary>
    public const double FeedMoodBonus = 6.0;

    /// <summary>Прибавка привязанности за кормление.</summary>
    public const double FeedAffectionBonus = 4.0;

    /// <summary>Прибавка настроения за игру.</summary>
    public const double PlayMoodBonus = 12.0;

    /// <summary>Прибавка привязанности за игру.</summary>
    public const double PlayAffectionBonus = 5.0;

    /// <summary>Прибавка усталости за игру.</summary>
    public const double PlayFatigueCost = 8.0;

    /// <summary>Прибавка усталости за базовую атаку.</summary>
    public const double BasicAttackFatigueCost = 2.0;

    /// <summary>Прибавка усталости за особую способность.</summary>
    public const double SpecialFatigueCost = 5.0;

    /// <summary>Рост усталости в движении, единиц в секунду.</summary>
    public const double MovingFatiguePerSecond = 1.0;

    /// <summary>Множитель роста усталости во время бегства.</summary>
    public const double FleeFatigueMultiplier = 1.5;

    /// <summary>Восстановление усталости в покое, единиц в секунду.</summary>
    public const double IdleFatigueRecoveryPerSecond = 0.8;

    /// <summary>Восстановление усталости в режиме <see cref="PetAiMode.Stay"/>, единиц в секунду.</summary>
    public const double StayFatigueRecoveryPerSecond = 2.5;

    /// <summary>Скорость изменения настроения к комфортному уровню, единиц в секунду.</summary>
    public const double MoodChangePerSecond = 6.0;

    /// <summary>Базовое желаемое настроение при нейтральных потребностях.</summary>
    public const double MoodBaseDesired = 55.0;

    /// <summary>Вклад привязанности в желаемое настроение (на единицу отклонения от 50).</summary>
    public const double MoodAffectionWeight = 0.30;

    /// <summary>Вклад голода в желаемое настроение (на единицу отклонения от 50).</summary>
    public const double MoodHungerWeight = 0.25;

    /// <summary>Вклад усталости в желаемое настроение (на единицу отклонения от 50).</summary>
    public const double MoodFatigueWeight = 0.12;

    /// <summary>Смещение желаемого настроения у ворчливого питомца.</summary>
    public const double MoodGrumpyBias = -5.0;

    /// <summary>Смещение желаемого настроения у игривого питомца.</summary>
    public const double MoodPlayfulBias = 5.0;

    /// <summary>Рост привязанности рядом с хозяином, единиц в секунду.</summary>
    public const double AffectionGrowthPerSecond = 0.05;

    /// <summary>Радиус «рядом с хозяином» для роста привязанности, м.</summary>
    public const double AffectionNearOwnerRange = 10.0;

    /// <summary>Начальная привязанность нового питомца.</summary>
    public const double DefaultAffection = 30.0;

    /// <summary>Начальное настроение нового питомца.</summary>
    public const double DefaultMood = 60.0;

    /// <summary>Начальный голод нового питомца.</summary>
    public const double DefaultHunger = 10.0;

    /// <summary>Начальная усталость нового питомца.</summary>
    public const double DefaultFatigue = 0.0;

    /// <summary>Бонус к урону от привязанности на 100 единиц (до +15 %).</summary>
    public const double AffectionDamageMaxBonus = 0.15;

    /// <summary>Минимальный множитель урона от настроения.</summary>
    public const double MoodDamageMin = 0.90;

    /// <summary>Максимальный множитель урона от настроения.</summary>
    public const double MoodDamageMax = 1.10;

    /// <summary>Надбавка к радиусу защиты вокруг хозяина, м.</summary>
    public const double DefendRadiusBonus = 2.0;

    /// <summary>Минимальный кулдаун базовой атаки после модификаторов, с.</summary>
    public const double MinAttackCooldownSeconds = 0.05;

    /// <summary>Возвращает базовую дистанцию следования для размера.</summary>
    /// <param name="size">Размер питомца.</param>
    public static double BaseFollowDistance(PetSize size) => size switch
    {
        PetSize.Tiny => TinyFollowDistance,
        PetSize.Small => SmallFollowDistance,
        PetSize.Medium => MediumFollowDistance,
        _ => LargeFollowDistance,
    };

    /// <summary>Возвращает дистанцию следования питомца с учётом размера и лени.</summary>
    /// <param name="definition">Описание вида.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="definition"/> равен <see langword="null"/>.</exception>
    public static double FollowDistance(PetDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        double distance = BaseFollowDistance(definition.Size);
        if (definition.HasTrait(PetTrait.Lazy))
        {
            distance += LazyFollowDistanceBonus;
        }

        return distance;
    }

    /// <summary>Радиус агрессии вида с учётом черт характера.</summary>
    /// <param name="definition">Описание вида.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="definition"/> равен <see langword="null"/>.</exception>
    public static double AggroRange(PetDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        double range = definition.Stats.AggroRange;
        if (definition.HasTrait(PetTrait.Aggressive))
        {
            range *= AggressiveAggroMultiplier;
        }

        if (definition.HasTrait(PetTrait.Skittish))
        {
            range *= SkittishAggroMultiplier;
        }

        return range;
    }

    /// <summary>Радиус защиты вокруг хозяина в режиме <see cref="PetAiMode.Defend"/>.</summary>
    /// <param name="definition">Описание вида.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="definition"/> равен <see langword="null"/>.</exception>
    public static double DefendRadius(PetDefinition definition) => AggroRange(definition) + DefendRadiusBonus;

    /// <summary>Порог здоровья для бегства (доля от максимума).</summary>
    /// <param name="definition">Описание вида.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="definition"/> равен <see langword="null"/>.</exception>
    public static double FleeThreshold(PetDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return definition.HasTrait(PetTrait.Skittish)
            ? FleeBaseThreshold + SkittishFleeBonus
            : FleeBaseThreshold;
    }
}
