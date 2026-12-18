using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Unique;

/// <summary>Небесное тело для гравитационного слингшота (параметры в км, км/с, км³/с²).</summary>
public sealed class GravitySlingshotBody
{
    /// <summary>Стабильный идентификатор тела.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Название для панели.</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>Гравитационный параметр μ = G·M, км³/с².</summary>
    public double MuKm3S2 { get; init; }

    /// <summary>Радиус тела, км.</summary>
    public double RadiusKm { get; init; }

    /// <summary>Верхняя граница атмосферы/комы над радиусом, км (0 — атмосферы нет).</summary>
    public double AtmosphereTopKm { get; init; }

    /// <summary>Орбитальная скорость тела вокруг звезды, км/с.</summary>
    public double BodySpeedKmS { get; init; }

    /// <summary>Скорость аппарата на бесконечности относительно тела, км/с.</summary>
    public double SpacecraftVInfKmS { get; init; }

    /// <summary>
    /// Опорная скорость для расчёта нагрева: нагрев = 1 при погружении на всю атмосферу с этой скоростью, км/с.
    /// </summary>
    public double ReferenceHeatSpeedKmS { get; init; }
}

/// <summary>Детерминированный каталог тел для слингшота: вариант среза выбирает тело по модулю.</summary>
public static class GravitySlingshotBodies
{
    private static readonly GravitySlingshotBody[] Catalog =
    {
        new()
        {
            Id = "luna-7",
            Title = "ЛУНА-7",
            MuKm3S2 = 4902.8,
            RadiusKm = 1737.4,
            AtmosphereTopKm = 0.0,
            BodySpeedKmS = 1.022,
            SpacecraftVInfKmS = 1.5,
            ReferenceHeatSpeedKmS = 8.0,
        },
        new()
        {
            Id = "gas-giant",
            Title = "ГАЗОВЫЙ ГИГАНТ",
            MuKm3S2 = 126_686_534.0,
            RadiusKm = 71_492.0,
            AtmosphereTopKm = 1400.0,
            BodySpeedKmS = 13.07,
            SpacecraftVInfKmS = 6.0,
            ReferenceHeatSpeedKmS = 4.0,
        },
        new()
        {
            Id = "comet-nucleus",
            Title = "ЯДРО КОМЕТЫ",
            MuKm3S2 = 120.0,
            RadiusKm = 18.0,
            AtmosphereTopKm = 300.0,
            BodySpeedKmS = 4.5,
            SpacecraftVInfKmS = 2.0,
            ReferenceHeatSpeedKmS = 1.5,
        },
    };

    /// <summary>Все тела каталога в стабильном порядке.</summary>
    public static IReadOnlyList<GravitySlingshotBody> All { get; } = Array.AsReadOnly(Catalog);

    /// <summary>Возвращает тело по номеру варианта (вариант приводится по модулю каталога).</summary>
    /// <param name="variant">Номер варианта (отрицательные значения берутся по модулю).</param>
    public static GravitySlingshotBody ForVariant(int variant)
    {
        int index = (int)((uint)variant % (uint)Catalog.Length);
        return Catalog[index];
    }
}
