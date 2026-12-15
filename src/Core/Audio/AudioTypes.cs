namespace DarkSpace.Core.Audio;

/// <summary>Логические группы громкости, которыми управляет пользователь в настройках.</summary>
public enum AudioGroup
{
    /// <summary>Общая громкость (шина Master).</summary>
    Master,

    /// <summary>Музыка и эмбиент меню (шина Menu).</summary>
    Music,

    /// <summary>Эмбиент космоса, биомов и фауны (шины Space/Biome/Fauna).</summary>
    Ambience,

    /// <summary>Игровые эффекты и портал (шины Portal/Flight/Combat).</summary>
    Effects,

    /// <summary>Интерфейс (шина UI; никогда не дакается).</summary>
    Ui,
}

/// <summary>Шины микшера, создаваемые <c>AudioDirector</c> программно.</summary>
public enum AudioBusId
{
    /// <summary>Мастер-шина (индекс 0, с HardLimiter).</summary>
    Master,

    /// <summary>Эмбиент и музыка меню.</summary>
    Menu,

    /// <summary>Все UI-звуки.</summary>
    Ui,

    /// <summary>Стемы портального перехода.</summary>
    Portal,

    /// <summary>Кабина, двигатель, суперкруиз.</summary>
    Flight,

    /// <summary>Космос-эмбиент и плазменные события.</summary>
    Space,

    /// <summary>Биомы и посадка.</summary>
    Biome,

    /// <summary>Фауна.</summary>
    Fauna,

    /// <summary>Бой.</summary>
    Combat,
}

/// <summary>Короткие UI-звуки (шина UI).</summary>
public enum UiCue
{
    /// <summary>Наведение/фокус на пункте.</summary>
    Hover,

    /// <summary>Нажатие кнопки.</summary>
    Click,

    /// <summary>Подтверждение действия.</summary>
    Confirm,

    /// <summary>Назад/отмена.</summary>
    Back,

    /// <summary>Действие отклонено (малая секунда).</summary>
    Denied,

    /// <summary>Критическая ошибка/запрет.</summary>
    Error,

    /// <summary>Тик терминала/печатающей машинки.</summary>
    Type,

    /// <summary>Открытие панели.</summary>
    PanelOpen,

    /// <summary>Закрытие панели.</summary>
    PanelClose,

    /// <summary>Переключатель включён.</summary>
    ToggleOn,

    /// <summary>Переключатель выключен.</summary>
    ToggleOff,

    /// <summary>Тик ползунка/значения.</summary>
    Slider,

    /// <summary>FM-колокол выбора тела на карте.</summary>
    MapPing,

    /// <summary>Захват цели (два бипа).</summary>
    TargetLock,

    /// <summary>Низкий уровень топлива (две нисходящие ноты).</summary>
    FuelWarning,

    /// <summary>Новый контакт в радиусе сканера.</summary>
    ScannerContact,

    /// <summary>Механический захват и подтверждение стыковки.</summary>
    DockingComplete,
}

/// <summary>Тембр процедурного «голосового» блипа NPC в диалоге (шина UI).</summary>
public enum VoiceBlipKind
{
    /// <summary>Человек — мягкий треугольный тон.</summary>
    Human = 0,

    /// <summary>Киборг — квадратный биткраш-тон.</summary>
    Cyborg = 1,

    /// <summary>Рептилоид — шипящий полосовой шум.</summary>
    Reptilian = 2,

    /// <summary>Насекомоид — двойной высокий щелчок-чириканье.</summary>
    Insectoid = 3,

    /// <summary>Энергетическая сущность — синус с вибрато.</summary>
    EnergyBeing = 4,
}

/// <summary>Одноразовые SFX (шина SFX/Space в зависимости от кью).</summary>
public enum SfxCue
{
    /// <summary>Плазменный вистлер (нисходящий дисперсионный тон).</summary>
    PlasmaWhistler,

    /// <summary>Хоровой всплеск из восходящих чирпов.</summary>
    PlasmaChorus,

    /// <summary>Радио-треск (пуассоновские импульсы).</summary>
    PlasmaCrackle,
}

/// <summary>Логическое состояние звуковой картины.</summary>
public enum AudioState
{
    /// <summary>Тишина/нет состояния.</summary>
    None,

    /// <summary>Главное меню.</summary>
    Menu,

    /// <summary>Полёт в системе (космос).</summary>
    Flight,

    /// <summary>Поверхность планеты.</summary>
    Planet,

    /// <summary>Под водой.</summary>
    Underwater,

    /// <summary>Станция/док.</summary>
    Docked,
}
