using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Gameplay.Visuals;
using Godot;

namespace DarkSpace.Gameplay.Station;

// Комнаты станции (канцелярия, храм, буфет, шлюз, кубрик), пристыкованный корабль за окном
// и сцена старта корабля «Утренняя Звезда».
public partial class StationHubView
{
    // ---------------------------------------------------------------------------------------------
    // Канцелярия контрактов (западное крыло)
    // ---------------------------------------------------------------------------------------------

    private void BuildMissionOffice()
    {
        var room = new Node3D { Name = "MissionOffice" };
        _world.AddChild(room);

        const float h = 3.4f;
        Color wall = new(0.07f, 0.125f, 0.22f);
        Color trim = new(0.24f, 0.36f, 0.50f);
        Color accent = new(0.20f, 0.78f, 0.88f);

        BuildRoomFloorAndCeiling(
            room, -16.0f, -9.5f, -3.4f, 2.8f, h,
            new Color(0.075f, 0.115f, 0.20f), new Color(0.095f, 0.14f, 0.235f), new Color(0.09f, 0.20f, 0.27f), 53,
            new Color(0.028f, 0.045f, 0.09f), new Color(0.06f, 0.095f, 0.18f), beamsAlongZ: true);

        BuildWallZ(room, "WallEast", -9.5f, -3.4f, 2.8f, h, wall, trim, accent, new WallOpening(-1.1f, 0.9f, 2.5f));
        // Проём в западной стене ведёт в процедурный район мега-хаба (дверь на общей стене с районом).
        BuildWallZ(room, "WallWest", -16.0f, -3.4f, 2.8f, h, wall, trim, accent, new WallOpening(-3.3f, -2.1f, MegaHubDoorTop));
        BuildWallX(room, "WallNorth", -3.4f, -16.0f, -9.5f, h, wall, trim, accent);
        BuildWallX(room, "WallSouth", 2.8f, -16.0f, -9.5f, h, wall, trim, accent);

        AddOmni(room, "OfficeLight", new Vector3(-12.8f, 3.0f, -1.6f), new Color(0.78f, 0.90f, 1.0f), 1.9f, 8.5f);
        AddOmni(room, "OfficeDeskLight", new Vector3(-13.4f, 1.55f, -1.85f), new Color(1.0f, 0.80f, 0.55f), 0.85f, 4.5f);
        AddOmni(room, "OfficeBoardLight", new Vector3(-15.1f, 1.9f, -0.3f), new Color(0.45f, 0.90f, 1.0f), 0.75f, 5.0f);
        AddCeilingTubeLamp(room, new Vector3(-12.8f, h - 0.16f, -1.6f), 90.0f, new Color(0.80f, 0.95f, 1.0f));
        AddCeilingTubeLamp(room, new Vector3(-13.2f, h - 0.16f, 1.2f), 90.0f, new Color(0.80f, 0.95f, 1.0f));

        // Большая стена-доска «КОНТРАКТЫ» + CRT-экран на западной стене (плоскость стены x = -15.85;
        // корпус доски толщиной 0.14 прижат к стене задней гранью, экран выступает на 1.5 см).
        var boardRoot = new Node3D { Name = "ContractsWall", Position = new Vector3(-15.70f, 1.5f, -0.3f), RotationDegrees = new Vector3(0.0f, 90.0f, 0.0f) };
        room.AddChild(boardRoot);
        AddBox(boardRoot, "Casing", new Vector3(0.0f, 0.0f, -0.08f), new Vector3(3.3f, 1.9f, 0.14f), Lit(new Color(0.08f, 0.13f, 0.24f)));
        AddBox(boardRoot, "CasingTop", new Vector3(0.0f, 0.955f, -0.03f), new Vector3(3.34f, 0.05f, 0.18f), Lit(ColSteelLight));
        AddBox(boardRoot, "CasingBottom", new Vector3(0.0f, -0.955f, -0.03f), new Vector3(3.34f, 0.05f, 0.18f), Lit(ColSteelDark));
        _crtContracts = CreateCrt(boardRoot, "ContractsCrt", new Vector3(0.0f, 0.0f, 0.005f), new Vector2(3.0f, 1.62f), 320, 180, out _);

        var signRoot = new Node3D { Name = "ContractsSign", Position = new Vector3(-15.815f, 2.95f, -0.3f), RotationDegrees = new Vector3(0.0f, 90.0f, 0.0f) };
        room.AddChild(signRoot);
        AddBox(signRoot, "Plate", Vector3.Zero, new Vector3(3.2f, 0.58f, 0.07f), Lit(new Color(0.03f, 0.055f, 0.12f)));
        Color border = new(0.16f, 0.72f, 0.86f);
        AddBox(signRoot, "BorderTop", new Vector3(0.0f, 0.28f, 0.03f), new Vector3(3.2f, 0.035f, 0.04f), Unshaded(border));
        AddBox(signRoot, "BorderBottom", new Vector3(0.0f, -0.28f, 0.03f), new Vector3(3.2f, 0.035f, 0.04f), Unshaded(border));
        AddBox(signRoot, "BorderLeft", new Vector3(-1.58f, 0.0f, 0.03f), new Vector3(0.035f, 0.58f, 0.04f), Unshaded(border));
        AddBox(signRoot, "BorderRight", new Vector3(1.58f, 0.0f, 0.03f), new Vector3(0.035f, 0.58f, 0.04f), Unshaded(border));
        AddLabel(signRoot, "Label", new Vector3(0.0f, 0.0f, 0.045f), "КОНТРАКТЫ", 72, 0.0056f, ColCyanBright, HorizontalAlignment.Center, 0.0f);

        // Надпись над входом внутри комнаты (внутренняя плоскость восточной стены x = -9.65).
        AddDoorwaySign(room, "SignEntrance", new Vector3(-9.675f, 2.97f, -0.1f), -90.0f, "ПРИЁМ ЗАЯВОК · ОКНО 1", ColAmber, 2.4f);

        // Стойка клерка у северной стены.
        var desk = new Node3D { Name = "ClerkDesk", Position = new Vector3(-13.4f, 0.0f, -2.15f) };
        room.AddChild(desk);
        AddBox(desk, "Front", new Vector3(0.0f, 0.46f, 0.33f), new Vector3(2.2f, 0.84f, 0.08f), Lit(ColSteelDark));
        AddBox(desk, "Top", new Vector3(0.0f, 0.90f, 0.0f), new Vector3(2.26f, 0.08f, 0.78f), Lit(ColSteel));
        AddBox(desk, "TopHi", new Vector3(0.0f, 0.945f, 0.0f), new Vector3(2.26f, 0.02f, 0.78f), Lit(ColSteelLight));
        AddBox(desk, "FrontPanel", new Vector3(0.0f, 0.48f, 0.375f), new Vector3(1.5f, 0.56f, 0.03f), Lit(new Color(0.06f, 0.10f, 0.20f)));
        AddBox(desk, "FrontNeon", new Vector3(0.0f, 0.80f, 0.395f), new Vector3(1.5f, 0.035f, 0.025f), Unshaded(accent));
        AddLabel(desk, "Nameplate", new Vector3(0.0f, 0.48f, 0.40f), "КЛЕРК · ОКНО 1", 36, 0.0034f, ColAmber, HorizontalAlignment.Center, 0.0f);
        AddColliderBox(desk, "Collider", new Vector3(0.0f, 0.47f, 0.0f), new Vector3(2.26f, 0.95f, 0.78f));
        // Подиум за стойкой: клерк виден по грудь.
        AddBox(desk, "ClerkPlatform", new Vector3(0.0f, 0.11f, -0.78f), new Vector3(2.0f, 0.22f, 0.62f), Lit(new Color(0.05f, 0.08f, 0.16f)));

        // Монитор, клавиатура, бумаги и кружка на стойке.
        AddBox(desk, "MonitorBody", new Vector3(-0.5f, 1.19f, -0.08f), new Vector3(0.66f, 0.48f, 0.12f), Lit(ColSteelDark));
        AddBox(desk, "MonitorScreen", new Vector3(-0.5f, 1.21f, -0.012f), new Vector3(0.54f, 0.34f, 0.02f), Unshaded(new Color(0.04f, 0.16f, 0.11f)));
        AddBox(desk, "MonitorGlow", new Vector3(-0.5f, 1.26f, -0.002f), new Vector3(0.40f, 0.03f, 0.012f), Unshaded(new Color(0.42f, 0.95f, 0.52f)));
        AddBox(desk, "Keyboard", new Vector3(-0.42f, 0.985f, 0.20f), new Vector3(0.52f, 0.035f, 0.18f), Lit(new Color(0.12f, 0.16f, 0.26f)));
        AddBox(desk, "Papers", new Vector3(0.42f, 0.965f, 0.10f), new Vector3(0.36f, 0.03f, 0.28f), Lit(new Color(0.88f, 0.86f, 0.76f)), new Vector3(0.0f, 12.0f, 0.0f));
        AddBox(desk, "PapersTop", new Vector3(0.44f, 0.992f, 0.08f), new Vector3(0.30f, 0.02f, 0.24f), Lit(new Color(0.80f, 0.80f, 0.70f)), new Vector3(0.0f, -7.0f, 0.0f));
        AddCylinder(desk, "Mug", new Vector3(0.82f, 1.03f, 0.14f), 0.055f, 0.05f, 0.12f, Lit(new Color(0.84f, 0.84f, 0.80f)), null, 8);
        AddBox(desk, "Stamp", new Vector3(0.82f, 1.00f, -0.16f), new Vector3(0.09f, 0.12f, 0.09f), Lit(new Color(0.55f, 0.18f, 0.14f)));

        // Настенная табличка «ОКНО 1» над клерком (внутренняя плоскость северной стены z = -3.25).
        AddBox(room, "WindowPlate", new Vector3(-13.4f, 2.42f, -3.22f), new Vector3(2.5f, 0.42f, 0.06f), Lit(new Color(0.03f, 0.05f, 0.11f)));
        AddLabel(room, "WindowPlateLabel", new Vector3(-13.4f, 2.42f, -3.18f), "ОКНО 1 · ПРИЁМ ЗАЯВОК", 38, 0.0038f, ColAmber, HorizontalAlignment.Center, 0.0f);

        // Терминал контрактов (интерактивный киоск) у входа.
        var kiosk = new Node3D { Name = "MissionTerminal", Position = new Vector3(-10.55f, 0.0f, -2.25f) };
        room.AddChild(kiosk);
        AddBox(kiosk, "Base", new Vector3(0.0f, 0.45f, 0.0f), new Vector3(0.92f, 0.90f, 0.50f), Lit(ColSteelDark));
        AddBox(kiosk, "BaseTrim", new Vector3(0.0f, 0.91f, 0.20f), new Vector3(0.96f, 0.05f, 0.36f), Lit(ColSteel));
        AddBox(kiosk, "Head", new Vector3(0.0f, 1.30f, -0.10f), new Vector3(0.92f, 0.68f, 0.24f), Lit(new Color(0.10f, 0.15f, 0.27f)));
        AddBox(kiosk, "HeadTop", new Vector3(0.0f, 1.66f, -0.10f), new Vector3(0.98f, 0.05f, 0.30f), Lit(ColSteelLight));
        _crtKiosk = CreateCrt(kiosk, "MissionKioskCrt", new Vector3(0.0f, 1.30f, 0.025f), new Vector2(0.72f, 0.405f), 320, 180, out _);
        AddBox(kiosk, "Shelf", new Vector3(0.0f, 0.95f, 0.20f), new Vector3(0.80f, 0.05f, 0.34f), Lit(new Color(0.12f, 0.17f, 0.28f)), new Vector3(10.0f, 0.0f, 0.0f));
        AddBox(kiosk, "KeyA", new Vector3(-0.18f, 0.99f, 0.22f), new Vector3(0.12f, 0.025f, 0.08f), Unshaded(new Color(0.30f, 0.90f, 1.0f)));
        AddBox(kiosk, "KeyB", new Vector3(0.02f, 0.99f, 0.22f), new Vector3(0.12f, 0.025f, 0.08f), Unshaded(ColAmber));
        AddBox(kiosk, "KeyC", new Vector3(0.22f, 0.99f, 0.22f), new Vector3(0.12f, 0.025f, 0.08f), Unshaded(ColOrange));
        AddBox(kiosk, "SideNeon", new Vector3(0.47f, 1.22f, 0.0f), new Vector3(0.025f, 0.46f, 0.06f), Unshaded(accent));
        AddColliderBox(kiosk, "Collider", new Vector3(0.0f, 0.85f, 0.0f), new Vector3(0.96f, 1.7f, 0.54f));

        // Второй письменный стол с компьютером.
        var deskB = new Node3D { Name = "DeskB", Position = new Vector3(-14.15f, 0.0f, 1.55f), RotationDegrees = new Vector3(0.0f, 24.0f, 0.0f) };
        room.AddChild(deskB);
        AddBox(deskB, "Top", new Vector3(0.0f, 0.90f, 0.0f), new Vector3(1.8f, 0.08f, 0.72f), Lit(new Color(0.30f, 0.22f, 0.16f)));
        AddBox(deskB, "PedestalL", new Vector3(-0.68f, 0.44f, 0.0f), new Vector3(0.34f, 0.86f, 0.60f), Lit(ColSteelDark));
        AddBox(deskB, "PedestalR", new Vector3(0.68f, 0.44f, 0.0f), new Vector3(0.34f, 0.86f, 0.60f), Lit(ColSteelDark));
        AddBox(deskB, "PCBody", new Vector3(0.35f, 1.14f, -0.12f), new Vector3(0.56f, 0.42f, 0.44f), Lit(new Color(0.64f, 0.62f, 0.50f)));
        AddBox(deskB, "PCScreen", new Vector3(0.35f, 1.15f, 0.105f), new Vector3(0.44f, 0.30f, 0.02f), Unshaded(new Color(0.04f, 0.14f, 0.10f)));
        AddBox(deskB, "PCGlow", new Vector3(0.35f, 1.20f, 0.115f), new Vector3(0.30f, 0.025f, 0.012f), Unshaded(new Color(0.42f, 0.95f, 0.52f)));
        AddBox(deskB, "Keyboard", new Vector3(0.30f, 0.965f, 0.24f), new Vector3(0.48f, 0.035f, 0.16f), Lit(new Color(0.62f, 0.60f, 0.50f)));
        AddBox(deskB, "Folder", new Vector3(-0.42f, 0.97f, 0.12f), new Vector3(0.34f, 0.05f, 0.28f), Lit(new Color(0.20f, 0.36f, 0.58f)), new Vector3(0.0f, -10.0f, 0.0f));
        AddChairAt(room, new Vector3(-13.55f, 0.0f, 1.15f), 200.0f, ColSteel);
        AddColliderBox(deskB, "Collider", new Vector3(0.0f, 0.47f, 0.0f), new Vector3(1.82f, 0.94f, 0.74f));

        // Картотека вдоль южной стены.
        var cabinets = new Node3D { Name = "Cabinets", Position = new Vector3(-11.5f, 0.0f, 2.48f) };
        room.AddChild(cabinets);
        for (int i = 0; i < 3; i++)
        {
            float cx = (i - 1) * 0.66f;
            AddBox(cabinets, "Cabinet", new Vector3(cx, 0.68f, 0.0f), new Vector3(0.62f, 1.36f, 0.50f), Lit(i == 1 ? new Color(0.16f, 0.24f, 0.34f) : new Color(0.12f, 0.19f, 0.30f)));
            foreach (float dy in new[] { 0.32f, 0.66f, 1.0f })
            {
                AddBox(cabinets, "Drawer", new Vector3(cx, dy, -0.255f), new Vector3(0.52f, 0.26f, 0.03f), Lit(new Color(0.20f, 0.30f, 0.42f)));
                AddBox(cabinets, "Handle", new Vector3(cx, dy + 0.04f, -0.275f), new Vector3(0.18f, 0.04f, 0.03f), Unshaded(ColAmber));
            }

            AddBox(cabinets, "Folder", new Vector3(cx + 0.05f, 1.42f, 0.02f), new Vector3(0.34f, 0.10f, 0.28f), Lit(new Color(0.74f, 0.66f, 0.44f)), new Vector3(0.0f, (i - 1) * 14.0f, 0.0f));
        }

        AddColliderBox(cabinets, "Collider", new Vector3(0.0f, 0.68f, 0.0f), new Vector3(2.0f, 1.36f, 0.52f));

        AddPlant(room, "OfficePlant", new Vector3(-15.45f, 0.0f, 2.2f), 0.95f);
        AddFloorStrip(room, -12.2f, -12.06f, -1.9f, 1.9f, new Color(0.22f, 0.62f, 0.85f), 0.012f);
    }

