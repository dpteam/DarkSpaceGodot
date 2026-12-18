using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using DarkSpace.Core.Rendering.ShaderPresets;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Юнит-тесты ядра каталога шейдерных пресетов: состав 18 пресетов, согласованность флагов,
/// диапазоны слотов, валидация и терпимый JSON-обмен (схема 1).
/// </summary>
public sealed class ShaderPresetCatalogTests
{
    private static readonly ShaderPresetId[] DoubleSidedIds =
    {
        ShaderPresetId.BaseDoubleSided,
        ShaderPresetId.BaseTransparentDoubleSided,
        ShaderPresetId.AddDoubleSided,
        ShaderPresetId.ReflectionDoubleSided,
        ShaderPresetId.ReflectionAndSpecularDoubleSided,
        ShaderPresetId.SpecularDoubleSided,
    };

    private static readonly ShaderPresetId[] StandardIds =
    {
        ShaderPresetId.Base,
        ShaderPresetId.BaseTransparent,
        ShaderPresetId.BaseDoubleSided,
        ShaderPresetId.BaseTransparentDoubleSided,
        ShaderPresetId.Color,
        ShaderPresetId.Translucent,
    };

    private static readonly ShaderPresetId[] ShaderIds =
    {
        ShaderPresetId.Add,
        ShaderPresetId.AddDoubleSided,
        ShaderPresetId.Detail,
        ShaderPresetId.MultiLayer,
        ShaderPresetId.Reflection,
        ShaderPresetId.ReflectionDoubleSided,
        ShaderPresetId.ReflectionAndSpecular,
        ShaderPresetId.ReflectionAndSpecularDoubleSided,
        ShaderPresetId.Specular,
        ShaderPresetId.SpecularDoubleSided,
        ShaderPresetId.LavaDisplace,
    };

    [Fact]
    public void All_ContainsEighteenPresetsInEnumOrder()
    {
        IReadOnlyList<ShaderPresetDefinition> all = ShaderPresetCatalog.All;

        Assert.Equal(18, all.Count);
        Assert.Equal(Enum.GetValues<ShaderPresetId>().Length, all.Count);

        for (int index = 0; index < all.Count; index++)
        {
            Assert.Equal((ShaderPresetId)index, all[index].Id);
            Assert.Same(all[index], ShaderPresetCatalog.ById((ShaderPresetId)index));
        }
    }

    [Fact]
    public void All_HasUniqueIdsKeysAndRussianDisplayNames()
    {
        var ids = new HashSet<ShaderPresetId>();
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (ShaderPresetDefinition preset in ShaderPresetCatalog.All)
        {
            Assert.True(ids.Add(preset.Id), $"дубликат id: {preset.Id}");
            Assert.True(keys.Add(preset.Key), $"дубликат ключа: {preset.Key}");
            Assert.True(names.Add(preset.DisplayName), $"дубликат названия: {preset.DisplayName}");
            Assert.False(string.IsNullOrWhiteSpace(preset.DisplayName));
            Assert.False(string.IsNullOrWhiteSpace(preset.Description));
            Assert.Contains(preset.DisplayName, symbol => symbol >= 'А' && symbol <= 'я');
            Assert.True(preset.DisplayName.Length <= ShaderPresetCatalog.MaxTextLength);
            Assert.True(preset.Description.Length <= ShaderPresetCatalog.MaxTextLength);
            Assert.InRange(preset.Overbright, ShaderPresetLimits.OverbrightMin, ShaderPresetLimits.OverbrightMax);
        }
    }

