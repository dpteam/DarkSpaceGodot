using System;
using System.Collections.Generic;
using DarkSpace.Core.PlayerEditor;
using Godot;

namespace DarkSpace.Gameplay.Visuals;

/// <summary>
/// Процедурная low-poly 3D-модель колобка-пилота по <see cref="PilotAppearance"/> для 3D-превью
/// редактора и будущих сцен (хаб/лобби/кооп). Без внешних ассетов: только примитивы Godot
/// (<see cref="SphereMesh"/>, <see cref="CapsuleMesh"/>, <see cref="CylinderMesh"/>, <see cref="BoxMesh"/>,
/// <see cref="TorusMesh"/>) и <see cref="StandardMaterial3D"/>.
/// </summary>
/// <remarks>
/// <para>
/// Модель собственной сборки: корень <see cref="Root"/> смотрящего в +Z (лицом к камере при yaw = 0),
/// ноги стоят на y = 0. <see cref="Apply(PilotAppearance)"/> полностью пересобирает дочернюю геометрию под текущую
/// внешность (форма, масштаб, толщина, голова, 5 цветов, 7 слотов косметики, одежда и тир отделки);
/// метод дешёвый для меню и вызывается только при реальном изменении внешности. <see cref="Advance"/>
/// оживляет модель лёгким дыханием и редким морганием.
/// </para>
/// <para>
/// При <c>lowSpec = true</c> уменьшается число сегментов сфер/цилиндров/торов для слабых устройств
/// (PS1/Compatibility/ANGLE, Mali-G31) — силуэт и косметика сохраняются.
/// </para>
/// </remarks>
public sealed class PilotAvatar3D
{
    private const float BodyRadius = 0.44f;
    private const float BodyCenterY = 0.86f;
    private const float EyeBlinkPeriod = 3.6f;
    private const float EyeBlinkPhaseOffset = 0.35f;
    private const float EyeBlinkDuration = 0.15f;

    private readonly bool _lowSpec;
    private readonly Node3D _root;
    private readonly List<(Node3D Node, Vector3 BaseScale)> _eyeGroups = new();

    private Node3D? _model;
    private Node3D? _breath;
    private Palette _mat = null!;
    private SecretCosmeticsLook _secretLook = SecretCosmeticsLook.Empty;
    private float _bw;
    private float _bh;
    private float _bd;
    private float _hs;
    private int _sphereRadial;
    private int _sphereRings;
    private int _cylSegments;
    private int _torusRings;
    private int _torusSegments;

    /// <summary>Корень модели (добавляется в 3D-сцену превью).</summary>
    public Node3D Root => _root;

    /// <summary>Создаёт пустую модель; геометрия строится вызовом <see cref="Apply(PilotAppearance)"/>.</summary>
    /// <param name="lowSpec">Упрощённая геометрия для слабых устройств.</param>
    public PilotAvatar3D(bool lowSpec = false)
    {
        _lowSpec = lowSpec;
        _root = new Node3D { Name = "PilotAvatar3D" };
    }

    /// <summary>
    /// Пересобирает модель по внешности пилота. Внешность копируется и нормализуется; исходный
    /// объект не изменяется. Метод детерминирован и не использует случайных чисел.
    /// </summary>
    /// <param name="appearance">Внешность пилота.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="appearance"/> равен <see langword="null"/>.</exception>
    public void Apply(PilotAppearance appearance) => Apply(appearance, null);

    /// <summary>
    /// Пересобирает модель по внешности и надетым секретным предметам. Набор цветов перекрашивает
    /// копию внешности только для отрисовки (профиль не меняется), шлем/визор/патч добавляют
    /// процедурную геометрию поверх обычной косметики.
    /// </summary>
    /// <param name="appearance">Внешность пилота.</param>
    /// <param name="secrets">Коллекция находок (может быть <see langword="null"/> — без секретов).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="appearance"/> равен <see langword="null"/>.</exception>
    public void Apply(PilotAppearance appearance, SecretCosmeticsState? secrets)
    {
        ArgumentNullException.ThrowIfNull(appearance);
        var a = appearance.Clone();
        a.Normalize();
        _secretLook = SecretCosmeticsCatalog.Resolve(secrets);
        SecretCosmeticsCatalog.ApplyPalette(a, _secretLook.Palette);

        Clear();
        _mat = Palette.Create(a);
        _bw = BodyRadius * a.BodyThickness * ShapeWidthFactor(a.Shape);
        _bh = BodyRadius * ShapeHeightFactor(a.Shape);
        _bd = BodyRadius * a.BodyThickness * 0.92f;
        _hs = a.HeadScale;
        _sphereRadial = _lowSpec ? 8 : 16;
        _sphereRings = _lowSpec ? 4 : 8;
        _cylSegments = _lowSpec ? 8 : 12;
        _torusRings = _lowSpec ? 10 : 18;
        _torusSegments = _lowSpec ? 4 : 6;

        _model = new Node3D { Name = "BodyScale", Scale = Vector3.One * a.BodyScale };
        _root.AddChild(_model);
        _breath = new Node3D { Name = "Breath" };
        _model.AddChild(_breath);

        BuildLegsAndBoots(a);
        BuildOutfitBody(a);
        BuildBackpack(a);
        BuildCloak(a);
        BuildArms(a);
        BuildFace(a);
        BuildEmblem(a);
        BuildCross(a);
        BuildTierPips(a);
        BuildTierTrim(a);
        BuildHat(a);
        BuildAntenna(a);
        BuildSecretHelmet();
        BuildSecretPatch(a);
    }

    /// <summary>
    /// Анимирует лёгкое дыхание и редкое моргание модели. Не влияет на камеру и внешность.
    /// </summary>
    /// <param name="seconds">Время анимации, с.</param>
    public void Advance(float seconds)
    {
        if (!float.IsFinite(seconds))
        {
            return;
        }

        if (_breath is not null)
        {
            float wave = MathF.Sin(seconds * 1.8f);
            _breath.Scale = new Vector3(1.0f + (wave * 0.004f), 1.0f + (wave * 0.009f), 1.0f);
        }

        float blinkPhase = (seconds + EyeBlinkPhaseOffset) % EyeBlinkPeriod;
        float blink = blinkPhase > (EyeBlinkPeriod - EyeBlinkDuration) ? 0.14f : 1.0f;
        for (int i = 0; i < _eyeGroups.Count; i++)
        {
            (Node3D node, Vector3 baseScale) = _eyeGroups[i];
            if (IsInstanceValid(node))
            {
                node.Scale = new Vector3(baseScale.X, baseScale.Y * blink, baseScale.Z);
            }
        }
    }

    private static bool IsInstanceValid(GodotObject? obj) => GodotObject.IsInstanceValid(obj);

    private void Clear()
    {
        _eyeGroups.Clear();
        if (_model is not null)
        {
            _root.RemoveChild(_model);
            _model.QueueFree();
            _model = null;
        }

        _breath = null;
    }

    // ------------------------------------------------------------------ Тело, ноги, ботинки

    private void BuildLegsAndBoots(PilotAppearance a)
    {
        Node3D parent = _breath!;
        float widthScale = _bw / BodyRadius;
        float legX = 0.155f * MathF.Max(0.88f, widthScale);
        Color bootColor = a.Outfit == PilotOutfitKind.Robe ? Darken(_mat.Boot.AlbedoColor, 0.82f) : _mat.Boot.AlbedoColor;
        StandardMaterial3D bootMat = _mat.Remap(bootColor);

        float legRadius = 0.085f * MathF.Max(0.92f, widthScale);
        Color legColor = a.Outfit switch
        {
            PilotOutfitKind.Jumpsuit => _mat.Suit.AlbedoColor,
            PilotOutfitKind.Robe => _mat.Robe.AlbedoColor,
            _ => _mat.SuitDark.AlbedoColor,
        };
        StandardMaterial3D legMat = _mat.Remap(legColor);

        foreach (float side in new[] { -1.0f, 1.0f })
        {
            AddCapsule(
                parent,
                "Leg",
                new Vector3(side * legX, 0.30f, 0.0f),
                legRadius,
                0.36f,
                legMat);
            AddBox(parent, "Boot", new Vector3(side * legX, 0.068f, 0.055f), new Vector3(0.20f, 0.115f, 0.30f), bootMat);
            AddBox(
                parent,
                "BootSole",
                new Vector3(side * legX, 0.019f, 0.062f),
                new Vector3(0.215f, 0.036f, 0.325f),
                _mat.BootSole);
            AddCylinder(
                parent,
                "BootCuff",
                new Vector3(side * legX, 0.128f, 0.015f),
                legRadius * 1.16f,
                legRadius * 1.20f,
                0.05f,
                _mat.Remap(Darken(bootColor, 0.72f)));
        }
    }

    private void BuildOutfitBody(PilotAppearance a)
    {
        Node3D parent = _breath!;
        Color bodyColor = a.Outfit switch
        {
            PilotOutfitKind.Suit => _mat.Suit.AlbedoColor,
            PilotOutfitKind.Robe => _mat.Suit.AlbedoColor,
            _ => _mat.Primary.AlbedoColor,
        };
        StandardMaterial3D bodyMat = _mat.Remap(bodyColor);

        // Основа — эллипсоид колобка; толщина/форма заложены в _bw/_bh/_bd.
        AddEllipsoid(parent, "Body", new Vector3(0f, BodyCenterY, 0f), new Vector3(_bw, _bh, _bd), bodyMat);
        if (a.Shape == PilotBodyShape.Pear)
        {
            AddEllipsoid(
                parent,
                "BodyBelly",
                new Vector3(0f, BodyCenterY - (_bh * 0.26f), 0f),
                new Vector3(_bw * 1.02f, _bh * 0.66f, _bd * 1.02f),
                bodyMat);
        }

        switch (a.Outfit)
        {
            case PilotOutfitKind.Suit:
                BuildSuit(parent);
                break;
            case PilotOutfitKind.Jumpsuit:
                BuildJumpsuit(parent);
                break;
            case PilotOutfitKind.Armor:
                BuildArmor(parent);
                break;
            case PilotOutfitKind.Robe:
                BuildRobe(parent);
                break;
        }
    }

    private void BuildSuit(Node3D parent)
    {
        float beltY = BodyCenterY - (_bh * 0.50f);
        AddBodyRing(parent, "Belt", beltY, 1.5f, _mat.SuitDark, 1.02f);
        AddBodyRing(parent, "BeltTrim", beltY, 0.7f, _mat.Remap(Darken(_mat.Suit.AlbedoColor, 0.45f)), 1.035f);
        float surface = FrontZ(0f, beltY);
        AddBox(
            parent,
            "Buckle",
            new Vector3(0f, beltY, surface + 0.05f),
            new Vector3(0.10f, 0.075f, 0.045f),
            _mat.Accent);
        AddBox(
            parent,
            "BuckleCore",
            new Vector3(0f, beltY, surface + 0.075f),
            new Vector3(0.045f, 0.04f, 0.02f),
            _mat.DarkInk);
        AddBodyRing(parent, "Collar", BodyCenterY + (_bh * 0.58f), 1.1f, _mat.Accent, 1.015f);
    }