    private void AddChairAt(Node3D parent, Vector3 position, float yawDegrees, Color seatColor)
    {
        var chair = new Node3D { Name = "Chair", Position = position, RotationDegrees = new Vector3(0.0f, yawDegrees, 0.0f) };
        parent.AddChild(chair);
        AddBox(chair, "Seat", new Vector3(0.0f, 0.46f, 0.0f), new Vector3(0.48f, 0.08f, 0.48f), Lit(seatColor));
        AddBox(chair, "Back", new Vector3(0.0f, 0.78f, -0.21f), new Vector3(0.46f, 0.52f, 0.07f), Lit(seatColor));
        AddCylinder(chair, "Pole", new Vector3(0.0f, 0.22f, 0.0f), 0.05f, 0.06f, 0.44f, Lit(ColSteelDark), null, 6);
        AddCylinder(chair, "Base", new Vector3(0.0f, 0.03f, 0.0f), 0.24f, 0.26f, 0.06f, Lit(ColSteelDark), null, 8);
        AddColliderBox(chair, "Collider", new Vector3(0.0f, 0.5f, 0.0f), new Vector3(0.5f, 1.0f, 0.5f));
    }

    // ---------------------------------------------------------------------------------------------
    // Храм / исповедальня «Вселенское Православие» (юго-западное крыло)
    // ---------------------------------------------------------------------------------------------

    private void BuildChapel()
    {
        var room = new Node3D { Name = "Chapel" };
        _world.AddChild(room);

        const float h = 4.6f;
        const float cx = -4.3f;
        Color wall = new(0.13f, 0.08f, 0.20f);
        Color trim = new(0.42f, 0.30f, 0.22f);
        Color accent = new(0.62f, 0.42f, 0.86f);

        BuildRoomFloorAndCeiling(
            room, -9.5f, 0.9f, 8.2f, 14.8f, h,
            new Color(0.095f, 0.07f, 0.15f), new Color(0.12f, 0.09f, 0.185f), new Color(0.16f, 0.11f, 0.10f), 59,
            new Color(0.045f, 0.03f, 0.075f), new Color(0.10f, 0.065f, 0.14f), beamsAlongZ: true);

        BuildWallX(room, "WallNorth", 8.2f, -9.5f, 0.9f, h, wall, trim, accent, new WallOpening(-5.3f, -3.3f, 2.5f));
        BuildWallX(room, "WallSouth", 14.8f, -9.5f, 0.9f, h, wall, trim, accent);
        BuildWallZ(room, "WallWest", -9.5f, 8.2f, 14.8f, h, wall, trim, accent);
        BuildWallZ(room, "WallEast", 0.9f, 8.2f, 14.8f, h, wall, trim, accent);

        // Ковровая дорожка к алтарю.
        AddFloorStrip(room, cx - 0.72f, cx + 0.72f, 8.45f, 13.45f, new Color(0.28f, 0.07f, 0.10f), 0.012f);
        AddFloorStrip(room, cx - 0.80f, cx - 0.72f, 8.45f, 13.45f, new Color(0.60f, 0.44f, 0.16f), 0.013f);
        AddFloorStrip(room, cx + 0.72f, cx + 0.80f, 8.45f, 13.45f, new Color(0.60f, 0.44f, 0.16f), 0.013f);

        // Свет: тёплая люстра, свечи алтаря и фиолетовая подсветка нефа.
        AddOmni(room, "ChapelChandelierLight", new Vector3(cx, 3.0f, 11.3f), new Color(1.0f, 0.76f, 0.52f), 1.6f, 9.5f);
        AddOmni(room, "ChapelAltarLight", new Vector3(cx, 1.75f, 13.55f), new Color(1.0f, 0.62f, 0.30f), 1.25f, 6.0f);
        AddOmni(room, "ChapelVioletFill", new Vector3(cx, 3.7f, 9.3f), new Color(0.62f, 0.42f, 1.0f), 0.95f, 9.0f);

        // Люстра-паникадило.
        var chandelier = new Node3D { Name = "Chandelier", Position = new Vector3(cx, 3.25f, 11.3f) };
        room.AddChild(chandelier);
        AddCylinder(chandelier, "Chain", new Vector3(0.0f, 0.72f, 0.0f), 0.025f, 0.025f, 1.4f, Lit(ColSteelDark), null, 5);
        AddTorus(chandelier, "Ring", Vector3.Zero, 0.58f, 0.72f, Lit(new Color(0.50f, 0.36f, 0.16f), 0.15f), null, 16, 6);
        for (int i = 0; i < 6; i++)
        {
            float a = i * Mathf.Tau / 6.0f;
            Vector3 p = new(Mathf.Cos(a) * 0.65f, 0.10f, Mathf.Sin(a) * 0.65f);
            AddCylinder(chandelier, "ChCandle", p, 0.03f, 0.035f, 0.18f, Lit(new Color(0.92f, 0.88f, 0.78f)), null, 6);
            Node3D flame = AddSphere(chandelier, "ChFlame", p + new Vector3(0.0f, 0.14f, 0.0f), 0.05f, Unshaded(ColAmber), 6, 4, new Vector3(1.0f, 1.5f, 1.0f));
            _flames.Add(flame);
        }

        // Иконостас на южной стене.
        BuildIconostasis(room, cx);

        // Престол перед иконостасом.
        var altar = new Node3D { Name = "Altar", Position = new Vector3(cx, 0.0f, 13.72f) };
        room.AddChild(altar);
        AddBox(altar, "Body", new Vector3(0.0f, 0.48f, 0.0f), new Vector3(1.86f, 0.96f, 0.70f), Lit(new Color(0.22f, 0.13f, 0.08f)));
        AddBox(altar, "Cloth", new Vector3(0.0f, 1.0f, 0.0f), new Vector3(1.98f, 0.06f, 0.82f), Lit(new Color(0.55f, 0.16f, 0.14f)));
        AddBox(altar, "ClothGold", new Vector3(0.0f, 1.005f, 0.38f), new Vector3(1.98f, 0.07f, 0.06f), Unshaded(new Color(0.92f, 0.72f, 0.30f)));
        AddBox(altar, "FrontPanel", new Vector3(0.0f, 0.48f, 0.36f), new Vector3(1.4f, 0.62f, 0.03f), Lit(new Color(0.34f, 0.12f, 0.16f)));
        AddLabel(altar, "AltarLabel", new Vector3(0.0f, 0.48f, 0.385f), "ДА ХРАНИТ ВАС АРХИТЕКТОР", 30, 0.0034f, new Color(1.0f, 0.82f, 0.42f), HorizontalAlignment.Center, 0.0f);
        AddColliderBox(altar, "Collider", new Vector3(0.0f, 0.52f, 0.0f), new Vector3(2.0f, 1.04f, 0.84f));
        // Книга и золотой крест на престоле.
        AddBox(altar, "Gospel", new Vector3(-0.36f, 1.07f, 0.02f), new Vector3(0.44f, 0.07f, 0.30f), Lit(new Color(0.86f, 0.80f, 0.62f)), new Vector3(0.0f, 8.0f, 0.0f));
        AddBox(altar, "CrossV", new Vector3(0.24f, 1.30f, -0.05f), new Vector3(0.07f, 0.52f, 0.06f), Unshaded(new Color(0.95f, 0.76f, 0.32f)));
        AddBox(altar, "CrossH", new Vector3(0.24f, 1.38f, -0.05f), new Vector3(0.26f, 0.065f, 0.06f), Unshaded(new Color(0.95f, 0.76f, 0.32f)));
        AddBox(altar, "CrossBase", new Vector3(0.24f, 1.06f, -0.05f), new Vector3(0.20f, 0.05f, 0.16f), Lit(new Color(0.55f, 0.40f, 0.16f)));
        foreach (float cxp in new[] { -0.78f, 0.78f })
        {
            AddCylinder(altar, "AltarCandle", new Vector3(cxp, 1.15f, 0.0f), 0.035f, 0.035f, 0.22f, Lit(new Color(0.92f, 0.88f, 0.78f)), null, 6);
            Node3D flame = AddSphere(altar, "AltarFlame", new Vector3(cxp, 1.31f, 0.0f), 0.055f, Unshaded(ColAmber), 6, 4, new Vector3(1.0f, 1.5f, 1.0f));
            _flames.Add(flame);
        }

        // Подсвечники по сторонам алтаря.
        foreach (float sx in new[] { cx - 2.95f, cx + 2.95f })
        {
            var stand = new Node3D { Name = "CandleStand", Position = new Vector3(sx, 0.0f, 13.95f) };
            room.AddChild(stand);
            AddCylinder(stand, "Base", new Vector3(0.0f, 0.04f, 0.0f), 0.22f, 0.26f, 0.08f, Lit(ColSteelDark), null, 10);
            AddCylinder(stand, "Pole", new Vector3(0.0f, 0.62f, 0.0f), 0.035f, 0.05f, 1.16f, Lit(new Color(0.50f, 0.36f, 0.16f)), null, 6);
            AddCylinder(stand, "Tray", new Vector3(0.0f, 1.22f, 0.0f), 0.27f, 0.27f, 0.05f, Lit(new Color(0.50f, 0.36f, 0.16f)), null, 10);
            for (int i = 0; i < 5; i++)
            {
                float a = i * Mathf.Tau / 5.0f;
                var p = new Vector3(Mathf.Cos(a) * 0.17f, 1.38f, Mathf.Sin(a) * 0.17f);
                float candleH = 0.18f + (0.06f * (i % 2));
                AddCylinder(stand, "Candle", new Vector3(p.X, 1.25f + (candleH * 0.5f), p.Z), 0.028f, 0.032f, candleH, Lit(new Color(0.94f, 0.90f, 0.78f)), null, 6);
                Node3D flame = AddSphere(stand, "Flame", new Vector3(p.X, 1.27f + candleH, p.Z), 0.045f, Unshaded(ColAmber), 6, 4, new Vector3(1.0f, 1.5f, 1.0f));
                _flames.Add(flame);
            }

            AddColliderBox(stand, "Collider", new Vector3(0.0f, 0.65f, 0.0f), new Vector3(0.42f, 1.3f, 0.42f));
        }

        // Скамьи (3 ряда × 2 колонки) по сторонам от центрального прохода.
        foreach (float pz in new[] { 10.25f, 11.15f, 12.05f })
        {
            AddPew(room, "PewL", new Vector3(cx - 2.4f, 0.0f, pz));
            AddPew(room, "PewR", new Vector3(cx + 2.4f, 0.0f, pz));
        }

        // Витражные окна на боковых стенах (светящиеся панели в рамах).
        Color[] glassColors = { new(0.50f, 0.28f, 0.82f), new(0.90f, 0.58f, 0.22f), new(0.22f, 0.62f, 0.82f) };
        float[] glassZ = { 10.1f, 11.8f, 13.5f };
        for (int i = 0; i < 3; i++)
        {
            AddStainedGlass(room, -9.33f, 0.0f, glassZ[i], glassColors[i]);
            AddStainedGlass(room, 0.73f, 180.0f, glassZ[i], glassColors[(i + 1) % 3]);
        }

        // Табличка над входом (внутренняя плоскость северной стены храма z = 8.35).
        var signRoot = new Node3D { Name = "ChapelSign", Position = new Vector3(cx, 3.15f, 8.38f) };
        room.AddChild(signRoot);
        AddBox(signRoot, "Plate", Vector3.Zero, new Vector3(4.8f, 0.56f, 0.06f), Lit(new Color(0.06f, 0.035f, 0.10f)));
        AddBox(signRoot, "BorderTop", new Vector3(0.0f, 0.27f, 0.02f), new Vector3(4.8f, 0.035f, 0.045f), Unshaded(new Color(0.92f, 0.72f, 0.30f)));
        AddBox(signRoot, "BorderBottom", new Vector3(0.0f, -0.27f, 0.02f), new Vector3(4.8f, 0.035f, 0.045f), Unshaded(new Color(0.92f, 0.72f, 0.30f)));
        AddLabel(signRoot, "Label", new Vector3(0.0f, 0.0f, 0.045f), "ВСЕЛЕНСКОЕ ПРАВОСЛАВИЕ", 48, 0.0044f, new Color(1.0f, 0.84f, 0.50f), HorizontalAlignment.Center, 0.0f);

        // «Тихий угол»: ниша у северо-западной стены — точка сохранения (ритуал/чёрный ящик).
        BuildQuietCorner(room);
    }

