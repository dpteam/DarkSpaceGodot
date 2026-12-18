using System;
using System.Collections.Generic;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Unique;

/// <summary>Результат одного эхо-пинга.</summary>
public readonly record struct EchoPingResult(
    bool Accepted,
    bool Clamped,
    int RevealedCells,
    int NewlyRevealed,
    int CavitiesFound,
    double Noise,
    bool FaunaAttracted,
    string Reason);

/// <summary>
/// Phase 1 срез эхо-локации: детерминированная карта полостей, пинги с радиусом раскрытия и шумом.
/// </summary>
/// <remarks>
/// <para>Правила: каждый пинг раскрывает ромб Манхэттена радиуса <see cref="RevealRadius"/> и добавляет шум
/// <see cref="PingBaseNoise"/> плюс <see cref="VoidNoiseWeight"/> за каждую пустоту в радиусе. Шум выше
/// <see cref="NoiseCap"/> привлекает фауну (риск и потеря успеха). Успех — найти <see cref="RequiredFinds"/>
/// полостей, не перейдя предел шума; координаты пинга зажимаются в сетку.</para>
/// <para>Состояние локально для сессии, мир не мутируется; результат отдаёт только гуки наград и риски.</para>
/// </remarks>
public sealed class EchoLocationRun
{
    /// <summary>Число пингов за сессию.</summary>
    public const int MaxPings = 6;

    /// <summary>Радиус раскрытия пинга (манхэттен).</summary>
    public const int RevealRadius = 2;

    /// <summary>Базовый шум одного пинга.</summary>
    public const double PingBaseNoise = 10.0;

    /// <summary>Дополнительный шум за каждую пустоту в радиусе пинга.</summary>
    public const double VoidNoiseWeight = 10.0;

    /// <summary>Предел шума, после которого приходит фауна.</summary>
    public const double NoiseCap = 100.0;

    /// <summary>Сколько полостей нужно найти для успеха.</summary>
    public const int RequiredFinds = 3;

    /// <summary>Порог счёта для успеха.</summary>
    public const int SuccessScore = 520;

    /// <summary>Счёт за «чистое» сканирование (достижение).</summary>
    public const int AchievementScore = 900;

    private readonly EchoLocationMap _map;
    private readonly bool[] _revealed;

    /// <summary>Создаёт сессию эхо-локации из сида.</summary>
    /// <param name="seed">Сид сессии.</param>
    /// <param name="difficulty">Сложность (1..3); влияет на итог и награды.</param>
    /// <param name="variant">Вариант среза (0..999), смешивается с сидом карты.</param>
    public EchoLocationRun(ulong seed, int difficulty = 1, int variant = 0)
    {
        Seed = seed;
        Difficulty = Math.Clamp(difficulty, 1, 3);
        Variant = Math.Clamp(variant, 0, 999);
        _map = EchoLocationMap.Generate(
            SeedHelper.Combine(seed, "unique-echo", unchecked((ulong)(uint)Variant)),
            RequiredFinds);
        _revealed = new bool[EchoLocationMap.Width * EchoLocationMap.Height];
    }

    /// <summary>Сид сессии.</summary>
    public ulong Seed { get; }

    /// <summary>Сложность (1..3).</summary>
    public int Difficulty { get; }

    /// <summary>Вариант среза (0..999).</summary>
    public int Variant { get; }

    /// <summary>Карта подземного слоя.</summary>
    public EchoLocationMap Map => _map;

    /// <summary>Сколько пингов уже сделано.</summary>
    public int PingsUsed { get; private set; }

    /// <summary>Сколько пингов отклонено (сессия завершена).</summary>
    public int PingsIgnored { get; private set; }

    /// <summary>Сколько пингов пришлось зажать в границы сетки.</summary>
    public int PingsClamped { get; private set; }

    /// <summary>Сколько полостей раскрыто.</summary>
    public int CavitiesFound { get; private set; }

    /// <summary>Накопленный шум.</summary>
    public double Noise { get; private set; }

    /// <summary>Пришла ли фауна на шум.</summary>
    public bool FaunaAttracted { get; private set; }

    /// <summary>Сессия завершена (цель достигнута, пинги кончились или пришла фауна).</summary>
    public bool Finished => CavitiesFound >= RequiredFinds || PingsUsed >= MaxPings || FaunaAttracted;

    /// <summary>Раскрыта ли ячейка (координаты зажимаются).</summary>
    /// <param name="x">Столбец.</param>
    /// <param name="y">Строка.</param>
    public bool IsRevealed(int x, int y) => _revealed[EchoLocationMap.Index(x, y)];

    /// <summary>Тип ячейки карты (координаты зажимаются).</summary>
    /// <param name="x">Столбец.</param>
    /// <param name="y">Строка.</param>
    public EchoTile TileAt(int x, int y) => _map.TileAt(x, y);