    [Fact]
    public void Backend_MatchesPresetFamily()
    {
        foreach (ShaderPresetId id in StandardIds)
        {
            ShaderPresetDefinition preset = ShaderPresetCatalog.ById(id);
            Assert.Equal(ShaderPresetBackend.Standard, preset.Backend);
            Assert.Null(preset.ShaderFile);
        }

        foreach (ShaderPresetId id in ShaderIds)
        {
            ShaderPresetDefinition preset = ShaderPresetCatalog.ById(id);
            Assert.Equal(ShaderPresetBackend.Shader, preset.Backend);
            Assert.False(string.IsNullOrWhiteSpace(preset.ShaderFile));
            Assert.DoesNotContain('.', preset.ShaderFile!);
            Assert.NotEmpty(preset.TextureSlots);
        }

        ShaderPresetDefinition invisible = ShaderPresetCatalog.ById(ShaderPresetId.Invisible);
        Assert.Equal(ShaderPresetBackend.None, invisible.Backend);
        Assert.Equal(ShaderAlphaMode.None, invisible.AlphaMode);
        Assert.False(invisible.IsRenderable);
        Assert.Null(invisible.ShaderFile);
        Assert.Empty(invisible.TextureSlots);
        Assert.Empty(invisible.ColorSlots);
        Assert.Empty(invisible.FloatSlots);
    }

    [Fact]
    public void DoubleSidedPresets_DisableCulling_AndOthersCullBack()
    {
        foreach (ShaderPresetDefinition preset in ShaderPresetCatalog.All)
        {
            bool expected = DoubleSidedIds.Contains(preset.Id);
            Assert.Equal(expected, preset.DoubleSided);
            Assert.Equal(expected ? ShaderCullMode.None : ShaderCullMode.Back, preset.Cull);
        }
    }

    [Fact]
    public void AlphaModes_FollowSeriousSemantics()
    {
        Assert.Equal(ShaderAlphaMode.BlendAdd, ShaderPresetCatalog.ById(ShaderPresetId.Add).AlphaMode);
        Assert.Equal(ShaderAlphaMode.BlendAdd, ShaderPresetCatalog.ById(ShaderPresetId.AddDoubleSided).AlphaMode);
        Assert.Equal(ShaderAlphaMode.BlendAlpha, ShaderPresetCatalog.ById(ShaderPresetId.Translucent).AlphaMode);
        Assert.Equal(
            ShaderAlphaMode.BlendAlpha,
            ShaderPresetCatalog.ById(ShaderPresetId.BaseTransparentDoubleSided).AlphaMode);
        Assert.Equal(ShaderAlphaMode.AlphaScissor, ShaderPresetCatalog.ById(ShaderPresetId.Base).AlphaMode);
        Assert.Equal(ShaderAlphaMode.Opaque, ShaderPresetCatalog.ById(ShaderPresetId.Color).AlphaMode);
        Assert.Equal(ShaderAlphaMode.Opaque, ShaderPresetCatalog.ById(ShaderPresetId.Detail).AlphaMode);

        foreach (ShaderPresetDefinition preset in ShaderPresetCatalog.All)
        {
            if (preset.AlphaMode == ShaderAlphaMode.None)
            {
                Assert.False(preset.DepthWrite);
                continue;
            }

            bool transparent = preset.AlphaMode is ShaderAlphaMode.BlendAdd or ShaderAlphaMode.BlendAlpha;
            Assert.Equal(!transparent, preset.DepthWrite);
        }
    }

    [Fact]
    public void UnshadedPresets_UseFullBright()
    {
        Assert.True(ShaderPresetCatalog.ById(ShaderPresetId.Add).FullBright);
        Assert.True(ShaderPresetCatalog.ById(ShaderPresetId.AddDoubleSided).FullBright);
        Assert.True(ShaderPresetCatalog.ById(ShaderPresetId.Color).FullBright);
        Assert.False(ShaderPresetCatalog.ById(ShaderPresetId.Base).FullBright);
        Assert.False(ShaderPresetCatalog.ById(ShaderPresetId.LavaDisplace).FullBright);
    }

