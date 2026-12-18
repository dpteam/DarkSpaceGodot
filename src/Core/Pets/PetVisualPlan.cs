using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Pets;

/// <summary>Форма low-poly части питомца (без типов движка).</summary>
public enum PetVisualShape
{
    /// <summary>Куб/параллелепипед.</summary>
    Box = 0,

    /// <summary>Сфера/эллипсоид.</summary>
    Sphere = 1,

    /// <summary>Цилиндр (лапы, шея, антенны).</summary>
    Cylinder = 2,

    /// <summary>Призма (шипы, гребни, клюв, уши).</summary>
    Prism = 3,
}

/// <summary>Назначение узла-сустава для процедурной анимации.</summary>
public enum PetVisualSocketKind
{
    /// <summary>Корень модели.</summary>
    Root = 0,

    /// <summary>Корпус.</summary>
    Body = 1,

    /// <summary>Голова (может кивать/поворачиваться).</summary>
    Head = 2,

    /// <summary>Лапа (качается при ходьбе).</summary>
    Leg = 3,

    /// <summary>Хвост (виляет).</summary>
    Tail = 4,

    /// <summary>Крыло (машет).</summary>
    Wing = 5,
}

/// <summary>Узел-сустав модели питомца в локальных координатах (метры).</summary>
/// <param name="Name">Уникальное имя узла.</param>
/// <param name="Kind">Назначение узла.</param>
/// <param name="Index">Индекс для симметричных узлов (лапы/крылья), иначе 0.</param>
/// <param name="X">Смещение по X.</param>
/// <param name="Y">Смещение по Y.</param>
/// <param name="Z">Смещение по Z.</param>
/// <param name="YawDegrees">Поворот вокруг Y, градусы.</param>
public sealed record PetVisualSocket(
    string Name,
    PetVisualSocketKind Kind,
    int Index,
    double X,
    double Y,
    double Z,
    double YawDegrees);

/// <summary>Одна low-poly часть модели: примитив, цвет и трансформ относительно узла-сустава.</summary>
/// <param name="Name">Уникальное имя части.</param>
/// <param name="Socket">Имя узла-сустава, к которому крепится часть.</param>
/// <param name="Shape">Форма примитива.</param>
/// <param name="ColorHex">Цвет <c>#RRGGBB</c>.</param>
/// <param name="X">Смещение по X.</param>
/// <param name="Y">Смещение по Y.</param>
/// <param name="Z">Смещение по Z.</param>
/// <param name="SizeX">Размер по X (диаметр для сферы/цилиндра).</param>
/// <param name="SizeY">Размер по Y (высота для цилиндра).</param>
/// <param name="SizeZ">Размер по Z.</param>
/// <param name="YawDegrees">Поворот вокруг Y, градусы.</param>
/// <param name="Unshaded">Рисовать без освещения (глаза, блики, акценты).</param>
public sealed record PetVisualPart(
    string Name,
    string Socket,
    PetVisualShape Shape,
    string ColorHex,
    double X,
    double Y,
    double Z,
    double SizeX,
    double SizeY,
    double SizeZ,
    double YawDegrees,
    bool Unshaded);

/// <summary>
/// Детерминированный план процедурной low-poly модели питомца, построенный из
/// <see cref="PetAppearance"/> и сида экземпляра.
/// </summary>
/// <remarks>
/// <para>
/// План не зависит от движка: это данные (примитивы + трансформы + цвета), которые
/// <c>PetVisualFactory</c> превращает в узлы движка. Одинаковые вид и сид всегда дают
/// одинаковый план (см. <see cref="Signature"/>), поэтому внешность воспроизводима в
/// сохранениях, сети и реплеях без ассетов и случайности.
/// </para>
/// <para>
/// Модель низкополигональная по построению: сферы с малым числом сегментов, кубы,
/// цилиндры и призмы. Узор (полосы/пятна) — отдельные мелкие примитивы, а не текстура.
/// </para>
/// </remarks>
public sealed class PetVisualPlan
{
    private PetVisualPlan(
        string definitionKey,
        string bodyKind,
        string pattern,
        double scale,
        double heightMeters,
        double lengthMeters,
        double widthMeters,
        double eyeSize,
        string primaryHex,
        string secondaryHex,
        string accentHex,
        IReadOnlyList<PetVisualSocket> sockets,
        IReadOnlyList<PetVisualPart> parts)
    {
        DefinitionKey = definitionKey;
        BodyKind = bodyKind;
        Pattern = pattern;
        Scale = scale;
        HeightMeters = heightMeters;
        LengthMeters = lengthMeters;
        WidthMeters = widthMeters;
        EyeSize = eyeSize;
        PrimaryHex = primaryHex;
        SecondaryHex = secondaryHex;
        AccentHex = accentHex;
        Sockets = sockets;
        Parts = parts;
        Signature = BuildSignature();
    }

