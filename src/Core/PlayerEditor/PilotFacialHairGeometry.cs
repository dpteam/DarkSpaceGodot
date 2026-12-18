using System;
using System.Collections.Generic;

namespace DarkSpace.Core.PlayerEditor;

/// <summary>Часть волос на лице пилота-колобка.</summary>
public enum PilotFacialHairPart
{
    /// <summary>Усы: пара горизонтальных сегментов под глазами.</summary>
    Mustache = 0,

    /// <summary>Завиток на конце уса (только у пышных усов).</summary>
    Curl = 1,

    /// <summary>Борода на подбородке.</summary>
    Beard = 2,
}

/// <summary>Тон волос на лице: основной и светлый (усы поверх бороды читаются отдельно).</summary>
public enum PilotFacialHairTone
{
    /// <summary>Основной (тёмный) тон волос.</summary>
    Dark = 0,

    /// <summary>Светлый тон верхнего слоя.</summary>
    Light = 1,
}

/// <summary>
/// Один эллипсоид волос на лице в координатах узла лица: центр лица — <c>(0, 0, 0)</c>,
/// <c>+Z</c> — вперёд (лицо смотрит в камеру превью), единицы — как у тела колобка.
/// </summary>
/// <param name="Part">Часть волос (усы, завиток, борода).</param>
/// <param name="Tone">Тон материала.</param>
/// <param name="X">Смещение центра по X (влево/вправо).</param>
/// <param name="Y">Смещение центра по Y (вверх/вниз; лицо растёт вверх).</param>
/// <param name="Z">Глубина центра: всегда впереди поверхности головы в этой точке.</param>
/// <param name="RadiusX">Радиус эллипсоида по X.</param>
/// <param name="RadiusY">Радиус эллипсоида по Y.</param>
/// <param name="RadiusZ">Радиус эллипсоида по Z.</param>
public readonly record struct PilotFacialHairPiece(
    PilotFacialHairPart Part,
    PilotFacialHairTone Tone,
    float X,
    float Y,
    float Z,
    float RadiusX,
    float RadiusY,
    float RadiusZ);

/// <summary>
/// Метрики головы колобка для посадки волос на лице (в единицах тела: радиус тела = 0.44).
/// </summary>
/// <param name="BodyWidth">Полуширина тела по X (с учётом толщины и формы).</param>
/// <param name="BodyHeight">Полувысота тела по Y (с учётом формы).</param>
/// <param name="BodyDepth">ПолуГлубина тела по Z (с учётом толщины).</param>
/// <param name="FaceCenterY">Смещение узла лица относительно центра тела (<c>0.20 · BodyHeight</c>).</param>
/// <param name="HasFacePatch">Есть ли светлое «лицо» (скафандр и роба); у комбинезона и брони его нет.</param>
/// <param name="DarkVisor">Есть ли тёмный визор (скафандр или очки-визор).</param>
public readonly record struct PilotHeadMetrics(
    float BodyWidth,
    float BodyHeight,
    float BodyDepth,
    float FaceCenterY,
    bool HasFacePatch,
    bool DarkVisor);

/// <summary>
/// Чистая геометрия волос на лице: где именно рисовать усы и бороду для выбранного id косметики.
/// </summary>
/// <remarks>
/// <para>
/// Зачем отдельный расчёт: раньше усы и борода ставились на глубину, выведенную из <em>глубины тела</em>
/// (<c>0.84 · BodyDepth</c> для бороды, <c>0.99 · BodyDepth</c> для усов без визора). Голова колобка —
/// это шар радиусом <c>BodyDepth</c>, поэтому при комбинезоне и броне (у них нет светлого «лица» и
/// визора) волосы оказывались <em>внутри</em> головы: наружу выступала тонкая полоска, и выбор
/// «усы/борода» выглядел как «ничего не применилось». Теперь глубина каждой части считается от
/// фактической поверхности головы в её точке (тело, «лицо», визор) плюс гарантированный выступ
/// <see cref="ProtrusionFactor"/> · радиус глаза, поэтому волосы видны при любой одежде, форме тела и
/// масштабе головы.
/// </para>
/// <para>
/// Модуль без Godot-типов и без случайных чисел: результат детерминирован, пригоден для unit-тестов и
/// используется и превью редактора (<c>PilotAvatar3D</c>), и игровым ригом (<c>PilotRigAppearance</c>),
/// чтобы геометрия бороды и усов не расходилась между редактором и хабом/интерьером/поверхностью.
/// </para>
/// </remarks>
public static class PilotFacialHairGeometry
{
    /// <summary>Радиус глаза как доля полуширины тела (общая константа модели).</summary>
    public const float EyeRadiusFactor = 0.17f;

