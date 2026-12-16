using System;
using System.Collections.Generic;
using DarkSpace.Core.Atmosphere;

namespace DarkSpace.Core.Lighting;

/// <summary>
/// Сцена освещения: звёзды, отражающие тела, локальные источники, окклюдеры, атмосфера и настройки.
/// </summary>
/// <remarks>
/// <para>
/// Контекст — чистые данные без состояния и без привязки к движку. Координаты и расстояния — в
/// астрономических единицах (как в <c>StarSystemModel</c>), время — в игровых секундах.
/// Атмосфера задаётся неизменяемым профилем <see cref="AtmosphereProfile"/> из
/// <c>DarkSpace.Core.Atmosphere</c> (только чтение; модуль освещения не изменяет профиль).
/// </para>
/// <para>
/// <see cref="AmbientBaseColor"/> — фоновый ambient глубокого космоса/интерьера (по умолчанию
/// соответствует текущему ambient проекта: (0.18, 0.20, 0.28)·0.45 в линейном приближении).
/// </para>
/// </remarks>
public sealed record LightingContext
{
    /// <summary>Фоновый ambient по умолчанию (линейный RGB).</summary>
    /// <remarks>Объявлен раньше <see cref="Empty"/>, чтобы статическая инициализация не оставила ambient нулевым.</remarks>
    public static LightingRgb DeepSpaceAmbient { get; } = new(0.081, 0.090, 0.126);

    /// <summary>Пустая сцена: только фоновый ambient.</summary>
    public static LightingContext Empty { get; } = new();

    /// <summary>Звёзды сцены (одинарные, бинарные, тройные — сколько угодно источников).</summary>
    public IReadOnlyList<StarLightSource> Stars { get; init; } = Array.Empty<StarLightSource>();

    /// <summary>Отражающие тела: планеты, луны, кольца.</summary>
    public IReadOnlyList<ReflectedLightSource> Reflectors { get; init; } = Array.Empty<ReflectedLightSource>();

    /// <summary>Локальные источники: станции, корабли, двигатели, эмиссия.</summary>
    public IReadOnlyList<LocalLightSource> LocalLights { get; init; } = Array.Empty<LocalLightSource>();

    /// <summary>Окклюдеры для затмений (сферы).</summary>
    public IReadOnlyList<LightOccluder> Occluders { get; init; } = Array.Empty<LightOccluder>();

    /// <summary>Атмосфера планеты/мира, в которой находится точка наблюдения (или <see langword="null"/> в вакууме).</summary>
    public AtmosphereProfile? Atmosphere { get; init; }

    /// <summary>Высота точки наблюдения над опорным уровнем атмосферы, км (0 — поверхность).</summary>
    public double SurfaceAltitudeKm { get; init; }

    /// <summary>Базовый ambient-цвет сцены (глубокий космос/интерьер), линейный RGB.</summary>
    public LightingRgb AmbientBaseColor { get; init; } = DeepSpaceAmbient;

    /// <summary>Настройки расчёта.</summary>
    public LightingSettings Settings { get; init; } = LightingSettings.Default;

    /// <summary>Возвращает нормализованную копию: нефинитные поля, лишние и битые элементы отбрасываются/клампятся.</summary>
    public LightingContext Clamped()
    {
        return new LightingContext
        {
            Stars = ClampList(Stars, static star => star?.Clamped(), 64),
            Reflectors = ClampList(Reflectors, static body => body?.Clamped(), 512),
            LocalLights = ClampList(LocalLights, static light => light?.Clamped(), 512),
            Occluders = ClampList(Occluders, static occluder => occluder?.Clamped(), 512),
            Atmosphere = Atmosphere,
            SurfaceAltitudeKm = LightingMath.ClampFinite(SurfaceAltitudeKm, 0.0, 1.0e6, 0.0),
            AmbientBaseColor = ClampAmbient(AmbientBaseColor),
            Settings = (Settings ?? LightingSettings.Default).Clamped(),
        };
    }

    private static IReadOnlyList<T> ClampList<T, TSource>(IReadOnlyList<TSource>? source, Func<TSource, T?> map, int limit)
        where T : class
    {
        if (source is null || source.Count == 0)
        {
            return Array.Empty<T>();
        }

        int count = Math.Min(source.Count, limit);
        var result = new List<T>(count);
        for (int i = 0; i < count; i++)
        {
            TSource item = source[i];
            if (item is null)
            {
                continue;
            }

            T? mapped = map(item);
            if (mapped is not null)
            {
                result.Add(mapped);
            }
        }

        return result.Count == 0 ? Array.Empty<T>() : result;
    }

    private static LightingRgb ClampAmbient(LightingRgb color)
    {
        LightingRgb safe = color.Sanitized();
        return new LightingRgb(
            LightingMath.ClampFinite(safe.R, 0.0, 10.0, 0.0),
            LightingMath.ClampFinite(safe.G, 0.0, 10.0, 0.0),
            LightingMath.ClampFinite(safe.B, 0.0, 10.0, 0.0));
    }
}
