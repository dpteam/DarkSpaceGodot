using System;
using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.Photo;
using DarkSpace.Core.UI;
using DarkSpace.Core.Versioning;
using Xunit;

namespace DarkSpace.Tests.Unit;

public class PhotoPoseGalleryTests
{
    private static PhotoAlbumEntry Entry(
        string fileName,
        string place = "СОЛ · станция Ковчег",
        string time = "18.12.2026 14:20",
        string caption = "",
        ulong seed = 42UL,
        PhotoPoseId pose = PhotoPoseId.Wave,
        PhotoFilter filter = PhotoFilter.Ps1,
        PhotoFrameStyle frame = PhotoFrameStyle.Classic,
        PhotoStickerKind sticker = PhotoStickerKind.None,
        PhotoLogoMode logo = PhotoLogoMode.WordmarkVersion,
        bool poseStamp = true)
        => new(fileName, place, time, caption, seed, pose, filter, frame, sticker, logo, poseStamp);

    [Fact]
    public void PoseCatalog_HasStableRequiredPoses()
    {
        Assert.True(PhotoPoseCatalog.Count >= 8);
        Assert.Equal(PhotoPoseCatalog.Count, PhotoPoseCatalog.Items.Length);
        Assert.Equal(PhotoPoseId.Stand, PhotoPoseCatalog.DefaultPose);
        Assert.Equal("stand", PhotoPoseCatalog.Default.Id);

        var required = new[] { "wave", "point", "bow", "thumbsUp", "salute", "dance", "sit" };
        foreach (string id in required)
        {
            PhotoPoseDefinition? pose = PhotoPoseCatalog.FindById(id);
            Assert.NotNull(pose);
            Assert.True(pose!.LoopSeconds > 0f);
            Assert.True(pose.CameraDistance > 0f);
        }

        for (int i = 0; i < PhotoPoseCatalog.Items.Length; i++)
        {
            PhotoPoseDefinition pose = PhotoPoseCatalog.Items[i];
            Assert.Equal(i, pose.Index);
            Assert.False(string.IsNullOrWhiteSpace(pose.Id));
            Assert.False(string.IsNullOrWhiteSpace(pose.Title));
            Assert.InRange(pose.ShortLabel.Length, 1, 9);
        }

        Assert.Equal(PhotoPoseCatalog.Count, PhotoPoseCatalog.Items.Select(p => p.Id).Distinct().Count());
    }

    [Fact]
    public void PoseCatalog_CycleWrapsAndUnknownFallsBackToDefault()
    {
        Assert.Equal(PhotoPoseId.Wave, PhotoPoseCatalog.Cycle(PhotoPoseId.Stand, 1));
        Assert.Equal(PhotoPoseId.Laugh, PhotoPoseCatalog.Cycle(PhotoPoseId.Stand, -1));
        Assert.Equal(
            PhotoPoseId.Stand,
            PhotoPoseCatalog.Cycle(PhotoPoseId.Laugh, 1));
        Assert.Equal(
            PhotoPoseId.Stand,
            PhotoPoseCatalog.Cycle((PhotoPoseId)99, PhotoPoseCatalog.Count));
        Assert.Equal(
            PhotoPoseCatalog.DefaultPose,
            PhotoPoseCatalog.Cycle((PhotoPoseId)99, 0));
        Assert.Equal("Волна", PhotoPoseCatalog.Title(PhotoPoseId.Wave));
        Assert.Equal(PhotoPoseCatalog.Default.ShortLabel, PhotoPoseCatalog.ShortLabel((PhotoPoseId)(-5)));
        Assert.Equal(PhotoPoseCatalog.Default.Rgb, PhotoPoseCatalog.Rgb((PhotoPoseId)1234));
    }

    [Fact]
    public void PoseCatalog_FindByIdIsOrdinalIgnoreCase()
    {
        Assert.Equal(PhotoPoseId.Wave, (PhotoPoseId)PhotoPoseCatalog.FindById("WAVE")!.Index);
        Assert.Equal(PhotoPoseId.Wave, (PhotoPoseId)PhotoPoseCatalog.FindById(" wave ")!.Index);
        Assert.Null(PhotoPoseCatalog.FindById("unknown"));
        Assert.Null(PhotoPoseCatalog.FindById(""));
        Assert.Null(PhotoPoseCatalog.FindById(null));
        Assert.Null(PhotoPoseCatalog.Find((PhotoPoseId)(-1)));
    }

