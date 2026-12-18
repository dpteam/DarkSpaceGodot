using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Station;
using DarkSpace.UI.Rendering;
using Godot;

namespace DarkSpace.Gameplay.Station;

/// <summary>
/// Материалы 3D-хаба станции по карте <see cref="HubMaterialThemeMap"/>: элемент → пресет
/// Serious Engine (Base/Add/Color/Translucent/Detail/MultiLayer/Invisible).
/// </summary>
/// <remarks>
/// <para>
/// Тема — тонкий адаптер между чистой таблицей пресетов в ядре и движком: она либо берёт общий
/// шейдер из <c>res://assets/shaders/materials/</c> через <see cref="MaterialPresets"/> (если файл
/// есть в проекте), либо собирает эквивалент на <see cref="StandardMaterial3D"/> с теми же флагами.
/// Поэтому хаб работает и до появления шейдеров, и после — без второго набора материалов.
/// </para>
/// <para>
/// Бюджет LowSpec/Compatibility: ни один пресет хаба не тянет отражения, блик-слои и
/// screen/depth-текстуры; число мешей, материалов и draw call'ов не меняется (тема только
/// подменяет материал существующих мешей и кэширует его по ключу). Детализация поверхностей —
/// одна процедурная текстура зерна (64×64, детерминированная), общая для всех поверхностей:
/// пол — Detail (зерно как альбедо × цвет плитки), стены — MultiLayer (слой того же зерна с
/// мелким тайлингом и весом). В LowSpec второй слой гаснет (вес 0), поэтому вторая текстура
/// не привязывается, а стена остаётся базовым слоем.
/// </para>
/// <para>
/// Детерминизм: текстура зерна строится целочисленным хешем с фиксированной солью — ни
/// генератора случайных чисел, ни системных часов; на геймплей тема не влияет (чистый рендер).
/// </para>
/// </remarks>
public sealed class HubMaterialTheme
{
    /// <summary>Сторона процедурной текстуры зерна, пиксели (PS1-масштаб, кратен степени двойки).</summary>
    private const int GrainSize = 64;

    /// <summary>Нижняя граница яркости зерна: темнее палитру не делаем заметно (≈3.5% в среднем).</summary>
    private const float GrainFloor = 0.93f;

    /// <summary>Верхняя граница яркости зерна (нейтральный белый — палитра сохраняется).</summary>
    private const float GrainCeiling = 1.0f;

    /// <summary>Соль процедурного зерна: фиксирована, чтобы картинка была одинаковой на всех запусках.</summary>
    private const uint GrainSalt = 0x5EED1A7u;

    /// <summary>Доля «шума» в зерне (остальное — вертикальные штрихи шлифовки).</summary>
    private const float GrainNoiseWeight = 0.6f;

    /// <summary>Прозрачность стекла по умолчанию, если в тинте не задана альфа.</summary>
    private const float DefaultGlassAlpha = 0.55f;

    /// <summary>Ключ метаданных: материалу нужно умножать альбедо на вершинный цвет.</summary>
    public const string VertexColorMeta = "hub_material_vertex_color";

    /// <summary>Ключ метаданных: шейдерный материал — билборд-свечение.</summary>
    public const string BillboardMeta = "hub_material_billboard";

    /// <summary>Базовая шероховатость: хаб не бликует (LowSpec/Compatibility).</summary>
    private const float BaseRoughness = 1.0f;

    /// <summary>Слабая спекулярка вместо честного блика: дёшево и без отражений.</summary>
    private const float BaseMetallicSpecular = 0.05f;

    private readonly Dictionary<string, Material> _cache = new();
    private Texture2D? _grainTexture;

    /// <summary>Создаёт тему материалов хаба.</summary>
    /// <param name="lowSpec">
    /// Щадящий профиль: второй слой стен вырождается в один (минус сэмпл текстуры).
    /// </param>
    public HubMaterialTheme(bool lowSpec)
    {
        LowSpec = lowSpec;
    }

    /// <summary>Тема для текущего профиля платформы (<c>PlatformProfile.LowSpec</c>).</summary>
    /// <returns>Готовая тема; живёт столько же, сколько вид хаба.</returns>
    public static HubMaterialTheme CreateForPlatform() => new(PlatformProfile.LowSpec);

    /// <summary>Щадящий профиль, с которым собрана тема.</summary>
    public bool LowSpec { get; }

