using System;

namespace DarkSpace.Core.Liquids;

/// <summary>
/// Настройки поведения одной жидкости: как течёт, до каких пор держится, когда испаряется,
/// когда оставляет блоки и с чем реагирует.
/// </summary>
/// <remarks>
/// <para>
/// Порт «агентных» настроек <c>FlowingLiquidAgent</c> (DarkSpaceCpp) в чистые данные. В прототипе
/// параметры были полями агента на 2D-сетке, здесь они вынесены в неизменяемую запись каталога,
/// чтобы одинаковые жидкости в разных регионах вели себя одинаково, а снимок мира не тянул за
/// собой код. Ничего не зависит от времени, платформы или <see cref="System.Random"/>.
/// </para>
/// <para>
/// Единицы уровня — целые «капли» объёма. <see cref="Full"/> — обычная вместимость ячейки,
/// <see cref="OverflowFull"/> — уровень, после которого жидкость давит вверх, <see cref="Max"/> —
/// предел сжатия столбом. Порядок: <c>0 &lt;= Trivial &lt; Full &lt;= OverflowFull &lt;= Max</c>.
/// </para>
/// <para>
/// Скорости — множители [0, 2]: сколько <see cref="Full"/> объёмов жидкость способна передать
/// за один тик. Это не метры в секунду: реальная скорость задаётся частотой вызова
/// <see cref="LiquidFlowSolver.Step()"/>, а множитель отвечает за «вязкость» (лава медленнее воды).
/// </para>
/// </remarks>
public sealed record LiquidSettings
{
    /// <summary>Минимальный множитель скорости (жидкость стоит).</summary>
    public const double MinSpeedModifier = 0.0;

    /// <summary>Максимальный множитель скорости (быстрый поток).</summary>
    public const double MaxSpeedModifier = 2.0;

    /// <summary>Обычная вместимость ячейки по умолчанию, единиц.</summary>
    public const ushort DefaultFull = 8;

    /// <summary>Идентификатор жидкости.</summary>
    public required LiquidId Id { get; init; }

    /// <summary>Короткое русское название для HUD/журнала («вода», «лава», «кислота»).</summary>
    public required string Title { get; init; }

    /// <summary>
    /// Жидкость течёт по профилю другой жидкости (скорости и пороги берутся у неё).
    /// </summary>
    /// <remarks>
    /// Нужно для «разновидностей» одного поведения (кислота течёт как вода, но испаряется
    /// и травит по-своему). Испарение, блоки и взаимодействия всегда берутся у собственных
    /// настроек — см. <see cref="LiquidCatalog.ResolveFlow"/>.
    /// </remarks>
    public LiquidId FlowsAs { get; init; } = LiquidId.None;

    /// <summary>Бесконечный источник: каждый тик уровень доливается до <see cref="Full"/>.</summary>
    public bool Endless { get; init; }

    /// <summary>Множитель скорости перетока вниз за тик, [0, 2].</summary>
    public double DownSpeed { get; init; } = 1.0;

    /// <summary>Множитель скорости горизонтального растекания за тик, [0, 2].</summary>
    public double SideSpeed { get; init; } = 0.5;

    /// <summary>Множитель скорости выдавливания вверх за тик, [0, 2].</summary>
    public double UpSpeed { get; init; } = 0.5;

    /// <summary>Уровень, на котором и ниже капля считается мусором и обнуляется (0 — не обнулять).</summary>
    public ushort Trivial { get; init; }

    /// <summary>Обычная вместимость ячейки: до неё жидкость наливается без давления.</summary>
    public ushort Full { get; init; } = DefaultFull;

    /// <summary>Уровень, после которого жидкость давит вверх и в переполненных соседей.</summary>
    public ushort OverflowFull { get; init; } = DefaultFull + 2;

    /// <summary>Предел сжатия ячейки столбом жидкости.</summary>
    public ushort Max { get; init; } = DefaultFull + 4;

    /// <summary>
    /// Доля лишнего уровня сверх <see cref="OverflowFull"/>, превращаемая в напор за тик, [0, 1].
    /// </summary>
    /// <remarks>
    /// Давление вверх за тик = <c>1 + (Level - OverflowFull - 1) * PressurePerLevel</c> единиц.
    /// Ноль означает «по одной единице за тик»: жидкость всё равно выдавливается, но медленно.
    /// </remarks>
    public double PressurePerLevel { get; init; } = 0.5;

    /// <summary>Вероятность потерять единицу уровня за тик (испарение), [0, 1]. 0 — не испаряется.</summary>
    public double EvaporationChance { get; init; }

    /// <summary>Вероятность окаменеть в блок за тик для мелкой лужи, [0, 1]. 0 — блоков не даёт.</summary>
    public double BlockGenerationChance { get; init; }