    private void BuildJumpsuit(Node3D parent)
    {
        AddEllipsoid(
            parent,
            "Bib",
            new Vector3(0f, BodyCenterY - (_bh * 0.34f), _bd * 0.52f),
            new Vector3(_bw * 0.74f, _bh * 0.50f, _bd * 0.52f),
            _mat.Suit);
        float zipperY = BodyCenterY - (_bh * 0.30f);
        AddBox(
            parent,
            "Zipper",
            new Vector3(0f, zipperY, _bd * 1.055f),
            new Vector3(0.035f, _bh * 0.60f, 0.028f),
            _mat.Accent);
        AddBox(
            parent,
            "ZipperPull",
            new Vector3(0f, zipperY + (_bh * 0.18f), _bd * 1.075f),
            new Vector3(0.065f, 0.055f, 0.025f),
            _mat.Steel);
        AddEllipsoid(
            parent,
            "Pocket",
            new Vector3(-_bw * 0.42f, BodyCenterY - (_bh * 0.40f), _bd * 0.86f),
            new Vector3(_bw * 0.18f, _bh * 0.13f, _bd * 0.14f),
            _mat.SuitDark);
        AddEllipsoid(
            parent,
            "Pocket",
            new Vector3(_bw * 0.42f, BodyCenterY - (_bh * 0.40f), _bd * 0.86f),
            new Vector3(_bw * 0.18f, _bh * 0.13f, _bd * 0.14f),
            _mat.SuitDark);
        float beltY = BodyCenterY - (_bh * 0.62f);
        AddBodyRing(parent, "Belt", beltY, 1.3f, _mat.SuitDark, 1.02f);
        AddBox(
            parent,
            "Buckle",
            new Vector3(0f, beltY, FrontZ(0f, beltY) + 0.05f),
            new Vector3(0.08f, 0.06f, 0.04f),
            _mat.Accent);
    }

    private void BuildArmor(Node3D parent)
    {
        AddEllipsoid(
            parent,
            "ChestPlate",
            new Vector3(0f, BodyCenterY - (_bh * 0.14f), _bd * 0.48f),
            new Vector3(_bw * 0.82f, _bh * 0.56f, _bd * 0.56f),
            _mat.Suit);
        AddEllipsoid(
            parent,
            "ChestPlateInset",
            new Vector3(0f, BodyCenterY - (_bh * 0.08f), _bd * 0.74f),
            new Vector3(_bw * 0.44f, _bh * 0.30f, _bd * 0.34f),
            _mat.SuitLight);
        float waistY = BodyCenterY - (_bh * 0.55f);
        AddBodyRing(parent, "Waist", waistY, 1.8f, _mat.SuitDark, 1.02f);
        AddBodyRing(parent, "WaistTrim", waistY, 0.7f, _mat.Accent, 1.04f);
        float waistSurface = FrontZ(0f, waistY);
        AddBox(
            parent,
            "WaistStud",
            new Vector3(-_bw * 0.34f, waistY, waistSurface + 0.045f),
            new Vector3(0.045f, 0.045f, 0.03f),
            _mat.Accent);
        AddBox(
            parent,
            "WaistStud",
            new Vector3(_bw * 0.34f, waistY, waistSurface + 0.045f),
            new Vector3(0.045f, 0.045f, 0.03f),
            _mat.Accent);

        float shoulderY = BodyCenterY + (_bh * 0.46f);
        float shoulderX = (_bw * 0.98f) + 0.02f;
        foreach (float side in new[] { -1.0f, 1.0f })
        {
            AddEllipsoid(
                parent,
                "ShoulderPad",
                new Vector3(side * shoulderX, shoulderY, 0.02f),
                new Vector3(0.175f, 0.135f, 0.175f),
                _mat.SuitLight);
            AddBox(
                parent,
                "ShoulderStripe",
                new Vector3(side * shoulderX, shoulderY + 0.115f, 0.02f),
                new Vector3(0.13f, 0.03f, 0.15f),
                _mat.Accent);
            AddEllipsoid(
                parent,
                "KneePad",
                new Vector3(side * 0.155f * MathF.Max(0.88f, _bw / BodyRadius), 0.31f, 0.10f),
                new Vector3(0.10f, 0.105f, 0.075f),
                _mat.SuitDark);
        }
    }

    private void BuildRobe(Node3D parent)
    {
        const float skirtTopY = 0.66f;
        const float skirtBottomY = 0.13f;
        float topRadius = _bw * 0.80f;
        float bottomRadius = _bw * 1.12f;
        float height = skirtTopY - skirtBottomY;
        float centerY = (skirtTopY + skirtBottomY) * 0.5f;
        float depthScale = 0.80f;
        AddCylinder(parent, "RobeSkirt", new Vector3(0f, centerY, 0f), topRadius, bottomRadius, height, _mat.Robe, null, _cylSegments)
            .Scale = new Vector3(1.0f, 1.0f, depthScale);
        AddCylinder(
            parent,
            "RobeHem",
            new Vector3(0f, skirtBottomY + 0.03f, 0f),
            bottomRadius * 1.015f,
            bottomRadius * 1.02f,
            0.055f,
            _mat.Accent,
            null,
            _cylSegments).Scale = new Vector3(1.0f, 1.0f, depthScale);
        float slopeDegrees = -MathF.Atan2(bottomRadius - topRadius, height) * (180.0f / MathF.PI);
        float midRadius = (topRadius + bottomRadius) * 0.5f;
        AddBox(
            parent,
            "RobePlacket",
            new Vector3(0f, centerY, (midRadius * depthScale) + 0.015f),
            new Vector3(0.05f, height * 0.94f, 0.03f),
            _mat.Accent,
            new Vector3(slopeDegrees, 0f, 0f));
        AddBodyRing(parent, "RobeWaist", BodyCenterY - (_bh * 0.42f), 1.3f, _mat.SuitDark, 1.025f);
    }

    private void BuildArms(PilotAppearance a)
    {
        Node3D parent = _breath!;
        Color sleeveColor = a.Outfit switch
        {
            PilotOutfitKind.Suit => _mat.SuitDark.AlbedoColor,
            PilotOutfitKind.Jumpsuit => _mat.Suit.AlbedoColor,
            PilotOutfitKind.Armor => _mat.SuitDark.AlbedoColor,
            PilotOutfitKind.Robe => _mat.Robe.AlbedoColor,
            _ => _mat.Suit.AlbedoColor,
        };
        StandardMaterial3D sleeveMat = _mat.Remap(sleeveColor);
        float armRadius = a.Outfit == PilotOutfitKind.Robe ? 0.10f : 0.085f;
        float armHeight = a.Outfit == PilotOutfitKind.Robe ? 0.42f : 0.38f;
        float shoulderX = (_bw * 0.99f) + armRadius + 0.015f;
        float shoulderY = BodyCenterY - (_bh * 0.08f);

        foreach (float side in new[] { -1.0f, 1.0f })
        {
            float tilt = side * 10.0f;
            Vector3 armCenter = new(side * shoulderX, shoulderY - (armHeight * 0.34f), 0.03f);
            AddCapsule(
                parent,
                "Arm",
                armCenter,
                armRadius,
                armHeight,
                sleeveMat,
                new Vector3(0f, 0f, tilt));
            float handY = armCenter.Y - ((armHeight * 0.5f) - (armRadius * 1.05f)) - 0.035f;
            float handX = armCenter.X + (side * MathF.Sin(Math.Abs(tilt) * MathF.PI / 180.0f) * (armHeight * 0.34f));
            AddEllipsoid(
                parent,
                "Hand",
                new Vector3(handX, handY, 0.05f),
                new Vector3(armRadius * 1.05f, armRadius * 1.08f, armRadius * 1.05f),
                _mat.Primary);
            if (a.OutfitTier >= 2)
            {
                AddTorus(
                    parent,
                    "Cuff",
                    new Vector3(armCenter.X + (side * 0.012f), armCenter.Y - (armHeight * 0.34f), 0.035f),
                    armRadius * 0.92f,
                    armRadius * 1.26f,
                    _mat.Accent,
                    new Vector3(0f, 0f, tilt),
                    0,
                    0);
            }
        }
    }

    // ------------------------------------------------------------------ Лицо, очки, усы

    private void BuildFace(PilotAppearance a)
    {
        Node3D bodyParent = _breath!;
        float faceY = BodyCenterY + (_bh * 0.20f);
        var faceRoot = new Node3D { Name = "Face", Position = new Vector3(0f, faceY, 0f), Scale = Vector3.One * _hs };
        bodyParent.AddChild(faceRoot);

        float eyeDx = _bw * 0.30f;
        float eyeR = _bw * 0.17f;
        bool darkVisor = a.Outfit == PilotOutfitKind.Suit || a.GlassesId == "glasses_visor";

        if (a.Outfit is PilotOutfitKind.Suit or PilotOutfitKind.Robe)
        {
            AddEllipsoid(
                faceRoot,
                "FacePatch",
                new Vector3(0f, 0f, _bd * 0.70f),
                new Vector3(_bw * 0.66f, _bh * 0.46f, _bd * 0.34f),
                _mat.Primary);
        }

        if (darkVisor)
        {
            AddEllipsoid(
                faceRoot,
                "Visor",
                new Vector3(0f, 0f, _bd * 0.80f),
                new Vector3(_bw * 0.58f, _bh * 0.275f, _bd * 0.30f),
                _mat.Visor);
            bool explicitVisor = a.GlassesId == "glasses_visor";
            float trimWidth = _bw * (explicitVisor ? 0.90f : 0.66f);
            float trimY = _bh * 0.215f;
            AddBox(
                faceRoot,
                "VisorTrim",
                new Vector3(0f, trimY, _bd * 1.03f),
                new Vector3(trimWidth, eyeR * 0.24f, eyeR * 0.24f),
                _mat.Accent);
            if (explicitVisor)
            {
                AddBox(
                    faceRoot,
                    "VisorTrimLow",
                    new Vector3(0f, -trimY, _bd * 1.03f),
                    new Vector3(trimWidth * 0.86f, eyeR * 0.16f, eyeR * 0.2f),
                    _mat.Eye);
                foreach (float side in new[] { -1.0f, 1.0f })
                {
                    AddBox(
                        faceRoot,
                        "VisorSide",
                        new Vector3(side * (_bw * 0.56f), 0f, _bd * 0.86f),
                        new Vector3(eyeR * 0.2f, _bh * 0.38f, _bd * 0.22f),
                        _mat.Accent);
                }
            }
        }

        float eyeZ = darkVisor ? _bd * 1.10f : _bd * 0.99f;
        float eyeScale = darkVisor ? 0.92f : 1.0f;
        foreach (float side in new[] { -1.0f, 1.0f })
        {
            CreateEye(faceRoot, side * eyeDx, eyeZ, eyeR * eyeScale, darkVisor);
        }

        BuildMustache(faceRoot, a, eyeR, darkVisor);
        BuildGlasses(bodyParent, faceRoot, a, eyeDx, eyeR, eyeZ, faceY);
        BuildSecretVisor(faceRoot, eyeDx, eyeR, eyeZ);
    }