    /// <summary>Процедурная текстура зерна поверхностей (создаётся один раз на тему).</summary>
    public Texture2D Grain
    {
        get
        {
            _grainTexture ??= BuildGrainTexture();
            return _grainTexture;
        }
    }

    /// <summary>Материал «сплошной» поверхности: неон, стекло, пол/стены, переборка.</summary>
    /// <param name="kind">Элемент хаба из карты пресетов.</param>
    /// <param name="tint">Цвет/тинт элемента (палитра хаба не меняется).</param>
    /// <returns>Кэшированный материал пресета.</returns>
    public Material Surface(HubSurfaceKind kind, Color tint)
        => Cached(kind, tint, texture: null, vertexColor: false, billboard: false);

    /// <summary>Материал поверхности, красящейся вершинными цветами (плитка пола).</summary>
    /// <param name="kind">Элемент хаба из карты пресетов.</param>
    /// <returns>Кэшированный материал пресета с включённым вершинным альбедо.</returns>
    public Material VertexColorSurface(HubSurfaceKind kind)
        => Cached(kind, Colors.White, texture: null, vertexColor: true, billboard: false);

    /// <summary>Материал экрана с текстурой (CRT-контент из <see cref="SubViewport"/>).</summary>
    /// <param name="kind">Элемент хаба из карты пресетов.</param>
    /// <param name="texture">Текстура экрана.</param>
    /// <param name="tint">Тинт (по умолчанию белый — цвета экрана не искажаются).</param>
    /// <returns>Кэшированный материал пресета.</returns>
    public Material Screen(HubSurfaceKind kind, Texture2D texture, Color? tint = null)
        => Cached(kind, tint ?? Colors.White, texture, vertexColor: false, billboard: false);

    /// <summary>Аддитивный материал свечения/голограммы (Add) поверх готовой текстуры-глоу.</summary>
    /// <param name="texture">Текстура ореола (процедурная, из <c>MakeGlowTexture</c>).</param>
    /// <param name="tint">Тинт свечения.</param>
    /// <param name="billboard">Разворачивать меш к камере (как у прежних глоу-билбордов).</param>
    /// <returns>Кэшированный материал пресета Add.</returns>
    public Material Glow(Texture2D texture, Color tint, bool billboard = true)
        => Cached(HubSurfaceKind.Hologram, tint, texture, vertexColor: false, billboard);

    /// <summary>Прячет невидимый якорь: пресет Invisible не рисуется и не отбрасывает тень.</summary>
    /// <param name="mesh">Меш-якорь (например, запасная планета за окном до готовности шейдера).</param>
    public void ApplyInvisible(MeshInstance3D mesh)
    {
        HubSurfaceRecipe recipe = HubMaterialThemeMap.For(HubSurfaceKind.InvisibleAnchor, LowSpec);
        // Invisible в Serious-семантике — «не рисуется вовсе»: дешевле скрыть узел, чем гонять
        // discard-материал и платить за него draw call.
        mesh.Visible = recipe.IsDrawn;
        mesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
    }

    private Material Cached(
        HubSurfaceKind kind,
        Color tint,
        Texture2D? texture,
        bool vertexColor,
        bool billboard)
    {
        string key = string.Create(
            CultureInfo.InvariantCulture,
            $"{kind}|{tint.ToHtml(true)}|{texture?.GetInstanceId() ?? 0}|{(vertexColor ? 1 : 0)}|{(billboard ? 1 : 0)}");
        if (_cache.TryGetValue(key, out Material? cached))
        {
            return cached;
        }

        HubSurfaceRecipe recipe = HubMaterialThemeMap.For(kind, LowSpec);
        Material material = TryBuildShader(recipe, tint, texture, vertexColor, billboard)
            ?? BuildStandard(recipe, tint, texture, vertexColor, billboard);
        _cache[key] = material;
        return material;
    }

