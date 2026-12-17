using System;
using System.Collections.Generic;
using System.Globalization;

namespace DarkSpace.Core.Cheats.SecretCodes;

/// <summary>
/// Контроллер секретных кодов: связывает детектор ввода, каталог, состояние, правила допуска
/// и журнал аудита. Эффекты возвращаются как <see cref="SecretEffectIntent"/> и не мутируют мир.
/// </summary>
/// <remarks>
/// <para>
/// Поток обработки: <see cref="Press"/>/<see cref="FeedText"/>/<see cref="Update"/> передают
/// ввод в <see cref="SecretCodeDetector"/>; при совпадении контроллер проверяет перезарядку и
/// правила <see cref="SecretCodeEligibility"/> (одиночная игра, разрешения, блокировка ввода),
/// записывает попытку в <see cref="Audit"/> и либо отклоняет её, либо обновляет <see cref="State"/>
/// и возвращает намерение эффекта. Никаких обращений к движку, сети, часам или ГПСЧ.
/// </para>
/// <para>
/// Состояние после каждого принятого кода нормализуется, поэтому JSON и списки всегда
/// каноничны и воспроизводимы при одинаковой последовательности ввода и времени.
/// </para>
/// </remarks>
public sealed class SecretCodeController
{
    private const string FirstTag = "first";
    private const string RepeatTag = "repeat";
    private const string ToggleOnTag = "toggle=on";
    private const string ToggleOffTag = "toggle=off";

    /// <summary>Создаёт контроллер для каталога, состояния и настроек детектора.</summary>
    /// <param name="catalog">Каталог кодов; по умолчанию <see cref="SecretCodeCatalog.Default"/>.</param>
    /// <param name="state">Состояние (например, загруженное из сейва); по умолчанию новое.</param>
    /// <param name="options">Настройки детектора; по умолчанию <see cref="SecretCodeDetectorOptions.Default"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если настройки детектора некорректны.</exception>
    public SecretCodeController(
        SecretCodeCatalog? catalog = null,
        SecretCodesState? state = null,
        SecretCodeDetectorOptions? options = null)
    {
        Catalog = catalog ?? SecretCodeCatalog.Default;
        State = state ?? new SecretCodesState();
        State.Normalize(Catalog);
        Detector = new SecretCodeDetector(Catalog, options);
    }

    /// <summary>Каталог кодов.</summary>
    public SecretCodeCatalog Catalog { get; }

    /// <summary>Состояние найденных кодов и эффектов.</summary>
    public SecretCodesState State { get; }

    /// <summary>Детектор ввода.</summary>
    public SecretCodeDetector Detector { get; }

    /// <summary>Журнал аудита попыток (часть <see cref="State"/>).</summary>
    public SecretCodeAuditLog Audit => State.Audit;

    /// <summary>Обрабатывает одиночное нажатие/символ и при совпадении разрешает или отклоняет код.</summary>
    /// <param name="token">Устройство-независимый токен.</param>
    /// <param name="gameSeconds">Игровое время, с.</param>
    /// <param name="context">Контекст допуска (не <see langword="null"/>).</param>
    /// <returns>Результат попытки либо <see langword="null"/>, если код не совпал.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="context"/> равен <see langword="null"/>.</exception>
    public SecretCodeRedemption? Press(SecretInputToken token, double gameSeconds, SecretCodeContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        SecretCodeDetection? detection = Detector.Press(token, gameSeconds);
        return detection is null ? null : Resolve(detection, context);
    }

    /// <summary>
    /// Обрабатывает текст как последовательность буквенных нажатий (регистр не важен,
    /// не-буквы игнорируются).
    /// </summary>
    /// <param name="text">Введённый текст (может быть <see langword="null"/> или пустым).</param>
    /// <param name="gameSeconds">Игровое время, с.</param>
    /// <param name="context">Контекст допуска (не <see langword="null"/>).</param>
    /// <returns>Все сработавшие/отклонённые попытки в порядке ввода букв.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="context"/> равен <see langword="null"/>.</exception>
    public IReadOnlyList<SecretCodeRedemption> FeedText(string? text, double gameSeconds, SecretCodeContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (string.IsNullOrEmpty(text) || !SecretCodesJson.IsValidSeconds(gameSeconds))
        {
            return Array.Empty<SecretCodeRedemption>();
        }

        List<SecretCodeRedemption>? results = null;
        for (int i = 0; i < text.Length; i++)
        {
            SecretInputToken token = SecretInputTokens.ForLetter(text[i]);
            if (token == SecretInputToken.None)
            {
                continue;
            }

            SecretCodeRedemption? redemption = Press(token, gameSeconds, context);
            if (redemption is not null)
            {
                results ??= new List<SecretCodeRedemption>();
                results.Add(redemption);
            }
        }

        return results ?? (IReadOnlyList<SecretCodeRedemption>)Array.Empty<SecretCodeRedemption>();
    }

