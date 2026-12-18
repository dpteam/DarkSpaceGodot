using System;
using System.Collections.Generic;
using DarkSpace.Core.Visuals;
using DarkSpace.UI.Rendering;
using Godot;

namespace DarkSpace.Gameplay.Ship;

/// <summary>
/// Применяет пресеты материалов в полёте и космосе: корпус корабля (Base+Specular), панели
/// станции и интерьера (Detail), астероиды (Detail), кольца (MultiLayer+Reflection), лава
/// (LavaDisplace), врата/свечение (Add/Translucent) и служебные маркеры (Invisible).
/// </summary>
/// <remarks>
/// <para>
/// <b>Что здесь, а что в ядре.</b> Какое правило к какой поверхности применять — решает
/// <see cref="FlightMaterialCatalog"/> (проверяется unit-тестами без движка). Здесь только
/// сборка Godot-материала: процедурные текстуры, юниформы и общая визуальная «катушка времени»
/// (<c>time_seconds</c>), которую крутит главный вид полёта.
/// </para>
/// <para>
/// <b>LowSpec.</b> Флаг приходит из плана качества полёта (<c>LowSpecShaders</c>): выключаются
/// блик и отражение, обнуляется вершинное смещение лавы, текстуры мельче. Пересборка материалов
/// на смене пресета идёт через <see cref="Clear"/> + повторное применение к сохранённым узлам.
/// </para>
/// <para>
/// <b>Бесшовный мир (AGENT.md §3.2).</b> Материалы — обычные ресурсы узлов одной сцены:
/// станция, корабль, интерьер и поверхность планеты живут в том же дереве и получают те же
/// пресеты; ни сцен, ни загрузок этот код не создаёт.
/// </para>
/// </remarks>
public static class FlightMaterialTheme
{
    /// <summary>Максимум материалов, которым каждый кадр обновляется <c>time_seconds</c>.</summary>
    public const int MaxAnimatedMaterials = 256;

    /// <summary>Предел шага времени за кадр: после долгой паузы анимация не «прыгает».</summary>
    public const double MaxAdvanceSeconds = 0.25;

    private const int NormalTextureSize = 64;
    private const int LowSpecTextureSize = 32;
    private const int MaskTextureSize = 32;
    private const float HullNoiseFrequency = 0.055f;
    private const float PanelNoiseFrequency = 0.09f;
    private const float RockNoiseFrequency = 0.13f;
    private const float RingNoiseFrequency = 0.26f;
    private const float LavaNoiseFrequency = 0.07f;
    private const float VeinNoiseFrequency = 0.22f;
    private const float SpecularNoiseFrequency = 0.35f;
    private const float ReflectionNoiseFrequency = 0.17f;

    // Соли сида: узоры разных поверхностей не совпадают, но остаются детерминированными.
    private const ulong HullSalt = 0x9E3779B97F4A7C15UL;
    private const ulong PanelSalt = 0xC2B2AE3D27D4EB4FUL;
    private const ulong RockSalt = 0x165667B19E3779F9UL;
    private const ulong RingSalt = 0x27D4EB2F165667C5UL;
    private const ulong LavaSalt = 0x85EBCA77C2B2AE63UL;
    private const ulong GrimeSalt = 0xD6E8FEB86659FD93UL;
    private const ulong DustSalt = 0xA0761D6478BD642FUL;
    private const ulong VeinSalt = 0xE7037ED1A0B428DBUL;
    private const ulong SpecularSalt = 0x8EBC6AF09C88C6E3UL;
    private const ulong ReflectionSalt = 0x589965CC75374CC3UL;
    private const ulong FilmSalt = 0x1D8E4E27C47D124FUL;

    private static readonly Dictionary<string, Material> Cache = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, Texture2D> Textures = new(StringComparer.Ordinal);
    private static readonly List<ShaderMaterial> Animated = new();
    private static readonly HashSet<ShaderMaterial> AnimatedSet = new();
    private static double _seconds;

    /// <summary>Сколько материалов сейчас получает обновление <c>time_seconds</c> (для QA/тестов).</summary>
    public static int AnimatedMaterialCount => Animated.Count;

    /// <summary>Текущее визуальное время материалов, с.</summary>
    public static double Seconds => _seconds;