    [Fact]
    public void TilingSlots_RespectGlobalRange()
    {
        int tilingSlots = 0;
        foreach (ShaderPresetDefinition preset in ShaderPresetCatalog.All)
        {
            foreach (ShaderFloatSlot slot in preset.FloatSlots)
            {
                if (!ShaderPresetUniforms.TilingNames.Contains(slot.Name))
                {
                    continue;
                }

                tilingSlots++;
                Assert.True(slot.Min >= ShaderPresetLimits.TilingMin, $"{preset.Key}.{slot.Name}: min");
                Assert.True(slot.Max <= ShaderPresetLimits.TilingMax, $"{preset.Key}.{slot.Name}: max");
                Assert.InRange(slot.Default, slot.Min, slot.Max);
            }
        }

        Assert.True(tilingSlots >= 3, "ожидались тайлинг-слоты у Detail и MultiLayer");
    }

    [Fact]
    public void LavaDisplace_HasBoundedDisplacementSlots()
    {
        ShaderPresetDefinition lava = ShaderPresetCatalog.ById(ShaderPresetId.LavaDisplace);

        ShaderFloatSlot amplitude = Assert.IsType<ShaderFloatSlot>(
            lava.FindFloatSlot(ShaderPresetUniforms.Amplitude));
        Assert.Equal(ShaderPresetLimits.AmplitudeMin, amplitude.Min);
        Assert.Equal(ShaderPresetLimits.AmplitudeMax, amplitude.Max);
        Assert.Equal(0.75f, ShaderPresetLimits.AmplitudeMax);
        Assert.InRange(amplitude.Default, 0f, 0.75f);

        Assert.NotNull(lava.FindFloatSlot(ShaderPresetUniforms.Ripples));
        Assert.NotNull(lava.FindFloatSlot(ShaderPresetUniforms.Frequency));

        // Время анимируется uniform'ом time_seconds, а не полноценным слотом с диапазоном.
        foreach (ShaderPresetDefinition preset in ShaderPresetCatalog.All)
        {
            Assert.Null(preset.FindFloatSlot(ShaderPresetUniforms.TimeSeconds));
        }
    }