    private void BuildIconostasis(Node3D room, float cx)
    {
        // Иконостас развёрнут лицом на север (в неф, -Z): раньше он смотрел в южную стену,
        // из-за чего лики/надписи оказывались за задней панелью. Задняя грань прижата к стене (z = 14.65).
        var icon = new Node3D
        {
            Name = "Iconostasis",
            Position = new Vector3(cx, 0.0f, 14.53f),
            RotationDegrees = new Vector3(0.0f, 180.0f, 0.0f),
        };
        room.AddChild(icon);
        AddColliderBox(icon, "Collider", new Vector3(0.0f, 1.88f, 0.05f), new Vector3(7.4f, 3.76f, 0.34f));
        Color wood = new(0.16f, 0.09f, 0.07f);
        Color woodLight = new(0.28f, 0.17f, 0.10f);
        Color gold = new(0.86f, 0.66f, 0.26f);

        // Задняя стена и карнизы.
        AddBox(icon, "BackPanel", new Vector3(0.0f, 2.0f, -0.06f), new Vector3(7.4f, 3.7f, 0.12f), Lit(wood));
        AddBox(icon, "CorniceTop", new Vector3(0.0f, 3.86f, 0.0f), new Vector3(7.6f, 0.14f, 0.22f), Lit(gold, 0.18f));
        AddBox(icon, "CorniceMid", new Vector3(0.0f, 2.72f, 0.0f), new Vector3(7.5f, 0.08f, 0.16f), Lit(gold, 0.18f));
        AddBox(icon, "CorniceBottom", new Vector3(0.0f, 0.30f, 0.0f), new Vector3(7.5f, 0.12f, 0.16f), Lit(gold, 0.12f));
        foreach (float px in new[] { -3.62f, -3.12f, -2.0f, -0.78f, 0.78f, 2.0f, 3.12f, 3.62f })
        {
            AddBox(icon, "Pilaster", new Vector3(px, 2.0f, 0.0f), new Vector3(0.10f, 3.3f, 0.10f), Lit(woodLight));
        }

        // Царские врата (центральный проём).
        AddBox(icon, "RoyalArch", new Vector3(0.0f, 2.34f, 0.02f), new Vector3(1.36f, 0.16f, 0.10f), Lit(gold, 0.18f));
        foreach (float dx in new[] { -0.29f, 0.29f })
        {
            AddBox(icon, "RoyalDoor", new Vector3(dx, 1.16f, 0.03f), new Vector3(0.52f, 2.20f, 0.08f), Lit(woodLight));
            AddBox(icon, "RoyalDoorTrim", new Vector3(dx, 1.16f, 0.075f), new Vector3(0.06f, 2.0f, 0.02f), Unshaded(gold));
            AddBox(icon, "RoyalDoorPane", new Vector3(dx, 1.75f, 0.075f), new Vector3(0.32f, 0.42f, 0.02f), Lit(new Color(0.30f, 0.18f, 0.52f), 0.5f));
            AddBox(icon, "RoyalDoorBottom", new Vector3(dx, 0.85f, 0.075f), new Vector3(0.34f, 0.62f, 0.02f), Lit(new Color(0.44f, 0.26f, 0.12f)));
        }

        // Центральная икона «АРХИТЕКТОР» над вратами.
        AddIconPanel(icon, new Vector3(0.0f, 3.12f, 0.0f), 1.15f, 0.92f, new Color(0.24f, 0.13f, 0.46f), gold, haloScale: 1.0f);
        AddLabel(icon, "ArchitectLabel", new Vector3(0.0f, 2.79f, 0.10f), "АРХИТЕКТОР", 32, 0.0040f, new Color(1.0f, 0.86f, 0.48f), HorizontalAlignment.Center, 0.0f);

        // Боковые иконы нижнего яруса.
        AddIconPanel(icon, new Vector3(-2.55f, 2.02f, 0.0f), 0.86f, 1.34f, new Color(0.30f, 0.16f, 0.52f), gold, haloScale: 1.0f);
        AddLabel(icon, "LeftIconLabel", new Vector3(-2.55f, 1.22f, 0.10f), "ЗАСТУПНИЦА", 30, 0.0038f, new Color(1.0f, 0.86f, 0.48f), HorizontalAlignment.Center, 0.0f);
        AddIconPanel(icon, new Vector3(-1.38f, 2.02f, 0.0f), 0.68f, 1.20f, new Color(0.14f, 0.36f, 0.44f), gold, haloScale: 0.85f);
        AddIconPanel(icon, new Vector3(1.38f, 2.02f, 0.0f), 0.68f, 1.20f, new Color(0.46f, 0.26f, 0.14f), gold, haloScale: 0.85f);
        AddIconPanel(icon, new Vector3(2.55f, 2.02f, 0.0f), 0.86f, 1.34f, new Color(0.44f, 0.18f, 0.22f), gold, haloScale: 1.0f);
        AddLabel(icon, "RightIconLabel", new Vector3(2.55f, 1.22f, 0.10f), "АРХАНГЕЛ", 30, 0.0038f, new Color(1.0f, 0.86f, 0.48f), HorizontalAlignment.Center, 0.0f);
    }

    private void AddIconPanel(Node3D parent, Vector3 localPosition, float width, float height, Color paneColor, Color gold, float haloScale)
    {
        var panel = new Node3D { Name = "Icon", Position = localPosition };
        parent.AddChild(panel);
        AddBox(panel, "Frame", Vector3.Zero, new Vector3(width, height, 0.08f), Lit(gold, 0.18f));
        AddBox(panel, "Pane", new Vector3(0.0f, 0.0f, 0.035f), new Vector3(width - 0.14f, height - 0.14f, 0.04f), Lit(paneColor, 0.45f));
        // Фигура: нимб, одеяние и крест.
        AddSphere(panel, "Halo", new Vector3(0.0f, height * 0.20f, 0.07f), 0.16f * haloScale, Unshaded(new Color(1.0f, 0.84f, 0.42f)), 10, 5, new Vector3(1.0f, 1.0f, 0.25f));
        AddBox(panel, "Face", new Vector3(0.0f, height * 0.20f, 0.075f), new Vector3(0.15f * haloScale, 0.17f * haloScale, 0.03f), Lit(new Color(0.90f, 0.74f, 0.58f), 0.2f));
        AddBox(panel, "Robe", new Vector3(0.0f, -height * 0.10f, 0.07f), new Vector3(width * 0.42f, height * 0.42f, 0.035f), Lit(paneColor.Lerp(ColWhite, 0.35f), 0.35f));
        AddBox(panel, "CrossV", new Vector3(width * 0.28f, -height * 0.10f, 0.08f), new Vector3(0.035f, height * 0.26f, 0.025f), Unshaded(gold));
        AddBox(panel, "CrossH", new Vector3(width * 0.28f, -height * 0.06f, 0.08f), new Vector3(width * 0.14f, 0.035f, 0.025f), Unshaded(gold));
    }

    private void AddPew(Node3D parent, string name, Vector3 position)
    {
        var pew = new Node3D { Name = name, Position = position };
        parent.AddChild(pew);
        Color seat = new(0.30f, 0.18f, 0.11f);
        Color back = new(0.22f, 0.13f, 0.085f);
        AddBox(pew, "Seat", new Vector3(0.0f, 0.46f, 0.0f), new Vector3(2.8f, 0.10f, 0.46f), Lit(seat));
        AddBox(pew, "SeatTop", new Vector3(0.0f, 0.515f, 0.0f), new Vector3(2.8f, 0.02f, 0.46f), Lit(seat.Lerp(ColAmber, 0.22f)));
        AddBox(pew, "Backrest", new Vector3(0.0f, 0.80f, -0.22f), new Vector3(2.8f, 0.52f, 0.10f), Lit(back));
        AddBox(pew, "BackrestTop", new Vector3(0.0f, 1.08f, -0.22f), new Vector3(2.86f, 0.05f, 0.12f), Lit(new Color(0.42f, 0.30f, 0.16f)));
        foreach (float ex in new[] { -1.36f, 1.36f })
        {
            AddBox(pew, "EndPanel", new Vector3(ex, 0.48f, -0.02f), new Vector3(0.09f, 0.96f, 0.58f), Lit(back));
        }

        AddColliderBox(pew, "Collider", new Vector3(0.0f, 0.54f, -0.04f), new Vector3(2.88f, 1.08f, 0.60f));
    }

    private void AddStainedGlass(Node3D parent, float x, float yawDegrees, float z, Color color)
    {
        var pane = new Node3D { Name = "StainedGlass", Position = new Vector3(x, 2.35f, z) };
        parent.AddChild(pane);
        float thickness = 0.05f;
        AddBox(pane, "Frame", Vector3.Zero, new Vector3(thickness, 2.15f, 0.80f), Lit(new Color(0.30f, 0.20f, 0.12f)));
        AddBox(pane, "Glass", new Vector3(yawDegrees > 90.0f ? -0.02f : 0.02f, 0.0f, 0.0f), new Vector3(thickness, 1.92f, 0.58f), Lit(color, 0.85f));
        float offset = yawDegrees > 90.0f ? -0.045f : 0.045f;
        AddBox(pane, "MullionV", new Vector3(offset, 0.0f, 0.0f), new Vector3(0.02f, 1.92f, 0.05f), Lit(new Color(0.16f, 0.10f, 0.08f)));
        AddBox(pane, "MullionH", new Vector3(offset, 0.0f, 0.0f), new Vector3(0.02f, 0.05f, 0.58f), Lit(new Color(0.16f, 0.10f, 0.08f)));
        AddBox(pane, "Sill", new Vector3(yawDegrees > 90.0f ? -0.04f : 0.04f, -1.10f, 0.0f), new Vector3(0.18f, 0.08f, 0.92f), Lit(new Color(0.36f, 0.24f, 0.14f)));
    }

    // ---------------------------------------------------------------------------------------------
    // Буфет «Усталый штурман» (юго-восточное крыло)
    // ---------------------------------------------------------------------------------------------

