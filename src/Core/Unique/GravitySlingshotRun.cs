using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Unique;

/// <summary>Параметры одного пролёта для слингшота (нормализуются <see cref="Normalize"/>).</summary>
public sealed class GravitySlingshotConfig
{
    /// <summary>Высота перицентра по умолчанию, км.</summary>
    public const double DefaultAltitudeKm = 500.0;

    /// <summary>Минимальная допустимая высота в конфиге, км (ниже поверхности — провал).</summary>
    public const double MinAltitudeKm = -1000.0;

    /// <summary>Максимальная высота перицентра в конфиге, км.</summary>
    public const double MaxAltitudeKm = 500_000.0;

    /// <summary>Сид среза.</summary>
    public ulong Seed { get; set; }

    /// <summary>Сложность (1..3).</summary>
    public int Difficulty { get; set; } = 1;

    /// <summary>Вариант: индекс тела в каталоге по модулю.</summary>
    public int Variant { get; set; }

    /// <summary>Высота перицентра над поверхностью, км.</summary>
    public double PeriapsisAltitudeKm { get; set; } = DefaultAltitudeKm;

    /// <summary>Угол между вектором v_∞ и скоростью тела, градусы (0..180).</summary>
    public double ApproachAngleDegrees { get; set; } = 30.0;

    /// <summary>Направление поворота: &lt; 0 — минус, иначе плюс.</summary>
    public int TurnSign { get; set; } = 1;

    /// <summary>Нормализует параметры: сложность 1..3, вариант 0..999, высота и угол без NaN, знак поворота ±1.</summary>
    public void Normalize()
    {
        Difficulty = Math.Clamp(Difficulty, 1, 3);
        Variant = Math.Clamp(Variant, 0, 999);
        PeriapsisAltitudeKm = NormalizeAltitude(PeriapsisAltitudeKm);
        ApproachAngleDegrees = NormalizeAngle(ApproachAngleDegrees);
        TurnSign = TurnSign < 0 ? -1 : 1;
    }

    /// <summary>Возвращает нормализованную копию конфигурации.</summary>
    public GravitySlingshotConfig Clamped()
    {
        GravitySlingshotConfig copy = Clone();
        copy.Normalize();
        return copy;
    }

    /// <summary>Возвращает поверхностную копию конфигурации без нормализации.</summary>
    public GravitySlingshotConfig Clone() => new()
    {
        Seed = Seed,
        Difficulty = Difficulty,
        Variant = Variant,
        PeriapsisAltitudeKm = PeriapsisAltitudeKm,
        ApproachAngleDegrees = ApproachAngleDegrees,
        TurnSign = TurnSign,
    };

    /// <summary>Нормализует высоту: NaN/бесконечность → значение по умолчанию, кламп, округление до метра.</summary>
    /// <param name="altitudeKm">Высота, км.</param>
    public static double NormalizeAltitude(double altitudeKm)
    {
        if (double.IsNaN(altitudeKm) || double.IsInfinity(altitudeKm))
        {
            return DefaultAltitudeKm;
        }

        double clamped = Math.Clamp(altitudeKm, MinAltitudeKm, MaxAltitudeKm);
        return Math.Round(clamped, 3, MidpointRounding.AwayFromZero);
    }

    /// <summary>Нормализует угол: NaN/бесконечность → 0, кламп [0; 180], округление до 0.001°.</summary>
    /// <param name="degrees">Угол, градусы.</param>
    public static double NormalizeAngle(double degrees)
    {
        if (double.IsNaN(degrees) || double.IsInfinity(degrees))
        {
            return 0.0;
        }

        return Math.Round(Math.Clamp(degrees, 0.0, 180.0), 3, MidpointRounding.AwayFromZero);
    }
}

