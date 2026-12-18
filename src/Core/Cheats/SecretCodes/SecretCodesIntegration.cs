using System;

namespace DarkSpace.Core.Cheats.SecretCodes;

/// <summary>
/// Куда внешний слой (полёт/хаб/UI) должен применить разрешённый эффект секретного кода.
/// </summary>
/// <remarks>
/// Целевые системы живут вне ядра секретных кодов: косметика — в профиле пилота, тема — в
/// представлении, отладочный оверлей — в диагностике, флаг песочницы и игрушка — контракты для
/// слоя мира. Ядро только классифицирует намерение, ничего не мутируя.
/// </remarks>
public enum SecretEffectTarget
{
    /// <summary>Эффекта нет (неизвестный тип или отклонённый ввод).</summary>
    None = 0,

    /// <summary>Косметика: ключ каталога секретных предметов внешности.</summary>
    Cosmetic = 1,

    /// <summary>Тема интерфейса: ключ <c>theme_*</c>.</summary>
    Theme = 2,

    /// <summary>Переключатель отладочного оверлея.</summary>
    DebugOverlay = 3,

    /// <summary>Флаг песочницы: ключ <c>sandbox.*</c>.</summary>
    SandboxFlag = 4,

    /// <summary>Секретное сообщение/шутка для показа игроку.</summary>
    Message = 5,

    /// <summary>Спавн игрушки в песочнице/хабе: ключ <c>toy_*</c>.</summary>
    Toy = 6,
}

/// <summary>
/// Проверенное и нормализованное указание применить эффект секретного кода во внешнем слое.
/// </summary>
/// <param name="Target">Целевая система (не <see cref="SecretEffectTarget.None"/> у разрешённых).</param>
/// <param name="Key">Стабильный ключ-контракт эффекта (обрезан по краям).</param>
/// <param name="Text">Текст для тоста/сообщения (обычно описание эффекта).</param>
/// <param name="Toggle">Переключаемый ли эффект (вкл/выкл по повторному вводу).</param>
/// <param name="Enabled">Новое состояние переключателя; <see langword="false"/> при отказе.</param>
/// <param name="DisablesAchievements">Помечает ли эффект прогресс/достижения как затронутые читом.</param>
/// <param name="CodeId">Идентификатор кода, породившего намерение.</param>
/// <param name="Reason">Причина отказа (<see cref="SecretCodeDenialReason.None"/> при допуске).</param>
public sealed record SecretEffectCommand(
    SecretEffectTarget Target,
    string Key,
    string Text,
    bool Toggle,
    bool Enabled,
    bool DisablesAchievements,
    string CodeId,
    SecretCodeDenialReason Reason)
{
    /// <summary>Разрешён ли эффект к применению: причина отказа отсутствует, цель известна.</summary>
    public bool IsAllowed => Reason == SecretCodeDenialReason.None && Target != SecretEffectTarget.None;
}

/// <summary>
/// Маршрутизация намерений <see cref="SecretEffectIntent"/> в команды внешнего слоя.
/// </summary>
/// <remarks>
/// <para>
/// Ядро секретных кодов возвращает намерение, но не решает, как его применить. Маршрутизатор
/// повторно проверяет контекст (<see cref="SecretCodeEligibility"/>), нормализует ключ и
/// проверяет префикс контракта, чтобы слой представления не получал мусорные ключи и не
/// применял эффекты в мультиплеере/при заблокированном вводе.
/// </para>
/// <para>
/// Функция чистая и детерминированная: без времени, ГПСЧ, культуры и обращений к движку.
/// </para>
/// </remarks>
public static class SecretEffectRouting
{
    /// <summary>Префикс ключей косметики (совпадает с каталогом секретных предметов).</summary>
    public const string CosmeticPrefix = "secret_";

    /// <summary>Префикс ключей темы интерфейса.</summary>
    public const string ThemePrefix = "theme_";

    /// <summary>Префикс ключей флагов песочницы.</summary>
    public const string SandboxPrefix = "sandbox.";

    /// <summary>Префикс ключей секретных сообщений.</summary>
    public const string MessagePrefix = "msg_";

    /// <summary>Префикс ключей игрушек.</summary>
    public const string ToyPrefix = "toy_";