    private void CreateEye(Node3D parent, float x, float z, float radius, bool darkVisor)
    {
        var group = new Node3D { Name = "Eye", Position = new Vector3(x, 0f, z) };
        parent.AddChild(group);
        AddEllipsoid(
            group,
            "EyeWhite",
            new Vector3(0f, 0f, 0f),
            new Vector3(radius, radius * 0.95f, radius * 0.70f),
            _mat.Eye);
        AddEllipsoid(
            group,
            "Pupil",
            new Vector3(0f, 0f, radius * 0.56f),
            new Vector3(radius * 0.46f, radius * 0.46f, radius * 0.30f),
            _mat.DarkInk);
        AddEllipsoid(
            group,
            "Glint",
            new Vector3(-radius * 0.22f, radius * 0.28f, radius * 0.78f),
            new Vector3(radius * 0.17f, radius * 0.17f, radius * 0.11f),
            _mat.Glint);
        _eyeGroups.Add((group, Vector3.One));
        if (darkVisor)
        {
            // На тёмном визоре глаза чуть ярче, как индикаторы шлема.
            AddEllipsoid(
                group,
                "VisorGlow",
                new Vector3(0f, 0f, -radius * 0.08f),
                new Vector3(radius * 1.06f, radius * 1.02f, radius * 0.55f),
                _mat.EyeGlow);
        }
    }

    private void BuildMustache(Node3D faceRoot, PilotAppearance a, float eyeR, bool darkVisor)
    {
        string id = a.MustacheId;
        if (id == PilotCosmeticCatalog.MustacheNone || string.IsNullOrEmpty(id))
        {
            return;
        }

        float y = -eyeR * 1.55f;
        float zFace = darkVisor ? _bd * 1.12f : _bd * 0.99f;
        switch (id)
        {
            case "mustache_thin":
                foreach (float side in new[] { -1.0f, 1.0f })
                {
                    AddEllipsoid(
                        faceRoot,
                        "Mustache",
                        new Vector3(side * eyeR * 0.55f, y, zFace),
                        new Vector3(eyeR * 0.72f, eyeR * 0.16f, eyeR * 0.24f),
                        _mat.Beard);
                }

                break;
            case "mustache_handlebar":
                AddHandlebarMustache(faceRoot, y, zFace, eyeR, _mat.Beard);
                break;
            case "mustache_beard":
                AddEllipsoid(
                    faceRoot,
                    "Beard",
                    new Vector3(0f, -eyeR * 2.55f, _bd * 0.84f),
                    new Vector3(_bw * 0.42f, eyeR * 1.28f, _bd * 0.24f),
                    _mat.Beard);
                AddHandlebarMustache(faceRoot, y, zFace, eyeR, _mat.BeardLight);
                break;
        }
    }

    private void AddHandlebarMustache(Node3D parent, float y, float z, float eyeR, StandardMaterial3D mat)
    {
        foreach (float side in new[] { -1.0f, 1.0f })
        {
            AddEllipsoid(
                parent,
                "Mustache",
                new Vector3(side * eyeR * 0.65f, y, z),
                new Vector3(eyeR * 0.90f, eyeR * 0.30f, eyeR * 0.30f),
                mat);
            AddEllipsoid(
                parent,
                "MustacheCurl",
                new Vector3(side * eyeR * 1.55f, y + (eyeR * 0.16f), z),
                new Vector3(eyeR * 0.30f, eyeR * 0.30f, eyeR * 0.30f),
                mat);
        }
    }

    private void BuildGlasses(
        Node3D bodyParent,
        Node3D faceRoot,
        PilotAppearance a,
        float eyeDx,
        float eyeR,
        float eyeZ,
        float faceY)
    {
        string id = a.GlassesId;
        if (id == PilotCosmeticCatalog.GlassesNone || string.IsNullOrEmpty(id))
        {
            return;
        }

        float ringZ = eyeZ + (eyeR * 0.42f);
        switch (id)
        {
            case "glasses_round":
            {
                float ringR = eyeR * 1.42f;
                float tube = eyeR * 0.15f;
                foreach (float side in new[] { -1.0f, 1.0f })
                {
                    AddTorus(
                        faceRoot,
                        "RoundFrame",
                        new Vector3(side * eyeDx, 0f, ringZ),
                        ringR - tube,
                        ringR + tube,
                        _mat.GlassFrame,
                        new Vector3(90f, 0f, 0f));
                    AddBox(
                        faceRoot,
                        "RoundTemple",
                        new Vector3(side * (eyeDx + ringR + (eyeR * 0.08f)), 0f, ringZ - (_bd * 0.42f)),
                        new Vector3(eyeR * 0.16f, eyeR * 0.16f, _bd * 0.86f),
                        _mat.GlassFrame);
                }

                AddBox(
                    faceRoot,
                    "RoundBridge",
                    new Vector3(0f, 0f, ringZ),
                    new Vector3(eyeDx * 0.62f, eyeR * 0.16f, eyeR * 0.16f),
                    _mat.GlassFrame);
                break;
            }

            case "glasses_monocle":
            {
                float ringR = eyeR * 1.48f;
                float tube = eyeR * 0.17f;
                float cx = eyeDx;
                AddTorus(
                    faceRoot,
                    "Monocle",
                    new Vector3(cx, 0f, ringZ),
                    ringR - tube,
                    ringR + tube,
                    _mat.Gold,
                    new Vector3(90f, 0f, 0f));
                AddRod(
                    faceRoot,
                    "MonocleChain",
                    new Vector3(cx + (ringR * 0.72f), -ringR * 0.72f, ringZ),
                    new Vector3(cx * 0.7f, -eyeR * 4.3f, _bd * 1.0f),
                    eyeR * 0.07f,
                    _mat.Gold);
                break;
            }

            case "glasses_goggles":
            {
                float ringR = eyeR * 1.44f;
                float tube = eyeR * 0.27f;
                foreach (float side in new[] { -1.0f, 1.0f })
                {
                    AddTorus(
                        faceRoot,
                        "GoggleRim",
                        new Vector3(side * eyeDx, 0f, ringZ),
                        ringR - tube,
                        ringR + tube,
                        _mat.Steel,
                        new Vector3(90f, 0f, 0f));
                    AddCylinder(
                        faceRoot,
                        "GoggleLens",
                        new Vector3(side * eyeDx, 0f, ringZ - (eyeR * 0.05f)),
                        eyeR * 1.12f,
                        eyeR * 1.12f,
                        0.025f,
                        _mat.Visor,
                        new Vector3(90f, 0f, 0f),
                        _cylSegments);
                }

                AddBox(
                    faceRoot,
                    "GoggleBridge",
                    new Vector3(0f, 0f, ringZ),
                    new Vector3(eyeDx * 0.72f, eyeR * 0.24f, eyeR * 0.26f),
                    _mat.Accent);
                foreach (float side in new[] { -1.0f, 1.0f })
                {
                    AddBox(
                        bodyParent,
                        "GoggleStrap",
                        new Vector3(side * _bw * 0.96f, faceY, -_bd * 0.18f),
                        new Vector3(0.035f, eyeR * 0.52f * _hs, _bd * 1.16f),
                        _mat.DarkStrap);
                    AddBox(
                        faceRoot,
                        "GoggleSide",
                        new Vector3(side * _bw * 0.62f, 0f, _bd * 0.30f),
                        new Vector3(eyeR * 0.30f, eyeR * 0.50f, eyeR * 0.35f),
                        _mat.Accent);
                }

                break;
            }
        }
    }

    // ------------------------------------------------------------------ Эмблема, тир, косметика

    private void BuildEmblem(PilotAppearance a)
    {
        string id = a.EmblemId;
        if (id == PilotCosmeticCatalog.EmblemNone || string.IsNullOrEmpty(id))
        {
            return;
        }

        // Если на груди есть крестик, эмблема сдвигается на бок, чтобы не перекрывать подвеску.
        float emblemX = PilotCrossCatalog.HasCross(a.CrossId) ? _bw * 0.44f : 0f;
        var emblemRoot = new Node3D { Name = "EmblemRoot", Position = new Vector3(emblemX, 0f, 0f) };
        _breath!.AddChild(emblemRoot);
        Node3D parent = emblemRoot;
        float emblemY = BodyCenterY - (_bh * 0.10f);
        float emblemZ = a.Outfit == PilotOutfitKind.Armor
            ? _bd * 1.085f
            : FrontZ(0f, emblemY) + 0.02f;
        float badge = 0.105f * MathF.Min(1.18f, _bw / BodyRadius);
        float front = emblemZ + 0.028f;
        AddCylinder(
            parent,
            "EmblemBack",
            new Vector3(0f, emblemY, emblemZ - 0.012f),
            badge * 1.12f,
            badge * 1.12f,
            0.028f,
            _mat.EmblemBack,
            new Vector3(90f, 0f, 0f),
            10);
        AddCylinder(
            parent,
            "EmblemPlate",
            new Vector3(0f, emblemY, emblemZ + 0.005f),
            badge,
            badge,
            0.035f,
            _mat.Accent,
            new Vector3(90f, 0f, 0f),
            10);
        StandardMaterial3D ink = _mat.DarkInk;
        switch (id)
        {
            case "emblem_arch":
                AddGlyphBox(parent, emblemY, -badge * 0.34f, 0f, badge * 0.22f, badge * 0.86f, front, ink, 0f);
                AddGlyphBox(parent, emblemY, badge * 0.34f, 0f, badge * 0.22f, badge * 0.86f, front, ink, 0f);
                AddGlyphBox(parent, emblemY, 0f, badge * 0.36f, badge * 1.02f, badge * 0.22f, front, ink, 0f);
                break;
            case "emblem_cross":
                AddGlyphBox(parent, emblemY, 0f, 0f, badge * 0.30f, badge * 1.24f, front, ink, 0f);
                AddGlyphBox(parent, emblemY, 0f, badge * 0.10f, badge * 1.14f, badge * 0.30f, front, ink, 0f);
                break;
            case "emblem_gear":
                AddCylinder(
                    parent,
                    "GearBody",
                    new Vector3(0f, emblemY, front),
                    badge * 0.56f,
                    badge * 0.56f,
                    0.024f,
                    ink,
                    new Vector3(90f, 0f, 0f),
                    10);
                AddCylinder(
                    parent,
                    "GearHub",
                    new Vector3(0f, emblemY, front + 0.014f),
                    badge * 0.24f,
                    badge * 0.24f,
                    0.024f,
                    _mat.Accent,
                    new Vector3(90f, 0f, 0f),
                    8);
                for (int i = 0; i < 6; i++)
                {
                    float angle = (MathF.Tau / 6f) * i;
                    float tx = MathF.Cos(angle) * badge * 0.66f;
                    float ty = MathF.Sin(angle) * badge * 0.66f;
                    AddGlyphBox(
                        parent,
                        emblemY,
                        tx,
                        ty,
                        badge * 0.24f,
                        badge * 0.24f,
                        front,
                        ink,
                        angle * (180.0f / MathF.PI));
                }

                break;
            case "emblem_coin":
                AddTorus(
                    parent,
                    "CoinRing",
                    new Vector3(0f, emblemY, front),
                    badge * 0.42f,
                    badge * 0.68f,
                    ink,
                    new Vector3(90f, 0f, 0f),
                    0,
                    0);
                AddGlyphBox(parent, emblemY, 0f, 0f, badge * 0.16f, badge * 0.80f, front + 0.005f, ink, 0f);
                break;
            case "emblem_star":
                for (int i = 0; i < 5; i++)
                {
                    float angle = (-MathF.PI / 2f) + (i * MathF.Tau / 5f);
                    float sx = MathF.Cos(angle) * badge * 0.36f;
                    float sy = MathF.Sin(angle) * badge * 0.36f;
                    float rot = (angle * (180.0f / MathF.PI)) + 90.0f;
                    AddGlyphBox(parent, emblemY, sx, sy, badge * 0.25f, badge * 0.66f, front, ink, rot);
                }

                AddCylinder(
                    parent,
                    "StarHub",
                    new Vector3(0f, emblemY, front + 0.01f),
                    badge * 0.22f,
                    badge * 0.22f,
                    0.022f,
                    ink,
                    new Vector3(90f, 0f, 0f),
                    8);
                break;
        }
    }

