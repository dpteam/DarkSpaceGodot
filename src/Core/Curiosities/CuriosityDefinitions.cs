using System.Collections.Generic;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Curiosities;

/// <summary>Описание типа космического аномального объекта из каталога.</summary>
/// <param name="Id">Стабильный ASCII-идентификатор типа (уникален в каталоге).</param>
/// <param name="Rarity">Редкость типа; влияет на вес выбора и шанс появления.</param>
/// <param name="Danger">Уровень опасности при приближении и сканировании.</param>
/// <param name="RewardKind">Тип награды/эффекта при первом сканировании.</param>
/// <param name="MinRadiusAu">Минимальный радиус объекта/зоны влияния, AU.</param>
/// <param name="MaxRadiusAu">Максимальный радиус объекта/зоны влияния, AU.</param>
/// <param name="MinOrbitAu">Минимальная большая полуось орбиты вокруг звезды, AU.</param>
/// <param name="MaxOrbitAu">Максимальная большая полуось орбиты вокруг звезды, AU.</param>
/// <param name="MinEccentricity">Минимальный эксцентриситет орбиты (&gt;= 0 и &lt; 1).</param>
/// <param name="MaxEccentricity">Максимальный эксцентриситет орбиты (&lt; 1).</param>
/// <param name="NamePatterns">Шаблоны имени с подстановкой <c>{0}</c> — процедурного обозначения.</param>
/// <param name="Descriptions">Лорные описания (выбирается одно детерминированно).</param>
/// <param name="RewardTexts">Тексты награды/эффекта сканирования.</param>
public sealed record SpaceCuriosityDefinition(
    string Id,
    CuriosityRarity Rarity,
    CuriosityDanger Danger,
    CuriosityRewardKind RewardKind,
    double MinRadiusAu,
    double MaxRadiusAu,
    double MinOrbitAu,
    double MaxOrbitAu,
    double MinEccentricity,
    double MaxEccentricity,
    IReadOnlyList<string> NamePatterns,
    IReadOnlyList<string> Descriptions,
    IReadOnlyList<string> RewardTexts);

/// <summary>Описание типа редкой аномальной планеты (слой-дескриптор поверх <see cref="PlanetType"/>).</summary>
/// <param name="Id">Стабильный ASCII-идентификатор типа (уникален в каталоге).</param>
/// <param name="ModifierCode">Код визуального/геймплейного модификатора для будущих фаз.</param>
/// <param name="Rarity">Редкость типа; влияет на вес выбора.</param>
/// <param name="Danger">Уровень опасности аномалии.</param>
/// <param name="RewardKind">Тип награды/эффекта при первом сканировании.</param>
/// <param name="CompatiblePlanetTypes">Типы планет ядра, на которые может лечь эта аномалия.</param>
/// <param name="NamePatterns">Шаблоны имени с подстановкой <c>{0}</c> — имени планеты-хозяина.</param>
/// <param name="Descriptions">Лорные описания (выбирается одно детерминированно).</param>
/// <param name="RewardTexts">Тексты награды/эффекта сканирования.</param>
public sealed record PlanetCuriosityDefinition(
    string Id,
    string ModifierCode,
    CuriosityRarity Rarity,
    CuriosityDanger Danger,
    CuriosityRewardKind RewardKind,
    IReadOnlyList<PlanetType> CompatiblePlanetTypes,
    IReadOnlyList<string> NamePatterns,
    IReadOnlyList<string> Descriptions,
    IReadOnlyList<string> RewardTexts);