    /// <summary>
    /// Строит команду применения эффекта или отказа, проверяя контекст и контракт ключа.
    /// </summary>
    /// <param name="intent">Намерение эффекта (может быть <see langword="null"/>).</param>
    /// <param name="context">Контекст допуска (может быть <see langword="null"/> — тогда отказ).</param>
    /// <returns>Команда внешнему слою; <see cref="SecretEffectCommand.IsAllowed"/> = false при отказе.</returns>
    public static SecretEffectCommand Route(SecretEffectIntent? intent, SecretCodeContext? context)
    {
        if (intent is null)
        {
            return Reject(SecretEffectTarget.None, string.Empty, string.Empty, false, false, SecretCodeDenialReason.InvalidInput);
        }

        SecretEffectTarget target = TargetFor(intent.Kind);
        string key = Normalize(intent.Key);
        string text = string.IsNullOrWhiteSpace(intent.Summary) ? key : intent.Summary.Trim();
        string codeId = intent.CodeId ?? string.Empty;

        if (target == SecretEffectTarget.None || key.Length == 0 || !HasContractPrefix(target, key))
        {
            return Reject(target, key, text, intent.IsToggle, intent.DisablesAchievements, SecretCodeDenialReason.InvalidInput);
        }

        SecretCodeDenialReason denial = SecretCodeEligibility.Evaluate(context);
        if (denial != SecretCodeDenialReason.None)
        {
            return new SecretEffectCommand(
                target,
                key,
                text,
                intent.IsToggle,
                false,
                intent.DisablesAchievements,
                codeId,
                denial);
        }

        bool enabled = !intent.IsToggle || intent.ToggleEnabled;
        return new SecretEffectCommand(
            target,
            key,
            text,
            intent.IsToggle,
            enabled,
            intent.DisablesAchievements,
            codeId,
            SecretCodeDenialReason.None);
    }

    /// <summary>Переводит тип эффекта ядра в целевую систему внешнего слоя.</summary>
    /// <param name="kind">Тип эффекта.</param>
    /// <returns>Цель применения либо <see cref="SecretEffectTarget.None"/>.</returns>
    public static SecretEffectTarget TargetFor(SecretEffectKind kind) => kind switch
    {
        SecretEffectKind.Cosmetic => SecretEffectTarget.Cosmetic,
        SecretEffectKind.UiTheme => SecretEffectTarget.Theme,
        SecretEffectKind.DebugOverlayToggle => SecretEffectTarget.DebugOverlay,
        SecretEffectKind.SandboxFlag => SecretEffectTarget.SandboxFlag,
        SecretEffectKind.SecretMessage => SecretEffectTarget.Message,
        SecretEffectKind.SpawnToy => SecretEffectTarget.Toy,
        _ => SecretEffectTarget.None,
    };

    /// <summary>
    /// Проверяет, что ключ соответствует контракту цели (например, косметика начинается с
    /// <c>secret_</c>, тема — с <c>theme_</c>, флаг песочницы — с <c>sandbox.</c>).
    /// </summary>
    /// <param name="target">Цель применения.</param>
    /// <param name="key">Ключ-контракт (может быть пустым).</param>
    /// <returns><see langword="true"/>, если ключ допустим для цели.</returns>
    public static bool HasContractPrefix(SecretEffectTarget target, string? key)
    {
        string value = Normalize(key);
        if (value.Length == 0)
        {
            return false;
        }

        return target switch
        {
            SecretEffectTarget.Cosmetic => value.StartsWith(CosmeticPrefix, StringComparison.Ordinal),
            SecretEffectTarget.Theme => value.StartsWith(ThemePrefix, StringComparison.Ordinal),
            SecretEffectTarget.SandboxFlag => value.StartsWith(SandboxPrefix, StringComparison.Ordinal),
            SecretEffectTarget.Message => value.StartsWith(MessagePrefix, StringComparison.Ordinal),
            SecretEffectTarget.Toy => value.StartsWith(ToyPrefix, StringComparison.Ordinal),
            SecretEffectTarget.DebugOverlay => true,
            _ => false,
        };
    }

    /// <summary>Обрезает ключ по краям; <see langword="null"/> превращается в пустую строку.</summary>
    /// <param name="value">Исходное значение.</param>
    /// <returns>Нормализованный ключ.</returns>
    public static string Normalize(string? value) => value is null ? string.Empty : value.Trim();

    private static SecretEffectCommand Reject(
        SecretEffectTarget target,
        string key,
        string text,
        bool toggle,
        bool disablesAchievements,
        SecretCodeDenialReason reason)
        => new(target, key, text, toggle, false, disablesAchievements, string.Empty, reason);
}

/// <summary>Тема акцента оверлея секретных кодов, включаемая кодом-эффектом.</summary>
public enum SecretCodeTheme
{
    /// <summary>Штатный зелёный терминал Dark Space.</summary>
    Default = 0,

    /// <summary>Ретро-тема «Аркадный CRT».</summary>
    ArcadeCrt = 1,