    private void AddGlyphBox(
        Node3D parent,
        float centerY,
        float offsetX,
        float offsetY,
        float width,
        float height,
        float z,
        StandardMaterial3D material,
        float rotationZDegrees)
    {
        AddBox(
            parent,
            "Glyph",
            new Vector3(offsetX, centerY + offsetY, z),
            new Vector3(width, height, 0.022f),
            material,
            new Vector3(0f, 0f, rotationZDegrees));
    }

    // ------------------------------------------------------------------ Нательный крестик

    private void BuildCross(PilotAppearance a)
    {
        string id = PilotCrossCatalog.NormalizeId(a.CrossId);
        if (id == PilotCrossCatalog.Atheist)
        {
            return;
        }

        // Крестик висит по центру груди ниже лица; эмблема при этом сдвигается вбок.
        const float crossX = 0f;
        float s = MathF.Min(1.0f, MathF.Max(0.78f, (_bw / BodyRadius) * 0.92f));
        float crossY = BodyCenterY - (_bh * 0.24f);
        float crossZ = a.Outfit == PilotOutfitKind.Armor ? _bd * 1.16f : FrontZ(crossX, crossY) + 0.060f;
        float topY = crossY + (0.086f * s);
        var crossRoot = new Node3D { Name = "CrossRoot", Position = new Vector3(crossX, 0f, 0f) };
        _breath!.AddChild(crossRoot);
        Node3D parent = crossRoot;

        StandardMaterial3D metal;
        StandardMaterial3D cord;
        switch (id)
        {
            case PilotCrossCatalog.OldBeliever:
                metal = _mat.Bronze;
                cord = _mat.DarkStrap;
                break;
            case PilotCrossCatalog.Architect:
                metal = _mat.Accent;
                cord = _mat.Steel;
                break;
            case PilotCrossCatalog.Amulet:
                metal = _mat.WoodLight;
                cord = _mat.DarkStrap;
                break;
            default:
                metal = _mat.Gold;
                cord = _mat.Gold;
                break;
        }

        // Шнурок/цепочка: две тонкие перекладины от шеи к подвеске.
        float neckY = crossY + (_bh * 0.27f);
        float neckX = _bw * 0.20f;
        float neckZ = FrontZ(neckX, neckY) + 0.035f;
        Vector3 cordEnd = new(0f, topY + (0.004f * s), crossZ + 0.006f);
        foreach (float side in new[] { -1.0f, 1.0f })
        {
            AddRod(
                parent,
                "CrossCord",
                new Vector3((side * neckX) - crossX, neckY, neckZ),
                cordEnd,
                0.009f * s,
                cord);
        }

        if (id == PilotCrossCatalog.Amulet)
        {
            // Крест-оберег: деревянный круглый медальон с крестом и акцентной бусиной.
            AddCylinder(
                parent,
                "AmuletDisc",
                new Vector3(0f, crossY, crossZ - 0.008f),
                0.078f * s,
                0.078f * s,
                0.024f * s,
                _mat.Wood,
                new Vector3(90f, 0f, 0f),
                _cylSegments);
            AddTorus(
                parent,
                "AmuletRim",
                new Vector3(0f, crossY, crossZ - 0.004f),
                0.070f * s,
                0.086f * s,
                _mat.WoodLight,
                new Vector3(90f, 0f, 0f));
            AddBox(parent, "AmuletCrossV", new Vector3(0f, crossY, crossZ + 0.012f), new Vector3(0.028f * s, 0.132f * s, 0.020f * s), _mat.WoodLight);
            AddBox(parent, "AmuletCrossH", new Vector3(0f, crossY + (0.012f * s), crossZ + 0.014f), new Vector3(0.086f * s, 0.028f * s, 0.020f * s), _mat.WoodLight);
            AddEllipsoid(parent, "AmuletBead", new Vector3(0f, crossY + (0.012f * s), crossZ + 0.030f), Vector3.One * (0.017f * s), _mat.Accent);
            AddEllipsoid(parent, "AmuletTopBead", new Vector3(0f, topY + (0.016f * s), crossZ + 0.010f), Vector3.One * (0.016f * s), _mat.Accent);
            return;
        }

        AddTorus(
            parent,
            "CrossBail",
            new Vector3(0f, topY + (0.010f * s), crossZ + 0.008f),
            0.012f * s,
            0.022f * s,
            metal,
            new Vector3(90f, 0f, 0f));

        switch (id)
        {
            case PilotCrossCatalog.OldBeliever:
            {
                // Старообрядческий восьмиконечный крест: три перекладины, нижняя под наклоном.
                AddBox(parent, "CrossVertical", new Vector3(0f, crossY - (0.006f * s), crossZ), new Vector3(0.034f * s, 0.206f * s, 0.024f * s), metal);
                AddBox(parent, "CrossTopBar", new Vector3(0f, crossY + (0.074f * s), crossZ), new Vector3(0.054f * s, 0.022f * s, 0.024f * s), metal);
                AddBox(parent, "CrossMiddleBar", new Vector3(0f, crossY + (0.026f * s), crossZ + (0.002f * s)), new Vector3(0.104f * s, 0.028f * s, 0.024f * s), metal);
                AddBox(
                    parent,
                    "CrossLowerBar",
                    new Vector3(0f, crossY - (0.044f * s), crossZ + (0.002f * s)),
                    new Vector3(0.072f * s, 0.022f * s, 0.024f * s),
                    metal,
                    new Vector3(0f, 0f, 20f));
                AddBox(
                    parent,
                    "CrossCenter",
                    new Vector3(0f, crossY + (0.026f * s), crossZ + (0.010f * s)),
                    new Vector3(0.032f * s, 0.032f * s, 0.024f * s),
                    _mat.Gold,
                    new Vector3(0f, 0f, 45f));
                break;
            }

            case PilotCrossCatalog.Architect:
            {
                // Архитекторский механический крест: акцентные лучи и шестигранная шестерня-гекс.
                float hy = crossY + (0.020f * s);
                AddBox(parent, "CrossVertical", new Vector3(0f, crossY, crossZ), new Vector3(0.026f * s, 0.172f * s, 0.022f * s), _mat.Accent);
                AddBox(parent, "CrossHorizontal", new Vector3(0f, hy, crossZ + (0.002f * s)), new Vector3(0.112f * s, 0.026f * s, 0.022f * s), _mat.Accent);
                foreach (float sx in new[] { -1.0f, 1.0f })
                {
                    foreach (float sy in new[] { -1.0f, 1.0f })
                    {
                        AddBox(
                            parent,
                            "CrossStud",
                            new Vector3(sx * 0.040f * s, hy + (sy * 0.040f * s), crossZ + (0.004f * s)),
                            new Vector3(0.022f * s, 0.022f * s, 0.026f * s),
                            _mat.Steel,
                            new Vector3(0f, 0f, 45f));
                    }
                }

                AddCylinder(
                    parent,
                    "CrossHex",
                    new Vector3(0f, hy, crossZ + (0.006f * s)),
                    0.050f * s,
                    0.050f * s,
                    0.030f * s,
                    _mat.Steel,
                    new Vector3(90f, 0f, 0f),
                    6);
                AddCylinder(
                    parent,
                    "CrossHexCore",
                    new Vector3(0f, hy, crossZ + (0.020f * s)),
                    0.026f * s,
                    0.026f * s,
                    0.024f * s,
                    _mat.Accent,
                    new Vector3(90f, 0f, 0f),
                    6);
                AddCylinder(
                    parent,
                    "CrossHexPin",
                    new Vector3(0f, hy, crossZ + (0.030f * s)),
                    0.012f * s,
                    0.012f * s,
                    0.020f * s,
                    _mat.DarkInk,
                    new Vector3(90f, 0f, 0f),
                    6);
                break;
            }

            case PilotCrossCatalog.Order:
            {
                // Орденский крест: расширяющиеся концы и геральдический ромб в центре.
                float hy = crossY + (0.018f * s);
                AddBox(parent, "CrossVertical", new Vector3(0f, crossY, crossZ), new Vector3(0.036f * s, 0.156f * s, 0.024f * s), _mat.Gold);
                AddBox(parent, "CrossHorizontal", new Vector3(0f, hy, crossZ + (0.002f * s)), new Vector3(0.128f * s, 0.034f * s, 0.024f * s), _mat.Gold);
                foreach (float side in new[] { -1.0f, 1.0f })
                {
                    AddBox(parent, "CrossArmSide", new Vector3(side * 0.056f * s, hy, crossZ + (0.002f * s)), new Vector3(0.044f * s, 0.072f * s, 0.026f * s), _mat.Gold);
                    AddBox(parent, "CrossArmEnd", new Vector3(0f, crossY + (side * 0.070f * s), crossZ), new Vector3(0.072f * s, 0.044f * s, 0.026f * s), _mat.Gold);
                }

                AddBox(parent, "CrossDiamond", new Vector3(0f, hy, crossZ + (0.008f * s)), new Vector3(0.086f * s, 0.086f * s, 0.026f * s), _mat.Accent, new Vector3(0f, 0f, 45f));
                AddBox(parent, "CrossDiamondCore", new Vector3(0f, hy, crossZ + (0.018f * s)), new Vector3(0.042f * s, 0.042f * s, 0.022f * s), _mat.DarkInk, new Vector3(0f, 0f, 45f));
                AddBox(parent, "CrossDiamondPin", new Vector3(0f, hy, crossZ + (0.026f * s)), new Vector3(0.020f * s, 0.020f * s, 0.020f * s), _mat.Gold, new Vector3(0f, 0f, 45f));
                break;
            }

            default:
            {
                // Православный классический четырёхконечный крест с расширенными концами и акцентным ромбом.
                float hy = crossY + (0.022f * s);
                AddBox(parent, "CrossVertical", new Vector3(0f, crossY, crossZ), new Vector3(0.032f * s, 0.172f * s, 0.024f * s), _mat.Gold);
                AddBox(parent, "CrossHorizontal", new Vector3(0f, hy, crossZ + (0.002f * s)), new Vector3(0.112f * s, 0.030f * s, 0.024f * s), _mat.Gold);
                foreach (float side in new[] { -1.0f, 1.0f })
                {
                    AddBox(parent, "CrossArmCap", new Vector3(side * 0.054f * s, hy, crossZ + (0.002f * s)), new Vector3(0.032f * s, 0.044f * s, 0.026f * s), _mat.Gold);
                    AddBox(parent, "CrossEndCap", new Vector3(0f, crossY + (side * 0.076f * s), crossZ), new Vector3(0.044f * s, 0.030f * s, 0.026f * s), _mat.Gold);
                }

                AddBox(parent, "CrossCenter", new Vector3(0f, hy, crossZ + (0.010f * s)), new Vector3(0.050f * s, 0.050f * s, 0.024f * s), _mat.Accent, new Vector3(0f, 0f, 45f));
                break;
            }
        }
    }