    [Fact]
    public void PoseCatalog_PhaseIsDeterministicAndWraps()
    {
        PhotoPoseDefinition pose = PhotoPoseCatalog.FindById("dance")!;
        Assert.Equal(0f, PhotoPoseCatalog.Phase(pose, 0.0));
        Assert.Equal(0f, PhotoPoseCatalog.Phase(pose, pose.LoopSeconds));
        Assert.Equal(0f, PhotoPoseCatalog.Phase(pose, pose.LoopSeconds * 2));
        Assert.Equal(
            PhotoPoseCatalog.Phase(pose, 0.5),
            PhotoPoseCatalog.Phase(pose, 0.5 + pose.LoopSeconds),
            6);
        Assert.Equal(
            PhotoPoseCatalog.Phase(pose, 0.5),
            PhotoPoseCatalog.Phase(PhotoPoseId.Dance, 0.5),
            6);
        Assert.InRange(PhotoPoseCatalog.Phase(pose, -0.1), 0f, 1f);
        Assert.Equal(0f, PhotoPoseCatalog.Phase(pose, double.NaN));
        Assert.Equal(0f, PhotoPoseCatalog.Phase(pose, double.PositiveInfinity));
    }

    [Fact]
    public void StyleState_HasDeterministicDefaultsAndIgnoresInvalidInput()
    {
        var style = new PhotoStyleState();
        Assert.Equal(PhotoPoseCatalog.DefaultPose, style.Pose);
        Assert.Equal(PhotoFrameCatalog.DefaultFrame, style.Frame);
        Assert.Equal(PhotoFrameCatalog.DefaultSticker, style.Sticker);
        Assert.Equal(PhotoFrameCatalog.DefaultLogo, style.Logo);
        Assert.True(style.ShowPoseStamp);

        style.SetPose((PhotoPoseId)99);
        style.SetFrame((PhotoFrameStyle)(-3));
        style.SetSticker((PhotoStickerKind)55);
        style.SetLogo((PhotoLogoMode)7);
        Assert.Equal(PhotoPoseCatalog.DefaultPose, style.Pose);
        Assert.Equal(PhotoFrameCatalog.DefaultFrame, style.Frame);
        Assert.Equal(PhotoFrameCatalog.DefaultSticker, style.Sticker);
        Assert.Equal(PhotoFrameCatalog.DefaultLogo, style.Logo);

        style.CyclePose(1);
        style.CycleFrame(1);
        style.CycleSticker(1);
        style.CycleLogo(1);
        style.TogglePoseStamp();
        Assert.NotEqual(PhotoPoseCatalog.DefaultPose, style.Pose);
        Assert.NotEqual(PhotoFrameCatalog.DefaultSticker, style.Sticker);
        Assert.False(style.ShowPoseStamp);

        style.Reset();
        Assert.Equal(PhotoPoseCatalog.DefaultPose, style.Pose);
        Assert.Equal(PhotoFrameCatalog.DefaultFrame, style.Frame);
        Assert.True(style.ShowPoseStamp);
    }

    [Fact]
    public void FrameCatalog_IdsRoundTripAndDefaultsAreStable()
    {
        Assert.Equal(PhotoFrameCatalog.Frames.Length, PhotoFrameCatalog.FrameCount);
        Assert.Equal(PhotoFrameCatalog.Stickers.Length, PhotoFrameCatalog.StickerCount);
        Assert.Equal((int)PhotoFrameStyle.None, PhotoFrameCatalog.Frames[0].Index);
        Assert.Equal("classic", PhotoFrameCatalog.FrameId(PhotoFrameCatalog.DefaultFrame));
        Assert.Equal("none", PhotoFrameCatalog.StickerId(PhotoFrameCatalog.DefaultSticker));

        for (int i = 0; i < PhotoFrameCatalog.FrameCount; i++)
        {
            PhotoFrameStyle frame = (PhotoFrameStyle)i;
            string id = PhotoFrameCatalog.FrameId(frame);
            Assert.Equal(frame, PhotoFrameCatalog.ParseFrame(id));
            Assert.Equal(frame, PhotoFrameCatalog.ParseFrame(id.ToUpperInvariant()));
            Assert.Equal(i, PhotoFrameCatalog.Frames[i].Index);
            Assert.False(string.IsNullOrWhiteSpace(PhotoFrameCatalog.FrameTitle(frame)));
        }

        for (int i = 0; i < PhotoFrameCatalog.StickerCount; i++)
        {
            PhotoStickerKind sticker = (PhotoStickerKind)i;
            Assert.Equal(sticker, PhotoFrameCatalog.ParseSticker(PhotoFrameCatalog.StickerId(sticker)));
        }

        foreach (PhotoLogoMode mode in Enum.GetValues<PhotoLogoMode>())
        {
            Assert.Equal(mode, PhotoFrameCatalog.ParseLogo(PhotoFrameCatalog.LogoId(mode)));
        }

        Assert.Equal(PhotoFrameCatalog.DefaultFrame, PhotoFrameCatalog.ParseFrame("unknown"));
        Assert.Equal(PhotoFrameCatalog.DefaultSticker, PhotoFrameCatalog.ParseSticker(null));
        Assert.Equal(PhotoFrameCatalog.DefaultLogo, PhotoFrameCatalog.ParseLogo(""));

        Assert.Equal(
            PhotoFrameStyle.None,
            PhotoFrameCatalog.CycleFrame(PhotoFrameStyle.Postcard, 1));
        Assert.Equal(
            PhotoFrameStyle.Postcard,
            PhotoFrameCatalog.CycleFrame(PhotoFrameStyle.None, -1));
        Assert.Equal(
            PhotoFrameCatalog.DefaultSticker,
            PhotoFrameCatalog.CycleSticker((PhotoStickerKind)99, 0));
    }