    /// <summary>
    /// Собирает материал общим шейдером пресета, если он есть в проекте; иначе <see langword="null"/>
    /// и вызывающий код падает в <see cref="StandardMaterial3D"/>-эквивалент.
    /// </summary>
    private Material? TryBuildShader(
        HubSurfaceRecipe recipe,
        Color tint,
        Texture2D? texture,
        bool vertexColor,
        bool billboard)
    {
        if (recipe.Preset == HubSurfacePreset.Invisible)
        {
            return null;
        }

        Texture2D? baseTexture = recipe.UsesBaseTexture ? texture ?? Grain : null;
        if (recipe.UsesBaseTexture && baseTexture is null)
        {
            return null;
        }

        string path = MaterialPresets.ShaderDirectory + recipe.ShaderFileName;
        if (!ResourceLoader.Exists(path))
        {
            return null;
        }

        ShaderMaterial material = MaterialPresets.LoadShaderMaterial(recipe.ShaderName);
        if (material.Shader is null)
        {
            return null;
        }

        if (baseTexture is not null)
        {
            SetUniform(material, MaterialPresets.BaseTextureParam, baseTexture);
        }

        SetUniform(material, MaterialPresets.BaseColorParam, tint);
        SetUniform(material, MaterialPresets.EmissionColorParam, tint);

        if (recipe.Preset == HubSurfacePreset.MultiLayer)
        {
            // Слой красится тем же тинтом, а его силу задаёт альфа: белый непрозрачный слой
            // заменял базу целиком, и крашеные стены становились бело-серыми.
            float layerStrength = HubMaterialThemeMap.LayerStrength(recipe);
            SetUniform(
                material,
                MaterialPresets.DetailColorParam,
                new Color(tint.R, tint.G, tint.B, layerStrength));
            SetTilingUniform(material, MaterialPresets.DetailTilingParam, recipe.DetailTiling);
            if (layerStrength > 0.0f)
            {
                SetUniform(material, MaterialPresets.DetailTextureParam, Grain);
            }
        }

        SetTilingUniform(material, MaterialPresets.BaseTilingParam, recipe.BaseTiling);
        MaterialPresets.SetFullBright(material, recipe.FullBright);
        MaterialPresets.SetDoubleSided(material, recipe.DoubleSided);
        MaterialPresets.SetOverbright(material, HubMaterialThemeMap.ClampOverbright(recipe.Overbright));
        if (vertexColor)
        {
            // Шейдер обязан умножить ALBEDO на COLOR, чтобы плитка пола осталась цветной.
            SetUniform(material, MaterialPresets.UseVertexColorParam, true);
            material.SetMeta(VertexColorMeta, true);
        }

        if (billboard)
        {
            material.SetMeta(BillboardMeta, true);
        }

        return material;
    }

    /// <summary>Собирает эквивалент пресета на <see cref="StandardMaterial3D"/> (fallback без шейдера).</summary>
    private Material BuildStandard(
        HubSurfaceRecipe recipe,
        Color tint,
        Texture2D? texture,
        bool vertexColor,
        bool billboard)
    {
        var material = new StandardMaterial3D
        {
            Roughness = BaseRoughness,
            Metallic = 0.0f,
            MetallicSpecular = recipe.UsesReflection ? 0.5f : BaseMetallicSpecular,
            CullMode = recipe.DoubleSided
                ? BaseMaterial3D.CullModeEnum.Disabled
                : BaseMaterial3D.CullModeEnum.Back,
            VertexColorUseAsAlbedo = vertexColor,
            TextureFilter = recipe.Kind == HubSurfaceKind.CrtScreen
                ? BaseMaterial3D.TextureFilterEnum.Nearest
                : BaseMaterial3D.TextureFilterEnum.LinearWithMipmaps,
        };

        switch (recipe.Preset)
        {
            case HubSurfacePreset.Color:
                material.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
                material.AlbedoColor = tint;
                if (texture is not null)
                {
                    material.AlbedoTexture = texture;
                }

                break;

            case HubSurfacePreset.Add:
                material.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
                material.AlbedoColor = tint;
                material.AlbedoTexture = texture;
                material.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
                material.BlendMode = BaseMaterial3D.BlendModeEnum.Add;
                material.DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled;
                material.BillboardMode = billboard
                    ? BaseMaterial3D.BillboardModeEnum.Enabled
                    : BaseMaterial3D.BillboardModeEnum.Disabled;
                material.BillboardKeepScale = true;
                break;

            case HubSurfacePreset.Translucent:
                material.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
                material.AlbedoColor = WithGlassAlpha(tint);
                material.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
                material.BlendMode = BaseMaterial3D.BlendModeEnum.Mix;
                material.DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.OpaqueOnly;
                break;

            case HubSurfacePreset.Detail:
            case HubSurfacePreset.MultiLayer:
                material.ShadingMode = BaseMaterial3D.ShadingModeEnum.PerPixel;
                material.AlbedoColor = tint;
                material.AlbedoTexture = Grain;
                material.Uv1Scale = new Vector3(recipe.BaseTiling, recipe.BaseTiling, 1.0f);
                break;

            case HubSurfacePreset.Invisible:
                material.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
                material.AlbedoColor = new Color(0.0f, 0.0f, 0.0f, 0.0f);
                material.DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled;
                break;

            default:
                // Base: обычный лит-материал, а с текстурой и FullBright — контент CRT
                // (встроенный материал без текстуры нарисовал бы белый прямоугольник).
                material.ShadingMode = recipe.FullBright
                    ? BaseMaterial3D.ShadingModeEnum.Unshaded
                    : BaseMaterial3D.ShadingModeEnum.PerPixel;
                material.AlbedoColor = tint;
                if (recipe.UsesBaseTexture && texture is not null)
                {
                    material.AlbedoTexture = texture;
                }

                break;
        }

        MaterialPresets.SetOverbright(material, HubMaterialThemeMap.ClampOverbright(recipe.Overbright));
        return material;
    }