    private void BuildBar()
    {
        var room = new Node3D { Name = "Bar" };
        _world.AddChild(room);

        const float h = 3.5f;
        Color wall = new(0.20f, 0.11f, 0.10f);
        Color trim = new(0.46f, 0.30f, 0.20f);
        Color accent = new(0.95f, 0.55f, 0.22f);

        BuildRoomFloorAndCeiling(
            room, 2.4f, 10.4f, 8.0f, 13.8f, h,
            new Color(0.11f, 0.08f, 0.08f), new Color(0.14f, 0.10f, 0.09f), new Color(0.16f, 0.12f, 0.07f), 61,
            new Color(0.045f, 0.028f, 0.028f), new Color(0.085f, 0.055f, 0.05f), beamsAlongZ: false);

        BuildWallX(room, "WallNorth", 8.0f, 2.4f, 10.4f, h, wall, trim, accent, new WallOpening(3.4f, 5.6f, 2.5f));
        BuildWallX(room, "WallSouth", 13.8f, 2.4f, 10.4f, h, wall, trim, accent);
        BuildWallZ(room, "WallWest", 2.4f, 8.0f, 13.8f, h, wall, trim, accent);
        BuildWallZ(room, "WallEast", 10.4f, 8.0f, 13.8f, h, wall, trim, accent);

        // Подвесные лампы: над стойкой бара и над столиком.
        AddPendantLamp(room, new Vector3(7.4f, h, 12.2f), 0.80f, new Color(1.0f, 0.80f, 0.50f), new Color(1.0f, 0.76f, 0.50f), 2.0f, 9.0f);
        AddPendantLamp(room, new Vector3(3.9f, h, 10.5f), 0.85f, new Color(1.0f, 0.80f, 0.50f), new Color(1.0f, 0.78f, 0.54f), 1.3f, 7.5f);
        AddPendantLamp(room, new Vector3(8.6f, h, 10.4f), 0.85f, new Color(1.0f, 0.78f, 0.46f), new Color(1.0f, 0.76f, 0.50f), 1.2f, 7.0f);
        AddOmni(room, "JukeboxGlow", new Vector3(9.35f, 1.7f, 11.3f), new Color(0.92f, 0.42f, 0.86f), 0.8f, 4.5f);

        // Стойка бара вдоль южной стены (с проходом для бармена позади).
        var counter = new Node3D { Name = "BarCounter", Position = new Vector3(6.3f, 0.0f, 12.62f) };
        room.AddChild(counter);
        AddBox(counter, "Body", new Vector3(0.0f, 0.51f, 0.0f), new Vector3(4.6f, 1.02f, 0.55f), Lit(new Color(0.20f, 0.11f, 0.07f)));
        AddBox(counter, "Top", new Vector3(0.0f, 1.07f, -0.04f), new Vector3(4.9f, 0.10f, 0.82f), Lit(new Color(0.46f, 0.30f, 0.18f)));
        AddBox(counter, "TopHi", new Vector3(0.0f, 1.125f, -0.04f), new Vector3(4.9f, 0.02f, 0.82f), Lit(new Color(0.62f, 0.44f, 0.28f)));
        AddBox(counter, "FrontPanel", new Vector3(0.0f, 0.50f, -0.29f), new Vector3(4.3f, 0.66f, 0.04f), Lit(new Color(0.14f, 0.075f, 0.05f)));
        AddBox(counter, "FrontNeon", new Vector3(0.0f, 0.90f, -0.31f), new Vector3(4.2f, 0.04f, 0.03f), Unshaded(new Color(1.0f, 0.62f, 0.24f)));
        AddCylinder(counter, "FootRail", new Vector3(0.0f, 0.22f, -0.40f), 0.035f, 0.035f, 4.6f, Lit(ColSteel), new Vector3(0.0f, 0.0f, 90.0f), 6);
        AddLabel(counter, "CounterLabel", new Vector3(0.0f, 0.52f, -0.32f), "УСТАЛЫЙ ШТУРМАН", 44, 0.0036f, new Color(1.0f, 0.80f, 0.46f), HorizontalAlignment.Center, 0.0f);
        AddColliderBox(counter, "Collider", new Vector3(0.0f, 0.56f, -0.03f), new Vector3(4.9f, 1.12f, 0.86f));

        // Задняя барная полка с бутылками и подиум для бармена.
        AddBox(room, "BackCabinet", new Vector3(6.3f, 0.45f, 13.64f), new Vector3(4.6f, 0.90f, 0.26f), Lit(new Color(0.16f, 0.09f, 0.06f)));
        AddBox(room, "BartenderPlatform", new Vector3(6.3f, 0.18f, 13.20f), new Vector3(4.5f, 0.36f, 0.52f), Lit(new Color(0.22f, 0.13f, 0.08f)));
        // Коллизии крупной мебели за стойкой, чтобы игрок не проходил сквозь шкаф/подиум и бутылки.
        AddColliderBox(room, "BackCabinetCollider", new Vector3(6.3f, 0.45f, 13.58f), new Vector3(4.6f, 0.90f, 0.30f));
        AddColliderBox(room, "BartenderPlatformCollider", new Vector3(6.3f, 0.18f, 13.20f), new Vector3(4.5f, 0.36f, 0.52f));
        foreach (float shelfY in new[] { 1.35f, 1.72f })
        {
            AddBox(room, "BackShelf", new Vector3(6.3f, shelfY, 13.58f), new Vector3(4.5f, 0.05f, 0.18f), Lit(new Color(0.30f, 0.17f, 0.10f)));
        }

        AddBox(room, "BackShelfGlow", new Vector3(6.3f, 1.55f, 13.69f), new Vector3(4.4f, 0.04f, 0.03f), Unshaded(new Color(1.0f, 0.62f, 0.24f)));
        Color[] bottleColors =
        {
            new(0.85f, 0.55f, 0.18f), new(0.16f, 0.52f, 0.30f), new(0.26f, 0.46f, 0.72f), new(0.72f, 0.20f, 0.18f),
            new(0.62f, 0.34f, 0.80f), new(0.88f, 0.84f, 0.62f), new(0.22f, 0.64f, 0.66f),
        };
        for (int i = 0; i < 14; i++)
        {
            float bx = 4.25f + (i * 0.315f);
            bool upper = (i & 1) == 0;
            float shelfY = upper ? 1.75f : 1.38f;
            float bh = 0.24f + (0.05f * (i % 3));
            Color c = bottleColors[i % bottleColors.Length];
            AddCylinder(room, "Bottle", new Vector3(bx, shelfY + (bh * 0.5f), 13.59f), 0.035f, 0.05f, bh, Lit(c, 0.18f), null, 6);
            AddCylinder(room, "BottleNeck", new Vector3(bx, shelfY + bh + 0.045f, 13.59f), 0.018f, 0.022f, 0.09f, Lit(c, 0.18f), null, 6);
        }

        // Меню-табло над полками (CRT на южной стене, лицом на -Z; плоскость стены z = 13.65,
        // корпус толщиной 0.12 прижат к ней, экран на 1.5 см впереди корпуса).
        var menuRoot = new Node3D { Name = "MenuBoard", Position = new Vector3(6.3f, 2.76f, 13.52f), RotationDegrees = new Vector3(0.0f, 180.0f, 0.0f) };
        room.AddChild(menuRoot);
        AddBox(menuRoot, "Casing", new Vector3(0.0f, 0.0f, -0.07f), new Vector3(3.6f, 1.18f, 0.12f), Lit(new Color(0.10f, 0.07f, 0.06f)));
        AddBox(menuRoot, "CasingTop", new Vector3(0.0f, 0.60f, -0.02f), new Vector3(3.66f, 0.05f, 0.16f), Lit(new Color(0.50f, 0.34f, 0.18f)));
        AddBox(menuRoot, "CasingBottom", new Vector3(0.0f, -0.60f, -0.02f), new Vector3(3.66f, 0.05f, 0.16f), Lit(new Color(0.30f, 0.18f, 0.10f)));
        _crtMenu = CreateCrt(menuRoot, "MenuCrt", new Vector3(0.0f, 0.0f, 0.005f), new Vector2(3.36f, 1.04f), 320, 180, out _);

        // Табличка над входом.
        AddDoorwaySign(room, "BarSign", new Vector3(4.5f, 2.95f, 8.17f), 0.0f, "БУФЕТ «УСТАЛЫЙ ШТУРМАН»", ColAmber, 2.7f);

        // Столики со стульями. TableB стоит с запасом от музыкального автомата и аркадного
        // автомата: раньше их коллизии смыкались с барной стойкой, и угол с «Archi-16»
        // оказывался отрезанным — подойти к автомату было нельзя (подсказка [E] ловилась
        // только с другой стороны стойки).
        const float tableBx = 8.05f;
        AddRoundTable(room, "TableA", new Vector3(3.9f, 0.0f, 10.5f), 0.62f, new Color(0.42f, 0.28f, 0.16f), ColSteelDark);
        AddRoundTable(room, "TableB", new Vector3(tableBx, 0.0f, 10.4f), 0.62f, new Color(0.42f, 0.28f, 0.16f), ColSteelDark);
        Color[] stoolSeats = { new(0.48f, 0.16f, 0.12f), new(0.24f, 0.36f, 0.44f), new(0.52f, 0.36f, 0.14f), new(0.26f, 0.40f, 0.24f) };
        float[] anglesA = { 0.45f, 1.85f, 3.95f, 5.15f };
        float[] anglesB = { 0.95f, 2.55f, 4.25f, 5.75f };
        for (int i = 0; i < 4; i++)
        {
            AddStool(room, "StoolA", new Vector3(3.9f + (Mathf.Cos(anglesA[i]) * 0.96f), 0.0f, 10.5f + (Mathf.Sin(anglesA[i]) * 0.96f)), stoolSeats[i]);
            AddStool(room, "StoolB", new Vector3(tableBx + (Mathf.Cos(anglesB[i]) * 0.96f), 0.0f, 10.4f + (Mathf.Sin(anglesB[i]) * 0.96f)), stoolSeats[(i + 1) % stoolSeats.Length]);
        }

        AddStool(room, "BarStoolL", new Vector3(4.85f, 0.0f, 11.82f), new Color(0.50f, 0.18f, 0.12f));
        AddStool(room, "BarStoolR", new Vector3(7.75f, 0.0f, 11.82f), new Color(0.50f, 0.18f, 0.12f));

        // Кружки и тарелки на столах.
        AddCylinder(room, "MugA", new Vector3(3.78f, 1.02f, 10.42f), 0.055f, 0.05f, 0.13f, Lit(new Color(0.86f, 0.84f, 0.76f)), null, 8);
        AddCylinder(room, "MugB", new Vector3(tableBx + 0.12f, 1.02f, 10.32f), 0.055f, 0.05f, 0.13f, Lit(new Color(0.86f, 0.84f, 0.76f)), null, 8);
        AddCylinder(room, "PlateA", new Vector3(4.08f, 0.985f, 10.66f), 0.16f, 0.13f, 0.03f, Lit(new Color(0.80f, 0.78f, 0.70f)), null, 10);
        AddCylinder(room, "PlateB", new Vector3(tableBx - 0.18f, 0.985f, 10.58f), 0.16f, 0.13f, 0.03f, Lit(new Color(0.80f, 0.78f, 0.70f)), null, 10);
        AddBox(room, "BottleOnTableA", new Vector3(3.98f, 1.12f, 10.32f), new Vector3(0.07f, 0.26f, 0.07f), Lit(new Color(0.20f, 0.52f, 0.28f), 0.15f));

        // Музыкальный автомат у восточной стены (плоскость стены x = 10.25; корпус глубиной 0.46 прижат).
        var jukebox = new Node3D { Name = "Jukebox", Position = new Vector3(10.02f, 0.0f, 11.3f), RotationDegrees = new Vector3(0.0f, -90.0f, 0.0f) };
        room.AddChild(jukebox);
        AddBox(jukebox, "Body", new Vector3(0.0f, 0.76f, 0.0f), new Vector3(0.96f, 1.52f, 0.46f), Lit(new Color(0.42f, 0.16f, 0.12f)));
        AddSphere(jukebox, "Arch", new Vector3(0.0f, 1.52f, 0.0f), 0.48f, Lit(new Color(0.52f, 0.20f, 0.14f)), 12, 6, new Vector3(1.0f, 0.62f, 0.48f));
        AddBox(jukebox, "NeonL", new Vector3(-0.40f, 0.86f, 0.24f), new Vector3(0.045f, 1.20f, 0.03f), Unshaded(new Color(0.20f, 0.90f, 1.0f)));
        AddBox(jukebox, "NeonR", new Vector3(0.40f, 0.86f, 0.24f), new Vector3(0.045f, 1.20f, 0.03f), Unshaded(new Color(1.0f, 0.35f, 0.80f)));
        AddBox(jukebox, "DisplayPanel", new Vector3(0.0f, 1.08f, 0.235f), new Vector3(0.66f, 0.34f, 0.03f), Unshaded(new Color(0.98f, 0.62f, 0.22f)));
        AddLabel(jukebox, "DisplayLabel", new Vector3(0.0f, 1.08f, 0.26f), "ХИТЫ СМЕНЫ", 30, 0.0034f, new Color(0.14f, 0.06f, 0.03f), HorizontalAlignment.Center, 0.0f);
        AddBox(jukebox, "SpeakerGrill", new Vector3(0.0f, 0.56f, 0.235f), new Vector3(0.68f, 0.52f, 0.04f), Lit(new Color(0.08f, 0.06f, 0.06f)));
        foreach (float dx in new[] { -0.17f, 0.17f })
        {
            AddCylinder(jukebox, "Speaker", new Vector3(dx, 0.56f, 0.26f), 0.13f, 0.13f, 0.025f, Lit(new Color(0.20f, 0.16f, 0.14f)), new Vector3(90.0f, 0.0f, 0.0f), 10);
            AddCylinder(jukebox, "SpeakerCore", new Vector3(dx, 0.56f, 0.275f), 0.055f, 0.055f, 0.02f, Unshaded(new Color(0.90f, 0.42f, 0.80f)), new Vector3(90.0f, 0.0f, 0.0f), 8);
        }

        AddColliderBox(jukebox, "Collider", new Vector3(0.0f, 0.85f, 0.0f), new Vector3(1.0f, 1.7f, 0.58f));

        // Аркадный автомат «Archi-16» рядом с музыкальным автоматом у восточной стены (глубина 0.56).
        var arcade = new Node3D { Name = "Archi16Cabinet", Position = new Vector3(9.97f, 0.0f, 12.65f), RotationDegrees = new Vector3(0.0f, -90.0f, 0.0f) };
        room.AddChild(arcade);
        AddBox(arcade, "Body", new Vector3(0.0f, 0.86f, 0.0f), new Vector3(0.86f, 1.72f, 0.56f), Lit(new Color(0.12f, 0.10f, 0.20f)));
        AddBox(arcade, "Screen", new Vector3(0.0f, 1.18f, 0.292f), new Vector3(0.64f, 0.46f, 0.02f), Unshaded(new Color(0.04f, 0.20f, 0.26f)));
        AddBox(arcade, "ScreenGlow", new Vector3(0.0f, 1.18f, 0.305f), new Vector3(0.50f, 0.06f, 0.01f), Unshaded(new Color(0.25f, 0.95f, 0.72f)));
        AddBox(arcade, "Marquee", new Vector3(0.0f, 1.58f, 0.292f), new Vector3(0.72f, 0.18f, 0.02f), Unshaded(new Color(1.0f, 0.36f, 0.72f)));
        AddLabel(arcade, "MarqueeLabel", new Vector3(0.0f, 1.58f, 0.31f), "ARCHI-16", 30, 0.0032f, new Color(0.08f, 0.02f, 0.10f), HorizontalAlignment.Center, 0.0f);
        AddBox(arcade, "ControlDeck", new Vector3(0.0f, 0.92f, 0.34f), new Vector3(0.78f, 0.10f, 0.22f), Lit(new Color(0.20f, 0.16f, 0.30f)));
        AddCylinder(arcade, "Joystick", new Vector3(-0.20f, 1.02f, 0.36f), 0.035f, 0.045f, 0.14f, Lit(new Color(0.80f, 0.16f, 0.22f)), null, 8);
        foreach (float dx in new[] { 0.04f, 0.14f, 0.24f })
        {
            AddCylinder(arcade, "Button", new Vector3(dx, 0.985f, 0.36f), 0.035f, 0.035f, 0.035f, Unshaded(new Color(1.0f, 0.78f, 0.22f)), null, 8);
        }
        AddColliderBox(arcade, "Collider", new Vector3(0.0f, 0.86f, 0.0f), new Vector3(0.90f, 1.72f, 0.62f));

        // Стенная доска «Рисунки экипажа» на западной стене (плоскость стены x = 2.55; корпус прижат,
// экран смотрит в зал, +Z корня → +X мира). Превью рисует HubCrtScreen.DrawingBoard.
        var drawingBoard = new Node3D { Name = "DrawingBoard", Position = new Vector3(2.605f, 1.62f, 10.9f), RotationDegrees = new Vector3(0.0f, 90.0f, 0.0f) };
        room.AddChild(drawingBoard);
        AddBox(drawingBoard, "Frame", new Vector3(0.0f, 0.0f, -0.015f), new Vector3(1.50f, 0.96f, 0.07f), Lit(new Color(0.34f, 0.22f, 0.13f)));
        AddBox(drawingBoard, "FrameTrimTop", new Vector3(0.0f, 0.50f, 0.02f), new Vector3(1.56f, 0.05f, 0.09f), Lit(new Color(0.52f, 0.36f, 0.20f)));
        AddBox(drawingBoard, "FrameTrimBottom", new Vector3(0.0f, -0.50f, 0.02f), new Vector3(1.56f, 0.05f, 0.09f), Lit(new Color(0.30f, 0.19f, 0.11f)));
        AddBox(drawingBoard, "BoardLabelPlate", new Vector3(0.0f, 0.585f, 0.02f), new Vector3(1.0f, 0.13f, 0.03f), Unshaded(new Color(0.10f, 0.24f, 0.28f)));
        AddLabel(drawingBoard, "BoardLabel", new Vector3(0.0f, 0.585f, 0.04f), "РИСУНКИ ЭКИПАЖА", 30, 0.0034f, new Color(0.80f, 0.97f, 1.0f), HorizontalAlignment.Center, 0.0f);
        _crtDrawing = CreateCrt(drawingBoard, "DrawingCrt", new Vector3(0.0f, 0.0f, 0.025f), new Vector2(1.38f, 0.78f), 320, 180, out _);
        _crtDrawing.ConfigureDrawingBoard(null, null, null);
        AddOmni(room, "DrawingBoardGlow", new Vector3(3.05f, 1.75f, 10.9f), new Color(0.55f, 0.88f, 1.0f), 0.55f, 3.6f);

        // Бочки у западной стены и скамья.
        foreach (var (bx, bz) in new[] { (2.92f, 13.25f), (3.02f, 12.55f) })
        {
            AddCylinder(room, "Keg", new Vector3(bx, 0.42f, bz), 0.28f, 0.30f, 0.84f, Lit(new Color(0.28f, 0.20f, 0.14f)), null, 10);
            AddTorus(room, "KegBand", new Vector3(bx, 0.62f, bz), 0.27f, 0.31f, Lit(ColSteelDark), null, 10, 4);
            AddTorus(room, "KegBand", new Vector3(bx, 0.22f, bz), 0.27f, 0.31f, Lit(ColSteelDark), null, 10, 4);
        }

        AddColliderBox(room, "KegCollider", new Vector3(2.97f, 0.42f, 12.9f), new Vector3(0.72f, 0.84f, 1.4f));
        AddBench(room, "BoothBench", new Vector3(3.0f, 0.0f, 9.0f), 90.0f, 1.3f);
        AddPlant(room, "BarPlant", new Vector3(2.95f, 0.0f, 8.5f), 0.9f);
        AddPoster(room, "BarPoster", new Vector3(10.22f, 2.15f, 9.2f), -90.0f, 1.4f, 0.5f, new Color(0.14f, 0.07f, 0.06f), new Color(0.46f, 0.30f, 0.20f), "ПЕЙТЕ КОМПОТ", "ОН ПОЛЕЗНЕЕ", ColAmber, ColCyanBright);
    }

    // ---------------------------------------------------------------------------------------------
    // Шлюз «ШЛЮЗ 3» (восточное крыло) + окно на пристыкованный корабль
    // ---------------------------------------------------------------------------------------------