    /// <summary>Ключ вида, для которого построен план.</summary>
    public string DefinitionKey { get; }

    /// <summary>Вид тела из каталога (feline, dino, slime, …).</summary>
    public string BodyKind { get; }

    /// <summary>Процедурный узор окраса из каталога.</summary>
    public string Pattern { get; }

    /// <summary>Множитель размера экземпляра (0.94…1.06), детерминированный по сиду.</summary>
    public double Scale { get; }

    /// <summary>Высота модели, метры.</summary>
    public double HeightMeters { get; }

    /// <summary>Длина модели, метры.</summary>
    public double LengthMeters { get; }

    /// <summary>Ширина модели, метры.</summary>
    public double WidthMeters { get; }

    /// <summary>Относительный размер глаз.</summary>
    public double EyeSize { get; }

    /// <summary>Основной цвет <c>#RRGGBB</c>.</summary>
    public string PrimaryHex { get; }

    /// <summary>Дополнительный цвет <c>#RRGGBB</c>.</summary>
    public string SecondaryHex { get; }

    /// <summary>Акцентный цвет <c>#RRGGBB</c>.</summary>
    public string AccentHex { get; }

    /// <summary>Узлы-суставы модели в порядке построения (root всегда первый).</summary>
    public IReadOnlyList<PetVisualSocket> Sockets { get; }

    /// <summary>Части модели в порядке построения.</summary>
    public IReadOnlyList<PetVisualPart> Parts { get; }

    /// <summary>Каноническая подпись плана для тестов детерминизма и сравнения версий.</summary>
    public string Signature { get; }

    /// <summary>Высота подписи с именем над моделью, метры.</summary>
    public double LabelHeight => (HeightMeters * Scale) + 0.35;

