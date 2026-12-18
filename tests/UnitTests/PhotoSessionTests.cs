using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Input;
using DarkSpace.Core.Photo;
using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Фотосессия вне полёта: доступность по контекстам (станция/поверхность/интерьер), чистая
/// математика орбиты камеры, метаданные кадра (место/время/сид мира) и общий альбом сессии.
/// </summary>
public class PhotoSessionTests
{
    private static PhotoSessionState State(PhotoSessionContext context) => context switch
    {
        PhotoSessionContext.Flight => new PhotoSessionState { InFlight = true },
        PhotoSessionContext.StationHub => new PhotoSessionState { InHubRoam = true },
        PhotoSessionContext.Surface => new PhotoSessionState { WalkingOnSurface = true },
        PhotoSessionContext.ShipInterior => new PhotoSessionState { InInterior = true },
        _ => new PhotoSessionState(),
    };

    [Fact]
    public void Policy_OpensOnlyInMatchingContext()
    {
        foreach (PhotoSessionContext context in Enum.GetValues<PhotoSessionContext>())
        {
            Assert.True(
                PhotoSessionPolicy.CanOpen(context, State(context)),
                $"Фоторежим должен открываться в контексте {context}.");
        }

        Assert.False(PhotoSessionPolicy.CanOpen(PhotoSessionContext.Flight, new PhotoSessionState { InHubRoam = true }));
        Assert.False(PhotoSessionPolicy.CanOpen(PhotoSessionContext.StationHub, new PhotoSessionState { InFlight = true }));
        Assert.False(PhotoSessionPolicy.CanOpen(PhotoSessionContext.Surface, new PhotoSessionState { InInterior = true }));
        Assert.False(PhotoSessionPolicy.CanOpen(PhotoSessionContext.ShipInterior, new PhotoSessionState { WalkingOnSurface = true }));
        Assert.False(PhotoSessionPolicy.CanOpen((PhotoSessionContext)99, State(PhotoSessionContext.Flight)));
        Assert.False(PhotoSessionPolicy.CanOpen(PhotoSessionContext.Flight, null));
    }

    [Fact]
    public void Policy_CommonBlockersDenyEveryContext()
    {
        foreach (PhotoSessionContext context in Enum.GetValues<PhotoSessionContext>())
        {
            PhotoSessionState open = State(context);
            Assert.False(PhotoSessionPolicy.CanOpen(context, open with { Leaving = true }));
            Assert.False(PhotoSessionPolicy.CanOpen(context, open with { Transitioning = true }));
            Assert.False(PhotoSessionPolicy.CanOpen(context, open with { ModalOpen = true }));
            Assert.False(PhotoSessionPolicy.CanOpen(context, open with { Paused = true }));
            Assert.False(PhotoSessionPolicy.CanOpen(context, open with { SummaryOpen = true }));
            Assert.False(PhotoSessionPolicy.CanOpen(context, open with { NetDisconnected = true }));
            Assert.False(PhotoSessionPolicy.CanOpen(context, open with { Destroyed = true }));
            Assert.False(PhotoSessionPolicy.CanOpen(context, open with { WheelOpen = true }));
            Assert.False(PhotoSessionPolicy.CanOpen(context, open with { InputBlocked = true }));
            Assert.True(PhotoSessionPolicy.CanOpen(context, open));
        }
    }

    [Fact]
    public void Policy_FlightDeniedDuringLanding_ButSurfaceWalkAllowed()
    {
        Assert.False(PhotoSessionPolicy.CanOpen(
            PhotoSessionContext.Flight,
            new PhotoSessionState { InFlight = true, LandingFlight = true }));

        // На поверхности игрок уже вышел из кокпита: фаза «Landed» не блокирует кадр.
        Assert.True(PhotoSessionPolicy.CanOpen(
            PhotoSessionContext.Surface,
            new PhotoSessionState { WalkingOnSurface = true, LandingFlight = true }));
    }

    [Fact]
    public void PhotoMode_IsAvailableInWalkContexts()
    {
        Assert.True(ContextResolver.IsActionAllowed(InputContext.Flight, InputAction.PhotoMode));
        Assert.True(ContextResolver.IsActionAllowed(InputContext.StationRoam, InputAction.PhotoMode));
        Assert.True(ContextResolver.IsActionAllowed(InputContext.ShipInterior, InputAction.PhotoMode));
        Assert.False(ContextResolver.IsActionAllowed(InputContext.StationModal, InputAction.PhotoMode));
        Assert.False(ContextResolver.IsActionAllowed(InputContext.Pause, InputAction.PhotoMode));

        // Подсказки прогулок содержат клавишу фоторежима (клавиатура; на геймпаде кнопки нет).
        Assert.Contains("[F10]", PromptFormatter.StationHint(InputDeviceKind.KeyboardMouse));
        Assert.Contains("[F10]", PromptFormatter.ShipInteriorHint(InputDeviceKind.KeyboardMouse));
    }