    private void BuildTierPips(PilotAppearance a)
    {
        Node3D parent = _breath!;
        int tier = Math.Clamp(a.OutfitTier, PilotAppearance.MinOutfitTier, PilotAppearance.MaxOutfitTier);
        float pipY = BodyCenterY - (_bh * 0.44f);
        float pipZ = a.Outfit switch
        {
            PilotOutfitKind.Jumpsuit => _bd * 1.045f,
            PilotOutfitKind.Armor => _bd * 0.975f,
            _ => FrontZ(0f, pipY) + 0.035f,
        };
        const float spacing = 0.078f;
        for (int i = 0; i < PilotAppearance.MaxOutfitTier; i++)
        {
            float x = (i - 1) * spacing;
            StandardMaterial3D mat = i < tier ? _mat.Accent : _mat.EmptyPip;
            AddBox(parent, "TierPip", new Vector3(x, pipY, pipZ), new Vector3(0.056f, 0.046f, 0.03f), mat);
        }
    }

    private void BuildTierTrim(PilotAppearance a)
    {
        Node3D parent = _breath!;
        int tier = Math.Clamp(a.OutfitTier, PilotAppearance.MinOutfitTier, PilotAppearance.MaxOutfitTier);
        if (tier < 3)
        {
            return;
        }

        float epauletteY = BodyCenterY + (_bh * 0.86f);
        float epauletteX = _bw * 0.52f;
        foreach (float side in new[] { -1.0f, 1.0f })
        {
            AddBox(
                parent,
                "Epaulette",
                new Vector3(side * epauletteX, epauletteY, 0.0f),
                new Vector3(0.15f, 0.04f, 0.13f),
                _mat.Accent,
                new Vector3(0f, 0f, side * -22.0f));
        }
    }

    private void BuildHat(PilotAppearance a)
    {
        string id = a.HatId;
        if (id == PilotCosmeticCatalog.HatNone || string.IsNullOrEmpty(id))
        {
            return;
        }

        float hw = _bw * 0.62f;
        float hh = _bh;
        var hatRoot = new Node3D
        {
            Name = "Hat",
            Position = new Vector3(0f, BodyCenterY + (_bh * 0.93f), 0f),
            Scale = Vector3.One * _hs,
        };
        _breath!.AddChild(hatRoot);

        switch (id)
        {
            case "hat_cap":
            {
                StandardMaterial3D crown = _mat.Remap(Darken(_mat.Suit.AlbedoColor, 0.55f));
                AddCylinder(hatRoot, "CapCrown", new Vector3(0f, 0.075f, 0f), hw * 0.98f, hw, hh * 0.30f, crown);
                AddCylinder(hatRoot, "CapBand", new Vector3(0f, 0.03f, 0f), hw * 1.02f, hw * 1.02f, 0.04f, _mat.Accent);
                AddBox(
                    hatRoot,
                    "CapBrim",
                    new Vector3(0f, 0.025f, hw * 0.86f),
                    new Vector3(hw * 1.72f, 0.03f, hw * 0.86f),
                    _mat.DarkInk,
                    new Vector3(-12f, 0f, 0f));
                AddEllipsoid(hatRoot, "CapBadge", new Vector3(0f, 0.105f, hw * 0.98f), new Vector3(0.035f, 0.035f, 0.02f), _mat.Gold);
                break;
            }

            case "hat_officer":
            {
                AddCylinder(hatRoot, "OfficerCrown", new Vector3(0f, 0.105f, 0f), hw * 1.10f, hw, hh * 0.36f, _mat.Suit);
                AddCylinder(hatRoot, "OfficerBand", new Vector3(0f, 0.035f, 0f), hw * 1.03f, hw * 1.03f, 0.045f, _mat.Accent);
                AddBox(
                    hatRoot,
                    "OfficerBrim",
                    new Vector3(0f, 0.025f, hw * 0.90f),
                    new Vector3(hw * 1.82f, 0.032f, hw * 0.92f),
                    _mat.DarkInk,
                    new Vector3(-14f, 0f, 0f));
                AddCylinder(
                    hatRoot,
                    "OfficerCockade",
                    new Vector3(0f, 0.105f, hw * 1.03f),
                    0.045f,
                    0.045f,
                    0.03f,
                    _mat.Gold,
                    new Vector3(90f, 0f, 0f),
                    8);
                AddBox(
                    hatRoot,
                    "OfficerChinStrap",
                    new Vector3(0f, 0.07f, hw * 0.94f),
                    new Vector3(hw * 1.45f, 0.028f, 0.025f),
                    _mat.Accent);
                break;
            }

            case "hat_hardhat":
            {
                AddEllipsoid(
                    hatRoot,
                    "HardHatDome",
                    new Vector3(0f, 0.055f, 0f),
                    new Vector3(hw * 1.04f, hw * 0.78f, hw * 1.04f),
                    _mat.HardHat);
                AddCylinder(hatRoot, "HardHatBrim", new Vector3(0f, 0.03f, hw * 0.04f), hw * 1.30f, hw * 1.30f, 0.04f, _mat.HardHatDark);
                AddBox(
                    hatRoot,
                    "HardHatRidge",
                    new Vector3(0f, 0.055f + (hw * 0.70f), 0f),
                    new Vector3(0.045f, 0.05f, hw * 1.65f),
                    _mat.HardHatLight);
                break;
            }

            case "hat_wide":
            {
                StandardMaterial3D hatMat = _mat.Remap(Darken(_mat.Suit.AlbedoColor, 0.60f));
                AddCylinder(hatRoot, "WideBrim", new Vector3(0f, 0.03f, 0f), hw * 1.55f, hw * 1.55f, 0.04f, hatMat);
                AddCylinder(hatRoot, "WideCrown", new Vector3(0f, 0.105f, 0f), hw * 0.62f, hw * 0.86f, hh * 0.36f, hatMat);
                AddCylinder(hatRoot, "WideBand", new Vector3(0f, 0.055f, 0f), hw * 0.89f, hw * 0.89f, 0.045f, _mat.Accent);
                break;
            }

            case "hat_tophat":
            {
                StandardMaterial3D topHat = _mat.Remap(Darken(_mat.Suit.AlbedoColor, 0.42f));
                AddCylinder(hatRoot, "TopBrim", new Vector3(0f, 0.03f, 0f), hw * 1.36f, hw * 1.36f, 0.035f, topHat);
                AddCylinder(hatRoot, "TopCrown", new Vector3(0f, 0.18f, 0f), hw * 0.98f, hw * 0.92f, hh * 0.74f, topHat);
                AddCylinder(hatRoot, "TopBand", new Vector3(0f, 0.06f, 0f), hw * 0.945f, hw * 0.945f, 0.05f, _mat.Accent);
                AddCylinder(hatRoot, "TopRim", new Vector3(0f, 0.18f + (hh * 0.37f), 0f), hw * 1.0f, hw * 1.0f, 0.025f, _mat.Accent);
                break;
            }

            case "hat_miter":
            {
                float miterHeight = hh * 1.02f;
                AddCylinder(
                    hatRoot,
                    "Miter",
                    new Vector3(0f, 0.03f + (miterHeight * 0.5f), 0f),
                    0.0f,
                    hw * 0.86f,
                    miterHeight,
                    _mat.Miter,
                    new Vector3(0f, 45f, 0f),
                    4);
                float midZ = hw * 0.36f;
                AddBox(
                    hatRoot,
                    "MiterCrossV",
                    new Vector3(0f, 0.05f + (miterHeight * 0.42f), midZ),
                    new Vector3(0.04f, miterHeight * 0.64f, 0.03f),
                    _mat.Accent,
                    new Vector3(-18f, 0f, 0f));
                AddBox(
                    hatRoot,
                    "MiterCrossH",
                    new Vector3(0f, 0.05f + (miterHeight * 0.40f), midZ + (hw * 0.10f)),
                    new Vector3(hw * 0.92f, 0.045f, 0.03f),
                    _mat.Accent);
                AddCylinder(hatRoot, "MiterBand", new Vector3(0f, 0.05f, 0f), hw * 0.90f, hw * 0.90f, 0.05f, _mat.Accent, new Vector3(0f, 45f, 0f), 4);
                break;
            }
        }
    }

    // ------------------------------------------------------------------ Секретные предметы (находки)