    /// <summary>
    /// Строит детерминированный план модели по виду и сиду экземпляра. Сид влияет только на
    /// вариацию размера и раскладку узора; вид — на набор частей и палитру.
    /// </summary>
    /// <param name="definition">Описание вида.</param>
    /// <param name="instanceSeed">Сид экземпляра (0 — служебный питомец; вариация выводится из ключа вида).</param>
    /// <returns>План модели с узлами и частями.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="definition"/> равен <see langword="null"/>.</exception>
    public static PetVisualPlan For(PetDefinition definition, ulong instanceSeed = 0)
    {
        ArgumentNullException.ThrowIfNull(definition);
        PetAppearance appearance = definition.Appearance;
        ulong key = instanceSeed != 0UL
            ? instanceSeed
            : SeedHelper.FromString("pet-visual:" + definition.Key);
        ulong hash = PetSeeds.For(PetSeeds.Root(0UL), PetSeedPurpose.AppearanceRoll, key, 0L, 0);
        double scale = 0.94 + ((hash >> 3) % 13UL) * 0.01;

        double height = Math.Clamp(appearance.HeightMeters, 0.12, 4.0);
        double length = Math.Clamp(appearance.LengthMeters, 0.12, 6.0);
        double width = Math.Clamp(appearance.WidthMeters, 0.10, 3.0);
        string bodyKind = (appearance.BodyKind ?? string.Empty).Trim().ToLowerInvariant();
        string pattern = (appearance.Pattern ?? string.Empty).Trim().ToLowerInvariant();

        var sockets = new List<PetVisualSocket>(10)
        {
            new("root", PetVisualSocketKind.Root, 0, 0.0, 0.0, 0.0, 0.0),
            new("body", PetVisualSocketKind.Body, 0, 0.0, 0.0, 0.0, 0.0),
            new("head", PetVisualSocketKind.Head, 0, 0.0, height * 0.70, length * 0.34, 0.0),
        };
        var parts = new List<PetVisualPart>(24);

        bool isSlime = bodyKind is "slime" or "blob";
        bool isBird = bodyKind is "penguin" or "bird" or "owl" or "moth";
        bool isLong = bodyKind is "crocodile" or "dino" or "tortoise" or "crab";
        bool hasEars = bodyKind is "feline" or "canine" or "mustelid" or "capybara";
        int legCount = isSlime || bodyKind == "moth" ? 0 : Math.Clamp(appearance.LegCount, 0, 8);

        // Корпус: сфера для зверей/птиц, куб для длинных/рептилий, «капля» для слизня.
        PetVisualShape bodyShape = isLong ? PetVisualShape.Box : PetVisualShape.Sphere;
        double bodyHeight = isSlime ? height * 0.92 : height * 0.62;
        double bodyWidth = isLong ? width : width * 0.92;
        double bodyLength = isLong ? length * 0.82 : length * 0.72;
        parts.Add(new PetVisualPart(
            "body",
            "body",
            bodyShape,
            appearance.PrimaryHex,
            0.0,
            isSlime ? height * 0.48 : height * 0.46,
            0.0,
            bodyWidth,
            bodyHeight,
            bodyLength,
            0.0,
            Unshaded: false));

        // Брюхо/подпалина: второй цвет, чуть ниже и вперёд.
        parts.Add(new PetVisualPart(
            "belly",
            "body",
            PetVisualShape.Sphere,
            appearance.SecondaryHex,
            0.0,
            height * 0.30,
            length * 0.06,
            bodyWidth * 0.72,
            bodyHeight * 0.42,
            bodyLength * 0.55,
            0.0,
            Unshaded: false));

        if (isSlime)
        {
            // Блик на слизи — акцентная сфера без освещения.
            parts.Add(new PetVisualPart(
                "slime-glint",
                "body",
                PetVisualShape.Sphere,
                appearance.AccentHex,
                -bodyWidth * 0.24,
                height * 0.66,
                bodyLength * 0.30,
                bodyWidth * 0.18,
                bodyHeight * 0.10,
                bodyLength * 0.14,
                0.0,
                Unshaded: true));
            double slimeEye = Math.Clamp(bodyWidth * 0.10 * Math.Clamp(appearance.EyeSize, 0.2, 4.0), 0.012, bodyWidth * 0.28);
            parts.Add(new PetVisualPart("eye-l", "body", PetVisualShape.Sphere, appearance.AccentHex, -bodyWidth * 0.22, height * 0.58, bodyLength * 0.36, slimeEye, slimeEye, slimeEye * 0.7, 0.0, Unshaded: true));
            parts.Add(new PetVisualPart("eye-r", "body", PetVisualShape.Sphere, appearance.AccentHex, bodyWidth * 0.22, height * 0.58, bodyLength * 0.36, slimeEye, slimeEye, slimeEye * 0.7, 0.0, Unshaded: true));
        }
        else
        {
            // Голова: сфера у зверей, куб у длинных, крупная сфера у птиц.
            double head = isBird ? Math.Min(width, height) * 0.46 : Math.Min(width, height) * 0.36;
            PetVisualShape headShape = isLong ? PetVisualShape.Box : PetVisualShape.Sphere;
            parts.Add(new PetVisualPart(
                "head",
                "head",
                headShape,
                appearance.PrimaryHex,
                0.0,
                0.0,
                0.0,
                head,
                head * (isLong ? 0.85 : 1.0),
                head * (isLong ? 1.15 : 0.96),
                0.0,
                Unshaded: false));

            // Морда/клюв: акцентная призма впереди головы.
            if (isBird && bodyKind != "moth")
            {
                parts.Add(new PetVisualPart(
                    "beak",
                    "head",
                    PetVisualShape.Prism,
                    appearance.AccentHex,
                    0.0,
                    -head * 0.10,
                    head * 0.86,
                    head * 0.34,
                    head * 0.26,
                    head * 0.42,
                    0.0,
                    Unshaded: false));
            }
            else
            {
                parts.Add(new PetVisualPart(
                    "muzzle",
                    "head",
                    PetVisualShape.Sphere,
                    appearance.SecondaryHex,
                    0.0,
                    -head * 0.22,
                    head * 0.60,
                    head * 0.58,
                    head * 0.42,
                    head * 0.48,
                    0.0,
                    Unshaded: false));
            }

            // Глаза: два акцентных шарика; размер из каталога (0.2…4).
            double eye = Math.Clamp(head * 0.20 * Math.Clamp(appearance.EyeSize, 0.2, 4.0), 0.012, head * 0.42);
            double eyeY = head * 0.14;
            double eyeZ = head * 0.78;
            double eyeX = head * 0.34;
            string eyeHex = appearance.AccentHex;
            parts.Add(new PetVisualPart("eye-l", "head", PetVisualShape.Sphere, eyeHex, -eyeX, eyeY, eyeZ, eye, eye, eye * 0.7, 0.0, Unshaded: true));
            parts.Add(new PetVisualPart("eye-r", "head", PetVisualShape.Sphere, eyeHex, eyeX, eyeY, eyeZ, eye, eye, eye * 0.7, 0.0, Unshaded: true));
            double glint = eye * 0.34;
            parts.Add(new PetVisualPart(
                "glint-l",
                "head",
                PetVisualShape.Sphere,
                "#FFFFFF",
                -eyeX - (eye * 0.18),
                eyeY + (eye * 0.20),
                eyeZ + (eye * 0.30),
                glint,
                glint,
                glint * 0.5,
                0.0,
                Unshaded: true));
            parts.Add(new PetVisualPart(
                "glint-r",
                "head",
                PetVisualShape.Sphere,
                "#FFFFFF",
                eyeX - (eye * 0.18),
                eyeY + (eye * 0.20),
                eyeZ + (eye * 0.30),
                glint,
                glint,
                glint * 0.5,
                0.0,
                Unshaded: true));

            if (hasEars)
            {
                double ear = head * 0.30;
                parts.Add(new PetVisualPart("ear-l", "head", PetVisualShape.Prism, appearance.SecondaryHex, -head * 0.44, head * 0.62, -head * 0.06, ear, ear * 1.25, ear * 0.45, -8.0, Unshaded: false));
                parts.Add(new PetVisualPart("ear-r", "head", PetVisualShape.Prism, appearance.SecondaryHex, head * 0.44, head * 0.62, -head * 0.06, ear, ear * 1.25, ear * 0.45, 8.0, Unshaded: false));
            }
        }

        // Лапы: два ряда по X, распределение по Z; сустав на бедре, часть свисает вниз.
        int frontLegs = legCount <= 2 ? legCount : (legCount + 1) / 2;
        int backLegs = legCount - frontLegs;
        for (int i = 0; i < legCount; i++)
        {
            bool front = i < frontLegs;
            int inRow = front ? i : i - frontLegs;
            int rowSize = front ? frontLegs : backLegs;
            double spread = rowSize <= 1 ? 0.0 : ((inRow / (double)(rowSize - 1)) * 2.0) - 1.0;
            double zSign = front ? 1.0 : -1.0;
            double z = zSign * length * (0.18 + (0.08 * Math.Abs(spread)));
            double x = spread * width * 0.34;
            string socketName = "leg-" + i.ToString(CultureInfo.InvariantCulture);
            sockets.Add(new PetVisualSocket(socketName, PetVisualSocketKind.Leg, i, x, height * 0.44, z, 0.0));
            parts.Add(new PetVisualPart(
                socketName + "-mesh",
                socketName,
                isLong ? PetVisualShape.Box : PetVisualShape.Cylinder,
                appearance.SecondaryHex,
                0.0,
                -height * 0.18,
                0.0,
                width * 0.16,
                height * 0.38,
                width * 0.16,
                0.0,
                Unshaded: false));
            parts.Add(new PetVisualPart(
                socketName + "-paw",
                socketName,
                PetVisualShape.Sphere,
                appearance.AccentHex,
                0.0,
                -height * 0.34,
                width * 0.04,
                width * 0.18,
                width * 0.12,
                width * 0.22,
                0.0,
                Unshaded: false));
        }

        // Хвост: сустав у кормы, часть вытянута назад.
        if (appearance.HasTail)
        {
            sockets.Add(new PetVisualSocket("tail", PetVisualSocketKind.Tail, 0, 0.0, height * 0.50, -length * 0.40, 0.0));
            parts.Add(new PetVisualPart(
                "tail-mesh",
                "tail",
                isLong ? PetVisualShape.Prism : PetVisualShape.Box,
                appearance.SecondaryHex,
                0.0,
                0.0,
                -length * 0.24,
                width * 0.16,
                height * 0.16,
                length * 0.52,
                0.0,
                Unshaded: false));
            parts.Add(new PetVisualPart(
                "tail-tip",
                "tail",
                PetVisualShape.Prism,
                appearance.AccentHex,
                0.0,
                height * 0.02,
                -length * 0.52,
                width * 0.10,
                height * 0.14,
                length * 0.18,
                0.0,
                Unshaded: true));
        }

        // Крылья: плоские кубы, машут вокруг сустава у лопаток.
        if (appearance.HasWings)
        {
            double wingSpan = length * 0.55;
            double wingY = height * 0.66;
            sockets.Add(new PetVisualSocket("wing-l", PetVisualSocketKind.Wing, 0, -width * 0.38, wingY, -length * 0.04, 0.0));
            sockets.Add(new PetVisualSocket("wing-r", PetVisualSocketKind.Wing, 1, width * 0.38, wingY, -length * 0.04, 0.0));
            parts.Add(new PetVisualPart("wing-l-mesh", "wing-l", PetVisualShape.Box, appearance.SecondaryHex, -wingSpan * 0.5, 0.0, 0.0, wingSpan, height * 0.05, length * 0.42, 0.0, Unshaded: false));
            parts.Add(new PetVisualPart("wing-r-mesh", "wing-r", PetVisualShape.Box, appearance.SecondaryHex, wingSpan * 0.5, 0.0, 0.0, wingSpan, height * 0.05, length * 0.42, 0.0, Unshaded: false));
        }

        // Гребень/шипы вдоль спины: призмы акцентного цвета, детерминированное число и шаг.
        int spikes = Math.Clamp(appearance.SpikeCount, 0, 8);
        for (int i = 0; i < spikes; i++)
        {
            double t = spikes <= 1 ? 0.5 : (double)i / (spikes - 1);
            double z = length * (0.28 - (0.62 * t));
            parts.Add(new PetVisualPart(
                "spike-" + i.ToString(CultureInfo.InvariantCulture),
                "body",
                PetVisualShape.Prism,
                appearance.AccentHex,
                0.0,
                height * 0.80,
                z,
                width * 0.10,
                height * 0.20 + (height * 0.06 * Math.Sin(t * Math.PI)),
                length * 0.10,
                0.0,
                Unshaded: false));
        }

        // Узор: полосы/пятна/чешуя — мелкие примитивы второго цвета по корпусу.
        if (pattern is not ("plain" or "void" or "glossy" or "dusty" or ""))
        {
            int marks = 2 + (int)((hash >> 9) % 3UL);
            for (int i = 0; i < marks; i++)
            {
                ulong markHash = PetSeeds.Mix(hash + (ulong)(i + 1) * 0x9E3779B97F4A7C15UL);
                double mx = PetSeeds.Range(markHash, -100, 101) / 140.0 * bodyWidth;
                double mz = PetSeeds.Range(PetSeeds.Mix(markHash), -100, 101) / 140.0 * bodyLength;
                double my = height * (0.52 + (PetSeeds.Range(markHash >> 7, 0, 30) / 100.0));
                parts.Add(new PetVisualPart(
                    "mark-" + i.ToString(CultureInfo.InvariantCulture),
                    "body",
                    PetVisualShape.Box,
                    appearance.AccentHex,
                    mx,
                    my,
                    mz,
                    bodyWidth * 0.16,
                    height * 0.03,
                    bodyLength * 0.26,
                    PetSeeds.Range(markHash >> 13, -40, 41),
                    Unshaded: false));
            }
        }

        return new PetVisualPlan(
            definition.Key,
            bodyKind,
            pattern,
            scale,
            height,
            length,
            width,
            appearance.EyeSize,
            appearance.PrimaryHex,
            appearance.SecondaryHex,
            appearance.AccentHex,
            sockets.AsReadOnly(),
            parts.AsReadOnly());
    }