    private void BuildGateHall()
    {
        var hall = new Node3D { Name = "GateHall" };
        _world.AddChild(hall);

        const float h = 3.7f;
        Color wall = new(0.095f, 0.135f, 0.225f);
        Color trim = new(0.28f, 0.40f, 0.58f);
        Color accent = new(0.22f, 0.75f, 0.88f);

        BuildRoomFloorAndCeiling(
            hall, 9.0f, 15.2f, -3.6f, 2.6f, h,
            new Color(0.08f, 0.11f, 0.18f), new Color(0.10f, 0.14f, 0.23f), new Color(0.20f, 0.13f, 0.06f), 67,
            new Color(0.03f, 0.045f, 0.09f), new Color(0.07f, 0.10f, 0.18f), beamsAlongZ: false);

        BuildWallZ(hall, "WallWest", 9.0f, -3.6f, 2.6f, h, wall, trim, accent, new WallOpening(-2.1f, -0.1f, 2.5f));
        BuildWallX(hall, "WallSouth", 2.6f, 9.0f, 15.2f, h, wall, trim, accent, new WallOpening(12.0f, 14.0f, 2.5f));
        BuildWallZ(hall, "WallEast", 15.2f, -3.6f, 2.6f, h, wall, trim, accent);
        BuildGateWindowWall(hall, wall, wallDark: new Color(0.04f, 0.065f, 0.12f));

        AddOmni(hall, "GateHallLightA", new Vector3(10.5f, 3.2f, -1.5f), new Color(0.78f, 0.90f, 1.0f), 1.8f, 8.5f);
        AddOmni(hall, "GateHallLightB", new Vector3(13.1f, 3.2f, 1.1f), new Color(0.78f, 0.90f, 1.0f), 1.6f, 8.0f);
        AddCeilingTubeLamp(hall, new Vector3(10.5f, h - 0.16f, -1.5f), 90.0f, new Color(0.80f, 0.95f, 1.0f));
        AddCeilingTubeLamp(hall, new Vector3(13.1f, h - 0.16f, 1.0f), 90.0f, new Color(0.80f, 0.95f, 1.0f));

        // Шлюз «ШЛЮЗ 3» на восточной стене (корень повёрнут на -90°, лицом в зал).
        _lampRed = Unshaded(ColRed);
        _lampGreen = Unshaded(new Color(0.30f, 0.95f, 0.36f));
        BuildGate(hall);

        // Окно на пристыкованный корабль «Утренняя Звезда».
        BuildDockedShipView(hall);

        // Направляющая от коридора к шлюзу.
        AddFloorGuide(hall, new Vector3(9.05f, 0.0f, -1.1f), new Vector3(13.55f, 0.0f, -0.5f), ColOrange, 0.68f, 0.085f, 0.32f, 0.25f, 0.3f);
        AddFloorChevron(hall, new Vector3(13.85f, 0.0f, -0.5f), new Vector3(1.0f, 0.0f, 0.0f), ColAmber);
        AddFloorStrip(hall, 14.0f, 14.95f, -1.42f, -1.30f, ColOrange, 0.014f);
        AddFloorStrip(hall, 14.0f, 14.95f, 0.30f, 0.42f, ColOrange, 0.014f);

        // Табличка «→ КУБРИК» над южным проёмом (внутренняя плоскость южной стены z = 2.45).
        AddDoorwaySign(hall, "SignCrew", new Vector3(13.0f, 2.97f, 2.425f), 180.0f, "КУБРИК · ЗАПРАВКА", new Color(0.70f, 0.95f, 0.85f), 2.4f);

        // Информационная стойка с табло рейсов у окна.
        var info = new Node3D { Name = "GateInfoPost", Position = new Vector3(9.85f, 0.0f, -2.55f), RotationDegrees = new Vector3(0.0f, 35.0f, 0.0f) };
        hall.AddChild(info);
        AddBox(info, "Pole", new Vector3(0.0f, 0.55f, 0.0f), new Vector3(0.30f, 1.10f, 0.20f), Lit(ColSteelDark));
        AddBox(info, "Base", new Vector3(0.0f, 0.04f, 0.0f), new Vector3(0.56f, 0.08f, 0.44f), Lit(ColSteel));
        AddBox(info, "Head", new Vector3(0.0f, 1.62f, 0.0f), new Vector3(1.18f, 0.74f, 0.12f), Lit(new Color(0.09f, 0.14f, 0.26f)));
        _crtGate = CreateCrt(info, "GateCrt", new Vector3(0.0f, 1.62f, 0.065f), new Vector2(1.04f, 0.585f), 320, 180, out _);
        AddColliderBox(info, "Collider", new Vector3(0.0f, 0.9f, 0.0f), new Vector3(0.9f, 1.8f, 0.42f));

        AddBench(hall, "GateBench", new Vector3(14.35f, 0.0f, 1.65f), -90.0f, 1.4f);
        AddPlant(hall, "GatePlant", new Vector3(9.55f, 0.0f, 2.05f), 0.95f);
        AddPoster(hall, "GatePoster", new Vector3(9.17f, 2.05f, 1.2f), 90.0f, 1.5f, 0.5f, new Color(0.04f, 0.07f, 0.15f), ColSteel, "ПОСАДКА ПО", "РАСПИСАНИЮ", ColCyanBright, ColAmber);

        // Дополнительные терминалы зала шлюза: питомцы и доска вакансий.
        // Табло рейсов у окна уже стоит — ему добавляется только интерактив.
        BuildGateHallTerminals(hall);
    }

    private void BuildGateWindowWall(Node3D hall, Color wall, Color wallDark)
    {
        const float z = -3.6f;
        const float thickness = 0.34f;
        const float winLeft = 10.2f;
        const float winRight = 14.2f;
        const float winBottom = 0.70f;
        const float winTop = 3.0f;
        float wallZ = z - (thickness * 0.5f);
        float midX = (winLeft + winRight) * 0.5f;
        float width = winRight - winLeft;

        AddSolidBox(hall, "GateWinLeft", new Vector3((9.0f + winLeft) * 0.5f, 1.85f, wallZ), new Vector3(winLeft - 9.0f, 3.7f, thickness), Lit(wall));
        AddSolidBox(hall, "GateWinRight", new Vector3((winRight + 15.2f) * 0.5f, 1.85f, wallZ), new Vector3(15.2f - winRight, 3.7f, thickness), Lit(wall));
        AddSolidBox(hall, "GateWinBottom", new Vector3(midX, winBottom * 0.5f, wallZ), new Vector3(width, winBottom, thickness), Lit(new Color(0.06f, 0.09f, 0.17f)));
        AddSolidBox(hall, "GateWinTop", new Vector3(midX, winTop + ((3.7f - winTop) * 0.5f), wallZ), new Vector3(width, 3.7f - winTop, thickness), Lit(wall));
        AddColliderBox(hall, "GateWindowGlassCollider", new Vector3(midX, (winBottom + winTop) * 0.5f, z - 0.1f), new Vector3(width, winTop - winBottom, 0.12f));

        const float fz = z + 0.06f;
        Color frameCol = new(0.18f, 0.28f, 0.47f);
        Color frameHi = new(0.28f, 0.41f, 0.63f);
        AddBox(hall, "GateWinFrameTop", new Vector3(midX, winTop + 0.06f, fz), new Vector3(width + 0.32f, 0.16f, 0.16f), Lit(frameCol));
        AddBox(hall, "GateWinFrameBottom", new Vector3(midX, winBottom - 0.06f, fz), new Vector3(width + 0.32f, 0.16f, 0.16f), Lit(frameCol));
        AddBox(hall, "GateWinSill", new Vector3(midX, winBottom - 0.16f, z + 0.20f), new Vector3(width + 0.5f, 0.10f, 0.44f), Lit(frameHi));
        AddBox(hall, "GateWinFrameLeft", new Vector3(winLeft - 0.06f, (winBottom + winTop) * 0.5f, fz), new Vector3(0.16f, winTop - winBottom + 0.2f, 0.16f), Lit(frameCol));
        AddBox(hall, "GateWinFrameRight", new Vector3(winRight + 0.06f, (winBottom + winTop) * 0.5f, fz), new Vector3(0.16f, winTop - winBottom + 0.2f, 0.16f), Lit(frameCol));
        foreach (float mx in new[] { 10.95f, 13.45f })
        {
            AddBox(hall, "GateWinMullion", new Vector3(mx, (winBottom + winTop) * 0.5f, fz), new Vector3(0.10f, winTop - winBottom, 0.13f), Lit(frameCol));
            AddBox(hall, "GateWinMullionHi", new Vector3(mx - 0.038f, (winBottom + winTop) * 0.5f, fz + 0.055f), new Vector3(0.022f, winTop - winBottom, 0.03f), Lit(frameHi));
        }

        _ = wallDark;
    }

    private void BuildGate(Node3D hall)
    {
        const float doorWidth = 1.8f;
        const float doorHeight = 2.5f;
        // Корень шлюза прижат к восточной стене (плоскость x = 15.05): рама/створки больше не висят в 6 см от неё.
        _gateRoot = new Node3D { Name = "AirlockGate", Position = new Vector3(15.08f, 0.0f, -0.5f), RotationDegrees = new Vector3(0.0f, -90.0f, 0.0f) };
        hall.AddChild(_gateRoot);

        // Светящийся проём за створками.
        AddQuad(_gateRoot, "DoorwayGlow", new Vector3(0.0f, doorHeight * 0.5f, 0.04f), new Vector2(doorWidth, doorHeight), Unshaded(new Color(0.84f, 0.97f, 1.0f)));
        AddQuad(_gateRoot, "DoorwayCore", new Vector3(0.0f, doorHeight * 0.55f, 0.05f), new Vector2(0.56f, doorHeight * 0.72f), Unshaded(ColWhite));

        // Створки «0» и «3» (каждая — узел с декором, сдвигаются при приближении игрока).
        _doorLeft = BuildGateDoorPanel(_gateRoot, "DoorLeft", isRight: false);
        _doorRight = BuildGateDoorPanel(_gateRoot, "DoorRight", isRight: true);
        _gateDoorHomeLeft = new Vector3(-doorWidth * 0.25f, doorHeight * 0.5f, 0.08f);
        _doorLeft.Position = _gateDoorHomeLeft;
        _doorRight.Position = new Vector3(doorWidth * 0.25f, doorHeight * 0.5f, 0.08f);
        _doorDigitLeft = _doorLeft.GetNode<Label3D>("Digit");
        _doorDigitRight = _doorRight.GetNode<Label3D>("Digit");

        // Рама шлюза + коллизии стоек (проём между ними свободен, перекрытий нет).
        AddBox(_gateRoot, "PostLeft", new Vector3(-1.08f, 1.46f, 0.24f), new Vector3(0.30f, 2.92f, 0.42f), Lit(ColSteel));
        AddBox(_gateRoot, "PostRight", new Vector3(1.08f, 1.46f, 0.24f), new Vector3(0.30f, 2.92f, 0.42f), Lit(ColSteel));
        AddColliderBox(_gateRoot, "PostLeftCollider", new Vector3(-1.08f, 1.46f, 0.24f), new Vector3(0.30f, 2.92f, 0.42f));
        AddColliderBox(_gateRoot, "PostRightCollider", new Vector3(1.08f, 1.46f, 0.24f), new Vector3(0.30f, 2.92f, 0.42f));
        AddBox(_gateRoot, "Lintel", new Vector3(0.0f, 2.74f, 0.24f), new Vector3(2.46f, 0.28f, 0.44f), Lit(ColSteelDark));
        AddBox(_gateRoot, "LintelFront", new Vector3(0.0f, 2.76f, 0.47f), new Vector3(2.46f, 0.05f, 0.05f), Lit(ColSteelLight));
        foreach (float sx in new[] { -1.08f, 1.08f })
        {
            AddBox(_gateRoot, "PostTrim", new Vector3(sx, 1.46f, 0.46f), new Vector3(0.05f, 2.84f, 0.05f), Lit(ColSteelLight));
            foreach (float sy in new[] { 0.55f, 0.95f, 1.35f, 1.75f })
            {
                AddBox(_gateRoot, "PostHazard", new Vector3(sx, sy, 0.47f), new Vector3(0.22f, 0.18f, 0.03f), Unshaded(ColOrange));
            }
        }

        // Большая 3D-табличка «ШЛЮЗ 3» вплотную к стене над рамой (плоскость стены в локальных
        // координатах шлюза z = 0.03; плита 0.08 прижата задней гранью, рамка и текст — перед плитой).
        AddBox(_gateRoot, "SignPlate", new Vector3(0.0f, 3.24f, 0.07f), new Vector3(2.75f, 0.60f, 0.08f), Lit(new Color(0.03f, 0.055f, 0.13f)));
        Color signBorder = new(0.16f, 0.72f, 0.86f);
        AddBox(_gateRoot, "SignBorderTop", new Vector3(0.0f, 3.52f, 0.12f), new Vector3(2.75f, 0.038f, 0.02f), Unshaded(signBorder));
        AddBox(_gateRoot, "SignBorderBottom", new Vector3(0.0f, 2.96f, 0.12f), new Vector3(2.75f, 0.038f, 0.02f), Unshaded(signBorder));
        AddBox(_gateRoot, "SignBorderLeft", new Vector3(-1.36f, 3.24f, 0.12f), new Vector3(0.038f, 0.60f, 0.02f), Unshaded(signBorder));
        AddBox(_gateRoot, "SignBorderRight", new Vector3(1.36f, 3.24f, 0.12f), new Vector3(0.038f, 0.60f, 0.02f), Unshaded(signBorder));
        AddLabel(_gateRoot, "GateSignLabel", new Vector3(0.0f, 3.24f, 0.135f), "ШЛЮЗ 3", 92, 0.0056f, ColCyanBright, HorizontalAlignment.Center, 0.0f);

        // Лампа статуса (красная/зелёная, мигает) и свет шлюза.
        _gateLamp = AddBox(_gateRoot, "GateLamp", new Vector3(0.0f, 2.74f, 0.47f), new Vector3(0.26f, 0.12f, 0.06f), _lampRed);
        _gateLight = AddOmni(_gateRoot, "GateLight", new Vector3(0.0f, 1.5f, 1.35f), new Color(0.74f, 0.95f, 1.0f), 0.0f, 7.0f);
    }

    private MeshInstance3D BuildGateDoorPanel(Node3D parent, string name, bool isRight)
    {
        const float doorWidth = 1.8f;
        const float doorHeight = 2.5f;
        var panel = new MeshInstance3D
        {
            Name = name,
            Mesh = new BoxMesh { Size = new Vector3(doorWidth * 0.5f, doorHeight, 0.08f) },
            MaterialOverride = Lit(ColDoor),
        };
        parent.AddChild(panel);
        float w = doorWidth * 0.5f;
        float dir = isRight ? 1.0f : -1.0f;
        AddBox(panel, "EdgeLight", new Vector3(-dir * ((w * 0.5f) - 0.04f), 0.0f, 0.045f), new Vector3(0.06f, doorHeight - 0.06f, 0.02f), Lit(ColSteelLight));
        AddBox(panel, "EdgeDark", new Vector3(dir * ((w * 0.5f) - 0.03f), 0.0f, 0.045f), new Vector3(0.05f, doorHeight - 0.06f, 0.02f), Lit(new Color(0.10f, 0.16f, 0.30f)));
        foreach (float sy in new[] { 0.48f, -0.12f, -0.78f })
        {
            AddBox(panel, "Seam", new Vector3(0.0f, sy, 0.045f), new Vector3(w - 0.08f, 0.035f, 0.02f), Lit(new Color(0.12f, 0.19f, 0.34f)));
        }

        AddBox(panel, "Porthole", new Vector3(dir * 0.10f, 0.32f, 0.05f), new Vector3(0.11f, 0.40f, 0.03f), Unshaded(new Color(0.24f, 0.82f, 0.95f)));
        AddBox(panel, "PortholeGlint", new Vector3(dir * 0.10f, 0.38f, 0.07f), new Vector3(0.04f, 0.15f, 0.02f), Unshaded(ColCyanBright));
        for (int i = 0; i < 3; i++)
        {
            float hx = (-w * 0.5f) + 0.125f + (i * 0.25f);
            AddBox(panel, "Hazard", new Vector3(hx, (-doorHeight * 0.5f) + 0.17f, 0.05f), new Vector3(0.13f, 0.28f, 0.02f), Unshaded(ColOrange));
        }

        AddLabel(panel, "Digit", new Vector3(0.0f, 0.70f, 0.06f), isRight ? "3" : "0", 84, 0.0046f, ColCyanBright, HorizontalAlignment.Center, 0.0f);
        return panel;
    }