    [Fact]
    public void SlotNames_AreKnownUniformsWithoutDuplicates()
    {
        foreach (ShaderPresetDefinition preset in ShaderPresetCatalog.All)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (ShaderTextureSlot slot in preset.TextureSlots)
            {
                Assert.True(names.Add(slot.Name), $"{preset.Key}: дубликат {slot.Name}");
                Assert.Contains(slot.Name, ShaderPresetUniforms.TextureNames);
                Assert.False(string.IsNullOrWhiteSpace(slot.Description));
            }

            foreach (ShaderColorSlot slot in preset.ColorSlots)
            {
                Assert.True(names.Add(slot.Name), $"{preset.Key}: дубликат {slot.Name}");
                Assert.Contains(slot.Name, ShaderPresetUniforms.ColorNames);
                Assert.True(slot.IsInRange(), $"{preset.Key}.{slot.Name}: цвет вне диапазона");
            }

            foreach (ShaderFloatSlot slot in preset.FloatSlots)
            {
                Assert.True(names.Add(slot.Name), $"{preset.Key}: дубликат {slot.Name}");
                Assert.Contains(slot.Name, ShaderPresetUniforms.FloatNames);
                Assert.True(slot.IsInRange(), $"{preset.Key}.{slot.Name}: диапазон недопустим");
            }

            if (preset.TextureSlots.Count > 0)
            {
                Assert.Contains(ShaderPresetUniforms.BaseTexture, preset.RequiredTextureNames());
            }
        }
    }

    [Fact]
    public void Validate_CompleteCatalog_IsClean()
    {
        ShaderPresetValidationResult result = ShaderPresetCatalog.Validate();
        Assert.True(result.IsValid, result.ToString());
        Assert.Empty(result.Issues);

        ShaderPresetValidationResult complete = ShaderPresetCatalog.ValidateComplete();
        Assert.True(complete.IsValid, complete.ToString());
    }

    [Fact]
    public void ById_UnknownValue_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ShaderPresetCatalog.ById((ShaderPresetId)999));
    }

    [Fact]
    public void Find_AcceptsKeysEnumNamesAndDisplayNames()
    {
        Assert.Equal(ShaderPresetId.MultiLayer, ShaderPresetCatalog.Find("multiLayer")?.Id);
        Assert.Equal(ShaderPresetId.MultiLayer, ShaderPresetCatalog.Find("multi_layer")?.Id);
        Assert.Equal(ShaderPresetId.MultiLayer, ShaderPresetCatalog.Find("  MULTILAYER  ")?.Id);
        Assert.Equal(
            ShaderPresetId.ReflectionAndSpecularDoubleSided,
            ShaderPresetCatalog.Find("ReflectionAndSpecularDoubleSided")?.Id);
        Assert.Equal(ShaderPresetId.LavaDisplace, ShaderPresetCatalog.Find("Лава (смещение)")?.Id);
        Assert.Null(ShaderPresetCatalog.Find("unobtainium"));
        Assert.Null(ShaderPresetCatalog.Find(null));
        Assert.Null(ShaderPresetCatalog.Find("   "));
    }

    [Theory]
    [InlineData(ShaderPresetId.Base)]
    [InlineData(ShaderPresetId.BaseTransparent)]
    [InlineData(ShaderPresetId.BaseDoubleSided)]
    [InlineData(ShaderPresetId.BaseTransparentDoubleSided)]
    [InlineData(ShaderPresetId.Add)]
    [InlineData(ShaderPresetId.AddDoubleSided)]
    [InlineData(ShaderPresetId.Color)]
    [InlineData(ShaderPresetId.Invisible)]
    [InlineData(ShaderPresetId.Translucent)]
    [InlineData(ShaderPresetId.Detail)]
    [InlineData(ShaderPresetId.MultiLayer)]
    [InlineData(ShaderPresetId.Reflection)]
    [InlineData(ShaderPresetId.ReflectionDoubleSided)]
    [InlineData(ShaderPresetId.ReflectionAndSpecular)]
    [InlineData(ShaderPresetId.ReflectionAndSpecularDoubleSided)]
    [InlineData(ShaderPresetId.Specular)]
    [InlineData(ShaderPresetId.SpecularDoubleSided)]
    [InlineData(ShaderPresetId.LavaDisplace)]
    public void EveryPreset_IsValidOnItsOwn(ShaderPresetId id)
    {
        ShaderPresetDefinition preset = ShaderPresetCatalog.ById(id);
        ShaderPresetValidationResult result = ShaderPresetCatalog.Validate(new[] { preset });
        Assert.True(result.IsValid, result.ToString());
        Assert.Equal(preset, ShaderPresetCatalog.Find(preset.Key));
    }

    [Fact]
    public void Validate_DetectsDuplicateIdAndKey()
    {
        ShaderPresetDefinition original = ShaderPresetCatalog.ById(ShaderPresetId.Base);
        ShaderPresetDefinition duplicate = ShaderPresetCatalog.ById(ShaderPresetId.Color) with
        {
            Id = ShaderPresetId.Base,
            Key = "colorCopy",
            DisplayName = "Копия цвета",
        };

        ShaderPresetValidationResult result = ShaderPresetCatalog.Validate(new[] { original, duplicate });

        Assert.False(result.IsValid);
        Assert.Contains(result.Issues, issue => issue.Message.Contains("дубликат идентификатора", StringComparison.Ordinal));
    }

    [Fact]
    public void Validate_DetectsBrokenShaderFileAndSlots()
    {
        ShaderPresetDefinition add = ShaderPresetCatalog.ById(ShaderPresetId.Add);
        AssertInvalid(add with { ShaderFile = null }, "файл шейдера");
        AssertInvalid(add with { ShaderFile = "Add Shader" }, "snake_case");
        AssertInvalid(
            add with { TextureSlots = new[] { new ShaderTextureSlot("emission_color", true, "не текстура") } },
            "неизвестный текстурный uniform");
        AssertInvalid(
            add with { TextureSlots = Array.Empty<ShaderTextureSlot>() },
            "текстурный слот");

        ShaderPresetDefinition detail = ShaderPresetCatalog.ById(ShaderPresetId.Detail);
        AssertInvalid(
            detail with { TextureSlots = new[] { detail.TextureSlots[1] } },
            "base_texture");
    }

    [Fact]
    public void Validate_DetectsRangeViolations()
    {
        ShaderPresetDefinition lava = ShaderPresetCatalog.ById(ShaderPresetId.LavaDisplace);
        AssertInvalid(
            lava with { FloatSlots = new[] { new ShaderFloatSlot("amplitude", 0f, 2f, 0.5f, "вне 0…0.75") } },
            "недопустим");

        ShaderPresetDefinition detail = ShaderPresetCatalog.ById(ShaderPresetId.Detail);
        AssertInvalid(
            detail with { FloatSlots = new[] { new ShaderFloatSlot("detail_tiling", 0.001f, 100f, 2f, "вне 0.01…64") } },
            "недопустим");

        AssertInvalid(lava with { Overbright = 3f }, "overbright");
    }

    [Fact]
    public void Validate_DetectsInconsistentRenderState()
    {
        ShaderPresetDefinition transparent = ShaderPresetCatalog.ById(ShaderPresetId.Translucent);
        AssertInvalid(transparent with { DepthWrite = true }, "глубин");

        ShaderPresetDefinition basePreset = ShaderPresetCatalog.ById(ShaderPresetId.Base);
        AssertInvalid(basePreset with { DoubleSided = true }, "doubleSided");

        ShaderPresetDefinition add = ShaderPresetCatalog.ById(ShaderPresetId.Add);
        AssertInvalid(add with { Cull = ShaderCullMode.Back, DoubleSided = true }, "doubleSided");

        AssertInvalid(basePreset with { Description = " " }, "описание");
    }

    [Fact]
    public void Export_WritesSchemaOneCamelCaseWithoutShaderFileForStandard()
    {
        string json = ShaderPresetCatalog.ExportJson();

        Assert.Equal(json, ShaderPresetCatalog.ExportJson());
        Assert.Contains("\"schema\": 1", json, StringComparison.Ordinal);
        Assert.Contains("\"doubleSided\":", json, StringComparison.Ordinal);
        Assert.Contains("\"alphaMode\":", json, StringComparison.Ordinal);
        Assert.Contains("\"shaderFile\":", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"DoubleSided\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"Schema\"", json, StringComparison.Ordinal);
        Assert.Contains("Базовый", json, StringComparison.Ordinal);

        using JsonDocument document = JsonDocument.Parse(json);
        Assert.Equal(1, document.RootElement.GetProperty("schema").GetInt32());
        JsonElement presets = document.RootElement.GetProperty("presets");
        Assert.Equal(18, presets.GetArrayLength());

        foreach (JsonElement preset in presets.EnumerateArray())
        {
            bool standard = preset.GetProperty("backend").GetString() == "standard";
            bool shader = preset.GetProperty("backend").GetString() == "shader";
            Assert.Equal(shader, preset.TryGetProperty("shaderFile", out _));
            Assert.False(standard && preset.TryGetProperty("shaderFile", out _));
        }
    }

    [Fact]
    public void Json_RoundTrip_RestoresCatalog()
    {
        string exported = ShaderPresetCatalog.ExportJson();
        ShaderPresetImportResult result = ShaderPresetCatalog.ImportJson(exported);

        Assert.True(result.Succeeded);
        Assert.Equal(1, result.Schema);
        Assert.Equal(18, result.Presets.Count);
        Assert.Equal(exported, ShaderPresetCatalog.ExportJson(result.Presets));

        for (int index = 0; index < result.Presets.Count; index++)
        {
            AssertSameDefinition(ShaderPresetCatalog.All[index], result.Presets[index]);
        }
    }

    [Fact]
    public void Json_LegacyArrayWithoutSchema_IsMigrated()
    {
        const string json = """
            [
              {
                "Id": "lavaDisplace",
                "Name": "Лава из тулзы",
                "Description": "старый формат без схемы",
                "Amplitude": 9,
                "floats": [
                  { "Name": "amplitude", "Min": 0, "Max": "0.75", "Default": "0.5", "Description": "смещение" }
                ]
              }
            ]
            """;

        ShaderPresetImportResult result = ShaderPresetCatalog.ImportJson(json);

        Assert.True(result.Succeeded);
        Assert.Single(result.Presets);
        Assert.Contains(result.Warnings, warning => warning.Contains("без схемы", StringComparison.Ordinal));

        ShaderPresetDefinition lava = result.Presets[0];
        Assert.Equal(ShaderPresetId.LavaDisplace, lava.Id);
        Assert.Equal("Лава из тулзы", lava.DisplayName);
        ShaderFloatSlot amplitude = Assert.IsType<ShaderFloatSlot>(lava.FindFloatSlot("amplitude"));
        Assert.Equal(0.5f, amplitude.Default);
        Assert.Equal(0.75f, amplitude.Max);
    }

    [Fact]
    public void Json_UnknownFieldsAndUnknownPresets_AreTolerated()
    {
        const string json = """
            {
              "schema": 1,
              "generator": "qa-tool",
              "presets": [
                { "id": "base", "quantumFlux": 42 },
                { "id": "unobtainium" }
              ]
            }
            """;

        ShaderPresetImportResult result = ShaderPresetCatalog.ImportJson(json);

        Assert.True(result.Succeeded);
        Assert.Single(result.Presets);
        Assert.Equal(ShaderPresetId.Base, result.Presets[0].Id);
        Assert.Contains(result.Warnings, warning => warning.Contains("Неизвестный пресет", StringComparison.Ordinal));
    }

    [Fact]
    public void Json_OutOfRangeAndBadTypes_AreClampedWithWarnings()
    {
        const string json = """
            {
              "schema": "1",
              "presets": [
                {
                  "id": "lavaDisplace",
                  "overbright": 5,
                  "backend": "quantum",
                  "alphaMode": "unknown",
                  "floats": [
                    { "name": "amplitude", "min": 0, "max": 2, "default": 1.5, "description": "x" },
                    { "name": "detail_tiling", "min": 0.001, "max": 128, "default": 4, "description": "x" }
                  ]
                }
              ]
            }
            """;

        ShaderPresetImportResult result = ShaderPresetCatalog.ImportJson(json);

        Assert.True(result.Succeeded);
        ShaderPresetDefinition lava = Assert.Single(result.Presets);
        Assert.Equal(ShaderPresetLimits.OverbrightMax, lava.Overbright);
        Assert.Equal(ShaderPresetBackend.Shader, lava.Backend);
        Assert.Equal(ShaderAlphaMode.Opaque, lava.AlphaMode);

        ShaderFloatSlot amplitude = Assert.IsType<ShaderFloatSlot>(lava.FindFloatSlot("amplitude"));
        Assert.Equal(ShaderPresetLimits.AmplitudeMax, amplitude.Max);
        Assert.Equal(ShaderPresetLimits.AmplitudeMax, amplitude.Default);

        ShaderFloatSlot tiling = Assert.IsType<ShaderFloatSlot>(lava.FindFloatSlot("detail_tiling"));
        Assert.True(tiling.Min >= ShaderPresetLimits.TilingMin);
        Assert.Equal(ShaderPresetLimits.TilingMax, tiling.Max);

        Assert.Contains(result.Warnings, warning => warning.Contains("overbright", StringComparison.Ordinal));
        Assert.Contains(result.Warnings, warning => warning.Contains("backend", StringComparison.Ordinal));
        Assert.Contains(result.Warnings, warning => warning.Contains("исправлен", StringComparison.Ordinal));
        Assert.True(ShaderPresetCatalog.Validate(result.Presets).IsValid);
    }

    [Fact]
    public void Json_BrokenInput_ReturnsEmptyResult()
    {
        foreach (string? input in new[] { null, "", "   ", "{", "42" })
        {
            ShaderPresetImportResult result = ShaderPresetCatalog.ImportJson(input);
            Assert.False(result.Succeeded);
            Assert.Empty(result.Presets);
            Assert.NotEmpty(result.Warnings);
        }

        Assert.False(ShaderPresetCatalog.TryImportJson("]", out ShaderPresetImportResult parsed));
        Assert.Empty(parsed.Presets);
    }

    [Fact]
    public void Json_PartialPreset_KeepsCatalogDefaults()
    {
        const string json = """
            {
              "schema": 1,
              "presets": [ { "id": "specular", "name": "Свой блик" } ]
            }
            """;

        ShaderPresetImportResult result = ShaderPresetCatalog.ImportJson(json);

        Assert.True(result.Succeeded);
        ShaderPresetDefinition imported = Assert.Single(result.Presets);
        ShaderPresetDefinition builtin = ShaderPresetCatalog.ById(ShaderPresetId.Specular);

        Assert.Equal("Свой блик", imported.DisplayName);
        Assert.Equal(builtin.Description, imported.Description);
        Assert.Equal(builtin.ShaderFile, imported.ShaderFile);
        Assert.Equal(builtin.TextureSlots.Count, imported.TextureSlots.Count);
        Assert.Equal(builtin.ColorSlots.Count, imported.ColorSlots.Count);
        Assert.Equal(builtin.DoubleSided, imported.DoubleSided);
    }

    [Fact]
    public void Json_DuplicatePresetsInDocument_KeepFirst()
    {
        const string json = """
            {
              "schema": 1,
              "presets": [
                { "id": "color", "name": "Первый" },
                { "id": "color", "name": "Второй" }
              ]
            }
            """;

        ShaderPresetImportResult result = ShaderPresetCatalog.ImportJson(json);

        Assert.True(result.Succeeded);
        ShaderPresetDefinition imported = Assert.Single(result.Presets);
        Assert.Equal("Первый", imported.DisplayName);
        Assert.Contains(result.Warnings, warning => warning.Contains("Дубликат", StringComparison.Ordinal));
    }

    private static void AssertInvalid(ShaderPresetDefinition preset, string expectedMessagePart)
    {
        ShaderPresetValidationResult result = ShaderPresetCatalog.Validate(new[] { preset });
        Assert.False(result.IsValid, $"{preset.Key}: ожидалась проблема «{expectedMessagePart}»");
        Assert.Contains(
            result.Issues,
            issue => issue.Message.Contains(expectedMessagePart, StringComparison.OrdinalIgnoreCase));
    }

    private static void AssertSameDefinition(ShaderPresetDefinition expected, ShaderPresetDefinition actual)
    {
        Assert.Equal(expected.Id, actual.Id);
        Assert.Equal(expected.Key, actual.Key);
        Assert.Equal(expected.DisplayName, actual.DisplayName);
        Assert.Equal(expected.Description, actual.Description);
        Assert.Equal(expected.Backend, actual.Backend);
        Assert.Equal(expected.ShaderFile, actual.ShaderFile);
        Assert.Equal(expected.AlphaMode, actual.AlphaMode);
        Assert.Equal(expected.Cull, actual.Cull);
        Assert.Equal(expected.DepthWrite, actual.DepthWrite);
        Assert.Equal(expected.DoubleSided, actual.DoubleSided);
        Assert.Equal(expected.FullBright, actual.FullBright);
        Assert.Equal(expected.Overbright, actual.Overbright);

        Assert.Equal(expected.TextureSlots.Count, actual.TextureSlots.Count);
        for (int index = 0; index < expected.TextureSlots.Count; index++)
        {
            Assert.Equal(expected.TextureSlots[index], actual.TextureSlots[index]);
        }

        Assert.Equal(expected.ColorSlots.Count, actual.ColorSlots.Count);
        for (int index = 0; index < expected.ColorSlots.Count; index++)
        {
            Assert.Equal(expected.ColorSlots[index], actual.ColorSlots[index]);
        }

        Assert.Equal(expected.FloatSlots.Count, actual.FloatSlots.Count);
        for (int index = 0; index < expected.FloatSlots.Count; index++)
        {
            Assert.Equal(expected.FloatSlots[index], actual.FloatSlots[index]);
        }
    }
}