/// <summary>
/// Phase 1 срез гравитационного слингшота: один детерминированный пролёт у тела.
/// </summary>
/// <remarks>
/// <para>Игрок выбирает тело (вариант), высоту перицентра, угол подхода и сторону поворота; ядро считает
/// физику (<see cref="GravitySlingshotPhysics"/>), нагрев, счёт, итог и риски. Никакого мирового состояния,
/// реплаев и случайности: одинаковые параметры дают одинаковый результат на любой платформе.</para>
/// <para>Провал: перицентр ниже поверхности (потеря корпуса) или нагрев выше предела (ожог). Награды —
/// только данные-хуки; решение применять их принимает мир.</para>
/// </remarks>
public sealed class GravitySlingshotRun
{
    /// <summary>Порог счёта для успеха.</summary>
    public const int SuccessScore = 550;

    /// <summary>Порог счёта для «чистого» пролёта с достижением.</summary>
    public const int AchievementScore = 900;

    /// <summary>Максимальный счёт для записываемого ожога (корпус потерян, но данные остались).</summary>
    public const int BurnedScoreCap = 300;

    private readonly double _vInf;
    private readonly double _approachAngleRad;
    private readonly double _incomingSpeed;
    private readonly double _turnAngle;

    /// <summary>Создаёт и сразу вычисляет пролёт по конфигурации.</summary>
    /// <param name="config">Параметры пролёта (копируются и нормализуются).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="config"/> равен <see langword="null"/>.</exception>
    public GravitySlingshotRun(GravitySlingshotConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        Config = config.Clamped();
        Body = GravitySlingshotBodies.ForVariant(Config.Variant);
        _vInf = GravitySlingshotPhysics.ClampInfinitySpeed(Body.SpacecraftVInfKmS);
        _approachAngleRad = Config.ApproachAngleDegrees * (Math.PI / 180.0);
        PeriapsisRadiusKm = Body.RadiusKm + Config.PeriapsisAltitudeKm;

        if (Config.PeriapsisAltitudeKm <= 0.0)
        {
            Crashed = true;
            _incomingSpeed = GravitySlingshotPhysics.RelativeSpeed(_vInf, Body.BodySpeedKmS, _approachAngleRad);
            MaxGainKmS = 0.0;
            Heat = 2.0;
            Evaluate();
            return;
        }

        _incomingSpeed = GravitySlingshotPhysics.RelativeSpeed(_vInf, Body.BodySpeedKmS, _approachAngleRad);
        _turnAngle = GravitySlingshotPhysics.TurnAngleRadians(PeriapsisRadiusKm, _vInf, Body.MuKm3S2);
        TurnAngleDegrees = _turnAngle * GravitySlingshotPhysics.DegreesPerRadian;
        OutgoingSpeedKmS = GravitySlingshotPhysics.OutgoingSpeed(
            _vInf,
            Body.BodySpeedKmS,
            _approachAngleRad,
            _turnAngle,
            Config.TurnSign);
        GainKmS = OutgoingSpeedKmS - _incomingSpeed;
        MaxGainKmS = GravitySlingshotPhysics.MaxGain(_vInf, Body.BodySpeedKmS, _incomingSpeed);
        Efficiency = GravitySlingshotPhysics.Efficiency(GainKmS, MaxGainKmS);
        Heat = GravitySlingshotPhysics.HeatFraction(Config.PeriapsisAltitudeKm, _vInf, Body);
        Evaluate();
    }

    /// <summary>Удобный конструктор пролёта без ручной сборки конфигурации.</summary>
    /// <param name="seed">Сид среза.</param>
    /// <param name="difficulty">Сложность (1..3).</param>
    /// <param name="variant">Номер тела в каталоге по модулю.</param>
    /// <param name="periapsisAltitudeKm">Высота перицентра, км.</param>
    /// <param name="approachAngleDegrees">Угол подхода, градусы.</param>
    /// <param name="turnSign">Сторона поворота.</param>
    public GravitySlingshotRun(
        ulong seed,
        int difficulty,
        int variant,
        double periapsisAltitudeKm,
        double approachAngleDegrees,
        int turnSign)
        : this(new GravitySlingshotConfig
        {
            Seed = seed,
            Difficulty = difficulty,
            Variant = variant,
            PeriapsisAltitudeKm = periapsisAltitudeKm,
            ApproachAngleDegrees = approachAngleDegrees,
            TurnSign = turnSign,
        })
    {
    }

