using System;
using DarkSpace.Core.Photo;
using DarkSpace.UI.Gameplay.Hub;
using Godot;

namespace DarkSpace.UI.Gameplay.Photo;

/// <summary>
/// Слой оформления кадра фоторежима (640×480): рамка, стикер, логотип с версией и штамп позы
/// колобка. Рисуется процедурно в <see cref="_Draw"/> без внешних ассетов.
/// </summary>
/// <remarks>
/// <para>
/// В отличие от панели подсказок, этот слой остаётся видимым на время захвата кадра, поэтому
/// рамка/логотип/штамп попадают в PNG «как видно» — это осознанная часть открытки, а не HUD.
/// Панель галереи перекрывает слой полностью, так что открытый альбом не смешивается с кадром.
/// </para>
/// <para>
/// Стиль читается из общей <see cref="PhotoStyleState"/> фоторежима: поза, рамка, стикер,
/// логотип и видимость штампа меняются клавишами/геймпадом без пересоздания сцены.
/// </para>
/// </remarks>
public partial class PhotoFrameOverlay : Control
{
    private const float DesignWidth = 640f;
    private const float DesignHeight = 480f;
    private const float FrameInnerGap = 4f;
    private const float DefaultInset = 12f;
    private const float HoloCornerLength = 34f;
    private const float PostcardStripHeight = 26f;
    private const float ArchiveStripHeight = 22f;
    private const float StickerRadius = 11f;
    private const float StampWidth = 138f;
    private const float StampHeight = 42f;
    private const float StampBodyRadius = 11f;
    private const float LogoFontSize = 9;
    private const float StampTitleFont = 7;
    private const float StampLabelFont = 10;

    private PhotoStyleState _style = new();
    private float _time;

    /// <summary>Привязывает общий стиль фоторежима.</summary>
    /// <param name="style">Состояние стиля кадра.</param>
    public void Bind(PhotoStyleState style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        FocusMode = FocusModeEnum.None;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        ProcessMode = ProcessModeEnum.Always;
        Visible = false;
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!Visible)
        {
            return;
        }

        float dt = (float)Math.Max(0.0, delta);
        _time += dt;
        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        if (!Visible)
        {
            return;
        }

        Font? font = ThemeDB.FallbackFont;
        Vector2 size = Size;
        if (size.X < 1f || size.Y < 1f)
        {
            size = new Vector2(DesignWidth, DesignHeight);
        }

        PhotoFrameDefinition? frame = PhotoFrameCatalog.FindFrame(_style.Frame);
        if (frame is null)
        {
            return;
        }

        bool hasFrame = frame.Index != (int)PhotoFrameStyle.None;
        float inset = hasFrame ? frame.Inset : DefaultInset;
        if (hasFrame)
        {
            DrawFrame(frame, size);
        }

