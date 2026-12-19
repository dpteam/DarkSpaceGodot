using System.Collections.Generic;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Station.Crowd;

/// <summary>
/// Семейство силуэта жителя для процедурной 3D-геометрии толпы.
/// </summary>
/// <remarks>
/// Одно семейство = один набор MultiMesh-мешей. Группировка сделана намеренно крупной:
/// четыре силуэта (органический, ксенос, машина, энергия) дают визуальное разнообразие рас,
/// но не умножают число draw call на каждую расу.
/// </remarks>
public enum StationCrowdBody
{
    /// <summary>Органический гуманоид (люди, киборги).</summary>
    Organic = 0,

    /// <summary>Ксенос: гребень, чешуя, плавники, хитин, мицелий.</summary>
    Alien = 1,

    /// <summary>Машина: визор, антенна, узкий корпус.</summary>
    Machine = 2,

    /// <summary>Энергетическая сущность: светящийся столб и ореол.</summary>
    Energy = 3,
}

/// <summary>
/// Доля расы в процедурной толпе (промилле, сумма по месту = 1000).
/// </summary>
/// <param name="Race">Архетип расы.</param>
/// <param name="SharePermille">Доля в промилле.</param>
public readonly record struct StationCrowdRaceShare(RaceArchetype Race, int SharePermille);

/// <summary>
/// Внешность расы для PS1-толпы: силуэт, палитра и пропорции.
/// </summary>
/// <remarks>
/// Цвета заданы как <c>0xRRGGBB</c>, чтобы ядро не зависело от Godot. Модель умножает
/// нейтральные vertex colors на цвет инстанса, поэтому палитра расы — единственный
/// материал на всю толпу.
/// </remarks>
public sealed class StationCrowdRaceProfile
{
    internal StationCrowdRaceProfile(
        RaceArchetype race,
        StationCrowdBody body,
        string label,
        uint skinRgb,
        uint outfitRgb,
        uint accentRgb,
        float minHeightScale,
        float maxHeightScale,
        float widthScale)
    {
        Race = race;
        Body = body;
        Label = label;
        SkinRgb = skinRgb;
        OutfitRgb = outfitRgb;
        AccentRgb = accentRgb;
        MinHeightScale = minHeightScale;
        MaxHeightScale = maxHeightScale;
        WidthScale = widthScale;
    }

    /// <summary>Архетип расы.</summary>
    public RaceArchetype Race { get; }

    /// <summary>Семейство силуэта.</summary>
    public StationCrowdBody Body { get; }

    /// <summary>Русская подпись расы для отладки/UI.</summary>
    public string Label { get; }

    /// <summary>Цвет кожи/корпуса (0xRRGGBB).</summary>
    public uint SkinRgb { get; }

    /// <summary>Цвет одежды/корпуса (0xRRGGBB).</summary>
    public uint OutfitRgb { get; }

    /// <summary>Акцентный цвет (визор, ореол, гребень), 0xRRGGBB.</summary>
    public uint AccentRgb { get; }

    /// <summary>Минимальный множитель роста.</summary>
    public float MinHeightScale { get; }

    /// <summary>Максимальный множитель роста.</summary>
    public float MaxHeightScale { get; }

    /// <summary>Множитель ширины корпуса.</summary>
    public float WidthScale { get; }
}