    /// <summary>Нормализованная конфигурация пролёта.</summary>
    public GravitySlingshotConfig Config { get; }

    /// <summary>Тело пролёта.</summary>
    public GravitySlingshotBody Body { get; }

    /// <summary>Радиус перицентра от центра тела, км.</summary>
    public double PeriapsisRadiusKm { get; }

    /// <summary>Скорость в системе звезды до пролёта, км/с.</summary>
    public double IncomingSpeedKmS => _incomingSpeed;

    /// <summary>Скорость в системе звезды после пролёта, км/с (0 при провале ниже поверхности).</summary>
    public double OutgoingSpeedKmS { get; }

    /// <summary>Прирост скорости за пролёт, км/с (может быть отрицательным при неудачной геометрии).</summary>
    public double GainKmS { get; }

    /// <summary>Максимально возможный прирост при данной геометрии, км/с.</summary>
    public double MaxGainKmS { get; }

    /// <summary>КПД пролёта [0; 1] относительно <see cref="MaxGainKmS"/>.</summary>
    public double Efficiency { get; }

    /// <summary>Угол поворота траектории, градусы.</summary>
    public double TurnAngleDegrees { get; }

    /// <summary>Доля нагрева корпуса [0; 2].</summary>
    public double Heat { get; }

    /// <summary>Перицентр ниже поверхности.</summary>
    public bool Crashed { get; }

    /// <summary>Нагрев выше предела корпуса.</summary>
    public bool Burned => !Crashed && Heat > GravitySlingshotPhysics.HullHeatLimit;

    /// <summary>Итог пролёта.</summary>
    public UniqueMechanicOutcome Outcome { get; private set; } = UniqueMechanicOutcome.InProgress;

    /// <summary>Счёт пролёта (0..1000).</summary>
    public int Score { get; private set; }

    /// <summary>Идентификаторы рисков пролёта.</summary>
    public IReadOnlyList<string> Risks { get; private set; } = Array.Empty<string>();

    /// <summary>Короткие машинные теги пролёта.</summary>
    public IReadOnlyList<string> Tags { get; private set; } = Array.Empty<string>();

    /// <summary>Краткое описание результата.</summary>
    public string Summary { get; private set; } = string.Empty;

    /// <summary>Собирает результат среза схемы 1 (счёта, теги, риски и награды-хуки).</summary>
    public UniqueMechanicResult BuildResult()
    {
        var rewards = new List<UniqueRewardHook>
        {
            UniqueRewardRules.ResearchPoints(Outcome, Config.Difficulty, Score),
        };
        if (Outcome != UniqueMechanicOutcome.Fail && !Burned && GainKmS > 0.01)
        {
            rewards.Add(new UniqueRewardHook
            {
                Kind = UniqueRewardKinds.Fuel,
                Id = "slingshot-fuel",
                Amount = UniqueFormat.RoundClamp(GainKmS * 10.0, 1, UniqueRewardRules.MaxRewardAmount),
                Description = "Сэкономленное топливо, ед.",
            });
        }

        if (Outcome == UniqueMechanicOutcome.Success)
        {
            rewards.Add(new UniqueRewardHook
            {
                Kind = UniqueRewardKinds.Blueprint,
                Id = "slingshot-chart",
                Amount = 1,
                Description = "Карта гравитационных окон",
            });
        }

        if (Outcome == UniqueMechanicOutcome.Success && Score >= AchievementScore)
        {
            rewards.Add(new UniqueRewardHook
            {
                Kind = UniqueRewardKinds.Achievement,
                Id = "gravity-surfer",
                Amount = 1,
                Description = "Серфер гравитации",
            });
        }

        return new UniqueMechanicResult
        {
            SchemaVersion = UniqueMechanicResult.CurrentSchemaVersion,
            Kind = UniqueMechanicKind.GravitySlingshot,
            Seed = Config.Seed,
            Difficulty = Config.Difficulty,
            Variant = Config.Variant,
            Outcome = Outcome,
            Score = Score,
            Steps = 1,
            Summary = Summary,
            Tags = new List<string>(Tags),
            Risks = new List<string>(Risks),
            Rewards = rewards,
        };
    }