    /// <summary>Шлем/корона из коллекции находок: рисуется поверх обычной шляпы.</summary>
    private void BuildSecretHelmet()
    {
        SecretCosmeticItem? item = _secretLook.Helmet;
        if (item is null)
        {
            return;
        }

        float hw = _bw * 0.62f;
        float hh = _bh;
        var root = new Node3D
        {
            Name = "SecretHelmet",
            Position = new Vector3(0f, BodyCenterY + (_bh * 0.93f), 0f),
            Scale = Vector3.One * _hs,
        };
        _breath!.AddChild(root);

        switch (item.Key)
        {
            case "secret_helm_ash_crown":
            {
                AddCylinder(root, "AshCrownBand", new Vector3(0f, 0.05f, 0f), hw * 0.94f, hw * 0.99f, 0.075f, _mat.Bronze);
                for (int i = 0; i < 5; i++)
                {
                    float angle = MathF.Tau / 5f * i;
                    AddCylinder(
                        root,
                        "AshCrownSpike",
                        new Vector3(MathF.Cos(angle) * hw * 0.84f, 0.16f, MathF.Sin(angle) * hw * 0.84f),
                        0.0f,
                        hw * 0.13f,
                        hh * 0.30f,
                        _mat.Gold,
                        null,
                        6);
                }

                AddCylinder(
                    root,
                    "AshCrownGem",
                    new Vector3(0f, 0.105f, hw * 0.94f),
                    0.035f,
                    0.035f,
                    0.03f,
                    _mat.Accent,
                    new Vector3(90f, 0f, 0f),
                    8);
                break;
            }

            case "secret_helm_diver":
            {
                AddEllipsoid(
                    root,
                    "DiverDome",
                    new Vector3(0f, 0.10f, 0f),
                    new Vector3(hw * 1.10f, hw * 0.96f, hw * 1.10f),
                    _mat.Steel);
                AddTorus(root, "DiverRing", new Vector3(0f, -0.01f, 0f), hw * 0.98f, hw * 1.16f, _mat.SteelDark);
                AddCylinder(
                    root,
                    "DiverPorthole",
                    new Vector3(0f, 0.15f, hw * 0.90f),
                    hw * 0.38f,
                    hw * 0.38f,
                    0.03f,
                    _mat.Visor,
                    new Vector3(90f, 0f, 0f),
                    _cylSegments);
                AddTorus(
                    root,
                    "DiverPortholeRim",
                    new Vector3(0f, 0.15f, hw * 0.90f),
                    hw * 0.36f,
                    hw * 0.45f,
                    _mat.Gold,
                    new Vector3(90f, 0f, 0f));
                foreach (float side in new[] { -1.0f, 1.0f })
                {
                    AddBox(
                        root,
                        "DiverBolt",
                        new Vector3(side * hw * 0.72f, 0.06f, hw * 0.62f),
                        new Vector3(0.035f, 0.035f, 0.035f),
                        _mat.Bronze);
                }

                break;
            }

            case "secret_helm_void_horn":
            {
                AddEllipsoid(
                    root,
                    "VoidDome",
                    new Vector3(0f, 0.09f, 0f),
                    new Vector3(hw * 1.05f, hw * 0.86f, hw * 1.05f),
                    _mat.DarkInk);
                AddCylinder(root, "VoidBand", new Vector3(0f, 0.035f, 0f), hw * 1.08f, hw * 1.08f, 0.04f, _mat.Accent);
                foreach (float side in new[] { -1.0f, 1.0f })
                {
                    AddRod(
                        root,
                        "VoidHorn",
                        new Vector3(side * hw * 0.70f, 0.16f, 0f),
                        new Vector3(side * hw * 1.46f, 0.52f, -hw * 0.10f),
                        hw * 0.10f,
                        _mat.Steel);
                    AddEllipsoid(
                        root,
                        "VoidHornTip",
                        new Vector3(side * hw * 1.46f, 0.52f, -hw * 0.10f),
                        new Vector3(hw * 0.10f, hw * 0.10f, hw * 0.10f),
                        _mat.Accent);
                }

                AddEllipsoid(root, "VoidGem", new Vector3(0f, 0.13f, hw * 0.98f), new Vector3(0.05f, 0.05f, 0.03f), _mat.Accent);
                break;
            }
        }
    }

    /// <summary>Визор/очки из коллекции находок: рисуется поверх обычных очков.</summary>
    private void BuildSecretVisor(Node3D faceRoot, float eyeDx, float eyeR, float eyeZ)
    {
        SecretCosmeticItem? item = _secretLook.Glasses;
        if (item is null)
        {
            return;
        }

        float ringZ = eyeZ + (eyeR * 0.45f);
        switch (item.Key)
        {
            case "secret_visor_ghost":
            {
                AddBox(
                    faceRoot,
                    "GhostVisor",
                    new Vector3(0f, 0f, ringZ - (eyeR * 0.18f)),
                    new Vector3(eyeDx * 2.6f, eyeR * 1.12f, 0.03f),
                    _mat.Visor);
                AddBox(
                    faceRoot,
                    "GhostVisorGlow",
                    new Vector3(0f, 0f, ringZ),
                    new Vector3(eyeDx * 2.2f, eyeR * 0.22f, 0.02f),
                    _mat.Accent);
                foreach (float side in new[] { -1.0f, 1.0f })
                {
                    AddBox(
                        faceRoot,
                        "GhostVisorNotch",
                        new Vector3(side * eyeDx * 1.16f, 0f, ringZ - (eyeR * 0.10f)),
                        new Vector3(eyeR * 0.16f, eyeR * 0.62f, 0.025f),
                        _mat.SteelDark);
                }

                break;
            }

            case "secret_visor_moth":
            {
                foreach (float side in new[] { -1.0f, 1.0f })
                {
                    AddTorus(
                        faceRoot,
                        "MothRim",
                        new Vector3(side * eyeDx, 0f, ringZ),
                        eyeR * 1.26f,
                        eyeR * 1.54f,
                        _mat.Gold,
                        new Vector3(90f, 0f, 0f));
                    AddCylinder(
                        faceRoot,
                        "MothLens",
                        new Vector3(side * eyeDx, 0f, ringZ - (eyeR * 0.05f)),
                        eyeR * 1.22f,
                        eyeR * 1.22f,
                        0.02f,
                        _mat.EyeGlow,
                        new Vector3(90f, 0f, 0f),
                        _cylSegments);
                }

                AddBox(
                    faceRoot,
                    "MothBridge",
                    new Vector3(0f, 0f, ringZ),
                    new Vector3(eyeDx * 0.42f, eyeR * 0.24f, eyeR * 0.20f),
                    _mat.Bronze);
                break;
            }
        }
    }

    /// <summary>Патч-нашёвка на груди скафандра (левый борт, чтобы не спорить с крестом и эмблемой).</summary>
    private void BuildSecretPatch(PilotAppearance a)
    {
        SecretCosmeticItem? item = _secretLook.Patch;
        if (item is null)
        {
            return;
        }

        float patchY = BodyCenterY - (_bh * 0.34f);
        float patchX = -_bw * 0.34f;
        float patchZ = a.Outfit == PilotOutfitKind.Armor
            ? (_bd * 1.09f) + 0.02f
            : FrontZ(patchX, patchY) + 0.02f;
        float size = 0.055f * MathF.Min(1.25f, _bw / BodyRadius);
        var root = new Node3D { Name = "SecretPatch" };
        _breath!.AddChild(root);
        AddBox(
            root,
            "SecretPatchBase",
            new Vector3(patchX, patchY, patchZ),
            new Vector3(size * 2.1f, size * 1.6f, 0.02f),
            _mat.DarkStrap);

        switch (item.Key)
        {
            case "secret_patch_cartographer":
            {
                AddTorus(
                    root,
                    "CartographerRing",
                    new Vector3(patchX, patchY, patchZ + 0.014f),
                    size * 0.44f,
                    size * 0.66f,
                    _mat.Gold,
                    new Vector3(90f, 0f, 0f),
                    0,
                    4);
                AddBox(
                    root,
                    "CartographerNeedle",
                    new Vector3(patchX, patchY, patchZ + 0.022f),
                    new Vector3(size * 0.10f, size * 1.05f, 0.014f),
                    _mat.Accent,
                    new Vector3(0f, 0f, 26f));
                break;
            }

            case "secret_patch_rat":
            {
                foreach (float side in new[] { -1.0f, 1.0f })
                {
                    AddEllipsoid(
                        root,
                        "RatEar",
                        new Vector3(patchX + (side * size * 0.52f), patchY + (size * 0.42f), patchZ + 0.018f),
                        new Vector3(size * 0.38f, size * 0.38f, 0.012f),
                        _mat.Bronze);
                }

                AddEllipsoid(
                    root,
                    "RatFace",
                    new Vector3(patchX, patchY - (size * 0.10f), patchZ + 0.018f),
                    new Vector3(size * 0.62f, size * 0.54f, 0.012f),
                    _mat.Accent);
                AddBox(
                    root,
                    "RatTail",
                    new Vector3(patchX + (size * 0.64f), patchY - (size * 0.52f), patchZ + 0.010f),
                    new Vector3(size * 0.62f, size * 0.10f, 0.012f),
                    _mat.Accent,
                    new Vector3(0f, 0f, 28f));
                break;
            }

            case "secret_patch_oracle":
            {
                AddTorus(
                    root,
                    "OracleRing",
                    new Vector3(patchX, patchY, patchZ + 0.014f),
                    size * 0.52f,
                    size * 0.76f,
                    _mat.Gold,
                    new Vector3(90f, 0f, 0f));
                AddEllipsoid(
                    root,
                    "OracleEye",
                    new Vector3(patchX, patchY, patchZ + 0.024f),
                    new Vector3(size * 0.30f, size * 0.22f, 0.012f),
                    _mat.Accent);
                break;
            }

            default:
            {
                // Патч «Ноль»: пустая рамка с точкой в центре.
                AddBox(
                    root,
                    "NullFrameTop",
                    new Vector3(patchX, patchY + (size * 0.52f), patchZ + 0.014f),
                    new Vector3(size * 1.5f, size * 0.10f, 0.014f),
                    _mat.EmptyPip);
                AddBox(
                    root,
                    "NullFrameBottom",
                    new Vector3(patchX, patchY - (size * 0.52f), patchZ + 0.014f),
                    new Vector3(size * 1.5f, size * 0.10f, 0.014f),
                    _mat.EmptyPip);
                AddEllipsoid(
                    root,
                    "NullDot",
                    new Vector3(patchX, patchY, patchZ + 0.020f),
                    new Vector3(size * 0.18f, size * 0.18f, 0.012f),
                    _mat.Accent);
                break;
            }
        }
    }

    private void BuildAntenna(PilotAppearance a)
    {
        string id = a.AntennaId;
        if (id == PilotCosmeticCatalog.AntennaNone || string.IsNullOrEmpty(id))
        {
            return;
        }

        Node3D parent = _breath!;
        if (id == "antenna_twin")
        {
            foreach (float side in new[] { -1.0f, 1.0f })
            {
                AddAntennaRod(parent, side, 0.28f);
            }

            return;
        }

        float length = id == "antenna_tall" ? 0.46f : 0.25f;
        AddAntennaRod(parent, 1.0f, length);
    }