    /// <summary>
    /// Делает эхо-пинг: раскрывает ромб радиуса <see cref="RevealRadius"/> и добавляет шум.
    /// </summary>
    /// <param name="x">Столбец (зажимается в [0; Width-1]).</param>
    /// <param name="y">Строка (зажимается в [0; Height-1]).</param>
    /// <returns>Результат пинга; при завершённой сессии <see cref="EchoPingResult.Accepted"/> = false.</returns>
    public EchoPingResult Ping(int x, int y)
    {
        if (Finished)
        {
            PingsIgnored++;
            return new EchoPingResult(
                Accepted: false,
                Clamped: false,
                RevealedCells: 0,
                NewlyRevealed: 0,
                CavitiesFound: CavitiesFound,
                Noise: Noise,
                FaunaAttracted: FaunaAttracted,
                Reason: "finished");
        }

        int cx = Math.Clamp(x, 0, EchoLocationMap.Width - 1);
        int cy = Math.Clamp(y, 0, EchoLocationMap.Height - 1);
        bool clamped = cx != x || cy != y;
        if (clamped)
        {
            PingsClamped++;
        }

        PingsUsed++;
        int revealed = 0;
        int newly = 0;
        int voids = 0;
        for (int dy = -RevealRadius; dy <= RevealRadius; dy++)
        {
            int span = RevealRadius - Math.Abs(dy);
            for (int dx = -span; dx <= span; dx++)
            {
                int tx = cx + dx;
                int ty = cy + dy;
                if (tx < 0 || tx >= EchoLocationMap.Width || ty < 0 || ty >= EchoLocationMap.Height)
                {
                    continue;
                }

                EchoTile tile = _map.TileAt(tx, ty);
                if (tile == EchoTile.Void)
                {
                    voids++;
                }

                int index = EchoLocationMap.Index(tx, ty);
                bool wasRevealed = _revealed[index];
                revealed++;
                if (!wasRevealed)
                {
                    _revealed[index] = true;
                    newly++;
                    if (tile == EchoTile.Cavity)
                    {
                        CavitiesFound++;
                    }
                }
            }
        }

        Noise += PingBaseNoise + (VoidNoiseWeight * voids);
        if (Noise >= NoiseCap)
        {
            FaunaAttracted = true;
            Noise = NoiseCap;
        }

        return new EchoPingResult(
            Accepted: true,
            Clamped: clamped,
            RevealedCells: revealed,
            NewlyRevealed: newly,
            CavitiesFound: CavitiesFound,
            Noise: Noise,
            FaunaAttracted: FaunaAttracted,
            Reason: FaunaAttracted ? "fauna" : Finished ? "finished" : "ok");
    }

    /// <summary>Собирает результат среза схемы 1 (счёт, риски, награды-хуки).</summary>
    public UniqueMechanicResult BuildResult()
    {
        bool enough = CavitiesFound >= RequiredFinds;
        int score;
        UniqueMechanicOutcome outcome;
        var risks = new List<string>();
        var tags = new List<string>();

        if (FaunaAttracted)
        {
            outcome = CavitiesFound > 0 ? UniqueMechanicOutcome.Partial : UniqueMechanicOutcome.Fail;
            score = CavitiesFound > 0 ? Math.Min(450, 150 + (80 * CavitiesFound)) : 0;
            risks.Add(UniqueRiskCatalog.NoiseWake);
            risks.Add(UniqueRiskCatalog.FaunaAttracted);
            tags.Add("noisy-scan");
        }
        else if (enough)
        {
            double quiet = 1.0 - UniqueFormat.Fraction(Noise / NoiseCap);
            double speed = 1.0 - (PingsUsed / (double)Math.Max(1, MaxPings));
            int extra = Math.Min(100, 25 * (CavitiesFound - RequiredFinds));
            score = Math.Clamp(
                450 + UniqueFormat.RoundClamp(250.0 * quiet, 0, 250)
                    + UniqueFormat.RoundClamp(200.0 * speed, 0, 200) + extra,
                0,
                UniqueMechanicResult.MaxScore);
            outcome = score >= SuccessScore ? UniqueMechanicOutcome.Success : UniqueMechanicOutcome.Partial;
            if (Noise >= NoiseCap * 0.75)
            {
                risks.Add(UniqueRiskCatalog.NoiseWake);
                tags.Add("noisy-scan");
            }
            else
            {
                tags.Add("quiet-scan");
            }
        }
        else
        {
            outcome = CavitiesFound > 0 ? UniqueMechanicOutcome.Partial : UniqueMechanicOutcome.Fail;
            score = CavitiesFound > 0 ? Math.Min(450, 150 + (80 * CavitiesFound)) : 0;
            risks.Add(UniqueRiskCatalog.MissedTarget);
            if (Noise >= NoiseCap * 0.75)
            {
                risks.Add(UniqueRiskCatalog.NoiseWake);
                tags.Add("noisy-scan");
            }
        }

        if (CavitiesFound > 0)
        {
            tags.Add("cavity-found");
        }

        string summary = FaunaAttracted
            ? "Фауна пришла на шум: полостей найдено " + UniqueFormat.Int(CavitiesFound) + ", сессия сорвана."
            : enough
                ? "Эхо-карта построена: полостей " + UniqueFormat.Int(CavitiesFound) + " из "
                    + UniqueFormat.Int(RequiredFinds) + ", шум " + UniqueFormat.Percent1(Noise / NoiseCap * 100.0) + "."
                : "Полостей найдено " + UniqueFormat.Int(CavitiesFound) + " из "
                    + UniqueFormat.Int(RequiredFinds) + ": цель не достигнута.";

        var rewards = new List<UniqueRewardHook>
        {
            UniqueRewardRules.ResearchPoints(outcome, Difficulty, score),
        };
        if (outcome == UniqueMechanicOutcome.Success)
        {
            rewards.Add(new UniqueRewardHook
            {
                Kind = UniqueRewardKinds.Blueprint,
                Id = "cave-map",
                Amount = 1,
                Description = "Эхо-карта подземного слоя",
            });
            if (CavitiesFound >= RequiredFinds + 2)
            {
                rewards.Add(new UniqueRewardHook
                {
                    Kind = UniqueRewardKinds.Blueprint,
                    Id = "mineral-vein",
                    Amount = 1,
                    Description = "Схема рудной жилы",
                });
            }
        }

        if (outcome == UniqueMechanicOutcome.Success && score >= AchievementScore)
        {
            rewards.Add(new UniqueRewardHook
            {
                Kind = UniqueRewardKinds.Achievement,
                Id = "echo-mapper",
                Amount = 1,
                Description = "Картограф пустот",
            });
        }

        return new UniqueMechanicResult
        {
            SchemaVersion = UniqueMechanicResult.CurrentSchemaVersion,
            Kind = UniqueMechanicKind.EchoLocation,
            Seed = Seed,
            Difficulty = Difficulty,
            Variant = Variant,
            Outcome = outcome,
            Score = score,
            Steps = PingsUsed,
            Summary = summary,
            Tags = tags,
            Risks = risks,
            Rewards = rewards,
        };
    }