        DrawSticker(size, inset);
        DrawLogo(font, size, frame, inset);
        if (_style.ShowPoseStamp)
        {
            DrawPoseStamp(font, size, frame, inset);
        }
    }

    private void DrawFrame(PhotoFrameDefinition frame, Vector2 size)
    {
        Color color = ToColor(frame.Rgb, 0.86f);
        var outer = new Rect2(frame.Inset, frame.Inset, size.X - (frame.Inset * 2f), size.Y - (frame.Inset * 2f));
        if (outer.Size.X <= 4f || outer.Size.Y <= 4f)
        {
            return;
        }

        switch (_style.Frame)
        {
            case PhotoFrameStyle.Ps1:
                DrawRect(outer, color, false, frame.Thickness);
                DrawPs1Corners(outer, frame.Thickness, color);
                break;

            case PhotoFrameStyle.Holo:
                DrawRect(outer, ToColor(frame.Rgb, 0.22f), false, 1f);
                DrawHoloCorners(outer, color);
                break;

            case PhotoFrameStyle.Archive:
                DrawRect(outer, color, false, frame.Thickness);
                DrawRect(outer.Grow(-FrameInnerGap), ToColor(frame.Rgb, 0.30f), false, 1f);
                DrawLabelStrip(outer, ArchiveStripHeight, ToColor(frame.Rgb, 0.16f), ToColor(frame.Rgb, 0.55f));
                break;

            case PhotoFrameStyle.Postcard:
                DrawRect(new Rect2(outer.Position, new Vector2(outer.Size.X, frame.Thickness)), color);
                DrawRect(new Rect2(outer.Position + new Vector2(0f, outer.Size.Y - frame.Thickness), new Vector2(outer.Size.X, frame.Thickness)), color);
                DrawRect(new Rect2(outer.Position, new Vector2(frame.Thickness, outer.Size.Y)), color);
                DrawRect(new Rect2(outer.Position + new Vector2(outer.Size.X - frame.Thickness, 0f), new Vector2(frame.Thickness, outer.Size.Y)), color);
                DrawLabelStrip(outer, PostcardStripHeight, ToColor(frame.Rgb, 0.12f), ToColor(frame.Rgb, 0.45f));
                break;

            default:
                DrawRect(outer, color, false, frame.Thickness);
                DrawRect(outer.Grow(-FrameInnerGap), ToColor(frame.Rgb, 0.30f), false, 1f);
                break;
        }
    }

    private void DrawPs1Corners(Rect2 outer, float thickness, Color color)
    {
        float corner = thickness * 3f;
        DrawRect(new Rect2(outer.Position, new Vector2(corner, corner)), color);
        DrawRect(new Rect2(outer.Position + new Vector2(outer.Size.X - corner, 0f), new Vector2(corner, corner)), color);
        DrawRect(new Rect2(outer.Position + new Vector2(0f, outer.Size.Y - corner), new Vector2(corner, corner)), color);
        DrawRect(new Rect2(outer.Position + new Vector2(outer.Size.X - corner, outer.Size.Y - corner), new Vector2(corner, corner)), color);
    }

    private void DrawHoloCorners(Rect2 outer, Color color)
    {
        float length = MathF.Min(HoloCornerLength, MathF.Min(outer.Size.X, outer.Size.Y) * 0.2f);
        Vector2 tl = outer.Position;
        Vector2 tr = outer.Position + new Vector2(outer.Size.X, 0f);
        Vector2 bl = outer.Position + new Vector2(0f, outer.Size.Y);
        Vector2 br = outer.Position + outer.Size;
        DrawLine(tl, tl + new Vector2(length, 0f), color, 2f);
        DrawLine(tl, tl + new Vector2(0f, length), color, 2f);
        DrawLine(tr, tr + new Vector2(-length, 0f), color, 2f);
        DrawLine(tr, tr + new Vector2(0f, length), color, 2f);
        DrawLine(bl, bl + new Vector2(length, 0f), color, 2f);
        DrawLine(bl, bl + new Vector2(0f, -length), color, 2f);
        DrawLine(br, br + new Vector2(-length, 0f), color, 2f);
        DrawLine(br, br + new Vector2(0f, -length), color, 2f);
    }

    private void DrawLabelStrip(Rect2 outer, float height, Color fill, Color line)
    {
        float stripY = outer.Position.Y + outer.Size.Y - height;
        DrawRect(new Rect2(outer.Position.X, stripY, outer.Size.X, height), fill);
        DrawRect(new Rect2(outer.Position.X, stripY, outer.Size.X, 1f), line);
    }

    private void DrawSticker(Vector2 size, float inset)
    {
        PhotoStickerDefinition? sticker = PhotoFrameCatalog.FindSticker(_style.Sticker);
        if (sticker is null || sticker.Index == (int)PhotoStickerKind.None)
        {
            return;
        }

        float centerX = size.X - inset - StickerRadius - 8f;
        float centerY = inset + StickerRadius + 8f;
        var center = new Vector2(centerX, centerY);
        Color color = ToColor(sticker.Rgb, 0.92f);
        switch (_style.Sticker)
        {
            case PhotoStickerKind.Star:
                DrawStar(center, StickerRadius, color);
                break;

            case PhotoStickerKind.Planet:
                DrawCircle(center, StickerRadius * 0.72f, color);
                DrawArc(center, StickerRadius, 0.18f, MathF.PI - 0.18f, 18, ToColor(sticker.Rgb, 0.65f), 1.5f);
                break;

            case PhotoStickerKind.Rocket:
                DrawColoredPolygon(new[]
                {
                    center + new Vector2(0f, -StickerRadius),
                    center + new Vector2(StickerRadius * 0.6f, StickerRadius * 0.7f),
                    center + new Vector2(-StickerRadius * 0.6f, StickerRadius * 0.7f),
                }, color);
                DrawRect(new Rect2(center + new Vector2(-2f, StickerRadius * 0.7f), new Vector2(4f, 5f)), ToColor(sticker.Rgb, 0.55f));
                break;

            case PhotoStickerKind.Kolobok:
                DrawKolobok(center, StickerRadius, color, PhotoPoseCatalog.DefaultPose, 0f, 1.2f);
                break;

            case PhotoStickerKind.Heart:
                DrawCircle(center + new Vector2(-StickerRadius * 0.4f, -StickerRadius * 0.2f), StickerRadius * 0.55f, color);
                DrawCircle(center + new Vector2(StickerRadius * 0.4f, -StickerRadius * 0.2f), StickerRadius * 0.55f, color);
                DrawColoredPolygon(new[]
                {
                    center + new Vector2(-StickerRadius * 0.92f, StickerRadius * 0.05f),
                    center + new Vector2(StickerRadius * 0.92f, StickerRadius * 0.05f),
                    center + new Vector2(0f, StickerRadius * 0.95f),
                }, color);
                break;
        }
    }

    private void DrawStar(Vector2 center, float radius, Color color)
    {
        var points = new Vector2[10];
        for (int i = 0; i < points.Length; i++)
        {
            float angle = (-MathF.PI * 0.5f) + (i * MathF.PI / 5f);
            float r = (i & 1) == 0 ? radius : radius * 0.45f;
            points[i] = center + new Vector2(MathF.Cos(angle) * r, MathF.Sin(angle) * r);
        }

        DrawColoredPolygon(points, color);
    }

    private void DrawLogo(Font font, Vector2 size, PhotoFrameDefinition frame, float inset)
    {
        string text = PhotoBranding.LogoText(_style.Logo);
        if (text.Length == 0)
        {
            return;
        }

        float fontSize = LogoFontSize;
        Vector2 measured = font.GetStringSize(text, HorizontalAlignment.Left, -1f, (int)fontSize);
        float stripLift = frame.LabelStrip ? frame.Thickness + 4f : 0f;
        float x = size.X - inset - 12f - measured.X;
        float y = size.Y - inset - 10f - stripLift;
        var position = new Vector2(x, y);
        DrawString(font, position + new Vector2(1f, 1f), text, HorizontalAlignment.Left, -1f, (int)fontSize, new Color(0f, 0f, 0f, 0.55f));
        DrawString(font, position, text, HorizontalAlignment.Left, -1f, (int)fontSize, new Color(0.88f, 0.95f, 1f, 0.88f));
    }

    private void DrawPoseStamp(Font font, Vector2 size, PhotoFrameDefinition frame, float inset)
    {
        PhotoPoseDefinition pose = PhotoPoseCatalog.Find(_style.Pose) ?? PhotoPoseCatalog.Default;
        float phase = PhotoPoseCatalog.Phase(pose, _time);
        Color accent = ToColor(pose.Rgb, 0.95f);
        float lift = frame.LabelStrip ? (frame.Inset + 22f) : 0f;
        float x = inset + 12f;
        float y = size.Y - inset - 12f - StampHeight - lift;
        var card = new Rect2(x, y, StampWidth, StampHeight);
        DrawRect(card, new Color(0.012f, 0.02f, 0.04f, 0.72f));
        DrawRect(card, ToColor(pose.Rgb, 0.55f), false, 1f);
        DrawRect(new Rect2(card.Position, new Vector2(3f, card.Size.Y)), accent);

        var bodyCenter = new Vector2(card.Position.X + 22f, card.Position.Y + (StampHeight * 0.5f));
        float bob = pose.Motion is PhotoPoseMotion.Dancing or PhotoPoseMotion.Waving
            ? MathF.Sin(phase * MathF.Tau) * 1.6f
            : 0f;
        DrawKolobok(bodyCenter + new Vector2(0f, bob), StampBodyRadius, accent, _style.Pose, phase, 1f);

        DrawString(
            font,
            new Vector2(card.Position.X + 42f, card.Position.Y + 15f),
            "ПОЗА",
            HorizontalAlignment.Left,
            -1f,
            (int)StampTitleFont,
            new Color(0.62f, 0.76f, 0.86f, 0.9f));
        DrawString(
            font,
            new Vector2(card.Position.X + 42f, card.Position.Y + 31f),
            StationHubUiTheme.FitSingleLine(font, pose.ShortLabel, StampWidth - 50f, (int)StampLabelFont),
            HorizontalAlignment.Left,
            -1f,
            (int)StampLabelFont,
            accent);
    }

    /// <summary>
    /// Рисует процедурного колобка в позе: тело, глаза, рот, руки и ноги. Фаза цикла
    /// детерминирована (<see cref="PhotoPoseCatalog.Phase(PhotoPoseDefinition, double)"/>),
    /// поэтому кадр воспроизводим.
    /// </summary>
    private void DrawKolobok(Vector2 center, float radius, Color color, PhotoPoseId pose, float phase, float detail)
    {
        PhotoPoseMotion motion = (PhotoPoseCatalog.Find(pose) ?? PhotoPoseCatalog.Default).Motion;
        float wave = MathF.Sin(phase * MathF.Tau);
        DrawCircle(center, radius, color);

        float eyeOffset = radius * 0.34f;
        float eyeRadius = MathF.Max(1f, radius * 0.11f * detail);
        DrawCircle(center + new Vector2(-eyeOffset, -radius * 0.18f), eyeRadius, new Color(0.05f, 0.06f, 0.09f, 0.92f));
        DrawCircle(center + new Vector2(eyeOffset, -radius * 0.18f), eyeRadius, new Color(0.05f, 0.06f, 0.09f, 0.92f));

        float mouthWidth = MathF.Max(2f, radius * 0.42f);
        float mouthY = center.Y + (radius * 0.32f);
        DrawLine(
            new Vector2(center.X - (mouthWidth * 0.5f), mouthY),
            new Vector2(center.X + (mouthWidth * 0.5f), mouthY + (motion == PhotoPoseMotion.Laughing ? -radius * 0.14f : 0f)),
            new Color(0.05f, 0.06f, 0.09f, 0.85f),
            MathF.Max(1f, radius * 0.09f));

        float armLength = radius * (detail > 1f ? 1.35f : 1.05f);
        var leftShoulder = center + new Vector2(-radius * 0.82f, radius * 0.05f);
        var rightShoulder = center + new Vector2(radius * 0.82f, radius * 0.05f);
        Vector2 leftHand = motion switch
        {
            PhotoPoseMotion.Waving => leftShoulder + new Vector2(-armLength * 0.9f, (-armLength * 0.8f) + (wave * armLength * 0.35f)),
            PhotoPoseMotion.Pointing => leftShoulder + new Vector2(-armLength, -armLength * 0.12f),
            PhotoPoseMotion.Dancing => leftShoulder + new Vector2(-armLength * 0.75f, (wave * armLength * 0.7f) - (armLength * 0.2f)),
            PhotoPoseMotion.Laughing => leftShoulder + new Vector2(-armLength * 0.55f, -armLength * 0.6f),
            _ => leftShoulder + new Vector2(-armLength * 0.45f, armLength * 0.75f),
        };
        Vector2 rightHand = motion switch
        {
            PhotoPoseMotion.ThumbsUp => rightShoulder + new Vector2(armLength * 0.55f, -armLength * 0.95f),
            PhotoPoseMotion.Saluting => rightShoulder + new Vector2(armLength * 0.4f, -armLength * 0.75f),
            PhotoPoseMotion.Peace => rightShoulder + new Vector2(armLength * 0.6f, -armLength * 0.9f),
            PhotoPoseMotion.Dancing => rightShoulder + new Vector2(armLength * 0.75f, (-wave * armLength * 0.7f) + (armLength * 0.2f)),
            PhotoPoseMotion.Bowing => rightShoulder + new Vector2(armLength * 0.5f, armLength * 0.55f),
            _ => rightShoulder + new Vector2(armLength * 0.45f, armLength * 0.75f),
        };
        var ink = new Color(0.06f, 0.07f, 0.10f, 0.75f);
        DrawLine(leftShoulder, leftHand, ink, MathF.Max(1f, radius * 0.16f));
        DrawLine(rightShoulder, rightHand, ink, MathF.Max(1f, radius * 0.16f));

        if (motion == PhotoPoseMotion.Sitting && detail >= 1f)
        {
            DrawLine(center + new Vector2(-radius * 0.4f, radius * 0.9f), center + new Vector2(-radius * 0.4f, radius * 1.35f), ink, MathF.Max(1f, radius * 0.16f));
            DrawLine(center + new Vector2(radius * 0.4f, radius * 0.9f), center + new Vector2(radius * 0.4f, radius * 1.35f), ink, MathF.Max(1f, radius * 0.16f));
            DrawLine(center + new Vector2(-radius * 0.9f, radius * 1.35f), center + new Vector2(radius * 0.9f, radius * 1.35f), ink, MathF.Max(1f, radius * 0.12f));
        }
        else
        {
            DrawLine(center + new Vector2(-radius * 0.42f, radius * 0.9f), center + new Vector2(-radius * 0.52f, radius * 1.28f), ink, MathF.Max(1f, radius * 0.16f));
            DrawLine(center + new Vector2(radius * 0.42f, radius * 0.9f), center + new Vector2(radius * 0.52f, radius * 1.28f), ink, MathF.Max(1f, radius * 0.16f));
        }
    }

    private static Color ToColor(uint rgb, float alpha) => new(
        ((rgb >> 16) & 0xFF) / 255f,
        ((rgb >> 8) & 0xFF) / 255f,
        (rgb & 0xFF) / 255f,
        alpha);
}