    private void AddAntennaRod(Node3D parent, float side, float length)
    {
        Vector3 start = new(side * _bw * 0.40f, BodyCenterY + (_bh * 0.84f), -0.02f);
        Vector3 end = new(start.X + (side * 0.09f), start.Y + length, start.Z - 0.03f);
        AddCylinder(
            parent,
            "AntennaMount",
            new Vector3(start.X, start.Y + 0.015f, start.Z),
            0.035f,
            0.045f,
            0.045f,
            _mat.SteelDark);
        AddRod(parent, "AntennaRod", start, end, 0.016f, _mat.Steel);
        AddEllipsoid(parent, "AntennaTip", end, new Vector3(0.055f, 0.055f, 0.055f), _mat.Accent);
    }

    // ------------------------------------------------------------------ Рюкзак и плащ

    private void BuildBackpack(PilotAppearance a)
    {
        string id = a.BackpackId;
        if (id == PilotCosmeticCatalog.BackpackNone || string.IsNullOrEmpty(id))
        {
            return;
        }

        Node3D parent = _breath!;
        float centerY = BodyCenterY - (_bh * 0.06f);
        float baseZ = -(_bd * 0.96f);
        switch (id)
        {
            case "backpack_crate":
            {
                float centerZ = baseZ - 0.14f;
                AddBox(parent, "Crate", new Vector3(0f, centerY, centerZ), new Vector3(0.50f, 0.48f, 0.26f), _mat.Wood);
                float backZ = centerZ - 0.132f;
                foreach (float y in new[] { -0.21f, 0.21f })
                {
                    AddBox(parent, "CrateEdge", new Vector3(0f, centerY + y, backZ), new Vector3(0.53f, 0.05f, 0.03f), _mat.WoodLight);
                }

                foreach (float x in new[] { -0.235f, 0.235f })
                {
                    AddBox(parent, "CrateEdge", new Vector3(x, centerY, backZ), new Vector3(0.05f, 0.49f, 0.03f), _mat.WoodLight);
                }

                AddBox(parent, "CrateStrap", new Vector3(0f, centerY + 0.05f, backZ - 0.012f), new Vector3(0.53f, 0.055f, 0.03f), _mat.Accent);
                AddBox(parent, "CrateHandle", new Vector3(0f, centerY + 0.26f, centerZ), new Vector3(0.18f, 0.045f, 0.10f), _mat.WoodLight);
                break;
            }

            case "backpack_tool":
            {
                float centerZ = baseZ - 0.11f;
                AddBox(parent, "ToolPack", new Vector3(0f, centerY, centerZ), new Vector3(0.44f, 0.48f, 0.22f), _mat.PackDark);
                float backZ = centerZ - 0.115f;
                foreach (float y in new[] { -0.22f, 0.22f })
                {
                    AddBox(parent, "ToolFrame", new Vector3(0f, centerY + y, backZ), new Vector3(0.47f, 0.04f, 0.03f), _mat.Accent);
                }

                foreach (float x in new[] { -0.225f, 0.225f })
                {
                    AddBox(parent, "ToolFrame", new Vector3(x, centerY, backZ), new Vector3(0.04f, 0.47f, 0.03f), _mat.Accent);
                }

                AddCylinder(parent, "ToolRoll", new Vector3(0.285f, centerY, centerZ), 0.055f, 0.055f, 0.36f, _mat.Orange, null, _cylSegments);
                AddCylinder(parent, "ToolCap", new Vector3(0.285f, centerY + 0.19f, centerZ), 0.065f, 0.065f, 0.045f, _mat.Steel, null, _cylSegments);
                AddBox(parent, "ToolLamp", new Vector3(-0.09f, centerY + 0.04f, backZ - 0.012f), new Vector3(0.09f, 0.16f, 0.025f), _mat.Accent);
                break;
            }

            case "backpack_tank":
            {
                float centerZ = baseZ - 0.10f;
                foreach (float x in new[] { -0.145f, 0.145f })
                {
                    AddCylinder(parent, "Tank", new Vector3(x, centerY, centerZ), 0.095f, 0.095f, 0.46f, _mat.TankSteel, null, _cylSegments);
                    AddEllipsoid(parent, "TankCap", new Vector3(x, centerY + 0.23f, centerZ), new Vector3(0.095f, 0.07f, 0.095f), _mat.TankSteel);
                    AddCylinder(parent, "TankBand", new Vector3(x, centerY + 0.02f, centerZ), 0.10f, 0.10f, 0.055f, _mat.Accent, null, _cylSegments);
                }

                AddBox(parent, "TankBridge", new Vector3(0f, centerY + 0.05f, centerZ), new Vector3(0.34f, 0.07f, 0.10f), _mat.PackDark);
                AddBox(parent, "TankValve", new Vector3(0f, centerY + 0.27f, centerZ), new Vector3(0.07f, 0.06f, 0.07f), _mat.Steel);
                break;
            }

            default:
            {
                float centerZ = baseZ - 0.11f;
                AddBox(parent, "Pack", new Vector3(0f, centerY, centerZ), new Vector3(0.42f, 0.44f, 0.22f), _mat.PackShell);
                float backZ = centerZ - 0.115f;
                AddBox(parent, "PackFlap", new Vector3(0f, centerY + 0.14f, centerZ - 0.01f), new Vector3(0.43f, 0.14f, 0.23f), _mat.PackDark);
                AddBox(parent, "PackLamp", new Vector3(0.10f, centerY - 0.05f, backZ - 0.012f), new Vector3(0.065f, 0.15f, 0.025f), _mat.Accent);
                AddBox(parent, "PackStripe", new Vector3(-0.04f, centerY + 0.02f, backZ - 0.01f), new Vector3(0.18f, 0.035f, 0.025f), _mat.Accent);
                break;
            }
        }
    }

    private void BuildCloak(PilotAppearance a)
    {
        string id = a.CloakId;
        if (id == PilotCosmeticCatalog.CloakNone || string.IsNullOrEmpty(id))
        {
            return;
        }

        Node3D parent = _breath!;
        bool tattered = id == "cloak_tattered";
        float topY = BodyCenterY + (_bh * 0.52f);
        float bottomY = id switch
        {
            "cloak_long" => 0.10f,
            "cloak_tattered" => 0.36f,
            _ => 0.44f,
        };
        float topW = _bw * 0.86f;
        float botW = _bw * (id == "cloak_long" ? 1.20f : 1.10f);
        float height = topY - bottomY;
        float centerY = (topY + bottomY) * 0.5f;
        float cloakZ = -((_bd * 0.94f) + 0.02f);
        const float depthScale = 0.13f;
        StandardMaterial3D cloakMat = _mat.Cloak;

        AddCylinder(parent, "Cloak", new Vector3(0f, centerY, cloakZ), topW, botW, height, cloakMat, null, _cylSegments)
            .Scale = new Vector3(1.0f, 1.0f, depthScale);

        if (!tattered)
        {
            AddCylinder(
                parent,
                "CloakHem",
                new Vector3(0f, bottomY + 0.055f, cloakZ),
                botW * 1.015f,
                botW * 1.02f,
                0.055f,
                _mat.Accent,
                null,
                _cylSegments).Scale = new Vector3(1.0f, 1.0f, depthScale + 0.015f);
        }
        else
        {
            float[] offsets = { -0.62f, -0.30f, 0.02f, 0.32f, 0.62f };
            float[] lengths = { 0.15f, 0.24f, 0.18f, 0.27f, 0.13f };
            for (int i = 0; i < offsets.Length; i++)
            {
                AddBox(
                    parent,
                    "CloakTatter",
                    new Vector3(offsets[i] * botW, bottomY - (lengths[i] * 0.5f) + 0.02f, cloakZ - (botW * 0.10f)),
                    new Vector3(botW * 0.24f, lengths[i], 0.05f),
                    cloakMat,
                    new Vector3(0f, 0f, (i - 2) * 3.0f));
            }
        }
    }

    // ------------------------------------------------------------------ Примитивы и материалы

    private static float ShapeWidthFactor(PilotBodyShape shape) => shape switch
    {
        PilotBodyShape.Tall => 0.88f,
        PilotBodyShape.Squat => 1.14f,
        PilotBodyShape.Pear => 1.05f,
        _ => 1.0f,
    };

    private static float ShapeHeightFactor(PilotBodyShape shape) => shape switch
    {
        PilotBodyShape.Tall => 1.18f,
        PilotBodyShape.Squat => 0.86f,
        PilotBodyShape.Pear => 1.0f,
        _ => 1.0f,
    };

    private float FrontZ(float x, float y)
    {
        float nx = x / MathF.Max(0.0001f, _bw);
        float ny = (y - BodyCenterY) / MathF.Max(0.0001f, _bh);
        float inside = MathF.Max(0f, 1.0f - (nx * nx) - (ny * ny));
        return _bd * MathF.Sqrt(inside);
    }

    private void AddBodyRing(Node3D parent, string name, float y, float tubeScale, StandardMaterial3D material, float outFactor)
    {
        float ny = (y - BodyCenterY) / MathF.Max(0.0001f, _bh);
        float factor = MathF.Sqrt(MathF.Max(0.04f, 1.0f - (ny * ny)));
        float rx = _bw * factor;
        float rz = _bd * factor;
        const float ringRadius = 0.47f;
        float scaleX = (rx * outFactor) / ringRadius;
        float scaleZ = (rz * outFactor) / ringRadius;
        MeshInstance3D ring = AddTorus(parent, name, new Vector3(0f, y, 0f), 0.44f, 0.50f, material);
        ring.Scale = new Vector3(scaleX, tubeScale, scaleZ);
    }

    private MeshInstance3D AddEllipsoid(
        Node3D parent,
        string name,
        Vector3 center,
        Vector3 radii,
        Material material,
        Vector3? rotationDegrees = null)
    {
        var mesh = new SphereMesh
        {
            Radius = 1.0f,
            Height = 2.0f,
            RadialSegments = _sphereRadial,
            Rings = _sphereRings,
        };
        return AddMesh(parent, name, mesh, material, center, rotationDegrees, radii);
    }

    private MeshInstance3D AddBox(
        Node3D parent,
        string name,
        Vector3 center,
        Vector3 size,
        Material material,
        Vector3? rotationDegrees = null)
        => AddMesh(parent, name, new BoxMesh { Size = size }, material, center, rotationDegrees, null);