    /// <summary>
    /// Собирает (или достаёт из кэша) материал поверхности.
    /// </summary>
    /// <param name="surface">Поверхность полёта/космоса.</param>
    /// <param name="tint">Тинт основного слоя (обычно альбедо прежнего материала).</param>
    /// <param name="lowSpec">Щадящий режим: без блика/отражения и без смещения вершин.</param>
    /// <param name="seed">Сид для процедурных текстур (мировой/визуальный сид владельца).</param>
    /// <param name="detailTint">Тинт слоя детали; по умолчанию выводится из <paramref name="tint"/>.</param>
    /// <returns>Материал пресета (шейдерный, либо встроенный фолбэк без шейдера).</returns>
    public static Material Create(
        FlightSurfaceKind surface,
        Color tint,
        bool lowSpec,
        ulong seed,
        Color? detailTint = null)
    {
        FlightMaterialPlan plan = FlightMaterialCatalog.For(surface, lowSpec);
        Color detail = detailTint ?? DetailTint(surface, tint);
        string key = CacheKey(plan, tint, detail, seed);
        if (Cache.TryGetValue(key, out Material? cached) && GodotObject.IsInstanceValid(cached))
        {
            return cached;
        }

        int size = plan.LowSpec ? LowSpecTextureSize : NormalTextureSize;
        Material material = MaterialPresets.CreateFlightMaterial(
            plan,
            tint,
            detail,
            BaseTexture(plan, seed, size),
            DetailTexture(plan, seed, size),
            plan.SpecularEnabled ? NoiseTexture("spec", seed ^ SpecularSalt, MaskTextureSize, SpecularNoiseFrequency) : null,
            plan.ReflectionEnabled ? NoiseTexture("refl", seed ^ ReflectionSalt, MaskTextureSize, ReflectionNoiseFrequency) : null);
        Cache[key] = material;
        Track(material);
        return material;
    }

    /// <summary>
    /// Ставит материалу поверхности пресет <paramref name="surface"/>. Узел может быть
    /// <see langword="null"/> или уже освобождённым — тогда ничего не происходит.
    /// </summary>
    /// <param name="mesh">Меш поверхности.</param>
    /// <param name="surface">Поверхность полёта.</param>
    /// <param name="tint">Тинт основного слоя.</param>
    /// <param name="lowSpec">Щадящий режим.</param>
    /// <param name="seed">Сид процедурных текстур.</param>
    /// <param name="detailTint">Тинт слоя детали (необязательно).</param>
    /// <returns>true — материал назначен.</returns>
    public static bool Apply(
        MeshInstance3D? mesh,
        FlightSurfaceKind surface,
        Color tint,
        bool lowSpec,
        ulong seed,
        Color? detailTint = null)
    {
        if (mesh is null || !GodotObject.IsInstanceValid(mesh))
        {
            return false;
        }

        mesh.MaterialOverride = Create(surface, tint, lowSpec, seed, detailTint);
        return true;
    }

    /// <summary>
    /// Заменяет материалы у мешей с указанными именами (по всему поддереву), сохраняя их цвет:
    /// тинт берётся из текущего <see cref="GeometryInstance3D.MaterialOverride"/>. Так пресет
    /// накладывается на уже собранную процедурную модель, не переписывая её геометрию.
    /// </summary>
    /// <param name="root">Корень поддерева (станция, модель корабля, интерьер).</param>
    /// <param name="names">Имена мешей (совпадение по <see cref="Node.Name"/>).</param>
    /// <param name="surface">Поверхность полёта.</param>
    /// <param name="lowSpec">Щадящий режим.</param>
    /// <param name="seed">Сид процедурных текстур.</param>
    /// <returns>Сколько мешей получили материал.</returns>
    public static int ApplyToNamed(
        Node? root,
        string[] names,
        FlightSurfaceKind surface,
        bool lowSpec,
        ulong seed)
    {
        if (root is null || !GodotObject.IsInstanceValid(root) || names.Length == 0)
        {
            return 0;
        }

        int applied = 0;
        foreach (Node child in root.GetChildren())
        {
            if (child is MeshInstance3D mesh && IsNamed(mesh, names))
            {
                Color tint = ExistingTint(mesh, surface);
                if (Apply(mesh, surface, tint, lowSpec, seed))
                {
                    applied++;
                }
            }

            applied += ApplyToNamed(child, names, surface, lowSpec, seed);
        }

        return applied;
    }

