using System;
using System.Collections.Generic;
using System.IO;
using DarkSpace.Core.PlayerEditor;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты волос на лице пилота: геометрия усов/бороды (посадка на поверхность головы для всех видов
/// одежды) и статические проверки рендереров — превью редактора и игровой риг должны брать геометрию
/// из общего плана и не терять ни один id слота «Усы» из каталога.
/// </summary>
public sealed class PlayerEditorFacialHairTests
{
    /// <summary>Метрики «эталонной» головы: скафандр без визора, тело по умолчанию.</summary>
    private static readonly PilotHeadMetrics PlainHead = new(
        BodyWidth: 0.44f,
        BodyHeight: 0.44f,
        BodyDepth: 0.405f,
        FaceCenterY: 0.088f,
        HasFacePatch: false,
        DarkVisor: false);

    [Fact]
    public void FacialHair_EveryCatalogId_BuildsPiecesOnTheFaceSurface()
    {
        IReadOnlyList<PilotCosmeticItem> items = PilotCosmeticCatalog.ItemsFor(PilotCosmeticSlot.Mustache);
        Assert.Equal(4, items.Count);

        int visible = 0;
        foreach (PilotCosmeticItem item in items)
        {
            IReadOnlyList<PilotFacialHairPiece> pieces = PilotFacialHairGeometry.Build(item.Id, PlainHead);
            if (item.Id == PilotCosmeticCatalog.MustacheNone)
            {
                Assert.Empty(pieces);
                Assert.False(PilotFacialHairGeometry.HasGeometry(item.Id));
                continue;
            }

            visible++;
            Assert.True(PilotFacialHairGeometry.HasGeometry(item.Id));
            Assert.NotEmpty(pieces);
            AssertVisible(pieces, PlainHead);
        }

        Assert.Equal(items.Count - 1, visible);
    }

    [Fact]
    public void FacialHair_IsVisibleForEveryOutfitShapeAndProportion()
    {
        // Одежда: скафандр и роба дают светлое «лицо», комбинезон и броня — нет; визор есть у скафандра
        // и у очков-визора. Формы тела меняют ширину/высоту, толщина — глубину: перебираем реальные
        // пределы модели (0.80..1.35 толщины, 0.80..1.25 масштаба, четыре формы).
        float[] widths = { 0.352f, 0.44f, 0.594f };
        float[] heights = { 0.352f, 0.44f, 0.55f };
        float[] depths = { 0.268f, 0.405f, 0.546f };

        foreach (string id in new[] { "mustache_thin", "mustache_handlebar", "mustache_beard" })
        {
            foreach (float width in widths)
            {
                foreach (float height in heights)
                {
                    foreach (float depth in depths)
                    {
                        foreach (bool patch in new[] { false, true })
                        {
                            foreach (bool visor in new[] { false, true })
                            {
                                var head = new PilotHeadMetrics(width, height, depth, height * 0.20f, patch, visor);
                                AssertVisible(PilotFacialHairGeometry.Build(id, head), head);
                            }
                        }
                    }
                }
            }
        }
    }

    [Fact]
    public void FacialHair_NeverSinksIntoTheHead_OnJumpsuitAndArmor()
    {
        // Регресс: у комбинезона и брони нет светлого «лица» и визора, поэтому раньше усы и борода
        // рисовались на глубине тела (0.84..0.99 · BodyDepth) и утопали в голове-шаре.
        var jumpsuit = PlainHead;
        var armor = PlainHead with { DarkVisor = false, HasFacePatch = false };
        foreach (string id in new[] { "mustache_thin", "mustache_handlebar", "mustache_beard" })
        {
            foreach (PilotHeadMetrics head in new[] { jumpsuit, armor })
            {
                foreach (PilotFacialHairPiece piece in PilotFacialHairGeometry.Build(id, head))
                {
                    float surface = PilotFacialHairGeometry.FaceSurfaceZ(head, piece.X, piece.Y);
                    // Часть может крепиться «внахлёст», но не меньше трети её глубины обязано торчать наружу:
                    // раньше борода тонула в голове на 80-90 % и читалась как «волосы не применились».
                    float visible = (piece.Z + piece.RadiusZ) - surface;
                    Assert.True(
                        visible >= 0.35f * 2f * piece.RadiusZ,
                        $"{id}: видно только {visible:0.000} из {2f * piece.RadiusZ:0.000} глубины");
                    Assert.True(piece.Z + piece.RadiusZ >= surface + (0.4f * PilotFacialHairGeometry.EyeRadius(head)), $"{id}: выступ меньше минимума");
                }
            }
        }
    }

    [Fact]
    public void FacialHair_NoneGarbageAndBrokenMetrics_ProduceNothing()
    {
        foreach (string? id in new[] { null, string.Empty, "   ", PilotCosmeticCatalog.MustacheNone, "mustache_future", "hat_cap" })
        {
            Assert.Empty(PilotFacialHairGeometry.Build(id, PlainHead));
            Assert.False(PilotFacialHairGeometry.HasGeometry(id));
        }

        PilotHeadMetrics[] broken =
        {
            PlainHead with { BodyWidth = 0f },
            PlainHead with { BodyDepth = -1f },
            PlainHead with { BodyHeight = float.NaN },
            PlainHead with { BodyDepth = float.PositiveInfinity },
            PlainHead with { FaceCenterY = float.NaN },
        };
        foreach (PilotHeadMetrics head in broken)
        {
            Assert.Empty(PilotFacialHairGeometry.Build("mustache_beard", head));
            Assert.Equal(0f, PilotFacialHairGeometry.FaceSurfaceZ(head, 0f, 0f));
        }
    }

    [Fact]
    public void FacialHair_IsDeterministicMirroredAndAnchoredOnTheHead()
    {
        foreach (string id in new[] { "mustache_thin", "mustache_handlebar", "mustache_beard" })
        {
            IReadOnlyList<PilotFacialHairPiece> first = PilotFacialHairGeometry.Build(id, PlainHead);
            IReadOnlyList<PilotFacialHairPiece> second = PilotFacialHairGeometry.Build(id, PlainHead);
            Assert.Equal(first.Count, second.Count);
            for (int i = 0; i < first.Count; i++)
            {
                Assert.Equal(first[i], second[i]);
            }

            float eyeR = PilotFacialHairGeometry.EyeRadius(PlainHead);
            Assert.All(first, piece =>
            {
                Assert.True(float.IsFinite(piece.X) && float.IsFinite(piece.Y) && float.IsFinite(piece.Z));
                Assert.True(piece.RadiusX > 0f && piece.RadiusY > 0f && piece.RadiusZ > 0f);
                Assert.InRange(piece.X, -1.9f * PlainHead.BodyWidth, 1.9f * PlainHead.BodyWidth);
                Assert.InRange(piece.Y, -3.6f * eyeR, 0.4f * eyeR);
                Assert.True(piece.Z > 0f);
            });

            // Симметрия: левая и правая части совпадают по модулю X и по глубине.
            foreach (PilotFacialHairPiece piece in first)
            {
                if (piece.X <= 0f)
                {
                    continue;
                }

                Assert.Contains(first, mirror =>
                    mirror.Part == piece.Part
                    && mirror.Tone == piece.Tone
                    && MathF.Abs(mirror.X + piece.X) < 0.0001f
                    && MathF.Abs(mirror.Y - piece.Y) < 0.0001f
                    && MathF.Abs(mirror.Z - piece.Z) < 0.0001f);
            }
        }

        Assert.Equal(2, PilotFacialHairGeometry.Build("mustache_thin", PlainHead).Count);
        Assert.Equal(4, PilotFacialHairGeometry.Build("mustache_handlebar", PlainHead).Count);

        IReadOnlyList<PilotFacialHairPiece> beard = PilotFacialHairGeometry.Build("mustache_beard", PlainHead);
        Assert.Equal(5, beard.Count);
        Assert.Equal(PilotFacialHairPart.Beard, beard[0].Part);
        Assert.Equal(PilotFacialHairTone.Dark, beard[0].Tone);
        Assert.Equal(0f, beard[0].X);
        Assert.Contains(beard, piece => piece.Part == PilotFacialHairPart.Mustache && piece.Tone == PilotFacialHairTone.Light);
    }

    [Fact]
    public void Renderers_UseTheSharedPlan_AndKeepEveryCatalogId()
    {
        string root = FindRepositoryRoot();
        string avatarPath = Path.Combine(root, "src", "Gameplay", "Visuals", "PilotAvatar3D.cs");
        string rigPath = Path.Combine(root, "src", "Gameplay", "Visuals", "PilotRigAppearance.cs");
        string avatar = File.ReadAllText(avatarPath);
        string rig = File.ReadAllText(rigPath);

        foreach (string text in new[] { avatar, rig })
        {
            // Геометрия волос — только из общего плана: ни одного «case "mustache_*"» с координатами.
            Assert.Contains("PilotFacialHairGeometry.Build(", text, StringComparison.Ordinal);
            Assert.Contains("PilotHeadMetrics", text, StringComparison.Ordinal);
            Assert.Contains("PilotFacialHairTone.Light", text, StringComparison.Ordinal);
            Assert.Contains("FacialHairNodeName", text, StringComparison.Ordinal);
            Assert.DoesNotContain("\"mustache_thin\"", text, StringComparison.Ordinal);
            Assert.DoesNotContain("\"mustache_handlebar\"", text, StringComparison.Ordinal);
            Assert.DoesNotContain("\"mustache_beard\"", text, StringComparison.Ordinal);
            Assert.DoesNotContain("AddHandlebarMustache", text, StringComparison.Ordinal);

            // Усы/борода рисуются из сборки лица, а не «когда-нибудь потом».
            Assert.Contains("BuildMustache(faceRoot", text, StringComparison.Ordinal);
            Assert.Contains("PilotOutfitKind.Suit or PilotOutfitKind.Robe", text, StringComparison.Ordinal);
        }

        // Игровой риг применяет все слоты косметики, которые умеет превью редактора.
        foreach (string slot in new[] { "BuildFace()", "BuildEmblem()", "BuildHat()", "BuildAntenna()", "BuildBackpack()", "BuildCloak()" })
        {
            Assert.Contains(slot, rig, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void RendererPlan_CoversEverySlotIdUsedByPresetsAndRandomAppearance()
    {
        foreach (PilotPreset preset in PilotPresetCatalog.All)
        {
            string id = preset.Appearance.MustacheId;
            bool expected = id != PilotCosmeticCatalog.MustacheNone;
            Assert.Equal(expected, PilotFacialHairGeometry.HasGeometry(id));
            Assert.Equal(expected, PilotFacialHairGeometry.Build(id, PlainHead).Count > 0);
        }

        for (ulong seed = 1; seed <= 32; seed++)
        {
            PilotAppearance random = PilotPresetCatalog.CreateRandom(seed);
            Assert.Equal(
                random.MustacheId != PilotCosmeticCatalog.MustacheNone,
                PilotFacialHairGeometry.HasGeometry(random.MustacheId));
        }
    }

    private static void AssertVisible(IReadOnlyList<PilotFacialHairPiece> pieces, PilotHeadMetrics head)
    {
        Assert.NotEmpty(pieces);
        float minProtrusion = 0.4f * PilotFacialHairGeometry.EyeRadius(head);
        foreach (PilotFacialHairPiece piece in pieces)
        {
            float surface = PilotFacialHairGeometry.FaceSurfaceZ(head, piece.X, piece.Y);
            Assert.True(
                piece.Z > surface,
                $"центр волос позади поверхности головы: z={piece.Z:0.000}, surface={surface:0.000}");
            Assert.True(
                piece.Z + piece.RadiusZ >= surface + minProtrusion,
                $"волосы почти не выступают: front={piece.Z + piece.RadiusZ:0.000}, surface={surface:0.000}");
        }
    }

    private static string FindRepositoryRoot()
    {
        string? directory = AppContext.BaseDirectory;
        while (!string.IsNullOrEmpty(directory))
        {
            if (File.Exists(Path.Combine(directory, "DarkSpace.sln")))
            {
                return directory;
            }

            directory = Directory.GetParent(directory)?.FullName;
        }

        throw new InvalidOperationException("Не найден корень репозитория (DarkSpace.sln).");
    }
}