    /// <summary>Тема «Янтарный терминал».</summary>
    AmberTerminal = 2,
}

/// <summary>
/// Каталог тем секретных кодов: ключ-контракт, название и цвет акцента.
/// </summary>
/// <remarks>
/// Темы — чистая презентация: они не меняют симуляцию, сохранения и сеть. Акцент отдаётся
/// байтами RGB, чтобы ядро оставалось без типов движка; UI-слой переводит его в цвет.
/// Неизвестный ключ детерминированно сводится к <see cref="SecretCodeTheme.Default"/>.
/// </remarks>
public static class SecretCodeThemes
{
    /// <summary>Ключ штатной темы.</summary>
    public const string DefaultKey = "theme_default";

    /// <summary>Ключ темы «Аркадный CRT».</summary>
    public const string ArcadeCrtKey = "theme_arcade_crt";

    /// <summary>Ключ темы «Янтарный терминал».</summary>
    public const string AmberTerminalKey = "theme_amber_terminal";

    /// <summary>Переводит ключ-контракт в тему (неизвестный/пустой ключ — штатная тема).</summary>
    /// <param name="key">Ключ темы (может быть <see langword="null"/>).</param>
    /// <returns>Тема акцента.</returns>
    public static SecretCodeTheme FromKey(string? key)
    {
        string value = SecretEffectRouting.Normalize(key);
        if (string.Equals(value, ArcadeCrtKey, StringComparison.Ordinal))
        {
            return SecretCodeTheme.ArcadeCrt;
        }

        if (string.Equals(value, AmberTerminalKey, StringComparison.Ordinal))
        {
            return SecretCodeTheme.AmberTerminal;
        }

        return SecretCodeTheme.Default;
    }

    /// <summary>Возвращает канонический ключ темы.</summary>
    /// <param name="theme">Тема акцента.</param>
    /// <returns>Ключ-контракт.</returns>
    public static string KeyOf(SecretCodeTheme theme) => theme switch
    {
        SecretCodeTheme.ArcadeCrt => ArcadeCrtKey,
        SecretCodeTheme.AmberTerminal => AmberTerminalKey,
        _ => DefaultKey,
    };

    /// <summary>Название темы для тоста/панели.</summary>
    /// <param name="theme">Тема акцента.</param>
    /// <returns>Человекочитаемое название.</returns>
    public static string Title(SecretCodeTheme theme) => theme switch
    {
        SecretCodeTheme.ArcadeCrt => "«Аркадный CRT»",
        SecretCodeTheme.AmberTerminal => "«Янтарный терминал»",
        _ => "штатный терминал",
    };

    /// <summary>Цвет акцента темы в байтах RGB.</summary>
    /// <param name="theme">Тема акцента.</param>
    /// <returns>Кортеж <c>(R, G, B)</c>.</returns>
    public static (byte R, byte G, byte B) Accent(SecretCodeTheme theme) => theme switch
    {
        SecretCodeTheme.ArcadeCrt => (0x3A, 0xC1, 0xFF),
        SecretCodeTheme.AmberTerminal => (0xFF, 0xB0, 0x2E),
        _ => (0x7D, 0xFC, 0x00),
    };
}

/// <summary>
/// Политика открытия/закрытия оверлея секретных кодов по <c>F9</c>.
/// </summary>
/// <remarks>
/// Оверлей не должен отбирать клавишу у чата/диалога/паузы: открыть его можно только при
/// свободном вводе, а закрыть — всегда (даже если ввод заблокировали уже при открытом оверлее).
/// Правило чистое, чтобы проверяться тестами без движка.
/// </remarks>
public static class SecretCodeOverlayInput
{
    /// <summary>
    /// Разрешено ли переключение оверлея: открытие требует свободного ввода, закрытие — всегда.
    /// </summary>
    /// <param name="isOpen">Открыт ли оверлей сейчас.</param>
    /// <param name="inputBlocked">Заблокирован ли ввод (чат, диалог, пауза, загрузка).</param>
    /// <returns><see langword="true"/>, если клавишу можно обработать переключением.</returns>
    public static bool AllowsToggle(bool isOpen, bool inputBlocked) => isOpen || !inputBlocked;

    /// <summary>Разрешён ли ввод кодов при открытом оверлее (для подсказок и гейтов).</summary>
    /// <param name="isOpen">Открыт ли оверлей сейчас.</param>
    /// <param name="inputBlocked">Заблокирован ли ввод.</param>
    /// <returns><see langword="true"/>, если оверлей открыт и ввод свободен.</returns>
    public static bool AllowsCodeEntry(bool isOpen, bool inputBlocked) => isOpen && !inputBlocked;
}