namespace DarkSpace.Core.Simulation.Run;

/// <summary>Звания «Полётного листа» по числу выполненных контрактов.</summary>
public static class RunRank
{
    /// <summary>Возвращает звание смены по числу выполненных контрактов.</summary>
    /// <param name="completedMissions">Число выполненных контрактов (отрицательные трактуются как 0).</param>
    public static string TitleFor(int completedMissions) => completedMissions switch
    {
        <= 1 => "Пассажир до стыковки",
        <= 3 => "Курьер на испытательном сроке",
        <= 5 => "Штатный логист Прихода",
        _ => "Любимец Великого Архитектора (по документам)",
    };
}