    [Fact]
    public void Orbit_DirectionIsUnitAndFollowsYawAndPitch()
    {
        Vector3D centre = PhotoSessionOrbit.Direction(0f, 0f);
        Assert.Equal(0.0, centre.X, 6);
        Assert.Equal(Math.Sin(PhotoSessionCatalog.OrbitElevationBiasRadians), centre.Y, 6);
        Assert.Equal(Math.Cos(PhotoSessionCatalog.OrbitElevationBiasRadians), centre.Z, 6);
        Assert.Equal(1.0, centre.Length, 6);

        Vector3D right = PhotoSessionOrbit.Direction(MathF.PI / 2f, 0f);
        Assert.True(right.X > 0.9);
        Assert.InRange(right.Z, -0.2, 0.2);

        Vector3D up = PhotoSessionOrbit.Direction(0f, 0.6f);
        Assert.True(up.Y > centre.Y);
        Assert.Equal(1.0, up.Length, 6);

        foreach (float yaw in new[] { -7f, -1.2f, 0.4f, 3.5f, 12f })
        {
            Assert.Equal(1.0, PhotoSessionOrbit.Direction(yaw, 0.3f).Length, 6);
        }
    }

    [Fact]
    public void Orbit_ClampsAnglesAndDistances()
    {
        Vector3D top = PhotoSessionOrbit.Direction(0f, 99f);
        Assert.Equal(Math.Sin(PhotoSessionCatalog.OrbitMaxElevationRadians), top.Y, 6);
        Vector3D bottom = PhotoSessionOrbit.Direction(0f, -99f);
        Assert.Equal(-Math.Sin(PhotoSessionCatalog.OrbitMaxElevationRadians), bottom.Y, 6);

        Assert.Equal(PhotoSessionOrbit.Direction(0f, 0f), PhotoSessionOrbit.Direction(float.NaN, float.NaN));

        Assert.Equal(PhotoSessionCatalog.CharacterOrbitDistanceMeters, PhotoSessionOrbit.ClampDistance(float.NaN));
        Assert.Equal(PhotoSessionCatalog.CharacterOrbitMinDistanceMeters, PhotoSessionOrbit.ClampDistance(0f));
        Assert.Equal(PhotoSessionCatalog.CharacterOrbitMaxDistanceMeters, PhotoSessionOrbit.ClampDistance(999f));
    }

    [Fact]
    public void Orbit_PositionKeepsDistanceAroundSubject()
    {
        var subject = new Vector3D(10.0, 2.0, -4.0);
        Vector3D position = PhotoSessionOrbit.Position(subject, 0.7f, 0.2f, 2.6f);
        double distance = (position - subject).Length;
        Assert.Equal(2.6, distance, 6);

        Vector3D clamped = PhotoSessionOrbit.Position(subject, 0f, 0f, 1000f);
        Assert.Equal(PhotoSessionCatalog.CharacterOrbitMaxDistanceMeters, (clamped - subject).Length, 6);
    }

    [Fact]
    public void Metadata_BuildsPlaceTimeSeedAndStyle()
    {
        var style = new PhotoStyleState();
        style.SetPose(PhotoPoseId.Salute);
        style.SetFrame(PhotoFrameStyle.Holo);
        style.SetSticker(PhotoStickerKind.Star);
        style.SetLogo(PhotoLogoMode.None);
        style.TogglePoseStamp();

        PhotoAlbumEntry entry = PhotoSessionMetadata.CreateEntry(
            PhotoSessionContext.StationHub,
            "darkspace_20261218_142000.png",
            "СОЛ",
            "«Ковчег»",
            "18.12.2026 14:20",
            4242UL,
            style,
            PhotoFilter.Sepia);

        Assert.Equal("darkspace_20261218_142000.png", entry.FileName);
        Assert.Equal("СОЛ · станция «Ковчег»", entry.Place);
        Assert.Equal("18.12.2026 14:20", entry.TimeLabel);
        Assert.Equal(4242UL, entry.WorldSeed);
        Assert.Equal(PhotoPoseId.Salute, entry.Pose);
        Assert.Equal(PhotoFilter.Sepia, entry.Filter);
        Assert.Equal(PhotoFrameStyle.Holo, entry.Frame);
        Assert.Equal(PhotoStickerKind.Star, entry.Sticker);
        Assert.Equal(PhotoLogoMode.None, entry.Logo);
        Assert.False(entry.PoseStamp);
        Assert.True(PhotoAlbumCatalog.IsValid(entry));
    }