    private string BuildSignature()
    {
        var builder = new StringBuilder(1024);
        builder.Append(DefinitionKey).Append('|')
            .Append(BodyKind).Append('|')
            .Append(Pattern).Append('|')
            .Append(Format(Scale)).Append('|')
            .Append(Format(HeightMeters)).Append('|')
            .Append(Format(LengthMeters)).Append('|')
            .Append(Format(WidthMeters)).Append('|')
            .Append(PrimaryHex).Append(SecondaryHex).Append(AccentHex).Append('\n');
        foreach (PetVisualSocket socket in Sockets)
        {
            builder.Append("S:").Append(socket.Name).Append(',')
                .Append((int)socket.Kind).Append(',')
                .Append(socket.Index).Append(',')
                .Append(Format(socket.X)).Append(',')
                .Append(Format(socket.Y)).Append(',')
                .Append(Format(socket.Z)).Append(',')
                .Append(Format(socket.YawDegrees)).Append('\n');
        }

        foreach (PetVisualPart part in Parts)
        {
            builder.Append("P:").Append(part.Name).Append(',')
                .Append(part.Socket).Append(',')
                .Append((int)part.Shape).Append(',')
                .Append(part.ColorHex).Append(',')
                .Append(Format(part.X)).Append(',')
                .Append(Format(part.Y)).Append(',')
                .Append(Format(part.Z)).Append(',')
                .Append(Format(part.SizeX)).Append(',')
                .Append(Format(part.SizeY)).Append(',')
                .Append(Format(part.SizeZ)).Append(',')
                .Append(Format(part.YawDegrees)).Append(',')
                .Append(part.Unshaded ? '1' : '0').Append('\n');
        }

        return builder.ToString();
    }

    private static string Format(double value)
        => value.ToString("0.###", CultureInfo.InvariantCulture);
}