    private void BuildDockedShipView(Node3D hall)
    {
        // Корабль «Утренняя Звезда» за окном шлюза (отдельный слой визуала 2, освещается только DockLight).
        // Модель общая с пристыкованным кораблём в полёте (DockedShipModel), чтобы силуэт/палитра совпадали.
        DockedShipModel ship = DockedShipModel.Create(includeNameLabel: true);
        _dockedShip = ship.Root;
        _dockedShip.Position = new Vector3(12.1f, 2.35f, -17.0f);
        _dockedShip.Scale = Vector3.One * 1.5f;
        _dockedShip.RotationDegrees = new Vector3(0.0f, 6.0f, -3.0f);
        hall.AddChild(_dockedShip);
        _dockedShipBase = _dockedShip.Position;
        for (int i = 0; i < ship.BlinkLights.Count; i++)
        {
            _dockBlinkLights.Add(ship.BlinkLights[i]);
        }

        // Стыковочная ферма станции (силуэт на переднем плане окна).
        Color gantry = new(0.12f, 0.17f, 0.28f);
        AddBox(hall, "DockGantry", new Vector3(12.2f, 3.55f, -9.5f), new Vector3(0.34f, 0.30f, 12.0f), Lit(gantry));
        AddBox(hall, "DockArmA", new Vector3(12.2f, 3.05f, -14.8f), new Vector3(0.22f, 1.0f, 0.22f), Lit(gantry));
        AddBox(hall, "DockArmB", new Vector3(10.9f, 3.25f, -15.0f), new Vector3(2.4f, 0.16f, 0.22f), Lit(gantry), new Vector3(0.0f, 0.0f, -14.0f));
        foreach (float gz in new[] { -5.5f, -8.0f, -10.5f, -13.0f })
        {
            AddBox(hall, "GantryLight", new Vector3(12.2f, 3.36f, gz), new Vector3(0.16f, 0.08f, 0.16f), Unshaded(ColAmber));
        }

        AddSphere(hall, "DockGuideLamp", new Vector3(12.2f, 3.35f, -15.2f), 0.09f, Unshaded(ColRed), 6, 4);

        // Отдельный источник для корабля (cull mask = 2): светит от станции в сторону корабля.
        _dockSun = AddSun(hall, "DockLight", new Vector3(-0.22f, 0.42f, -0.88f), new Color(1.0f, 0.90f, 0.78f), 1.3f);
        _dockSun.LightCullMask = 2u;
        SetVisualLayers(_dockedShip, 2u);
    }

    // ---------------------------------------------------------------------------------------------
    // Кубрик экипажа + терминал заправки (южное крыло шлюза)
    // ---------------------------------------------------------------------------------------------

    private void BuildCrewQuarters()
    {
        var room = new Node3D { Name = "CrewQuarters" };
        _world.AddChild(room);

        const float h = 3.3f;
        Color wall = new(0.065f, 0.14f, 0.155f);
        Color trim = new(0.22f, 0.42f, 0.44f);
        Color accent = new(0.23f, 0.78f, 0.62f);

        BuildRoomFloorAndCeiling(
            room, 11.4f, 18.2f, 5.6f, 11.4f, h,
            new Color(0.07f, 0.105f, 0.115f), new Color(0.085f, 0.125f, 0.135f), new Color(0.08f, 0.17f, 0.13f), 71,
            new Color(0.025f, 0.045f, 0.05f), new Color(0.055f, 0.09f, 0.10f), beamsAlongZ: true);

        BuildWallX(room, "WallNorth", 5.6f, 11.4f, 18.2f, h, wall, trim, accent, new WallOpening(12.0f, 14.0f, 2.5f));
        BuildWallX(room, "WallSouth", 11.4f, 11.4f, 18.2f, h, wall, trim, accent);
        BuildWallZ(room, "WallWest", 11.4f, 5.6f, 11.4f, h, wall, trim, accent);
        // Проём в восточной стене ведёт в процедурный район мега-хаба (второй вход в кольцо).
        BuildWallZ(room, "WallEast", 18.2f, 5.6f, 11.4f, h, wall, trim, accent, new WallOpening(8.3f, 9.5f, MegaHubDoorTop));

        AddOmni(room, "CrewLight", new Vector3(14.7f, 2.85f, 8.0f), new Color(0.78f, 0.95f, 0.90f), 1.7f, 8.5f);
        AddPendantLamp(room, new Vector3(16.1f, h, 8.5f), 0.80f, new Color(1.0f, 0.82f, 0.58f), new Color(1.0f, 0.82f, 0.60f), 0.95f, 5.0f);
        AddOmni(room, "KioskLight", new Vector3(15.3f, 1.7f, 9.55f), new Color(0.75f, 0.95f, 0.75f), 0.7f, 4.5f);
        AddOmni(room, "ShipyardLight", new Vector3(12.66f, 1.7f, 10.2f), new Color(1.0f, 0.74f, 0.42f), 0.65f, 4.0f);
        AddCeilingTubeLamp(room, new Vector3(14.7f, h - 0.16f, 8.0f), 90.0f, new Color(0.80f, 0.98f, 0.92f));

        // Двухъярусные койки вдоль западной стены.
        AddBunk(room, "BunkA", new Vector3(11.98f, 0.0f, 7.55f), teal: true);
        AddBunk(room, "BunkB", new Vector3(11.98f, 0.0f, 9.95f), teal: false);
        // Точка сохранения «Койка · лог смены»: слот-терминал на раме верхней койки.
        BuildBunkLog(room);

        // Шкафчики вдоль северной стены (правее проёма).
        var lockers = new Node3D { Name = "Lockers", Position = new Vector3(16.0f, 0.0f, 6.05f) };
        room.AddChild(lockers);
        for (int i = 0; i < 4; i++)
        {
            float lx = (i - 1.5f) * 0.65f;
            bool warm = (i & 1) == 1;
            Color body = warm ? new Color(0.22f, 0.34f, 0.20f) : new Color(0.13f, 0.28f, 0.32f);
            AddBox(lockers, "Locker", new Vector3(lx, 0.95f, 0.0f), new Vector3(0.62f, 1.9f, 0.50f), Lit(body));
            AddBox(lockers, "VentA", new Vector3(lx, 1.72f, 0.255f), new Vector3(0.40f, 0.04f, 0.02f), Lit(new Color(0.05f, 0.10f, 0.12f)));
            AddBox(lockers, "VentB", new Vector3(lx, 1.62f, 0.255f), new Vector3(0.40f, 0.04f, 0.02f), Lit(new Color(0.05f, 0.10f, 0.12f)));
            AddBox(lockers, "Handle", new Vector3(lx + 0.23f, 1.0f, 0.265f), new Vector3(0.04f, 0.16f, 0.03f), Unshaded(ColAmber));
            AddBox(lockers, "Tag", new Vector3(lx, 1.30f, 0.262f), new Vector3(0.18f, 0.08f, 0.02f), Lit(new Color(0.86f, 0.84f, 0.76f)));
        }

        AddColliderBox(lockers, "Collider", new Vector3(0.0f, 0.95f, 0.0f), new Vector3(2.62f, 1.9f, 0.52f));

        // Терминал заправки и снаряжения на южной стене.
        var kiosk = new Node3D { Name = "RefuelKiosk", Position = new Vector3(15.3f, 0.0f, 10.72f) };
        room.AddChild(kiosk);
        AddBox(kiosk, "Body", new Vector3(0.0f, 1.125f, 0.0f), new Vector3(1.9f, 2.25f, 0.92f), Lit(new Color(0.10f, 0.17f, 0.19f)));
        AddBox(kiosk, "Header", new Vector3(0.0f, 2.38f, 0.02f), new Vector3(2.02f, 0.44f, 0.98f), Lit(new Color(0.06f, 0.12f, 0.14f)));
        AddBox(kiosk, "HeaderNeon", new Vector3(0.0f, 2.58f, 0.52f), new Vector3(1.8f, 0.04f, 0.03f), Unshaded(new Color(0.30f, 0.92f, 0.62f)));
        AddLabel(kiosk, "HeaderLabel", new Vector3(0.0f, 2.38f, 0.525f), "ЗАПРАВКА · СНАРЯЖЕНИЕ", 36, 0.0040f, ColAmber, HorizontalAlignment.Center, 0.0f);
        AddBox(kiosk, "ScreenBezel", new Vector3(-0.05f, 1.55f, 0.47f), new Vector3(1.34f, 0.82f, 0.06f), Lit(ColSteelDark));
        _crtKiosk = CreateCrt(kiosk, "KioskCrt", new Vector3(-0.05f, 1.55f, 0.505f), new Vector2(1.18f, 0.664f), 320, 180, out _);
        Color[] buttonColors = { new(0.30f, 0.92f, 0.42f), ColAmber, new(1.0f, 0.36f, 0.30f), new(0.30f, 0.86f, 1.0f) };
        for (int i = 0; i < 4; i++)
        {
            AddBox(kiosk, "Button", new Vector3(0.74f, 1.82f - (i * 0.16f), 0.475f), new Vector3(0.16f, 0.08f, 0.04f), Unshaded(buttonColors[i]));
        }

        AddBox(kiosk, "Slot", new Vector3(0.0f, 1.02f, 0.47f), new Vector3(0.70f, 0.10f, 0.04f), Lit(ColSteelDark));
        AddBox(kiosk, "SlotLed", new Vector3(-0.30f, 1.02f, 0.50f), new Vector3(0.06f, 0.06f, 0.02f), Unshaded(ColAmber));
        AddBox(kiosk, "BaseKick", new Vector3(0.0f, 0.10f, 0.475f), new Vector3(1.84f, 0.20f, 0.04f), Lit(ColSteelDark));
        AddColliderBox(kiosk, "Collider", new Vector3(0.0f, 1.24f, 0.0f), new Vector3(2.0f, 2.48f, 0.98f));

        // Терминал верфи и гаража на южной стене (левее плаката, правее коек).
        BuildShipyardTerminal(room);

        // Топливные баллоны в юго-восточном углу.
        foreach (float tx in new[] { 16.65f, 17.15f })
        {
            AddCylinder(room, "FuelTank", new Vector3(tx, 0.62f, 10.98f), 0.22f, 0.22f, 1.24f, Lit(new Color(0.30f, 0.34f, 0.38f)), null, 10);
            AddTorus(room, "TankBand", new Vector3(tx, 1.02f, 10.98f), 0.205f, 0.235f, Unshaded(ColAmber), null, 10, 4);
            AddCylinder(room, "TankCap", new Vector3(tx, 1.30f, 10.98f), 0.07f, 0.10f, 0.14f, Lit(ColSteelDark), null, 6);
        }

        AddColliderBox(room, "TankCollider", new Vector3(16.9f, 0.62f, 10.98f), new Vector3(1.0f, 1.24f, 0.52f));

        // Стол экипажа и табуреты.
        AddRoundTable(room, "CrewTable", new Vector3(16.1f, 0.0f, 8.5f), 0.55f, new Color(0.38f, 0.30f, 0.20f), ColSteelDark);
        AddStool(room, "CrewStoolL", new Vector3(15.35f, 0.0f, 8.5f), new Color(0.20f, 0.44f, 0.40f));
        AddStool(room, "CrewStoolR", new Vector3(16.85f, 0.0f, 8.5f), new Color(0.46f, 0.34f, 0.16f));
        // Карты и кружки на столе.
        AddBox(room, "StarChart", new Vector3(16.05f, 0.965f, 8.45f), new Vector3(0.40f, 0.02f, 0.30f), Lit(new Color(0.14f, 0.24f, 0.40f)), new Vector3(0.0f, 14.0f, 0.0f));
        AddCylinder(room, "CrewMug", new Vector3(16.25f, 1.02f, 8.36f), 0.055f, 0.05f, 0.12f, Lit(new Color(0.82f, 0.84f, 0.80f)), null, 8);

        AddPlant(room, "CrewPlantA", new Vector3(17.75f, 0.0f, 6.3f), 0.9f);
        AddPlant(room, "CrewPlantB", new Vector3(17.75f, 0.0f, 10.5f), 0.8f);

        // Табличка над входом (внутренняя плоскость северной стены z = 5.75).
        AddDoorwaySign(room, "CrewSign", new Vector3(13.0f, 2.95f, 5.775f), 0.0f, "КУБРИК ЭКИПАЖА · СКЛАД", new Color(0.70f, 0.95f, 0.85f), 2.6f);
        AddPoster(room, "CrewPoster", new Vector3(14.0f, 2.0f, 11.225f), 180.0f, 1.25f, 0.46f, new Color(0.035f, 0.08f, 0.08f), new Color(0.22f, 0.42f, 0.44f), "СМЕНА КОНЧЕНА —", "ЛЮК ЗАКРЫТ", new Color(0.70f, 0.95f, 0.85f), ColAmber);
    }