/// <summary>
/// Каталог рас процедурной толпы: доли по умолчанию, силуэты, палитры и пропорции.
/// </summary>
/// <remarks>
/// <para>
/// Доли по умолчанию рассчитаны на торговую станцию: люди — большинство, ксеносы — заметное
/// меньшинство, синтетики — небольшая доля (роботы не должны заполнять станцию). Если у станции
/// есть <c>PopulationPlan</c>, доли берутся из него — толпа и панель населения показывают один
/// и тот же состав.
/// </para>
/// <para>
/// Каталог статичен и не зависит от сида: сид влияет только на выбор расы для слота и вариации
/// роста. Он не знает про Godot и тестируется без движка.
/// </para>
/// </remarks>
public static class StationCrowdRaceCatalog
{
    /// <summary>
    /// Доли рас по умолчанию для станционного хаба (промилле, сумма 1000).
    /// </summary>
    /// <remarks>
    /// Синтетики — 45‰, киборги — 75‰: вместе 12 %, то есть машины остаются меньшинством.
    /// </remarks>
    public static IReadOnlyList<StationCrowdRaceShare> DefaultShares { get; } = new[]
    {
        new StationCrowdRaceShare(RaceArchetype.Human, 520),
        new StationCrowdRaceShare(RaceArchetype.Reptilian, 90),
        new StationCrowdRaceShare(RaceArchetype.Amphibious, 80),
        new StationCrowdRaceShare(RaceArchetype.EnergyBeing, 75),
        new StationCrowdRaceShare(RaceArchetype.Cyborg, 75),
        new StationCrowdRaceShare(RaceArchetype.Insectoid, 60),
        new StationCrowdRaceShare(RaceArchetype.Fungoid, 55),
        new StationCrowdRaceShare(RaceArchetype.Synthetic, 45),
    };

    private static readonly StationCrowdRaceProfile[] ProfileList =
    {
        new(RaceArchetype.Human, StationCrowdBody.Organic, "ЛЮДИ",
            0xC99B74, 0x4F6F8F, 0xE0C070, 0.97f, 1.05f, 1.00f),
        new(RaceArchetype.Reptilian, StationCrowdBody.Alien, "РЕПТИЛОИДЫ",
            0x5F8F54, 0x6A4A2E, 0xD8C24A, 1.00f, 1.09f, 1.08f),
        new(RaceArchetype.Insectoid, StationCrowdBody.Alien, "НАСЕКОМООБРАЗНЫЕ",
            0x7A5B3A, 0x3E5548, 0x9CD0A0, 0.98f, 1.08f, 0.84f),
        new(RaceArchetype.EnergyBeing, StationCrowdBody.Energy, "ЭНЕРГОСУЩНОСТИ",
            0x6FD8FF, 0x2A5C8C, 0xBFF4FF, 1.00f, 1.10f, 0.72f),
        new(RaceArchetype.Cyborg, StationCrowdBody.Organic, "КИБОРГИ",
            0xA89080, 0x5A6470, 0x7FE0E8, 0.96f, 1.04f, 1.02f),
        new(RaceArchetype.Synthetic, StationCrowdBody.Machine, "СИНТЕТИКИ",
            0xB8C4CC, 0x6E7C86, 0xFF9A3C, 0.98f, 1.06f, 0.90f),
        new(RaceArchetype.Amphibious, StationCrowdBody.Alien, "АМФИБИИ",
            0x4F9A8A, 0x2F5E78, 0x64E0C0, 0.94f, 1.03f, 1.05f),
        new(RaceArchetype.Fungoid, StationCrowdBody.Alien, "ГРИБОИДЫ",
            0x9A6FA8, 0x5A4A38, 0xD0A8E8, 0.92f, 1.02f, 0.95f),
    };

    /// <summary>Все профили рас в порядке <see cref="RaceArchetype"/>.</summary>
    public static IReadOnlyList<StationCrowdRaceProfile> Profiles => ProfileList;

    /// <summary>Возвращает профиль внешности расы.</summary>
    /// <param name="race">Архетип расы.</param>
    public static StationCrowdRaceProfile Profile(RaceArchetype race)
    {
        int index = (int)race;
        if (index < 0 || index >= ProfileList.Length)
        {
            return ProfileList[(int)RaceArchetype.Human];
        }

        return ProfileList[index];
    }

    /// <summary>Возвращает семейство силуэта расы.</summary>
    /// <param name="race">Архетип расы.</param>
    public static StationCrowdBody BodyOf(RaceArchetype race) => Profile(race).Body;

    /// <summary>Считает долю синтетиков (роботов) в промилле.</summary>
    /// <param name="shares">Доли рас.</param>
    public static int SyntheticPermille(IReadOnlyList<StationCrowdRaceShare> shares)
    {
        int total = 0;
        for (int i = 0; i < shares.Count; i++)
        {
            if (shares[i].Race == RaceArchetype.Synthetic)
            {
                total += shares[i].SharePermille;
            }
        }

        return total;
    }
}