    /// <summary>Смещение усов вниз от центра глаз (в радиусах глаза).</summary>
    public const float MustacheOffsetFactor = 1.55f;

    /// <summary>Смещение бороды вниз от центра глаз (в радиусах глаза).</summary>
    public const float BeardOffsetFactor = 2.55f;

    /// <summary>
    /// Гарантированный выступ волос впереди поверхности головы (в радиусах глаза). Меньше — волосы
    /// утопают в голове и исчезают на комбинезоне/броне; больше — «накладные» усы отрываются от лица.
    /// </summary>
    public const float ProtrusionFactor = 0.30f;

    private const float PatchCenterDepth = 0.70f;
    private const float PatchWidthFactor = 0.66f;
    private const float PatchHeightFactor = 0.46f;
    private const float PatchDepthFactor = 0.34f;
    private const float VisorCenterDepth = 0.80f;
    private const float VisorWidthFactor = 0.58f;
    private const float VisorHeightFactor = 0.275f;
    private const float VisorDepthFactor = 0.30f;

    private static readonly PilotFacialHairPiece[] NoPieces = Array.Empty<PilotFacialHairPiece>();

    /// <summary>Радиус глаза для переданных метрик головы.</summary>
    /// <param name="head">Метрики головы.</param>
    /// <returns>Радиус глаза в единицах тела.</returns>
    public static float EyeRadius(PilotHeadMetrics head) => MathF.Max(0f, head.BodyWidth) * EyeRadiusFactor;

    /// <summary>
    /// Собирает эллипсоиды волос для выбранного id слота <see cref="PilotCosmeticSlot.Mustache"/>.
    /// </summary>
    /// <param name="mustacheId">Идентификатор из <see cref="PilotCosmeticCatalog"/> (может быть <see langword="null"/>).</param>
    /// <param name="head">Метрики головы текущей модели.</param>
    /// <returns>
    /// Список частей в порядке рисования; пустой для «без усов», неизвестного id и некорректных
    /// (NaN/∞/неположительных) метрик. Метод детерминирован и не бросает исключений.
    /// </returns>
    public static IReadOnlyList<PilotFacialHairPiece> Build(string? mustacheId, PilotHeadMetrics head)
    {
        if (!IsUsable(head))
        {
            return NoPieces;
        }

        PilotCosmeticItem? item = PilotCosmeticCatalog.Find(PilotCosmeticSlot.Mustache, mustacheId);
        if (item is null || item.Id == PilotCosmeticCatalog.MustacheNone)
        {
            return NoPieces;
        }

        return item.Id switch
        {
            "mustache_thin" => BuildThin(head),
            "mustache_handlebar" => BuildHandlebar(head, PilotFacialHairTone.Dark),
            "mustache_beard" => BuildBeard(head),
            _ => NoPieces,
        };
    }

    /// <summary>
    /// Глубина передней поверхности головы в точке <paramref name="x"/>/<paramref name="y"/> координат лица:
    /// максимум из тела, светлого «лица» (если есть) и визора (если есть).
    /// </summary>
    /// <param name="head">Метрики головы.</param>
    /// <param name="x">Смещение точки по X от центра лица.</param>
    /// <param name="y">Смещение точки по Y от центра лица.</param>
    /// <returns>
    /// Z передней поверхности; <c>0.98 · BodyDepth</c>, если точка вне силуэта головы или метрики битые —
    /// так волосы на краю силуэта не «проваливаются» в голову.
    /// </returns>
    public static float FaceSurfaceZ(PilotHeadMetrics head, float x, float y)
    {
        if (!IsUsable(head))
        {
            return 0f;
        }

        // Тело: центр в координатах лица смещён вниз на FaceCenterY.
        float body = EllipsoidFrontZ(x, y + head.FaceCenterY, head.BodyWidth, head.BodyHeight, head.BodyDepth, 0f);
        float front = body;
        if (head.HasFacePatch)
        {
            float patch = EllipsoidFrontZ(
                x,
                y,
                head.BodyWidth * PatchWidthFactor,
                head.BodyHeight * PatchHeightFactor,
                head.BodyDepth * PatchDepthFactor,
                head.BodyDepth * PatchCenterDepth);
            front = MathF.Max(front, patch);
        }

        if (head.DarkVisor)
        {
            float visor = EllipsoidFrontZ(
                x,
                y,
                head.BodyWidth * VisorWidthFactor,
                head.BodyHeight * VisorHeightFactor,
                head.BodyDepth * VisorDepthFactor,
                head.BodyDepth * VisorCenterDepth);
            front = MathF.Max(front, visor);
        }

        return float.IsNaN(front) ? head.BodyDepth * 0.98f : front;
    }