    private void BuildShipyardTerminal(Node3D room)
    {
        // Корень развёрнут на 180°: лицевая сторона (локальная +Z) смотрит в комнату (-Z).
        var terminal = new Node3D
        {
            Name = "ShipyardTerminal",
            Position = new Vector3(12.66f, 0.0f, 11.18f),
            RotationDegrees = new Vector3(0.0f, 180.0f, 0.0f),
        };
        room.AddChild(terminal);
        Color shell = new(0.12f, 0.15f, 0.22f);
        Color shellTrim = new(0.24f, 0.32f, 0.46f);
        Color accent = new(1.0f, 0.62f, 0.26f);
        Color screenDark = new(0.035f, 0.10f, 0.13f);
        Color screenHi = new(0.24f, 0.92f, 0.98f);

        AddBox(terminal, "Desk", new Vector3(0.0f, 0.50f, 0.02f), new Vector3(1.30f, 1.00f, 0.42f), Lit(shell));
        AddBox(terminal, "DeskTop", new Vector3(0.0f, 1.01f, 0.04f), new Vector3(1.38f, 0.05f, 0.50f), Lit(shellTrim));
        AddBox(terminal, "DeskKick", new Vector3(0.0f, 0.08f, 0.24f), new Vector3(1.26f, 0.16f, 0.04f), Lit(ColSteelDark));
        AddBox(terminal, "ScreenBezel", new Vector3(0.0f, 1.50f, 0.06f), new Vector3(0.78f, 0.50f, 0.07f), Lit(ColSteelDark));
        AddBox(terminal, "Screen", new Vector3(0.0f, 1.50f, 0.10f), new Vector3(0.66f, 0.38f, 0.02f), Unshaded(screenDark));
        // Силуэт корабля на экране: нос, корпус, крыло — подсказка, что это верфь.
        AddBox(terminal, "ScreenHull", new Vector3(0.0f, 1.50f, 0.115f), new Vector3(0.26f, 0.055f, 0.01f), Unshaded(screenHi));
        AddBox(terminal, "ScreenNose", new Vector3(-0.17f, 1.50f, 0.115f), new Vector3(0.08f, 0.03f, 0.01f), Unshaded(accent));
        AddBox(terminal, "ScreenWing", new Vector3(0.04f, 1.44f, 0.115f), new Vector3(0.10f, 0.12f, 0.01f), Unshaded(screenHi));
        AddBox(terminal, "ScreenLineA", new Vector3(-0.17f, 1.64f, 0.115f), new Vector3(0.24f, 0.016f, 0.01f), Unshaded(new Color(0.30f, 0.52f, 0.62f)));
        AddBox(terminal, "ScreenLineB", new Vector3(0.19f, 1.61f, 0.115f), new Vector3(0.16f, 0.016f, 0.01f), Unshaded(new Color(0.30f, 0.52f, 0.62f)));
        AddBox(terminal, "ScreenLineC", new Vector3(0.19f, 1.37f, 0.115f), new Vector3(0.20f, 0.016f, 0.01f), Unshaded(new Color(0.30f, 0.52f, 0.62f)));
        AddBox(terminal, "PostL", new Vector3(-0.44f, 1.20f, 0.0f), new Vector3(0.06f, 0.70f, 0.06f), Lit(shellTrim));
        AddBox(terminal, "PostR", new Vector3(0.44f, 1.20f, 0.0f), new Vector3(0.06f, 0.70f, 0.06f), Lit(shellTrim));
        AddBox(terminal, "HeaderPlate", new Vector3(0.0f, 1.94f, 0.02f), new Vector3(1.22f, 0.26f, 0.06f), Lit(new Color(0.05f, 0.08f, 0.13f)));
        AddBox(terminal, "HeaderNeon", new Vector3(0.0f, 1.80f, 0.06f), new Vector3(1.06f, 0.03f, 0.02f), Unshaded(accent));
        AddLabel(terminal, "HeaderLabel", new Vector3(0.0f, 1.94f, 0.062f), "ВЕРФЬ · ГАРАЖ", 36, 0.0038f, ColAmber, HorizontalAlignment.Center, 0.0f);
        AddBox(terminal, "Keypad", new Vector3(0.38f, 1.045f, 0.20f), new Vector3(0.30f, 0.03f, 0.14f), Unshaded(new Color(0.22f, 0.72f, 0.82f)));
        AddBox(terminal, "KeyLedA", new Vector3(-0.44f, 1.045f, 0.18f), new Vector3(0.06f, 0.025f, 0.05f), Unshaded(accent));
        AddBox(terminal, "KeyLedB", new Vector3(-0.33f, 1.045f, 0.18f), new Vector3(0.06f, 0.025f, 0.05f), Unshaded(new Color(0.30f, 0.92f, 0.42f)));
        AddColliderBox(terminal, "Collider", new Vector3(0.0f, 0.60f, 0.03f), new Vector3(1.36f, 1.20f, 0.52f));
    }

    /// <summary>
    /// Точки сохранения «Терминал сохранения» (зал), «Тихий угол» (храм) и «Койка · лог смены» (кубрик):
    /// одно взаимодействие <c>E</c> и панель слотов, без мини-игр. Визуал процедурный.
    /// </summary>
    /// <param name="hall">Корень зала ожидания (сцена строит терминал в мировых координатах).</param>
    private void BuildSaveTerminal(Node3D hall)
    {
        // Корень развёрнут на 180°: лицевая сторона (локальная +Z) смотрит в зал (-Z).
        var terminal = new Node3D
        {
            Name = "SaveTerminal",
            Position = SaveTerminalVisualPosition,
            RotationDegrees = new Vector3(0.0f, 180.0f, 0.0f),
        };
        hall.AddChild(terminal);
        Color shell = new(0.10f, 0.14f, 0.22f);
        Color shellTrim = new(0.22f, 0.32f, 0.46f);
        Color accent = new(0.30f, 0.92f, 0.62f);
        Color screenDark = new(0.02f, 0.10f, 0.09f);

        AddBox(terminal, "Desk", new Vector3(0.0f, 0.52f, 0.02f), new Vector3(1.28f, 1.04f, 0.42f), Lit(shell));
        AddBox(terminal, "DeskTop", new Vector3(0.0f, 1.05f, 0.04f), new Vector3(1.36f, 0.05f, 0.50f), Lit(shellTrim));
        AddBox(terminal, "DeskKick", new Vector3(0.0f, 0.08f, 0.24f), new Vector3(1.22f, 0.16f, 0.04f), Lit(ColSteelDark));
        AddBox(terminal, "ScreenBezel", new Vector3(0.0f, 1.52f, 0.06f), new Vector3(0.86f, 0.54f, 0.07f), Lit(ColSteelDark));
        AddBox(terminal, "Screen", new Vector3(0.0f, 1.52f, 0.10f), new Vector3(0.74f, 0.42f, 0.02f), Unshaded(screenDark));
        // Пиктограмма «сохранение»: рамка и полоска прогресса — читается без текста.
        AddBox(terminal, "ScreenFrameTop", new Vector3(0.0f, 1.66f, 0.115f), new Vector3(0.44f, 0.02f, 0.01f), Unshaded(accent));
        AddBox(terminal, "ScreenFrameBottom", new Vector3(0.0f, 1.38f, 0.115f), new Vector3(0.44f, 0.02f, 0.01f), Unshaded(accent));
        AddBox(terminal, "ScreenBar", new Vector3(-0.06f, 1.52f, 0.115f), new Vector3(0.30f, 0.05f, 0.01f), Unshaded(accent));
        AddBox(terminal, "ScreenDot", new Vector3(0.19f, 1.52f, 0.115f), new Vector3(0.05f, 0.05f, 0.01f), Unshaded(ColAmber));
        AddBox(terminal, "HeaderPlate", new Vector3(0.0f, 1.92f, 0.02f), new Vector3(1.24f, 0.26f, 0.06f), Lit(new Color(0.04f, 0.08f, 0.11f)));
        AddBox(terminal, "HeaderNeon", new Vector3(0.0f, 1.79f, 0.06f), new Vector3(1.08f, 0.03f, 0.02f), Unshaded(accent));
        AddLabel(terminal, "HeaderLabel", new Vector3(0.0f, 1.92f, 0.062f), "ТЕРМИНАЛ СОХРАНЕНИЯ", 34, 0.0036f, accent, HorizontalAlignment.Center, 0.0f);
        AddBox(terminal, "Keypad", new Vector3(0.36f, 1.075f, 0.20f), new Vector3(0.28f, 0.03f, 0.13f), Unshaded(new Color(0.22f, 0.62f, 0.52f)));
        AddBox(terminal, "KeyLedA", new Vector3(-0.40f, 1.075f, 0.18f), new Vector3(0.06f, 0.025f, 0.05f), Unshaded(accent));
        AddBox(terminal, "KeyLedB", new Vector3(-0.30f, 1.075f, 0.18f), new Vector3(0.06f, 0.025f, 0.05f), Unshaded(ColAmber));
        AddColliderBox(terminal, "Collider", new Vector3(0.0f, 0.62f, 0.03f), new Vector3(1.32f, 1.24f, 0.52f));
        AddOmni(terminal, "ScreenLight", new Vector3(0.0f, 1.60f, 0.42f), new Color(0.35f, 0.95f, 0.70f), 0.45f, 2.6f);
    }

    /// <summary>
    /// «Тихий угол» храма: аналой у северо-западной стены. С крестиком видны икона и свеча
    /// («Тихий груз»), у «Атеиста» — тот же аналой и светский «чёрный ящик» с тем же числом
    /// взаимодействий (см. <c>SaveSitePolicy</c>).
    /// </summary>
    /// <param name="room">Корень комнаты храма.</param>
    private void BuildQuietCorner(Node3D room)
    {
        var corner = new Node3D { Name = "QuietCorner", Position = SaveAltarVisualPosition };
        room.AddChild(corner);
        Color wood = new(0.26f, 0.16f, 0.10f);
        Color gold = new(0.92f, 0.72f, 0.30f);
        Color iconDeep = new(0.07f, 0.045f, 0.10f);

        AddBox(corner, "Stand", new Vector3(0.0f, 0.42f, 0.0f), new Vector3(0.52f, 0.84f, 0.44f), Lit(wood));
        AddBox(corner, "StandTop", new Vector3(0.0f, 0.86f, 0.0f), new Vector3(0.60f, 0.06f, 0.52f), Lit(new Color(0.34f, 0.21f, 0.12f)));
        AddBox(corner, "StandKick", new Vector3(0.0f, 0.06f, 0.0f), new Vector3(0.46f, 0.12f, 0.38f), Lit(ColSteelDark));
        AddColliderBox(corner, "Collider", new Vector3(0.0f, 0.46f, 0.0f), new Vector3(0.58f, 0.92f, 0.50f));

        // Икона на западной стене (x = -9.35): рама, тёмный лик, нимб и золотой крест.
        var crossRoot = new Node3D { Name = "RitualCross" };
        corner.AddChild(crossRoot);
        AddBox(crossRoot, "IconFrame", new Vector3(-0.30f, 1.62f, 0.0f), new Vector3(0.06f, 0.48f, 0.36f), Lit(new Color(0.38f, 0.24f, 0.11f)));
        AddBox(crossRoot, "IconPlate", new Vector3(-0.265f, 1.62f, 0.0f), new Vector3(0.02f, 0.40f, 0.28f), Lit(iconDeep));
        AddBox(crossRoot, "IconNimbus", new Vector3(-0.25f, 1.68f, 0.0f), new Vector3(0.02f, 0.11f, 0.11f), Unshaded(gold));
        AddBox(crossRoot, "IconBody", new Vector3(-0.25f, 1.57f, 0.0f), new Vector3(0.02f, 0.14f, 0.07f), Unshaded(new Color(0.80f, 0.66f, 0.42f)));
        AddBox(crossRoot, "CrossV", new Vector3(-0.245f, 1.60f, 0.095f), new Vector3(0.02f, 0.22f, 0.035f), Unshaded(gold));
        AddBox(crossRoot, "CrossH", new Vector3(-0.245f, 1.66f, 0.095f), new Vector3(0.02f, 0.035f, 0.12f), Unshaded(gold));

        // Свеча на аналое: пламя анимируется общей лентой огней хаба.
        var candleRoot = new Node3D { Name = "RitualCandle" };
        corner.AddChild(candleRoot);
        AddCylinder(candleRoot, "Candle", new Vector3(0.0f, 0.98f, 0.0f), 0.035f, 0.04f, 0.20f, Lit(new Color(0.94f, 0.90f, 0.78f)), null, 6);
        AddCylinder(candleRoot, "CandleHolder", new Vector3(0.0f, 0.89f, 0.0f), 0.09f, 0.11f, 0.03f, Lit(gold), null, 8);
        Node3D flame = AddSphere(candleRoot, "CandleFlame", new Vector3(0.0f, 1.13f, 0.0f), 0.055f, Unshaded(ColAmber), 6, 4, new Vector3(1.0f, 1.5f, 1.0f));
        _flames.Add(flame);
        AddOmni(candleRoot, "CandleLight", new Vector3(0.0f, 1.18f, 0.16f), new Color(1.0f, 0.66f, 0.32f), 0.55f, 2.4f);

        // Светский «чёрный ящик» у «Атеиста»: бронепанель с индикаторами записи на той же стене.
        var blackBox = new Node3D { Name = "BlackBox" };
        corner.AddChild(blackBox);
        Color boxShell = new(0.055f, 0.07f, 0.09f);
        AddBox(blackBox, "Panel", new Vector3(-0.28f, 1.30f, 0.0f), new Vector3(0.09f, 0.44f, 0.40f), Lit(boxShell));
        AddBox(blackBox, "PanelEdge", new Vector3(-0.235f, 1.52f, 0.0f), new Vector3(0.02f, 0.03f, 0.42f), Unshaded(new Color(0.24f, 0.86f, 0.92f)));
        AddBox(blackBox, "PanelScreen", new Vector3(-0.235f, 1.31f, 0.0f), new Vector3(0.02f, 0.16f, 0.26f), Unshaded(new Color(0.02f, 0.09f, 0.11f)));
        AddBox(blackBox, "LedA", new Vector3(-0.225f, 1.15f, -0.10f), new Vector3(0.02f, 0.04f, 0.04f), Unshaded(new Color(0.35f, 0.98f, 0.55f)));
        AddBox(blackBox, "LedB", new Vector3(-0.225f, 1.15f, 0.00f), new Vector3(0.02f, 0.04f, 0.04f), Unshaded(ColAmber));
        AddBox(blackBox, "LedC", new Vector3(-0.225f, 1.15f, 0.10f), new Vector3(0.02f, 0.04f, 0.04f), Unshaded(new Color(0.30f, 0.62f, 0.95f)));

        // Табличка над аналоем: текст зависит от крестика (ApplySaveSiteLabels).
        AddBox(corner, "SignPlate", new Vector3(-0.22f, 2.06f, 0.0f), new Vector3(0.05f, 0.24f, 1.10f), Lit(new Color(0.05f, 0.035f, 0.08f)));
        AddBox(corner, "SignNeonTop", new Vector3(-0.19f, 2.17f, 0.0f), new Vector3(0.02f, 0.02f, 1.04f), Unshaded(gold));
        AddBox(corner, "SignNeonBottom", new Vector3(-0.19f, 1.95f, 0.0f), new Vector3(0.02f, 0.02f, 1.04f), Unshaded(new Color(0.62f, 0.42f, 0.86f)));
        _ritualCornerLabel = AddLabel(
            corner,
            "QuietCornerLabel",
            new Vector3(-0.175f, 2.06f, 0.0f),
            "ТИХИЙ ГРУЗ",
            40,
            0.0032f,
            gold,
            HorizontalAlignment.Center,
            0.0f,
            new Vector3(0.0f, 90.0f, 0.0f));

        _ritualCrossRoot = crossRoot;
        _ritualCandleRoot = candleRoot;
        _blackBoxRoot = blackBox;
    }