    /// <summary>
    /// Крутит визуальные часы материалов на <paramref name="deltaSeconds"/>; вызывается из
    /// <c>SystemFlightView._Process</c> один раз за кадр (а не из каждой вложенной сцены).
    /// </summary>
    /// <param name="deltaSeconds">Время кадра, с (зажимается <see cref="MaxAdvanceSeconds"/>).</param>
    public static void Advance(double deltaSeconds)
    {
        if (double.IsNaN(deltaSeconds) || deltaSeconds <= 0.0)
        {
            return;
        }

        _seconds += Math.Min(deltaSeconds, MaxAdvanceSeconds);
        if (Animated.Count == 0)
        {
            return;
        }

        float value = (float)_seconds;
        for (int i = Animated.Count - 1; i >= 0; i--)
        {
            ShaderMaterial material = Animated[i];
            if (!GodotObject.IsInstanceValid(material))
            {
                AnimatedSet.Remove(material);
                Animated.RemoveAt(i);
                continue;
            }

            material.SetShaderParameter(MaterialPresets.TimeSecondsParam, value);
        }
    }

    /// <summary>Ставит визуальное время материалов напрямую (фоторежим/стенд кадров).</summary>
    /// <param name="seconds">Абсолютное время, с.</param>
    public static void SetSeconds(double seconds)
    {
        if (double.IsNaN(seconds) || seconds < 0.0)
        {
            return;
        }

        _seconds = seconds;
        float value = (float)_seconds;
        for (int i = Animated.Count - 1; i >= 0; i--)
        {
            ShaderMaterial material = Animated[i];
            if (!GodotObject.IsInstanceValid(material))
            {
                AnimatedSet.Remove(material);
                Animated.RemoveAt(i);
                continue;
            }

            material.SetShaderParameter(MaterialPresets.TimeSecondsParam, value);
        }
    }

    /// <summary>
    /// Сбрасывает кэш материалов и текстур (смена системы, пересборка мира, выход из полёта).
    /// Живые узлы сохраняют свои материалы: освобождаются только ссылки кэша.
    /// </summary>
    public static void Clear()
    {
        Cache.Clear();
        Textures.Clear();
        Animated.Clear();
        AnimatedSet.Clear();
        _seconds = 0.0;
    }

    private static void Track(Material material)
    {
        if (material is not ShaderMaterial shaderMaterial || !GodotObject.IsInstanceValid(shaderMaterial))
        {
            return;
        }

        if (AnimatedSet.Contains(shaderMaterial) || Animated.Count >= MaxAnimatedMaterials)
        {
            return;
        }

        AnimatedSet.Add(shaderMaterial);
        Animated.Add(shaderMaterial);
        shaderMaterial.SetShaderParameter(MaterialPresets.TimeSecondsParam, (float)_seconds);
    }