    /// <summary>Передаёт отпускание кнопки/направления в детектор (нужно для Hold и Combo).</summary>
    /// <param name="token">Токен кнопки/направления.</param>
    /// <param name="gameSeconds">Игровое время, с.</param>
    public void Release(SecretInputToken token, double gameSeconds)
        => Detector.Release(token, gameSeconds);

    /// <summary>
    /// Продвигает игровое время и обрабатывает срабатывания удержаний.
    /// </summary>
    /// <param name="gameSeconds">Игровое время, с.</param>
    /// <param name="context">Контекст допуска (не <see langword="null"/>).</param>
    /// <returns>Попытки для сработавших удержаний (в порядке каталога).</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="context"/> равен <see langword="null"/>.</exception>
    public IReadOnlyList<SecretCodeRedemption> Update(double gameSeconds, SecretCodeContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        IReadOnlyList<SecretCodeDetection> detections = Detector.Update(gameSeconds);
        if (detections.Count == 0)
        {
            return Array.Empty<SecretCodeRedemption>();
        }

        var results = new List<SecretCodeRedemption>(detections.Count);
        for (int i = 0; i < detections.Count; i++)
        {
            results.Add(Resolve(detections[i], context));
        }

        return results;
    }

    /// <summary>Сбрасывает runtime-состояние детектора (не найденные коды и не аудит).</summary>
    public void Reset() => Detector.Reset();

    /// <summary>Восстанавливает перезарядки из состояния на указанное игровое время.</summary>
    /// <param name="gameSeconds">Текущее игровое время, с.</param>
    public void RestoreCooldowns(double gameSeconds) => Detector.RestoreCooldowns(State, gameSeconds);

    private SecretCodeRedemption Resolve(SecretCodeDetection detection, SecretCodeContext context)
    {
        SecretCodeDefinition code = detection.Code;
        double time = detection.GameSeconds;

        if (detection.SuppressedByCooldown)
        {
            return Reject(code, time, context, SecretCodeDenialReason.OnCooldown, "cooldown");
        }

        SecretCodeDenialReason denial = SecretCodeEligibility.Evaluate(context);
        if (denial != SecretCodeDenialReason.None)
        {
            return Reject(code, time, context, denial, "denied");
        }

        SecretEffectDefinition effect = code.Effect;
        bool first = !State.IsDiscovered(code.Id, Catalog);
        bool toggleOn = effect.IsToggle && !State.IsEffectActive(effect.Key);
        SecretCodeStateUpdate update = State.ApplyRedemption(code, time, context.WorldSeed, toggleOn);
        State.Normalize(Catalog);

        Audit.Record(new SecretCodeAuditDraft(
            time,
            code.Id,
            code.Kind,
            true,
            SecretCodeDenialReason.None,
            effect.Kind,
            effect.Key,
            BuildDetail(update.FirstDiscovery, effect, update.ToggleEnabled),
            context.WorldSeed,
            context.ActorId));

        var intent = new SecretEffectIntent(
            effect.Kind,
            effect.Key,
            effect.Summary,
            effect.IsToggle,
            update.ToggleEnabled,
            effect.DisablesAchievements,
            code.Id,
            update.FirstDiscovery);

        return new SecretCodeRedemption(
            code.Id,
            code.Kind,
            time,
            true,
            SecretCodeDenialReason.None,
            update.FirstDiscovery,
            intent);
    }

    private SecretCodeRedemption Reject(
        SecretCodeDefinition code,
        double time,
        SecretCodeContext context,
        SecretCodeDenialReason reason,
        string tag)
    {
        string detail = string.Create(
            CultureInfo.InvariantCulture,
            $"denied={reason};tag={tag};first=false;toggle=none");
        Audit.Record(new SecretCodeAuditDraft(
            time,
            code.Id,
            code.Kind,
            false,
            reason,
            code.Effect.Kind,
            code.Effect.Key,
            detail,
            context.WorldSeed,
            context.ActorId));

        return new SecretCodeRedemption(code.Id, code.Kind, time, false, reason, false, null);
    }

    private static string BuildDetail(bool firstDiscovery, SecretEffectDefinition effect, bool toggleEnabled)
    {
        string firstTag = firstDiscovery ? FirstTag : RepeatTag;
        string toggleTag = effect.IsToggle
            ? (toggleEnabled ? ToggleOnTag : ToggleOffTag)
            : ToggleOnTag;
        return string.Create(
            CultureInfo.InvariantCulture,
            $"result=ok;{firstTag};{toggleTag};effect={effect.Key}");
    }
}