    [Fact]
    public void Branding_LogoIncludesSingleGameVersion()
    {
        Assert.Equal("DARK SPACE", PhotoBranding.LogoText(PhotoLogoMode.Wordmark));
        Assert.Equal(string.Empty, PhotoBranding.LogoText(PhotoLogoMode.None));
        string logo = PhotoBranding.LogoText(PhotoLogoMode.WordmarkVersion);
        Assert.Contains(GameVersion.Version, logo);
        Assert.StartsWith(PhotoBranding.Wordmark, logo);
        Assert.Equal("#DarkSpace", PhotoBranding.ShareTag);
    }

    [Fact]
    public void Album_NormalizeSanitizesStringsAndEnums()
    {
        var raw = new PhotoAlbumEntry(
            "  shot-1.png\n",
            new string('П', 200),
            new string('1', 100),
            new string('C', 300),
            ulong.MaxValue,
            (PhotoPoseId)77,
            (PhotoFilter)99,
            (PhotoFrameStyle)(-2),
            (PhotoStickerKind)42,
            (PhotoLogoMode)17,
            false);

        PhotoAlbumEntry normalized = PhotoAlbumCatalog.Normalize(raw);
        Assert.Equal("shot-1.png", normalized.FileName);
        Assert.Equal(PhotoAlbumLimits.MaxPlaceLength, normalized.Place.Length);
        Assert.Equal(PhotoAlbumLimits.MaxTimeLength, normalized.TimeLabel.Length);
        Assert.Equal(PhotoAlbumLimits.MaxCaptionLength, normalized.Caption.Length);
        Assert.Equal(ulong.MaxValue, normalized.WorldSeed);
        Assert.Equal(PhotoPoseCatalog.DefaultPose, normalized.Pose);
        Assert.Equal(PhotoFilter.Normal, normalized.Filter);
        Assert.Equal(PhotoFrameCatalog.DefaultFrame, normalized.Frame);
        Assert.Equal(PhotoFrameCatalog.DefaultSticker, normalized.Sticker);
        Assert.Equal(PhotoFrameCatalog.DefaultLogo, normalized.Logo);
        Assert.False(normalized.PoseStamp);

        PhotoAlbumEntry fallback = PhotoAlbumCatalog.Normalize(null);
        Assert.Equal(string.Empty, fallback.FileName);
        Assert.Equal(PhotoAlbumCatalog.UnknownPlace, fallback.Place);
        Assert.Equal(PhotoAlbumCatalog.UnknownTime, fallback.TimeLabel);
        Assert.False(PhotoAlbumCatalog.IsValid(fallback));

        Assert.Equal("СИСТЕМА · планета", PhotoAlbumCatalog.FormatPlace("СИСТЕМА", "планета"));
        Assert.Equal("СИСТЕМА", PhotoAlbumCatalog.FormatPlace("СИСТЕМА", "  "));
        Assert.Equal("планета", PhotoAlbumCatalog.FormatPlace(null, "планета"));
        Assert.Equal(PhotoAlbumCatalog.UnknownPlace, PhotoAlbumCatalog.FormatPlace("", ""));
    }

