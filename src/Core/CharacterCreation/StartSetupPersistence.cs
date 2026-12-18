using System.Collections.Generic;
using DarkSpace.Core.Utils.Logging;

namespace DarkSpace.Core.CharacterCreation;

/// <summary>
/// Сохранение и восстановление режима старта (дефолт/креатив-песочница) в блоке
/// <c>SaveGame.StartSetup</c>.
/// </summary>
/// <remarks>
/// <para>
/// Блок — это JSON <see cref="CharacterCreationJson"/> с нормализованными <see cref="NewGameSetup"/>.
/// Так «Продолжить» получает не только флаг креатива, но и профессию/ник, из которых
/// <see cref="CharacterCreationService.BuildStartPlan"/> детерминированно пересобирает
/// <see cref="NewGameStartPlan"/>: права песочницы, изоляцию прогресса и префикс песочных сейвов.
/// </para>
/// <para>
/// Старые сохранения без блока (и повреждённый/будущий JSON) дают <see langword="null"/> —
/// безопасный дефолт «обычная игра без песочницы». Исключений наружу методы не бросают:
/// сейв важнее режима, поэтому поломанный блок не мешает загрузить мир.
/// </para>
/// </remarks>
public static class StartSetupPersistence
{
    private const string LogCategory = "StartSetup";

    /// <summary>
    /// Сериализует настройки старта для записи в сейв.
    /// </summary>
    /// <param name="plan">План старта активной сессии или <see langword="null"/>.</param>
    /// <returns>JSON блока старта или <see langword="null"/>, если план не задан.</returns>
    public static string? Capture(NewGameStartPlan? plan)
        => plan is null ? null : CharacterCreationJson.ToJson(plan.Setup);

    /// <summary>
    /// Проверяет, относится ли сохранённый блок старта к креативу/песочнице.
    /// </summary>
    /// <param name="json">JSON блока <c>SaveGame.StartSetup</c> (может быть <see langword="null"/>).</param>
    /// <returns><see langword="true"/> только для корректного блока с включённой песочницей.</returns>
    public static bool IsSandbox(string? json)
        => CharacterCreationJson.TryFromJson(json, out NewGameSetup? setup)
            && setup is { IsSandbox: true };

    /// <summary>
    /// Разбирает настройки старта из сейва.
    /// </summary>
    /// <param name="json">JSON блока <c>SaveGame.StartSetup</c> (может быть <see langword="null"/>).</param>
    /// <returns>Нормализованные настройки или <see langword="null"/> для старого/битого блока.</returns>
    public static NewGameSetup? RestoreSetup(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            // Старый сейв без блока: режим обычный, песочница выключена.
            return null;
        }

        if (!CharacterCreationJson.TryFromJson(json, out NewGameSetup? setup) || setup is null)
        {
            Log.Warning(
                LogCategory,
                "Блок старта в сохранении повреждён или новее поддерживаемого; режим обычный, песочница выключена.");
            return null;
        }

        return setup;
    }

    /// <summary>
    /// Восстанавливает план старта из сейва для «Продолжить».
    /// </summary>
    /// <param name="json">JSON блока <c>SaveGame.StartSetup</c> (может быть <see langword="null"/>).</param>
    /// <param name="worldSeed">Мировой сид загружаемого мира (для детерминированной песочницы).</param>
    /// <returns>Согласованный план старта или <see langword="null"/> — обычная игра без песочницы.</returns>
    public static NewGameStartPlan? RestorePlan(string? json, ulong worldSeed)
    {
        NewGameSetup? setup = RestoreSetup(json);
        if (setup is null)
        {
            return null;
        }

        NewGameStartPlan plan = CharacterCreationService.BuildStartPlan(setup, worldSeed);
        IReadOnlyList<string> issues = CharacterCreationService.ValidateStartPlan(plan);
        if (issues.Count > 0)
        {
            // Несогласованный план не применяем: лучше обычный режим, чем «полукреатив» с дырами в правах.
            Log.Warning(
                LogCategory,
                $"План старта из сохранения не согласован ({issues.Count} проблем); режим обычный, песочница выключена.");
            return null;
        }

        return plan;
    }
}