    /// <summary>
    /// «Койка · лог смены» в кубрике: слот-терминал на раме верхней койки и табличка в проходе.
    /// </summary>
    /// <param name="room">Корень комнаты кубрика.</param>
    private void BuildBunkLog(Node3D room)
    {
        var log = new Node3D { Name = "BunkLog", Position = new Vector3(12.16f, 0.0f, 7.55f) };
        room.AddChild(log);
        Color accent = new(0.30f, 0.92f, 0.62f);

        AddBox(log, "SlotBox", new Vector3(0.22f, 1.08f, 0.0f), new Vector3(0.10f, 0.22f, 0.44f), Lit(ColSteelDark));
        AddBox(log, "SlotMouth", new Vector3(0.275f, 1.08f, 0.0f), new Vector3(0.02f, 0.05f, 0.30f), Unshaded(new Color(0.02f, 0.05f, 0.06f)));
        AddBox(log, "SlotLed", new Vector3(0.275f, 1.19f, 0.16f), new Vector3(0.02f, 0.03f, 0.05f), Unshaded(accent));
        AddBox(log, "SlotPlate", new Vector3(0.24f, 1.42f, 0.0f), new Vector3(0.05f, 0.18f, 0.80f), Lit(new Color(0.05f, 0.10f, 0.10f)));
        AddLabel(
            log,
            "SlotLabel",
            new Vector3(0.27f, 1.42f, 0.0f),
            "ЛОГ СМЕНЫ",
            34,
            0.0030f,
            accent,
            HorizontalAlignment.Center,
            0.0f,
            new Vector3(0.0f, 90.0f, 0.0f));
        AddOmni(log, "SlotLight", new Vector3(0.50f, 1.30f, 0.0f), new Color(0.40f, 0.98f, 0.70f), 0.35f, 2.0f);
    }

    private void AddBunk(Node3D parent, string name, Vector3 position, bool teal)
    {
        var bunk = new Node3D { Name = name, Position = position };
        foreach (float px in new[] { -0.40f, 0.40f })
        {
            foreach (float pz in new[] { -0.98f, 0.98f })
            {
                AddBox(bunk, "Post", new Vector3(px, 1.02f, pz), new Vector3(0.08f, 2.04f, 0.08f), Lit(ColSteelDark));
            }
        }

        Color mattress = teal ? new Color(0.28f, 0.52f, 0.56f) : new Color(0.52f, 0.38f, 0.22f);
        Color blanket = teal ? new Color(0.20f, 0.36f, 0.48f) : new Color(0.50f, 0.24f, 0.22f);
        foreach (float tierY in new[] { 0.42f, 1.32f })
        {
            AddBox(bunk, "Frame", new Vector3(0.0f, tierY, 0.0f), new Vector3(0.84f, 0.08f, 1.98f), Lit(ColSteel));
            AddBox(bunk, "Mattress", new Vector3(0.0f, tierY + 0.11f, 0.0f), new Vector3(0.76f, 0.14f, 1.84f), Lit(mattress));
            AddBox(bunk, "Pillow", new Vector3(0.0f, tierY + 0.22f, -0.70f), new Vector3(0.5f, 0.10f, 0.32f), Lit(new Color(0.88f, 0.90f, 0.86f)));
            AddBox(bunk, "Blanket", new Vector3(0.0f, tierY + 0.20f, 0.42f), new Vector3(0.78f, 0.06f, 0.92f), Lit(blanket));
        }

        // Лесенка сбоку.
        foreach (float rz in new[] { 0.58f, 0.86f })
        {
            AddBox(bunk, "LadderRail", new Vector3(0.47f, 0.80f, rz), new Vector3(0.04f, 1.30f, 0.04f), Lit(ColSteelLight));
        }

        AddBox(bunk, "LadderRungA", new Vector3(0.47f, 0.55f, 0.72f), new Vector3(0.04f, 0.035f, 0.30f), Lit(ColSteelLight));
        AddBox(bunk, "LadderRungB", new Vector3(0.47f, 0.95f, 0.72f), new Vector3(0.04f, 0.035f, 0.30f), Lit(ColSteelLight));
        AddColliderBox(bunk, "Collider", new Vector3(0.0f, 1.02f, 0.0f), new Vector3(0.88f, 2.04f, 2.02f));
    }

    // ---------------------------------------------------------------------------------------------
    // Сцена старта корабля «Утренняя Звезда» (внутри хаба, ~4.5 с)
    // ---------------------------------------------------------------------------------------------

    private void BuildLaunchStage()
    {
        _launchRoot = new Node3D { Name = "LaunchSpace" };
        AddChild(_launchRoot);

        _spaceSun = AddSun(_launchRoot, "SpaceSun", new Vector3(0.36f, -0.55f, 0.75f), new Color(1.0f, 0.93f, 0.82f), 1.35f);

        // Планета-лимб внизу слева (шейдерный вид создаётся в ApplyProceduralVisuals из сида).
        _launchPlanet = MeshInstance3DForPlanet("LaunchPlanet", LaunchPlanetPosition, LaunchPlanetRadius);
        _launchPlanet.Visible = false;
        _launchRoot.AddChild(_launchPlanet);

        // Колесо станции.
        _station = new Node3D { Name = "Station", Position = new Vector3(7.2f, 3.8f, -36.0f) };
        _launchRoot.AddChild(_station);
        Color stationSteel = new(0.22f, 0.32f, 0.52f);
        Color stationDark = new(0.10f, 0.15f, 0.28f);

        _stationRing = new Node3D { Name = "StationRing", RotationDegrees = new Vector3(90.0f, -48.0f, 0.0f) };
        _station.AddChild(_stationRing);
        AddTorus(_stationRing, "Torus", Vector3.Zero, 5.3f, 6.5f, Lit(stationSteel), null, 28, 8);
        for (int i = 0; i < 16; i++)
        {
            float a = (i * Mathf.Tau / 16.0f) + 0.2f;
            bool lit = (i % 4) != 1;
            Color wc = (i % 2) == 0 ? ColAmber : ColCyanBright;
            Vector3 wpos = new(Mathf.Cos(a) * 5.9f, 0.62f, Mathf.Sin(a) * 5.9f);
            AddBox(_stationRing, lit ? "Window" : "WindowOff", wpos, new Vector3(0.34f, 0.10f, 0.34f), lit ? Unshaded(wc) : Lit(stationDark));
        }

        for (int i = 0; i < 4; i++)
        {
            float deg = 35.0f + (i * 90.0f);
            float a = Mathf.DegToRad(deg);
            AddBox(_stationRing, "Spoke", new Vector3(Mathf.Cos(a) * 3.4f, 0.0f, Mathf.Sin(a) * 3.4f), new Vector3(0.34f, 0.30f, 4.4f), Lit(stationDark), new Vector3(0.0f, 90.0f - deg, 0.0f));
        }

        AddSphere(_stationRing, "Hub", Vector3.Zero, 1.55f, Lit(stationSteel), 12, 6);
        AddSphere(_stationRing, "HubCore", new Vector3(0.0f, 1.35f, 0.0f), 0.55f, Lit(ColCyan, 0.6f), 10, 5);
        AddBox(_stationRing, "HubWindow", new Vector3(0.0f, 1.86f, 0.0f), new Vector3(0.42f, 0.10f, 0.42f), Unshaded(ColCyanBright));

        AddCylinder(_station, "Mast", new Vector3(0.0f, 7.6f, 0.0f), 0.10f, 0.12f, 2.8f, Lit(stationDark), null, 6);
        AddBox(_station, "MastCross", new Vector3(0.0f, 7.8f, 0.0f), new Vector3(1.9f, 0.14f, 0.14f), Lit(stationDark));
        _stationBeacon = AddSphere(_station, "Beacon", new Vector3(0.0f, 9.15f, 0.0f), 0.24f, Unshaded(ColRed), 8, 4);

        var bay = new Node3D { Name = "DockingBay", Position = new Vector3(-6.3f, -3.3f, 2.2f) };
        _station.AddChild(bay);
        AddBox(bay, "Arm", new Vector3(1.4f, 0.75f, -0.55f), new Vector3(2.9f, 0.34f, 0.34f), Lit(stationDark), new Vector3(0.0f, 0.0f, -28.0f));
        AddBox(bay, "BayBody", Vector3.Zero, new Vector3(1.7f, 1.3f, 1.4f), Lit(stationSteel));
        AddBox(bay, "BayStripe", new Vector3(0.0f, 0.18f, 0.71f), new Vector3(1.72f, 0.26f, 0.04f), Unshaded(ColOrange));
        AddBox(bay, "BayMouth", new Vector3(-0.25f, -0.08f, 0.71f), new Vector3(0.62f, 0.46f, 0.04f), Unshaded(new Color(0.05f, 0.08f, 0.13f)));
        AddBox(bay, "BayLight", new Vector3(0.42f, -0.42f, 0.72f), new Vector3(0.22f, 0.18f, 0.05f), Unshaded(new Color(0.30f, 0.95f, 0.36f)));

        Vector3 bayWorld = _station.Position + new Vector3(-6.3f, -3.3f, 2.2f);
        _shipDockPos = bayWorld + new Vector3(-2.35f, 0.35f, 1.15f);
        _shipDockBasis = Basis.Identity;

        BuildLaunchShip();

        var emberAmber = AdditiveGlow(_glowTextureWarm!, new Color(1.0f, 0.72f, 0.36f, 0.9f));
        var emberCyan = AdditiveGlow(_glowTextureCyan!, new Color(0.65f, 0.95f, 1.0f, 0.9f));
        for (int i = 0; i < 10; i++)
        {
            var ember = AddQuad(_launchRoot, "Ember", Vector3.Zero, new Vector2(0.6f, 0.6f), (i % 3) == 0 ? emberCyan : emberAmber);
            ember.Visible = false;
            _embers.Add(ember);
        }

        _launchCamera = new Camera3D { Name = "LaunchCamera", Fov = 55.0f, Near = 0.05f, Far = 500.0f };
        _launchRoot.AddChild(_launchCamera);
        _launchRoot.Visible = false;
        _spaceSun.Visible = false;
    }

    private void BuildLaunchShip()
    {
        _ship = new Node3D { Name = "Ship", Position = _shipDockPos };
        _launchRoot.AddChild(_ship);

        Color hullShade = new(0.56f, 0.66f, 0.84f);
        Color hullDark = new(0.22f, 0.30f, 0.48f);

        AddCylinder(_ship, "Nose", new Vector3(-1.72f, 0.0f, 0.0f), 0.0f, 0.42f, 1.5f, Lit(ColHull), new Vector3(0.0f, 0.0f, 90.0f), 4).Scale = new Vector3(1.0f, 1.0f, 0.86f);
        AddBox(_ship, "Hull", new Vector3(0.55f, 0.0f, 0.0f), new Vector3(3.0f, 0.56f, 0.78f), Lit(ColHull));
        AddBox(_ship, "HullTop", new Vector3(0.45f, 0.295f, 0.0f), new Vector3(2.3f, 0.05f, 0.52f), Lit(ColWhite));
        AddBox(_ship, "HullBelly", new Vector3(0.55f, -0.295f, 0.0f), new Vector3(2.7f, 0.06f, 0.66f), Lit(hullShade));
        foreach (float sz in new[] { -0.40f, 0.40f })
        {
            AddBox(_ship, "Livery", new Vector3(0.55f, 0.02f, sz), new Vector3(2.5f, 0.14f, 0.035f), Lit(ColOrange, 0.25f));
            AddBox(_ship, "LiveryNose", new Vector3(-1.25f, 0.02f, sz * 0.72f), new Vector3(0.42f, 0.11f, 0.035f), Lit(ColOrangeDeep));
        }

        AddBox(_ship, "NoseStripe", new Vector3(-0.98f, 0.0f, 0.0f), new Vector3(0.18f, 0.60f, 0.80f), Lit(ColOrange));
        AddBox(_ship, "CanopyFrame", new Vector3(-0.58f, 0.36f, 0.0f), new Vector3(1.0f, 0.28f, 0.50f), Lit(hullDark));
        AddBox(_ship, "Canopy", new Vector3(-0.62f, 0.40f, 0.0f), new Vector3(0.78f, 0.18f, 0.38f), Unshaded(ColCyan));
        AddBox(_ship, "CanopyGlint", new Vector3(-0.80f, 0.455f, 0.06f), new Vector3(0.28f, 0.05f, 0.16f), Unshaded(ColCyanBright));

        foreach (float side in new[] { -1.0f, 1.0f })
        {
            AddBox(_ship, "Wing", new Vector3(0.95f, -0.06f, side * 1.15f), new Vector3(0.95f, 0.07f, 1.75f), Lit(hullShade), new Vector3(side * -8.0f, 0.0f, 0.0f));
            AddBox(_ship, "WingTip", new Vector3(1.15f, -0.06f, side * 1.95f), new Vector3(0.55f, 0.085f, 0.34f), Lit(ColOrange));
            AddBox(_ship, "Fin", new Vector3(1.55f, 0.45f, side * 0.36f), new Vector3(0.85f, 0.72f, 0.075f), Lit(hullShade), new Vector3(side * 16.0f, 0.0f, -8.0f));
            AddBox(_ship, "FinTip", new Vector3(1.82f, 0.80f, side * 0.44f), new Vector3(0.34f, 0.16f, 0.08f), Lit(ColOrange));
            AddBox(_ship, "RunLightCyan", new Vector3(1.15f, -0.01f, side * 2.13f), new Vector3(0.10f, 0.06f, 0.08f), Unshaded(ColCyanBright));
            AddCylinder(_ship, "Nacelle", new Vector3(1.85f, -0.02f, side * 0.34f), 0.17f, 0.20f, 0.55f, Lit(hullDark), new Vector3(0.0f, 0.0f, 90.0f), 8);
        }

        _nozzleMaterial = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.25f, 0.10f, 0.05f),
            Roughness = 1.0f,
            Metallic = 0.0f,
            MetallicSpecular = 0.05f,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.PerPixel,
        };
        _engineNozzles = new MeshInstance3D[2];
        for (int i = 0; i < 2; i++)
        {
            float sz = i == 0 ? -0.34f : 0.34f;
            _engineNozzles[i] = AddSphere(_ship, "NozzleGlow", new Vector3(2.14f, -0.02f, sz), 0.15f, _nozzleMaterial, 8, 4, new Vector3(0.5f, 1.0f, 1.0f));
        }

        _flameOuterRoot = new Node3D { Name = "FlameRoot", Position = new Vector3(2.1f, -0.02f, 0.0f) };
        _ship.AddChild(_flameOuterRoot);
        Color flameColor = new(1.0f, 0.45f, 0.14f);
        Color flameCore = new(1.0f, 0.90f, 0.62f);
        _flameOuter = AddCylinder(_flameOuterRoot, "FlameOuter", new Vector3(0.75f, 0.0f, 0.0f), 0.0f, 0.30f, 1.5f, Unshaded(flameColor), new Vector3(0.0f, 0.0f, -90.0f), 8);
        _flameInner = AddCylinder(_flameOuterRoot, "FlameInner", new Vector3(0.45f, 0.0f, -0.34f), 0.0f, 0.17f, 0.9f, Unshaded(flameCore), new Vector3(0.0f, 0.0f, -90.0f), 8);

        _shipGlow = AddQuad(_ship, "EngineGlow", new Vector3(2.42f, -0.02f, 0.0f), new Vector2(2.4f, 2.4f), AdditiveGlow(_glowTextureWarm!, new Color(1.0f, 0.72f, 0.36f, 0.95f)));
        _engineLight = AddOmni(_ship, "EngineLight", new Vector3(2.7f, 0.0f, 0.7f), new Color(1.0f, 0.60f, 0.30f), 0.0f, 7.0f);
    }
}