    [Fact]
    public void AlbumJson_RoundTripsWithStableCamelCaseKeys()
    {
        var entries = new[]
        {
            Entry(
                "darkspace_20261218_142000.png",
                place: "СОЛ · станция \"Ковчег\" \\ док",
                caption: "СМЕНА ПРИНЯТА.",
                seed: ulong.MaxValue,
                pose: PhotoPoseId.ThumbsUp,
                sticker: PhotoStickerKind.Kolobok,
                frame: PhotoFrameStyle.Postcard),
            Entry("darkspace_20261218_142100.png", pose: PhotoPoseId.Sit, seed: 0UL),
        };

        string json = PhotoAlbumCatalog.WriteJson(entries);
        Assert.Equal(json, PhotoAlbumCatalog.WriteJson(entries));
        Assert.Contains("\"schema\":1", json, StringComparison.Ordinal);
        Assert.Contains("\"fileName\":\"darkspace_20261218_142000.png\"", json, StringComparison.Ordinal);
        Assert.Contains("\"pose\":\"thumbsUp\"", json, StringComparison.Ordinal);
        Assert.Contains("\"frame\":\"postcard\"", json, StringComparison.Ordinal);
        Assert.Contains("\"sticker\":\"kolobok\"", json, StringComparison.Ordinal);
        Assert.Contains("\"logo\":\"wordmarkVersion\"", json, StringComparison.Ordinal);
        Assert.Contains("\"filter\":\"ps1\"", json, StringComparison.Ordinal);

        Assert.True(PhotoAlbumCatalog.TryParseJson(json, out IReadOnlyList<PhotoAlbumEntry> parsed, out string error));
        Assert.Equal(string.Empty, error);
        Assert.Equal(2, parsed.Count);
        Assert.Equal(entries[0], parsed[0]);
        Assert.Equal(entries[1], parsed[1]);
    }

    [Fact]
    public void AlbumJson_RejectsInvalidInput()
    {
        Assert.False(PhotoAlbumCatalog.TryParseJson(null, out IReadOnlyList<PhotoAlbumEntry> none, out string error));
        Assert.NotEmpty(error);
        Assert.Empty(none);

        Assert.False(PhotoAlbumCatalog.TryParseJson("   ", out _, out _));
        Assert.False(PhotoAlbumCatalog.TryParseJson("{ not json", out _, out _));
        Assert.False(PhotoAlbumCatalog.TryParseJson("{\"schema\":0,\"entries\":[]}", out _, out error));
        Assert.Contains("схема", error, StringComparison.OrdinalIgnoreCase);
        Assert.False(PhotoAlbumCatalog.TryParseJson("{\"schema\":99,\"entries\":[]}", out _, out _));
        Assert.False(PhotoAlbumCatalog.TryParseJson(new string('x', PhotoAlbumLimits.MaxJsonChars + 1), out _, out _));
        Assert.False(PhotoAlbumCatalog.TryParseJson("null", out _, out _));
    }

    [Fact]
    public void AlbumJson_EnforcesEntryLimitAndSkipsBadEntries()
    {
        var tooMany = Enumerable.Range(0, PhotoAlbumLimits.MaxEntries + 1)
            .Select(i => Entry($"shot_{i:00}.png"))
            .ToArray();
        string tooManyJson = PhotoAlbumCatalog.WriteJson(tooMany);
        Assert.False(PhotoAlbumCatalog.TryParseJson(tooManyJson, out _, out string error));
        Assert.Contains("Слишком много", error, StringComparison.Ordinal);

        const string messy = """
            {"schema":1,"entries":[
              {"fileName":"","pose":"wave"},
              {"fileName":"a.png","pose":"unknownPose","frame":"unknownFrame","sticker":"nope","logo":"nope","filter":"nope"},
              {"fileName":"a.png","pose":"wave"},
              {"fileName":"b.png","worldSeed":"18446744073709551615","pose":"SIT","frame":"PS1","sticker":"STAR","logo":"WORDMARK"}
            ]}
            """;
        Assert.True(PhotoAlbumCatalog.TryParseJson(messy, out IReadOnlyList<PhotoAlbumEntry> parsed, out error));
        Assert.Equal(string.Empty, error);
        Assert.Equal(2, parsed.Count);
        Assert.Equal("a.png", parsed[0].FileName);
        Assert.Equal(PhotoPoseCatalog.DefaultPose, parsed[0].Pose);
        Assert.Equal("b.png", parsed[1].FileName);
        Assert.Equal(ulong.MaxValue, parsed[1].WorldSeed);
        Assert.Equal(PhotoPoseId.Sit, parsed[1].Pose);
        Assert.Equal(PhotoFrameStyle.Ps1, parsed[1].Frame);
        Assert.Equal(PhotoStickerKind.Star, parsed[1].Sticker);
    }