    /// <summary>Строит модель панели для самодраного PS1-оверлея 640×480.</summary>
    public UniquePanelModel ToPanelModel()
    {
        UniqueMechanicInfo info = UniqueMechanicsCatalog.Get(UniqueMechanicKind.GravitySlingshot);
        var model = new UniquePanelModel
        {
            Kind = UniqueMechanicKind.GravitySlingshot,
            Visual = UniquePanelVisual.SlingshotArc,
            Tone = Outcome switch
            {
                UniqueMechanicOutcome.Success => UniquePanelTone.Good,
                UniqueMechanicOutcome.Partial => UniquePanelTone.Warn,
                _ => UniquePanelTone.Bad,
            },
            Title = info.Title,
            Subtitle = info.Subtitle,
            GaugeFraction = UniqueFormat.Fraction(Heat),
            GaugeLabel = "НАГРЕВ КОРПУСА",
            Footer = "[A]/[D] угол · [W]/[S] перицентр · [Enter] пролёт · [Esc] выход",
            Focus = new UniquePanelPoint(0.5, 0.5),
        };

        model.Stats.Add(Stat("ТЕЛО", Body.Title));
        model.Stats.Add(Stat("ПЕРИЦЕНТР", UniqueFormat.Int(PeriapsisRadiusKm) + " км"));
        model.Stats.Add(Stat("Δv", Signed(GainKmS) + " км/с", highlight: true));
        model.Stats.Add(Stat("МАКС. Δv", UniqueFormat.Number2(MaxGainKmS) + " км/с"));
        model.Stats.Add(Stat("УГОЛ", UniqueFormat.Number1(TurnAngleDegrees) + "°"));
        model.Stats.Add(Stat("КПД", UniqueFormat.Percent1(Efficiency * 100.0)));
        model.Stats.Add(Stat("СЧЁТ", UniqueFormat.Int(Score), highlight: true));
        model.Stats.Add(Stat("ИТОГ", OutcomeText(), highlight: true));

        foreach (string risk in Risks)
        {
            model.Notes.Add(RiskText(risk));
        }

        model.Notes.Add(info.Hook);
        BuildPath(model);
        return model.Clamped();
    }

    private void Evaluate()
    {
        var risks = new List<string>();
        var tags = new List<string>();
        double efficiency = double.IsNaN(Efficiency) ? 0.0 : Efficiency;
        int baseGain = UniqueFormat.RoundClamp(efficiency * 700.0, 0, 700);
        int precision = UniqueFormat.RoundClamp((1.0 - UniqueFormat.Fraction(Heat)) * 200.0, 0, 200);
        int bonus = GainKmS > 1e-9 ? 100 : 0;
        int score = Math.Clamp(baseGain + precision + bonus, 0, UniqueMechanicResult.MaxScore);

        if (Crashed)
        {
            Outcome = UniqueMechanicOutcome.Fail;
            Score = 0;
            risks.Add(UniqueRiskCatalog.HullLoss);
            risks.Add(UniqueRiskCatalog.WastedManeuver);
            tags.Add("impact");
            Summary = "Перицентр ниже поверхности: корпус потерян, пролёт не зачтён.";
        }
        else if (Heat > GravitySlingshotPhysics.HullHeatLimit)
        {
            Outcome = UniqueMechanicOutcome.Fail;
            Score = Math.Min(score, BurnedScoreCap);
            risks.Add(UniqueRiskCatalog.BurnUp);
            tags.Add("high-heat");
            tags.Add("burned");
            Summary = "Корпус сгорел в атмосфере: данные сняты, манёвр провален.";
        }
        else
        {
            if (Heat >= GravitySlingshotPhysics.HeatWarningLimit)
            {
                risks.Add(UniqueRiskCatalog.BurnUp);
                tags.Add("high-heat");
            }

            if (GainKmS <= 1e-9)
            {
                Outcome = UniqueMechanicOutcome.Fail;
                Score = score;
                risks.Add(UniqueRiskCatalog.WastedManeuver);
                tags.Add("wasted");
                Summary = "Геометрия пролёта не дала разгона: манёвр потерян.";
            }
            else if (score >= SuccessScore)
            {
                Outcome = UniqueMechanicOutcome.Success;
                Score = score;
                if (Heat < 0.25)
                {
                    tags.Add("clean-flyby");
                }

                Summary = "Пролёт дал +" + UniqueFormat.Number2(GainKmS) + " км/с при нагреве "
                    + UniqueFormat.Percent1(Heat * 100.0) + ": топливо сэкономлено.";
            }
            else
            {
                Outcome = UniqueMechanicOutcome.Partial;
                Score = score;
                Summary = "Пролёт состоялся, но выигрыш скромный: +" + UniqueFormat.Number2(GainKmS)
                    + " км/с, счёт " + UniqueFormat.Int(Score) + ".";
            }
        }

        Risks = risks;
        Tags = tags;
    }