    /// <summary>Максимальный уровень лужи, которая может окаменеть в блок.</summary>
    public ushort MinBlockLevel { get; init; }

    /// <summary>Материал блока, который жидкость оставляет представлению (см. <see cref="LiquidBlockMaterials"/>).</summary>
    public int BlockMaterialId { get; init; } = LiquidBlockMaterials.None;

    /// <summary>Единиц вниз за тик при текущих настройках.</summary>
    public int DownUnits => UnitsFor(DownSpeed);

    /// <summary>Единиц в сторону за тик при текущих настройках.</summary>
    public int SideUnits => UnitsFor(SideSpeed);

    /// <summary>Единиц вверх за тик при текущих настройках.</summary>
    public int UpUnits => UnitsFor(UpSpeed);

    /// <summary>Жидкость умеет испаряться.</summary>
    public bool Evaporates => EvaporationChance > 0.0;

    /// <summary>Жидкость умеет оставлять блоки.</summary>
    public bool GeneratesBlocks => BlockGenerationChance > 0.0 && MinBlockLevel > 0 && BlockMaterialId != LiquidBlockMaterials.None;

    /// <summary>Возвращает копию настроек, приведённую к допустимым диапазонам.</summary>
    public LiquidSettings Clamped()
    {
        ushort full = Full == 0 ? DefaultFull : Full;
        ushort max = Math.Max(Max, full);
        ushort overflow = (ushort)Math.Clamp(OverflowFull, full, max);

        return this with
        {
            Title = string.IsNullOrWhiteSpace(Title) ? "жидкость" : Title,
            DownSpeed = ClampSpeed(DownSpeed),
            SideSpeed = ClampSpeed(SideSpeed),
            UpSpeed = ClampSpeed(UpSpeed),
            Trivial = Math.Min(Trivial, (ushort)(full > 0 ? full - 1 : 0)),
            Full = full,
            OverflowFull = overflow,
            Max = max,
            PressurePerLevel = Clamp01(PressurePerLevel),
            EvaporationChance = Clamp01(EvaporationChance),
            BlockGenerationChance = Clamp01(BlockGenerationChance),
            MinBlockLevel = Math.Min(MinBlockLevel, max),
            BlockMaterialId = BlockGenerationChance > 0.0 ? BlockMaterialId : LiquidBlockMaterials.None,
        };
    }

    /// <summary>Проверяет согласованность порогов и настроек блока.</summary>
    /// <exception cref="ArgumentException">Если пороги противоречат друг другу.</exception>
    public void Validate()
    {
        if (Id.IsNone)
        {
            throw new ArgumentException("Идентификатор жидкости должен быть положительным.", nameof(Id));
        }

        if (string.IsNullOrWhiteSpace(Title))
        {
            throw new ArgumentException("Название жидкости не должно быть пустым.", nameof(Title));
        }

        if (Full == 0)
        {
            throw new ArgumentException("Вместимость Full должна быть положительной.", nameof(Full));
        }

        if (Max < Full)
        {
            throw new ArgumentException("Max не может быть меньше Full.", nameof(Max));
        }

        if (OverflowFull < Full || OverflowFull > Max)
        {
            throw new ArgumentException("OverflowFull обязан лежать в диапазоне [Full; Max].", nameof(OverflowFull));
        }

        if (Trivial >= Full)
        {
            throw new ArgumentException("Trivial должен быть меньше Full, иначе жидкость исчезает на старте.", nameof(Trivial));
        }

        if (BlockGenerationChance > 0.0 && BlockMaterialId == LiquidBlockMaterials.None)
        {
            throw new ArgumentException("Для генерации блоков нужен материал BlockMaterialId.", nameof(BlockMaterialId));
        }
    }

    /// <summary>Сколько единиц за тик даёт множитель скорости.</summary>
    /// <param name="speed">Множитель скорости.</param>
    private int UnitsFor(double speed)
    {
        double clamped = ClampSpeed(speed);
        if (clamped <= 0.0)
        {
            return 0;
        }

        int units = (int)(Full * clamped);
        return units < 1 ? 1 : units;
    }

    /// <summary>Приводит множитель скорости к [0, 2]; NaN и бесконечности — к безопасным краям.</summary>
    /// <param name="speed">Исходный множитель.</param>
    private static double ClampSpeed(double speed)
    {
        if (double.IsNaN(speed))
        {
            return 1.0;
        }

        return Math.Clamp(speed, MinSpeedModifier, MaxSpeedModifier);
    }

    /// <summary>Приводит долю/вероятность к [0, 1]; NaN — к нулю.</summary>
    /// <param name="value">Исходное значение.</param>
    private static double Clamp01(double value)
    {
        if (double.IsNaN(value))
        {
            return 0.0;
        }

        return Math.Clamp(value, 0.0, 1.0);
    }
}