    [Fact]
    public void Metadata_UsesContextPrefixesAndSanitizesInput()
    {
        Assert.Equal(
            "СОЛ · поверхность Марс",
            PhotoSessionCatalog.PlaceLabel(PhotoSessionContext.Surface, "СОЛ", "Марс"));
        Assert.Equal(
            "СОЛ · борт «Утренняя Звезда»",
            PhotoSessionCatalog.PlaceLabel(PhotoSessionContext.ShipInterior, "СОЛ", "«Утренняя Звезда»"));
        Assert.Equal(
            "СОЛ · станция",
            PhotoSessionCatalog.PlaceLabel(PhotoSessionContext.StationHub, "СОЛ", null));
        Assert.Equal(
            "поверхность",
            PhotoSessionCatalog.PlaceLabel(PhotoSessionContext.Surface, null, "  "));
        Assert.Equal(
            "открытый космос",
            PhotoSessionCatalog.PlaceLabel(PhotoSessionContext.Flight, null, "открытый космос"));

        PhotoAlbumEntry noisy = PhotoSessionMetadata.CreateEntry(
            PhotoSessionContext.Surface,
            "shot.png",
            "СОЛ\n\t ",
            "Марс\u0007",
            new string('9', 90),
            ulong.MaxValue,
            null,
            (PhotoFilter)99);

        Assert.Equal("СОЛ · поверхность Марс", noisy.Place);
        Assert.Equal(PhotoAlbumLimits.MaxTimeLength, noisy.TimeLabel.Length);
        Assert.Equal(PhotoFilter.Normal, noisy.Filter);
        Assert.Equal(PhotoPoseCatalog.DefaultPose, noisy.Pose);
        Assert.Equal(ulong.MaxValue, noisy.WorldSeed);
    }

    [Fact]
    public void Catalog_TitlesAreDistinctPerContext()
    {
        var titles = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
        foreach (PhotoSessionContext context in Enum.GetValues<PhotoSessionContext>())
        {
            Assert.True(PhotoSessionCatalog.IsDefined(context));
            Assert.True(titles.Add(PhotoSessionCatalog.ContextTitle(context)));
        }

        Assert.Equal("ФОТО", PhotoSessionCatalog.ContextTitle((PhotoSessionContext)99));
    }

    [Fact]
    public void AlbumSession_IsSharedByFlightAndWalkContexts()
    {
        PhotoAlbumSession.Reset();
        try
        {
            PhotoGalleryModel album = PhotoAlbumSession.Shared;
            PhotoSessionContext[] contexts =
            {
                PhotoSessionContext.Flight,
                PhotoSessionContext.StationHub,
                PhotoSessionContext.Surface,
                PhotoSessionContext.ShipInterior,
            };
            for (int i = 0; i < contexts.Length; i++)
            {
                PhotoAlbumEntry entry = PhotoSessionMetadata.CreateEntry(
                    contexts[i],
                    $"shot_{i}.png",
                    "СОЛ",
                    contexts[i] switch
                    {
                        PhotoSessionContext.StationHub => "«Ковчег»",
                        PhotoSessionContext.Surface => "Марс",
                        PhotoSessionContext.ShipInterior => "«Утренняя Звезда»",
                        _ => "открытый космос",
                    },
                    "18.12.2026 14:2" + i,
                    (ulong)(100 + i),
                    null,
                    PhotoFilter.Normal);
                Assert.Equal(PhotoGalleryAddResult.Added, album.TryAdd(entry));
            }

            Assert.Same(PhotoAlbumSession.Shared, album);
            Assert.Equal(4, album.Count);
            Assert.Equal("shot_3.png", album.Entries[0].FileName);
            Assert.Contains("борт «Утренняя Звезда»", album.Entries[0].Place);
            Assert.Contains("поверхность Марс", album.Entries[1].Place);
            Assert.Contains("станция «Ковчег»", album.Entries[2].Place);
            Assert.Contains("открытый космос", album.Entries[3].Place);
            Assert.Contains("СИД МИРА: 103", album.BuildShareText());

            // Галерея одна на все контексты: открытие/закрытие не теряет кадры.
            album.Open();
            Assert.True(album.IsOpen);
            album.Close();
            Assert.Equal(4, album.Count);
        }
        finally
        {
            PhotoAlbumSession.Reset();
        }
    }

    [Fact]
    public void AlbumSession_RejectsDuplicateFrameNamesAcrossContexts()
    {
        PhotoAlbumSession.Reset();
        try
        {
            PhotoGalleryModel album = PhotoAlbumSession.Shared;
            PhotoAlbumEntry first = PhotoSessionMetadata.CreateEntry(
                PhotoSessionContext.Flight, "same.png", "СОЛ", "космос", "t1", 1UL, null, PhotoFilter.Normal);
            PhotoAlbumEntry second = PhotoSessionMetadata.CreateEntry(
                PhotoSessionContext.Surface, "same.png", "СОЛ", "Марс", "t2", 2UL, null, PhotoFilter.Ps1);

            Assert.Equal(PhotoGalleryAddResult.Added, album.TryAdd(first));
            Assert.Equal(PhotoGalleryAddResult.Duplicate, album.TryAdd(second));
            Assert.Equal(1, album.Count);
            Assert.Equal("СОЛ · космос", album.Entries[0].Place);

            Assert.Equal(PhotoGalleryAddResult.Invalid, album.TryAdd(null));
        }
        finally
        {
            PhotoAlbumSession.Reset();
            Assert.Equal(0, PhotoAlbumSession.Shared.Count);
        }
    }
}