    private static bool IsNamed(MeshInstance3D mesh, string[] names)
    {
        string name = mesh.Name.ToString();
        for (int i = 0; i < names.Length; i++)
        {
            if (string.Equals(names[i], name, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static Color ExistingTint(MeshInstance3D mesh, FlightSurfaceKind surface)
        => mesh.MaterialOverride is BaseMaterial3D baseMaterial
            ? baseMaterial.AlbedoColor
            : DefaultTint(surface);

    private static Color DefaultTint(FlightSurfaceKind surface) => surface switch
    {
        FlightSurfaceKind.ShipHull => new Color(0.62f, 0.68f, 0.78f),
        FlightSurfaceKind.StationPanel => new Color(0.36f, 0.40f, 0.46f),
        FlightSurfaceKind.InteriorPanel => new Color(0.27f, 0.34f, 0.47f),
        FlightSurfaceKind.InteriorScreen => new Color(0.22f, 0.85f, 0.95f),
        FlightSurfaceKind.Asteroid => new Color(0.36f, 0.33f, 0.30f),
        FlightSurfaceKind.Ring => new Color(0.50f, 0.54f, 0.62f),
        FlightSurfaceKind.Lava => new Color(1.0f, 0.42f, 0.16f),
        FlightSurfaceKind.Gate => new Color(0.35f, 0.85f, 1.0f),
        FlightSurfaceKind.Portal => new Color(0.55f, 0.75f, 1.0f),
        FlightSurfaceKind.Glow => new Color(1.0f, 0.75f, 0.35f),
        FlightSurfaceKind.Marker => new Color(0.0f, 0.0f, 0.0f),
        _ => new Color(0.7f, 0.7f, 0.7f),
    };

    /// <summary>Тинт и альфа слоя детали: альфа — доля второго слоя в MultiLayer.</summary>
    private static Color DetailTint(FlightSurfaceKind surface, Color tint) => surface switch
    {
        FlightSurfaceKind.ShipHull => tint.Lightened(0.18f) with { A = 0.45f },
        FlightSurfaceKind.StationPanel => tint.Lightened(0.35f),
        FlightSurfaceKind.InteriorPanel => tint.Lightened(0.28f),
        FlightSurfaceKind.Asteroid => tint.Lightened(0.22f),
        FlightSurfaceKind.Ring => tint.Darkened(0.12f) with { A = 0.55f },
        FlightSurfaceKind.Lava => tint with { A = 1.0f },
        FlightSurfaceKind.Portal => tint with { A = 0.45f },
        FlightSurfaceKind.InteriorScreen => tint with { A = 1.0f },
        _ => tint,
    };

    private static string CacheKey(FlightMaterialPlan plan, Color tint, Color detail, ulong seed)
        => string.Format(
            System.Globalization.CultureInfo.InvariantCulture,
            "{0}|{1}|{2}|{3}|{4}|{5}|{6}|{7}|{8}|{9}",
            plan.Surface,
            plan.Preset,
            plan.Layers,
            plan.LowSpec,
            plan.DoubleSided,
            plan.FullBright,
            plan.Overbright,
            seed,
            tint.ToHtml(true),
            detail.ToHtml(true));

    private static Texture2D? BaseTexture(FlightMaterialPlan plan, ulong seed, int size) => plan.Preset switch
    {
        FlightMaterialPreset.Base => NoiseTexture("hull", seed ^ HullSalt, size, HullNoiseFrequency),
        FlightMaterialPreset.Detail => NoiseTexture(
            plan.Surface == FlightSurfaceKind.Asteroid ? "rock" : "panel",
            seed ^ (plan.Surface == FlightSurfaceKind.Asteroid ? RockSalt : PanelSalt),
            size,
            plan.Surface == FlightSurfaceKind.Asteroid ? RockNoiseFrequency : PanelNoiseFrequency),
        FlightMaterialPreset.MultiLayer => NoiseTexture("ring", seed ^ RingSalt, size, RingNoiseFrequency),
        FlightMaterialPreset.LavaDisplace => NoiseTexture("lava", seed ^ LavaSalt, size, LavaNoiseFrequency),
        FlightMaterialPreset.Translucent => NoiseTexture("film", seed ^ FilmSalt, size, PanelNoiseFrequency),
        _ => null,
    };

    private static Texture2D? DetailTexture(FlightMaterialPlan plan, ulong seed, int size) => plan.Preset switch
    {
        FlightMaterialPreset.Detail => NoiseTexture("grime", seed ^ GrimeSalt, size, PanelNoiseFrequency * 2.0f),
        FlightMaterialPreset.MultiLayer => NoiseTexture("dust", seed ^ DustSalt, size, RingNoiseFrequency * 1.5f),
        FlightMaterialPreset.LavaDisplace => NoiseTexture("veins", seed ^ VeinSalt, size, VeinNoiseFrequency),
        _ => null,
    };

    /// <summary>
    /// Процедурная текстура из детерминированного шума (без внешних ассетов, AGENT.md §4.1):
    /// кэшируется по имени/сиду/размеру, поэтому одна текстура обслуживает все материалы пресета.
    /// </summary>
    private static Texture2D NoiseTexture(string kind, ulong seed, int size, float frequency)
    {
        string key = string.Format(
            System.Globalization.CultureInfo.InvariantCulture,
            "{0}|{1}|{2}",
            kind,
            seed,
            size);
        if (Textures.TryGetValue(key, out Texture2D? cached) && GodotObject.IsInstanceValid(cached))
        {
            return cached;
        }

        // Младшие 31 бит: FastNoiseLite принимает int-сид, старшие биты терять нельзя.
        var noise = new FastNoiseLite
        {
            Seed = (int)(seed & 0x7FFFFFFFUL),
            NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth,
            Frequency = frequency,
            FractalType = FastNoiseLite.FractalTypeEnum.Fbm,
            FractalOctaves = 3,
        };
        var texture = new NoiseTexture2D
        {
            Width = size,
            Height = size,
            Seamless = true,
            GenerateMipmaps = true,
            Noise = noise,
        };
        Textures[key] = texture;
        return texture;
    }
}