    /// <summary>Строит модель панели эхо-карты для PS1-оверлея 640×480.</summary>
    public UniquePanelModel ToPanelModel()
    {
        UniqueMechanicInfo info = UniqueMechanicsCatalog.Get(UniqueMechanicKind.EchoLocation);
        bool enough = CavitiesFound >= RequiredFinds;
        var model = new UniquePanelModel
        {
            Kind = UniqueMechanicKind.EchoLocation,
            Visual = UniquePanelVisual.EchoGrid,
            Tone = FaunaAttracted
                ? UniquePanelTone.Bad
                : enough
                    ? UniquePanelTone.Good
                    : UniquePanelTone.Warn,
            Title = info.Title,
            Subtitle = info.Subtitle,
            GaugeFraction = UniqueFormat.Fraction(Noise / NoiseCap),
            GaugeLabel = "ШУМ / РИСК ФАУНЫ",
            Footer = "[WASD] курсор · [Enter] пинг · [Esc] выход",
            GridWidth = EchoLocationMap.Width,
            GridHeight = EchoLocationMap.Height,
            GridCells = new byte[EchoLocationMap.Width * EchoLocationMap.Height],
            GridRevealed = new bool[EchoLocationMap.Width * EchoLocationMap.Height],
        };

        for (int y = 0; y < EchoLocationMap.Height; y++)
        {
            for (int x = 0; x < EchoLocationMap.Width; x++)
            {
                int index = EchoLocationMap.Index(x, y);
                model.GridCells[index] = (byte)_map.TileAt(x, y);
                model.GridRevealed[index] = _revealed[index];
            }
        }

        model.Stats.Add(Stat("ПОЛОСТИ", UniqueFormat.Int(CavitiesFound) + " / " + UniqueFormat.Int(RequiredFinds),
            highlight: true));
        model.Stats.Add(Stat("ПИНГИ", UniqueFormat.Int(PingsUsed) + " / " + UniqueFormat.Int(MaxPings)));
        model.Stats.Add(Stat("ШУМ", UniqueFormat.Percent1(Noise / NoiseCap * 100.0)));
        model.Stats.Add(Stat("СЧЁТ", UniqueFormat.Int(BuildResult().Score), highlight: true));
        model.Stats.Add(Stat("СОСТОЯНИЕ", FaunaAttracted ? "ФАУНА" : Finished ? "ГОТОВО" : "ПОИСК",
            highlight: true));

        if (FaunaAttracted)
        {
            model.Notes.Add("РИСК: шум привлёк фауну — сессия сорвана");
        }
        else if (!enough && Finished)
        {
            model.Notes.Add("РИСК: полости не найдены за отведённые пинги");
        }

        model.Notes.Add(info.Hook);
        return model.Clamped();
    }

    private static UniquePanelStat Stat(string label, string value, bool highlight = false) => new()
    {
        Label = label,
        Value = value,
        Highlight = highlight,
    };
}