    /// <summary>Стекло: если в палитре пришёл непрозрачный цвет, даём ему студийную полупрозрачность.</summary>
    private static Color WithGlassAlpha(Color tint)
        => tint.A >= 0.99f ? new Color(tint.R, tint.G, tint.B, DefaultGlassAlpha) : tint;

    /// <summary>Ставит uniform, только если шейдер его действительно объявляет (иначе — тихо пропускаем).</summary>
    private static void SetUniform(ShaderMaterial material, string name, Variant value)
    {
        if (!TryGetUniformType(material, name, out _))
        {
            return;
        }

        material.SetShaderParameter(name, value);
    }

    /// <summary>Ставит тайлинг: шейдер может объявить его как <c>float</c> или как <c>vec2</c>.</summary>
    private static void SetTilingUniform(ShaderMaterial material, string name, float tiling)
    {
        if (!TryGetUniformType(material, name, out Variant.Type type))
        {
            return;
        }

        bool isVector = type == Variant.Type.Vector2;
        material.SetShaderParameter(name, isVector ? new Vector2(tiling, tiling) : tiling);
    }

    /// <summary>Ищет тип uniform'а в шейдере; отсутствующий uniform — не ошибка, а «шейдер другой ревизии».</summary>
    private static bool TryGetUniformType(ShaderMaterial material, string name, out Variant.Type type)
    {
        type = Variant.Type.Nil;
        if (material.Shader is null)
        {
            return false;
        }

        Godot.Collections.Array uniforms = material.Shader.GetShaderUniformList();
        for (int i = 0; i < uniforms.Count; i++)
        {
            Godot.Collections.Dictionary uniform = uniforms[i].AsGodotDictionary();
            if (uniform["name"].AsString() != name)
            {
                continue;
            }

            type = (Variant.Type)uniform["type"].AsInt64();
            return true;
        }

        return false;
    }

    /// <summary>
    /// Процедурное зерно поверхностей: шлифовка + шум. Целочисленный хеш с фиксированной солью —
    /// результат одинаков на всех запусках и машинах (без генератора случайных чисел).
    /// </summary>
    private static ImageTexture BuildGrainTexture()
    {
        var image = Image.CreateEmpty(GrainSize, GrainSize, false, Image.Format.Rgb8);
        for (int y = 0; y < GrainSize; y++)
        {
            for (int x = 0; x < GrainSize; x++)
            {
                float noise = Hash01(x, y, GrainSalt);
                float brush = Hash01(x, 0, GrainSalt ^ 0x9E37u);
                float value = GrainFloor + ((GrainCeiling - GrainFloor)
                    * ((noise * GrainNoiseWeight) + (brush * (1.0f - GrainNoiseWeight))));
                image.SetPixel(x, y, new Color(value, value, value));
            }
        }

        // Мип-уровни: зерно тайлится по стенам и полу, без них на дистанции появляется «шум».
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    /// <summary>Детерминированный хеш 0…1 (тот же приём, что у процедурной плитки хаба).</summary>
    private static float Hash01(int x, int y, uint salt)
    {
        unchecked
        {
            uint h = ((uint)x * 374761393u) + ((uint)y * 668265263u) + (salt * 1274126177u);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFF) / 65535.0f;
        }
    }
}