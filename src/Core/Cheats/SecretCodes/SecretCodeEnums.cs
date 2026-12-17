namespace DarkSpace.Core.Cheats.SecretCodes;

/// <summary>Способ ввода секретного кода.</summary>
public enum SecretCodeKind
{
    /// <summary>Неизвестный/некорректный тип (например, повреждённая запись аудита).</summary>
    Unknown = 0,

    /// <summary>Последовательность направлений и кнопок (Konami-подобная).</summary>
    Sequence = 1,

    /// <summary>Напечатанное слово из латинских букв (MISSINGNO-подобное).</summary>
    TypedWord = 2,

    /// <summary>Удержание одной кнопки заданное время.</summary>
    Hold = 3,

    /// <summary>Одновременное нажатие нескольких кнопок в пределах окна.</summary>
    Combo = 4,
}

/// <summary>
/// Тип эффекта секретного кода. Эффекты — это декларативные контракты/интенты:
/// ядро не мутирует мир, а возвращает описание того, что слой мира/UI может применить.
/// </summary>
public enum SecretEffectKind
{
    /// <summary>Эффекта нет (например, запись отклонена).</summary>
    None = 0,

    /// <summary>Косметика (ключ каталога косметики — контракт для слоя внешности).</summary>
    Cosmetic = 1,

    /// <summary>Флаг песочницы (контракт для системы песочницы; не включает её сам).</summary>
    SandboxFlag = 2,

    /// <summary>Тема интерфейса (контракт для UI-слоя).</summary>
    UiTheme = 3,

    /// <summary>Секретное сообщение/шутка (текст для показа).</summary>
    SecretMessage = 4,

    /// <summary>Спавн игрушки в песочнице/хабе (контракт для слоя мира).</summary>
    SpawnToy = 5,

    /// <summary>Переключатель отладочного оверлея (вкл/выкл хранится в состоянии).</summary>
    DebugOverlayToggle = 6,
}

/// <summary>Причина, по которой ввод кода не был принят.</summary>
public enum SecretCodeDenialReason
{
    /// <summary>Отказа нет: код принят.</summary>
    None = 0,

    /// <summary>Секретные коды запрещены вне одиночной игры (включая хоста мультиплеера).</summary>
    MultiplayerNotAllowed = 1,

    /// <summary>Секретные коды отключены настройкой/политикой.</summary>
    DisabledBySettings = 2,

    /// <summary>Ввод сейчас заблокирован (открыт чат/диалог/загрузка).</summary>
    InputBlocked = 3,

    /// <summary>Код недавно срабатывал и ещё на перезарядке.</summary>
    OnCooldown = 4,

    /// <summary>Некорректный ввод (неизвестный токен/время/состояние).</summary>
    InvalidInput = 5,

    /// <summary>Код не найден в каталоге.</summary>
    UnknownCode = 6,
}