    /// <summary>
    /// Проверяет, что id слота усов описывает видимые волосы (не «без усов» и не мусор).
    /// </summary>
    /// <param name="mustacheId">Идентификатор из каталога косметики.</param>
    /// <returns><see langword="true"/>, если для id строится непустой набор частей.</returns>
    public static bool HasGeometry(string? mustacheId)
        => PilotCosmeticCatalog.Find(PilotCosmeticSlot.Mustache, mustacheId) is { } item
            && item.Id != PilotCosmeticCatalog.MustacheNone;

    private static IReadOnlyList<PilotFacialHairPiece> BuildThin(PilotHeadMetrics head)
    {
        float eyeR = EyeRadius(head);
        float y = -MustacheOffsetFactor * eyeR;
        return new[]
        {
            Piece(head, PilotFacialHairPart.Mustache, PilotFacialHairTone.Dark, -0.55f * eyeR, y, 0.72f * eyeR, 0.16f * eyeR, 0.24f * eyeR),
            Piece(head, PilotFacialHairPart.Mustache, PilotFacialHairTone.Dark, 0.55f * eyeR, y, 0.72f * eyeR, 0.16f * eyeR, 0.24f * eyeR),
        };
    }

    private static IReadOnlyList<PilotFacialHairPiece> BuildHandlebar(PilotHeadMetrics head, PilotFacialHairTone tone)
    {
        float eyeR = EyeRadius(head);
        float y = -MustacheOffsetFactor * eyeR;
        return new[]
        {
            Piece(head, PilotFacialHairPart.Mustache, tone, -0.65f * eyeR, y, 0.90f * eyeR, 0.30f * eyeR, 0.30f * eyeR),
            Piece(head, PilotFacialHairPart.Mustache, tone, 0.65f * eyeR, y, 0.90f * eyeR, 0.30f * eyeR, 0.30f * eyeR),
            Piece(head, PilotFacialHairPart.Curl, tone, -1.55f * eyeR, y + (0.16f * eyeR), 0.30f * eyeR, 0.30f * eyeR, 0.30f * eyeR),
            Piece(head, PilotFacialHairPart.Curl, tone, 1.55f * eyeR, y + (0.16f * eyeR), 0.30f * eyeR, 0.30f * eyeR, 0.30f * eyeR),
        };
    }

    private static IReadOnlyList<PilotFacialHairPiece> BuildBeard(PilotHeadMetrics head)
    {
        float eyeR = EyeRadius(head);
        var pieces = new List<PilotFacialHairPiece>(5)
        {
            Piece(
                head,
                PilotFacialHairPart.Beard,
                PilotFacialHairTone.Dark,
                0f,
                -BeardOffsetFactor * eyeR,
                0.42f * head.BodyWidth,
                1.28f * eyeR,
                0.24f * head.BodyDepth),
        };
        pieces.AddRange(BuildHandlebar(head, PilotFacialHairTone.Light));
        return pieces;
    }

    private static PilotFacialHairPiece Piece(
        PilotHeadMetrics head,
        PilotFacialHairPart part,
        PilotFacialHairTone tone,
        float x,
        float y,
        float radiusX,
        float radiusY,
        float radiusZ)
    {
        float z = FaceSurfaceZ(head, x, y) + (ProtrusionFactor * EyeRadius(head));
        return new PilotFacialHairPiece(part, tone, x, y, z, radiusX, radiusY, radiusZ);
    }

    private static float EllipsoidFrontZ(float x, float y, float radiusX, float radiusY, float radiusZ, float centerZ)
    {
        if (radiusX <= 0f || radiusY <= 0f || radiusZ <= 0f)
        {
            return float.NaN;
        }

        float nx = x / radiusX;
        float ny = y / radiusY;
        float inside = 1f - (nx * nx) - (ny * ny);
        return inside <= 0f ? float.NaN : centerZ + (radiusZ * MathF.Sqrt(inside));
    }

    private static bool IsUsable(PilotHeadMetrics head)
        => float.IsFinite(head.BodyWidth)
            && float.IsFinite(head.BodyHeight)
            && float.IsFinite(head.BodyDepth)
            && float.IsFinite(head.FaceCenterY)
            && head.BodyWidth > 0f
            && head.BodyHeight > 0f
            && head.BodyDepth > 0f;
}