using System;
using System.Globalization;
using System.Text;

namespace DarkSpace.Core.Atmosphere.Storms;

/// <summary>
/// Состояние грозы для HUD/представления: профиль, текущая вспышка и последний удар с возрастом.
/// </summary>
/// <remarks>
/// Это presentation-данные: <c>SimulationSnapshot</c>, digest v9, golden и сеть не затрагиваются.
/// Урон не наносится — <see cref="LightningStrike.Danger01"/> остаётся пометкой для будущих систем.
/// </remarks>
public readonly record struct StormHudState
{
    /// <summary>Сколько секунд после удара предупреждение «ударило рядом» остаётся на экране.</summary>
    public const double NearWarningSeconds = 6.0;

    /// <summary>Создаёт состояние грозы.</summary>
    /// <param name="profile">Профиль грозы (или <see cref="StormProfile.None"/>).</param>
    /// <param name="flash01">Текущая яркость вспышки [0, 1].</param>
    /// <param name="lastStrike">Последний произошедший удар или <see langword="null"/>.</param>
    /// <param name="lastStrikeAgeSeconds">Сколько секунд прошло с последнего удара.</param>
    public StormHudState(in StormProfile profile, float flash01, LightningStrike? lastStrike, double lastStrikeAgeSeconds)
    {
        Profile = profile;
        Flash01 = float.IsFinite(flash01) ? Math.Clamp(flash01, 0.0f, 1.0f) : 0.0f;
        LastStrike = lastStrike;
        LastStrikeAgeSeconds = double.IsFinite(lastStrikeAgeSeconds) ? Math.Max(lastStrikeAgeSeconds, 0.0) : 0.0;
    }

    /// <summary>Профиль грозы на участке.</summary>
    public StormProfile Profile { get; }

    /// <summary>Текущая яркость вспышки [0, 1] (для засветки кадра/HUD).</summary>
    public float Flash01 { get; }

    /// <summary>Последний удар (или <see langword="null"/>).</summary>
    public LightningStrike? LastStrike { get; }

    /// <summary>Возраст последнего удара, секунды.</summary>
    public double LastStrikeAgeSeconds { get; }

    /// <summary>Есть ли на участке активная гроза.</summary>
    public bool HasStorm => Profile.IsActive;

    /// <summary>Есть ли разряды (активная гроза с молниями).</summary>
    public bool HasLightning => Profile.HasLightning;

    /// <summary>Удар был рядом (в радиусе опасности) и ещё «свежий» для предупреждения.</summary>
    public bool IsNearStrike
        => LastStrike is { } strike
            && strike.Danger01 > 0.0
            && LastStrikeAgeSeconds <= NearWarningSeconds;
}

/// <summary>
/// Чистые строки HUD для грозы и молний: строка погоды (тип грозы, частота ударов), предупреждение
/// «ударило рядом» с дистанцией, метка опасности. Без Godot, времени и состояния; форматирование
/// инвариантно к культуре.
/// </summary>
public static class StormHud
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    /// <summary>Строка грозы: тип, активность молний, средний интервал и доля ударов в землю.</summary>
    /// <param name="profile">Профиль грозы.</param>
    public static string StormLine(in StormProfile profile)
    {
        if (!profile.IsActive)
        {
            return string.Empty;
        }

        var builder = new StringBuilder("ГРОЗА · ");
        builder.Append(KindLabel(profile.Kind));
        builder.Append(" · молнии ").Append(Percent(profile.Lightning01));
        if (profile.HasLightning)
        {
            double interval = profile.MeanStrikeIntervalSeconds;
            builder.Append(" · удар раз в ").Append(Seconds(interval));
            builder.Append(" · к земле ").Append(Percent(profile.GroundStrikeChance01));
        }
        else
        {
            builder.Append(" · разрядов нет");
        }

        return builder.ToString();
    }

    /// <summary>Предупреждение об ударе рядом («УДАР РЯДОМ · 34 м · гром через 0.1 с»), пусто — если нет.</summary>
    /// <param name="state">Состояние грозы.</param>
    public static string NearWarning(in StormHudState state)
    {
        if (!state.IsNearStrike || state.LastStrike is not { } strike)
        {
            return string.Empty;
        }

        string distance = strike.DistanceMeters.ToString("0", Invariant);
        string danger = strike.Danger01.ToString("0.00", Invariant);
        return $"УДАР РЯДОМ · {distance} м · опасность {danger} · гром через {Seconds(strike.ThunderDelaySeconds)}";
    }

    /// <summary>Короткая метка опасности грозы для цвета строки HUD.</summary>
    /// <param name="profile">Профиль грозы.</param>
    public static string DangerLabel(in StormProfile profile) => profile switch
    {
        { Kind: StormKind.None } => "ясно",
        { HasLightning: true, DangerRadiusMeters: >= 120.0f } => "ОПАСНО · разряды у площадки",
        { HasLightning: true } => "ОПАСНО · разряды",
        _ => "шторм без разрядов",
    };

    /// <summary>Есть ли разряды, которые HUD подсвечивает как опасность (гроза с молниями).</summary>
    /// <param name="profile">Профиль грозы.</param>
    public static bool IsDangerous(in StormProfile profile) => profile.HasLightning;

    /// <summary>Русская метка типа грозы (для HUD/логов).</summary>
    /// <param name="kind">Тип грозы.</param>
    public static string KindLabel(StormKind kind) => kind switch
    {
        StormKind.Thunderstorm => "гроза",
        StormKind.MethaneStorm => "метановая гроза",
        StormKind.AcidStorm => "кислотная буря",
        StormKind.DustStorm => "пылевая буря",
        StormKind.AshStorm => "пепельная буря",
        StormKind.Blizzard => "метель",
        StormKind.HazeStorm => "дымная буря",
        _ => "ясно",
    };

    private static string Percent(float value)
        => $"{(int)Math.Round(Math.Clamp(float.IsFinite(value) ? value : 0.0f, 0.0f, 1.0f) * 100.0f)}%";

    private static string Seconds(double seconds)
    {
        double value = double.IsFinite(seconds) ? Math.Max(seconds, 0.0) : 0.0;
        return value < 10.0
            ? value.ToString("0.0", Invariant) + " с"
            : value.ToString("0", Invariant) + " с";
    }
}