    private void BuildPath(UniquePanelModel model)
    {
        double radius = Math.Max(Body.RadiusKm * 0.2, PeriapsisRadiusKm);
        double mu = Body.MuKm3S2;
        double eccentricity = 1.0 + (radius * _vInf * _vInf) / mu;
        double asymptotic = Math.Acos(-1.0 / eccentricity) - 0.10;
        double nuMax = Math.Max(0.05, asymptotic);
        double semiLatus = radius * (1.0 + eccentricity);
        const int samples = 32;
        var xs = new double[samples + 1];
        var ys = new double[samples + 1];
        double minX = double.PositiveInfinity;
        double maxX = double.NegativeInfinity;
        double minY = double.PositiveInfinity;
        double maxY = double.NegativeInfinity;
        int sign = Config.TurnSign < 0 ? -1 : 1;
        for (int i = 0; i <= samples; i++)
        {
            double nu = -nuMax + (2.0 * nuMax * i / samples);
            double r = semiLatus / (1.0 + (eccentricity * Math.Cos(nu)));
            xs[i] = r * Math.Cos(nu);
            ys[i] = r * Math.Sin(nu) * sign;
            minX = Math.Min(minX, xs[i]);
            maxX = Math.Max(maxX, xs[i]);
            minY = Math.Min(minY, ys[i]);
            maxY = Math.Max(maxY, ys[i]);
        }

        double spanX = Math.Max(1e-9, maxX - minX);
        double spanY = Math.Max(1e-9, maxY - minY);
        for (int i = 0; i <= samples; i++)
        {
            double x = 0.06 + (0.88 * ((xs[i] - minX) / spanX));
            double y = 0.06 + (0.88 * ((ys[i] - minY) / spanY));
            model.Path.Add(new UniquePanelPoint(x, y));
        }

        double focusX = 0.06 + (0.88 * ((0.0 - minX) / spanX));
        double focusY = 0.06 + (0.88 * ((0.0 - minY) / spanY));
        model.Focus = new UniquePanelPoint(
            Math.Clamp(focusX, 0.06, 0.94),
            Math.Clamp(focusY, 0.06, 0.94));
    }

    private string OutcomeText() => Outcome switch
    {
        UniqueMechanicOutcome.Success => "УСПЕХ",
        UniqueMechanicOutcome.Partial => "ЧАСТИЧНО",
        _ => "ПРОВАЛ",
    };

    private static string RiskText(string risk) => risk switch
    {
        UniqueRiskCatalog.HullLoss => "РИСК: перицентр ниже поверхности — корпус потерян",
        UniqueRiskCatalog.BurnUp => "РИСК: перегрев обшивки на входе в атмосферу",
        UniqueRiskCatalog.WastedManeuver => "РИСК: пролёт без прироста скорости",
        _ => "РИСК: " + risk,
    };

    private static UniquePanelStat Stat(string label, string value, bool highlight = false) => new()
    {
        Label = label,
        Value = value,
        Highlight = highlight,
    };

    private static string Signed(double value)
    {
        if (value >= 0.0)
        {
            return "+" + UniqueFormat.Number2(value);
        }

        return UniqueFormat.Number2(value);
    }
}