    [Fact]
    public void CaptionCatalog_CyclesDeterministicallyAndSanitizes()
    {
        Assert.Equal(PhotoCaptionCatalog.Default, PhotoCaptionCatalog.Items[0]);
        string first = PhotoCaptionCatalog.Cycle(PhotoCaptionCatalog.Default, 1);
        Assert.Equal(PhotoCaptionCatalog.Items[1], first);
        Assert.Equal(PhotoCaptionCatalog.Default, PhotoCaptionCatalog.Cycle(first, -1));
        Assert.Equal(
            PhotoCaptionCatalog.Items[^1],
            PhotoCaptionCatalog.Cycle(PhotoCaptionCatalog.Default, -1));
        Assert.Equal(
            PhotoCaptionCatalog.Items[1],
            PhotoCaptionCatalog.Cycle("неизвестная подпись", 1));

        var gallery = new PhotoGalleryModel();
        Assert.Equal(PhotoGalleryAddResult.Added, gallery.TryAdd(Entry("a.png")));
        Assert.True(gallery.CycleCaption(0, 1));
        Assert.Equal(first, gallery.Selected!.Caption);
        Assert.True(gallery.SetCaption(0, new string('Z', 200)));
        Assert.Equal(PhotoAlbumLimits.MaxCaptionLength, gallery.Selected!.Caption.Length);
        Assert.True(gallery.SetCaption(0, "  "));
        Assert.Equal(string.Empty, gallery.Selected!.Caption);
        Assert.False(gallery.SetCaption(5, "x"));
        Assert.False(gallery.CycleCaption(-1, 1));
    }

    [Fact]
    public void Gallery_TryAddEnforcesLimitDuplicatesAndInvalidEntries()
    {
        var gallery = new PhotoGalleryModel();
        Assert.Equal(PhotoGalleryCatalog.MaxEntries, gallery.Capacity);
        Assert.Equal(6, PhotoGalleryCatalog.PageSize);
        Assert.Equal(4, PhotoGalleryCatalog.MaxPages);
        Assert.Empty(gallery.Entries);

        Assert.Equal(PhotoGalleryAddResult.Invalid, gallery.TryAdd(null));
        Assert.Equal(PhotoGalleryAddResult.Invalid, gallery.TryAdd(Entry("   ")));
        Assert.Equal(PhotoGalleryAddResult.Added, gallery.TryAdd(Entry("a.png")));
        Assert.Equal(PhotoGalleryAddResult.Duplicate, gallery.TryAdd(Entry("a.png")));
        Assert.Equal(1, gallery.Count);

        for (int i = 1; i < PhotoGalleryCatalog.MaxEntries; i++)
        {
            Assert.Equal(PhotoGalleryAddResult.Added, gallery.TryAdd(Entry($"shot_{i:00}.png", seed: (ulong)i)));
        }

        Assert.True(gallery.IsFull);
        Assert.Equal(PhotoGalleryCatalog.MaxEntries, gallery.Count);
        Assert.Equal("shot_23.png", gallery.Entries[0].FileName);
        Assert.Equal(0, gallery.SelectedIndex);
        Assert.Equal(PhotoGalleryAddResult.Full, gallery.TryAdd(Entry("overflow.png")));
        Assert.Equal(PhotoGalleryCatalog.MaxEntries, gallery.Count);
    }