    private MeshInstance3D AddCylinder(
        Node3D parent,
        string name,
        Vector3 center,
        float topRadius,
        float bottomRadius,
        float height,
        Material material,
        Vector3? rotationDegrees = null,
        int segments = 0)
    {
        var mesh = new CylinderMesh
        {
            TopRadius = topRadius,
            BottomRadius = bottomRadius,
            Height = height,
            RadialSegments = segments > 0 ? segments : _cylSegments,
            Rings = 1,
        };
        return AddMesh(parent, name, mesh, material, center, rotationDegrees, null);
    }

    private MeshInstance3D AddCapsule(
        Node3D parent,
        string name,
        Vector3 center,
        float radius,
        float height,
        Material material,
        Vector3? rotationDegrees = null)
    {
        var mesh = new CapsuleMesh
        {
            Radius = radius,
            Height = MathF.Max(height, radius * 2.05f),
            RadialSegments = _cylSegments,
            Rings = _lowSpec ? 2 : 4,
        };
        return AddMesh(parent, name, mesh, material, center, rotationDegrees, null);
    }

    private MeshInstance3D AddTorus(
        Node3D parent,
        string name,
        Vector3 center,
        float innerRadius,
        float outerRadius,
        Material material,
        Vector3? rotationDegrees = null,
        int rings = 0,
        int ringSegments = 0)
    {
        var mesh = new TorusMesh
        {
            InnerRadius = innerRadius,
            OuterRadius = outerRadius,
            Rings = rings > 0 ? rings : _torusRings,
            RingSegments = ringSegments > 0 ? ringSegments : _torusSegments,
        };
        return AddMesh(parent, name, mesh, material, center, rotationDegrees, null);
    }

    private MeshInstance3D AddRod(
        Node3D parent,
        string name,
        Vector3 from,
        Vector3 to,
        float radius,
        Material material)
    {
        Vector3 delta = to - from;
        float length = delta.Length();
        if (length < 0.0001f)
        {
            length = 0.0001f;
        }

        MeshInstance3D rod = AddCylinder(
            parent,
            name,
            (from + to) * 0.5f,
            radius,
            radius,
            length,
            material,
            null,
            _lowSpec ? 4 : 6);
        rod.Basis = BasisFromYAxis(delta.Normalized());
        return rod;
    }

    private static Basis BasisFromYAxis(Vector3 direction)
    {
        float dot = Vector3.Up.Dot(direction);
        if (dot > 0.9999f)
        {
            return Basis.Identity;
        }

        if (dot < -0.9999f)
        {
            return new Basis(Vector3.Right, MathF.PI);
        }

        Vector3 axis = Vector3.Up.Cross(direction).Normalized();
        float angle = MathF.Acos(Math.Clamp(dot, -1.0f, 1.0f));
        return new Basis(axis, angle);
    }

    private static MeshInstance3D AddMesh(
        Node3D parent,
        string name,
        Mesh mesh,
        Material material,
        Vector3 center,
        Vector3? rotationDegrees,
        Vector3? scale)
    {
        var instance = new MeshInstance3D
        {
            Name = name,
            Mesh = mesh,
            MaterialOverride = material,
            Position = center,
        };
        if (rotationDegrees.HasValue)
        {
            instance.RotationDegrees = rotationDegrees.Value;
        }

        if (scale.HasValue)
        {
            instance.Scale = scale.Value;
        }

        parent.AddChild(instance);
        return instance;
    }

    private static Color Darken(Color color, float factor)
        => new(
            Math.Clamp(color.R * factor, 0f, 1f),
            Math.Clamp(color.G * factor, 0f, 1f),
            Math.Clamp(color.B * factor, 0f, 1f),
            color.A);

    private static Color Lighten(Color color, float amount)
        => color.Lerp(Colors.White, Math.Clamp(amount, 0f, 1f));

    private static Color FromHex(string? hex, Color fallback)
        => PilotPaletteCatalog.TryParseHex(hex, out byte r, out byte g, out byte b)
            ? new Color(r / 255f, g / 255f, b / 255f, 1f)
            : fallback;

    private static StandardMaterial3D Lit(Color color, float emission = 0.0f)
    {
        var material = new StandardMaterial3D
        {
            AlbedoColor = color,
            Roughness = 0.95f,
            Metallic = 0.0f,
            MetallicSpecular = 0.08f,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.PerPixel,
        };
        if (emission > 0.0f)
        {
            material.EmissionEnabled = true;
            material.Emission = color;
            material.EmissionEnergyMultiplier = emission;
        }

        return material;
    }

    private static StandardMaterial3D Unshaded(Color color)
        => new()
        {
            AlbedoColor = color,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        };

    private sealed class Palette
    {
        private readonly Dictionary<uint, StandardMaterial3D> _remapped = new();

        public StandardMaterial3D Suit { get; private init; } = null!;
        public StandardMaterial3D SuitDark { get; private init; } = null!;
        public StandardMaterial3D SuitLight { get; private init; } = null!;
        public StandardMaterial3D Primary { get; private init; } = null!;
        public StandardMaterial3D Accent { get; private init; } = null!;
        public StandardMaterial3D Eye { get; private init; } = null!;
        public StandardMaterial3D EyeGlow { get; private init; } = null!;
        public StandardMaterial3D Glint { get; private init; } = null!;
        public StandardMaterial3D Boot { get; private init; } = null!;
        public StandardMaterial3D BootSole { get; private init; } = null!;
        public StandardMaterial3D Visor { get; private init; } = null!;
        public StandardMaterial3D Beard { get; private init; } = null!;
        public StandardMaterial3D BeardLight { get; private init; } = null!;
        public StandardMaterial3D Steel { get; private init; } = null!;
        public StandardMaterial3D SteelDark { get; private init; } = null!;
        public StandardMaterial3D HardHat { get; private init; } = null!;
        public StandardMaterial3D HardHatDark { get; private init; } = null!;
        public StandardMaterial3D HardHatLight { get; private init; } = null!;
        public StandardMaterial3D Miter { get; private init; } = null!;
        public StandardMaterial3D Wood { get; private init; } = null!;
        public StandardMaterial3D WoodLight { get; private init; } = null!;
        public StandardMaterial3D DarkInk { get; private init; } = null!;
        public StandardMaterial3D GlassFrame { get; private init; } = null!;
        public StandardMaterial3D Gold { get; private init; } = null!;
        public StandardMaterial3D Bronze { get; private init; } = null!;
        public StandardMaterial3D PackShell { get; private init; } = null!;
        public StandardMaterial3D PackDark { get; private init; } = null!;
        public StandardMaterial3D TankSteel { get; private init; } = null!;
        public StandardMaterial3D Orange { get; private init; } = null!;
        public StandardMaterial3D DarkStrap { get; private init; } = null!;
        public StandardMaterial3D EmptyPip { get; private init; } = null!;
        public StandardMaterial3D EmblemBack { get; private init; } = null!;
        public StandardMaterial3D Robe { get; private init; } = null!;
        public StandardMaterial3D Cloak { get; private init; } = null!;

        public static Palette Create(PilotAppearance a)
        {
            Color primary = FromHex(a.PrimaryColor, new Color(1.0f, 0.78f, 0.45f));
            Color accent = FromHex(a.AccentColor, new Color(0.15f, 0.89f, 1.0f));
            Color eye = FromHex(a.EyeColor, new Color(0.91f, 0.93f, 0.95f));
            Color boot = FromHex(a.BootColor, new Color(0.15f, 0.19f, 0.26f));
            Color suit = FromHex(a.SuitColor, new Color(1.0f, 0.58f, 0.20f));
            Color robe = Lighten(Darken(suit, 0.82f), 0.05f);
            Color cloak = Darken(suit, 0.56f);
            Color visor = new(0.03f, 0.065f, 0.16f);
            Color beard = new(0.30f, 0.22f, 0.17f);
            Color hardHat = new(0.95f, 0.77f, 0.24f);
            Color miter = new(0.92f, 0.86f, 0.62f);
            Color steel = new(0.62f, 0.68f, 0.78f);
            Color steelDark = new(0.34f, 0.40f, 0.50f);
            Color packShell = new(0.40f, 0.48f, 0.62f);
            Color packDark = new(0.20f, 0.26f, 0.38f);

            return new Palette
            {
                Suit = Lit(suit),
                SuitDark = Lit(Darken(suit, 0.62f)),
                SuitLight = Lit(Lighten(suit, 0.18f)),
                Primary = Lit(primary),
                Accent = Lit(accent, 0.35f),
                Eye = Lit(eye, 0.20f),
                EyeGlow = Lit(eye, 0.65f),
                Glint = Unshaded(new Color(1f, 1f, 1f, 1f)),
                Boot = Lit(boot),
                BootSole = Lit(Lighten(boot, 0.25f)),
                Visor = Lit(visor, 0.08f),
                Beard = Lit(beard),
                BeardLight = Lit(Lighten(beard, 0.10f)),
                Steel = Lit(steel),
                SteelDark = Lit(steelDark),
                HardHat = Lit(hardHat, 0.08f),
                HardHatDark = Lit(Darken(hardHat, 0.78f)),
                HardHatLight = Lit(Lighten(hardHat, 0.35f)),
                Miter = Lit(miter, 0.08f),
                Wood = Lit(new Color(0.42f, 0.30f, 0.19f)),
                WoodLight = Lit(new Color(0.72f, 0.56f, 0.34f)),
                DarkInk = Lit(new Color(0.04f, 0.06f, 0.10f)),
                GlassFrame = Lit(new Color(0.88f, 0.93f, 0.98f)),
                Gold = Lit(new Color(0.85f, 0.71f, 0.29f), 0.25f),
                Bronze = Lit(new Color(0.58f, 0.34f, 0.16f), 0.12f),
                PackShell = Lit(packShell),
                PackDark = Lit(packDark),
                TankSteel = Lit(new Color(0.56f, 0.64f, 0.74f)),
                Orange = Lit(new Color(1.0f, 0.62f, 0.22f), 0.15f),
                DarkStrap = Lit(new Color(0.12f, 0.16f, 0.24f)),
                EmptyPip = Lit(new Color(0.07f, 0.09f, 0.14f)),
                EmblemBack = Lit(Darken(accent, 0.50f)),
                Robe = Lit(robe),
                Cloak = Lit(cloak),
            };
        }

        public StandardMaterial3D Remap(Color color)
        {
            uint key = ((uint)(byte)MathF.Round(Math.Clamp(color.R, 0f, 1f) * 255f) << 24)
                | ((uint)(byte)MathF.Round(Math.Clamp(color.G, 0f, 1f) * 255f) << 16)
                | ((uint)(byte)MathF.Round(Math.Clamp(color.B, 0f, 1f) * 255f) << 8)
                | 1u;
            if (_remapped.TryGetValue(key, out StandardMaterial3D? existing))
            {
                return existing;
            }

            StandardMaterial3D created = Lit(new Color(color.R, color.G, color.B, 1f));
            _remapped[key] = created;
            return created;
        }
    }
}