    [Fact]
    public void Gallery_NavigationStaysInsidePageAndBesideRemoval()
    {
        var gallery = new PhotoGalleryModel();
        for (int i = 0; i < 7; i++)
        {
            Assert.Equal(PhotoGalleryAddResult.Added, gallery.TryAdd(Entry($"shot_{i:00}.png")));
        }

        Assert.Equal(2, gallery.PageCount);
        Assert.Equal(0, gallery.PageIndex);
        Assert.False(gallery.HasPreviousPage);
        Assert.True(gallery.HasNextPage);

        Assert.True(gallery.MoveSelection(1, 0));
        Assert.Equal(1, gallery.SelectedIndex);
        Assert.True(gallery.MoveSelection(0, 1));
        Assert.Equal(4, gallery.SelectedIndex);
        Assert.True(gallery.MoveSelection(1, 0));
        Assert.Equal(5, gallery.SelectedIndex);
        Assert.False(gallery.MoveSelection(1, 0));
        Assert.False(gallery.MoveSelection(0, 1));
        Assert.Equal(5, gallery.SelectedIndex);

        Assert.True(gallery.NextPage());
        Assert.Equal(1, gallery.PageIndex);
        Assert.Equal(6, gallery.SelectedIndex);
        Assert.False(gallery.NextPage());
        Assert.True(gallery.PreviousPage());
        Assert.Equal(0, gallery.PageIndex);

        Assert.True(gallery.Select(99));
        Assert.Equal(6, gallery.SelectedIndex);
        Assert.False(gallery.Select(6));
        Assert.False(gallery.MoveSelection(0, 0));

        Assert.True(gallery.RemoveSelected());
        Assert.Equal(6, gallery.Count);
        Assert.Equal(5, gallery.SelectedIndex);
        Assert.False(gallery.RemoveAt(99));
        Assert.False(gallery.RemoveAt(-1));

        gallery.Open();
        Assert.True(gallery.IsOpen);
        gallery.Toggle();
        Assert.False(gallery.IsOpen);

        gallery.Clear();
        Assert.Empty(gallery.Entries);
        Assert.Equal(0, gallery.SelectedIndex);
        Assert.False(gallery.MoveSelection(1, 1));
        Assert.False(gallery.RemoveSelected());
    }

    [Fact]
    public void Gallery_ShareTextContainsMetadataAndSeed()
    {
        var gallery = new PhotoGalleryModel();
        Assert.Equal(string.Empty, gallery.BuildShareText());

        gallery.TryAdd(Entry(
            "darkspace_20261218_142000.png",
            place: "СОЛ · станция Ковчег",
            time: "18.12.2026 14:20",
            caption: "ЗДЕСЬ БЫЛ КОЛОБОК.",
            seed: 777UL,
            pose: PhotoPoseId.Salute,
            frame: PhotoFrameStyle.Holo,
            sticker: PhotoStickerKind.Star));

        string text = gallery.BuildShareText();
        Assert.Contains("DARK SPACE " + GameVersion.Version, text);
        Assert.Contains("СОЛ · станция Ковчег", text);
        Assert.Contains("18.12.2026 14:20", text);
        Assert.Contains("ЗДЕСЬ БЫЛ КОЛОБОК.", text);
        Assert.Contains("ПОЗА: ЧЕСТЬ", text);
        Assert.Contains("ФИЛЬТР: PS1", text);
        Assert.Contains("РАМКА: ГОЛОГРАММА", text);
        Assert.Contains("СТИКЕР: ЗВЕЗДА", text);
        Assert.Contains("СИД МИРА: 777", text);
        Assert.Contains("#DarkSpace", text);
        Assert.Equal(text, gallery.BuildShareText());
    }

    [Fact]
    public void Gallery_ExportImportRoundTripsAndRejectsOverflowWithoutClearing()
    {
        var gallery = new PhotoGalleryModel();
        gallery.TryAdd(Entry("a.png", seed: 1UL, pose: PhotoPoseId.Bow));
        gallery.TryAdd(Entry("b.png", seed: 2UL, pose: PhotoPoseId.Dance));

        string json = gallery.ExportJson();
        var restored = new PhotoGalleryModel();
        Assert.True(restored.ImportJson(json, out string error));
        Assert.Equal(string.Empty, error);
        Assert.Equal(2, restored.Count);
        Assert.Equal(gallery.Entries[0], restored.Entries[0]);
        Assert.Equal(gallery.Entries[1], restored.Entries[1]);

        var tooMany = Enumerable.Range(0, PhotoAlbumLimits.MaxEntries + 1)
            .Select(i => Entry($"over_{i:00}.png"))
            .ToArray();
        Assert.False(restored.ImportJson(PhotoAlbumCatalog.WriteJson(tooMany), out error));
        Assert.NotEmpty(error);
        Assert.Equal(2, restored.Count);
        Assert.False(restored.ImportJson("{broken", out _));
        Assert.Equal(2, restored.Count);
    }

    [Fact]
    public void Gallery_IsOpenOnlyReflectsPanelState()
    {
        var gallery = new PhotoGalleryModel();
        Assert.False(gallery.IsOpen);
        gallery.Open();
        Assert.True(gallery.IsOpen);
        gallery.Close();
        Assert.False(gallery.IsOpen);

        gallery.Open();
        gallery.Clear();
        Assert.True(gallery.IsOpen);
        gallery.Close();
        Assert.False(gallery.IsOpen);
    }
}