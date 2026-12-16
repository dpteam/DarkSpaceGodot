using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Data.Save;

/// <summary>Почему сохраняться сейчас нельзя.</summary>
public enum SaveBlockReason
{
    /// <summary>Сохраняться можно.</summary>
    None,

    /// <summary>Смена не активна — сохранять нечего (идёт «Полётный лист» или смена закрыта).</summary>
    RunClosed,

    /// <summary>Идёт посадка или взлёт: мир меняется слишком быстро.</summary>
    LandingManeuver,

    /// <summary>Бой (сейчас в игре боя нет, причина оставлена для будущих систем).</summary>
    Combat,

    /// <summary>Погоня/розыск: сохраняться нельзя до отрыва.</summary>
    Pursuit,

    /// <summary>Пилот на поверхности в опасности: мало здоровья, кислорода или большая доза.</summary>
    ExpeditionDanger,

    /// <summary>Критическое состояние корабля или пилота (грань смерти).</summary>
    CriticalHealth,

    /// <summary>Клиент сетевой игры не сохраняет мир: этим владеет хост/сервер.</summary>
    NetworkClient,

    /// <summary>
    /// Хост сетевой игры: мир принадлежит серверной симуляции, локальная запись мира ещё
    /// не подключена (серверные сохранения — следующая волна).
    /// </summary>
    ServerOwnedWorld,
}

/// <summary>
/// Ситуация, в которой игрок просит сохранение. Чистый снимок флагов: ядро не знает,
/// откуда они взялись (снимок мира, сеть, UI).
/// </summary>
/// <param name="RunActive">Смена активна.</param>
/// <param name="LandingManeuver">Идёт посадка или взлёт.</param>
/// <param name="InCombat">Идёт бой.</param>
/// <param name="UnderPursuit">Идёт погоня/розыск.</param>
/// <param name="ExpeditionOutside">Пилот снаружи корабля на поверхности.</param>
/// <param name="Health">Здоровье пилота (0..100).</param>
/// <param name="OxygenSeconds">Остаток кислорода скафандра, секунды.</param>
/// <param name="RadiationDose">Доза радиации (0..100).</param>
/// <param name="ShipDestroyed">Корабль уничтожен.</param>
/// <param name="NetworkClient">Это клиент сетевой комнаты (мир принадлежит хосту).</param>
/// <param name="NetworkHost">Это хост сетевой комнаты (мир живёт в серверной симуляции).</param>
public readonly record struct SaveSituation(
    bool RunActive,
    bool LandingManeuver,
    bool InCombat,
    bool UnderPursuit,
    bool ExpeditionOutside,
    double Health,
    double OxygenSeconds,
    double RadiationDose,
    bool ShipDestroyed,
    bool NetworkClient,
    bool NetworkHost = false)
{
    /// <summary>Мирная одиночная ситуация без активной смены (например, проверка из тестов).</summary>
    public static SaveSituation Peaceful => new(
        RunActive: true,
        LandingManeuver: false,
        InCombat: false,
        UnderPursuit: false,
        ExpeditionOutside: false,
        Health: 100.0,
        OxygenSeconds: 600.0,
        RadiationDose: 0.0,
        ShipDestroyed: false,
        NetworkClient: false);
}

/// <summary>Решение политики сохранений: можно ли писать и что сказать игроку при отказе.</summary>
/// <param name="Allowed">Запись разрешена.</param>
/// <param name="Reason">Причина отказа (<see cref="SaveBlockReason.None"/> при разрешении).</param>
/// <param name="Message">Готовая фраза для HUD/панели (пустая при разрешении).</param>
public readonly record struct SaveDecision(bool Allowed, SaveBlockReason Reason, string Message)
{
    /// <summary>Разрешение без пояснений.</summary>
    public static SaveDecision Allow => new(true, SaveBlockReason.None, string.Empty);

    /// <summary>Отказ с причиной и фразой.</summary>
    /// <param name="reason">Причина.</param>
    /// <param name="message">Фраза для игрока.</param>
    public static SaveDecision Deny(SaveBlockReason reason, string message) => new(false, reason, message);

    /// <summary>Короткая причина для строки панели (пустая при разрешении).</summary>
    public string ShortReason => Reason switch
    {
        SaveBlockReason.None => string.Empty,
        SaveBlockReason.RunClosed => "смена закрыта",
        SaveBlockReason.LandingManeuver => "посадка/взлёт",
        SaveBlockReason.Combat => "бой",
        SaveBlockReason.Pursuit => "погоня",
        SaveBlockReason.ExpeditionDanger => "опасность на поверхности",
        SaveBlockReason.CriticalHealth => "критическое состояние",
        SaveBlockReason.NetworkClient => "сетевой клиент",
        SaveBlockReason.ServerOwnedWorld => "мир на сервере",
        _ => "неизвестно",
    };
}

/// <summary>Событие мира, по которому пишется автосохранение.</summary>
public enum SaveTrigger
{
    /// <summary>Событие не распознано.</summary>
    None,

    /// <summary>Стыковка со станцией.</summary>
    Docking,

    /// <summary>Отстыковка от станции.</summary>
    Undocking,

    /// <summary>Посадка завершена (корабль на площадке).</summary>
    Landing,

    /// <summary>Начало взлёта.</summary>
    Takeoff,

    /// <summary>Смена звёздной системы (прыжок).</summary>
    Jump,

    /// <summary>Контракт принят или закрыт.</summary>
    Contract,

    /// <summary>Смена закрыта (завершена или брошена) — итоги «Полётного листа».</summary>
    ShiftEnd,
}

/// <summary>
/// Снимок «событийных» флагов мира для чистой проверки автосохранений.
/// </summary>
/// <param name="DockedStation">Корабль состыкован со станцией.</param>
/// <param name="Landed">Корабль стоит на площадке.</param>
/// <param name="DescentOrTakeoff">Идёт снижение или взлёт.</param>
/// <param name="SystemIndex">Текущая звёздная система.</param>
/// <param name="RunIndex">Номер активной смены.</param>
/// <param name="RunActive">Смена активна.</param>
/// <param name="MissionActive">Есть принятый контракт.</param>
public readonly record struct SaveTriggerState(
    bool DockedStation,
    bool Landed,
    bool DescentOrTakeoff,
    int SystemIndex,
    int RunIndex,
    bool RunActive,
    bool MissionActive);

/// <summary>
/// Чистая политика сохранений: разрешение ручной записи, ротация автосейвов и распознавание
/// событий, по которым стоит писать автосохранение. Никаких зависимостей от Godot и файловой системы.
/// </summary>
public static class SavePolicy
{
    /// <summary>Ниже этого здоровья пилот «на грани»: ручное сохранение запрещено.</summary>
    public const double CriticalHealthThreshold = 20.0;

    /// <summary>Ниже этого здоровья вылазка считается опасной.</summary>
    public const double OutsideDangerHealthThreshold = 35.0;

    /// <summary>Ниже этого остатка кислорода (секунды) вылазка считается опасной.</summary>
    public const double OutsideDangerOxygenSeconds = 60.0;

    /// <summary>Выше этой дозы радиации вылазка считается опасной.</summary>
    public const double OutsideDangerRadiationDose = 30.0;

    /// <summary>Проверяет, можно ли сейчас сохраняться, и возвращает причину отказа.</summary>
    /// <param name="situation">Флаги текущей ситуации.</param>
    /// <returns>Решение с причиной и фразой для игрока.</returns>
    public static SaveDecision Evaluate(in SaveSituation situation)
    {
        if (situation.NetworkClient)
        {
            return SaveDecision.Deny(
                SaveBlockReason.NetworkClient,
                "В сетевой игре мир сохраняет хост — клиент не пишет сохранения.");
        }

        if (situation.NetworkHost)
        {
            return SaveDecision.Deny(
                SaveBlockReason.ServerOwnedWorld,
                "Мир сетевой комнаты живёт на сервере: серверные сохранения — следующая волна.");
        }

        if (situation.ShipDestroyed || !double.IsFinite(situation.Health) || situation.Health <= CriticalHealthThreshold)
        {
            return SaveDecision.Deny(
                SaveBlockReason.CriticalHealth,
                "Критическое состояние: сохраниться можно только после восстановления.");
        }

        if (situation.LandingManeuver)
        {
            return SaveDecision.Deny(
                SaveBlockReason.LandingManeuver,
                "Идёт посадка или взлёт — дождитесь завершения.");
        }

        if (situation.InCombat)
        {
            return SaveDecision.Deny(SaveBlockReason.Combat, "Бой: сохраниться можно только в мирной ситуации.");
        }

        if (situation.UnderPursuit)
        {
            return SaveDecision.Deny(SaveBlockReason.Pursuit, "Погоня: сначала оторвитесь от преследователей.");
        }

        if (situation.ExpeditionOutside
            && (situation.Health <= OutsideDangerHealthThreshold
                || (double.IsFinite(situation.OxygenSeconds) && situation.OxygenSeconds <= OutsideDangerOxygenSeconds)
                || situation.RadiationDose >= OutsideDangerRadiationDose))
        {
            return SaveDecision.Deny(
                SaveBlockReason.ExpeditionDanger,
                "Вылазка в опасности: вернитесь на корабль и восстановитесь.");
        }

        if (!situation.RunActive)
        {
            return SaveDecision.Deny(SaveBlockReason.RunClosed, "Смена уже закрыта — сохранять нечего.");
        }

        return SaveDecision.Allow;
    }

    /// <summary>Распознаёт событие автосохранения между двумя снимками флагов.</summary>
    /// <param name="previous">Предыдущее состояние.</param>
    /// <param name="current">Текущее состояние.</param>
    /// <returns>Событие или <see cref="SaveTrigger.None"/>.</returns>
    public static SaveTrigger DetectTrigger(in SaveTriggerState previous, in SaveTriggerState current)
    {
        // Смена закрывается один раз: это самый важный снимок (итоги «Полётного листа»).
        if (previous.RunActive && !current.RunActive)
        {
            return SaveTrigger.ShiftEnd;
        }

        if (!previous.DockedStation && current.DockedStation)
        {
            return SaveTrigger.Docking;
        }

        if (previous.DockedStation && !current.DockedStation)
        {
            return SaveTrigger.Undocking;
        }

        if (!previous.Landed && current.Landed)
        {
            return SaveTrigger.Landing;
        }

        if (previous.Landed && current.DescentOrTakeoff)
        {
            return SaveTrigger.Takeoff;
        }

        if (previous.SystemIndex != current.SystemIndex)
        {
            return SaveTrigger.Jump;
        }

        if (previous.MissionActive != current.MissionActive
            || (current.RunIndex != previous.RunIndex && current.RunActive))
        {
            return SaveTrigger.Contract;
        }

        return SaveTrigger.None;
    }

    /// <summary>Человеческое название причины автосохранения для метаданных и уведомлений.</summary>
    /// <param name="trigger">Событие.</param>
    /// <returns>Короткая фраза в нижнем регистре.</returns>
    public static string DescribeTrigger(SaveTrigger trigger) => trigger switch
    {
        SaveTrigger.Docking => "стыковка",
        SaveTrigger.Undocking => "отстыковка",
        SaveTrigger.Landing => "посадка",
        SaveTrigger.Takeoff => "взлёт",
        SaveTrigger.Jump => "прыжок",
        SaveTrigger.Contract => "контракт",
        SaveTrigger.ShiftEnd => "завершение смены",
        _ => "автосохранение",
    };

    /// <summary>
    /// Выбирает слот автосохранения: первый свободный, иначе самый старый (ротация).
    /// Ручные слоты в ротации не участвуют никогда.
    /// </summary>
    /// <param name="existing">Текущие метаданные слотов (могут содержать пустые и ручные — они игнорируются).</param>
    /// <param name="slotCount">Сколько всего автослотов.</param>
    /// <returns>Номер автослота 1..slotCount.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Количество слотов меньше 1.</exception>
    public static int PickAutoSlot(IReadOnlyList<SaveSlotMetadata> existing, int slotCount = SaveSlotLayout.AutoSlotCount)
    {
        ArgumentNullException.ThrowIfNull(existing);
        if (slotCount < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(slotCount), slotCount, "Нужен хотя бы один автослот.");
        }

        var filled = new bool[slotCount + 1];
        DateTimeOffset oldest = DateTimeOffset.MaxValue;
        int oldestIndex = 1;

        foreach (SaveSlotMetadata meta in existing)
        {
            if (meta.Slot.Kind != SaveSlotKind.Auto || meta.Slot.Index < 1 || meta.Slot.Index > slotCount)
            {
                continue;
            }

            if (!meta.Exists)
            {
                continue;
            }

            filled[meta.Slot.Index] = true;
            if (meta.SavedAtUtc < oldest)
            {
                oldest = meta.SavedAtUtc;
                oldestIndex = meta.Slot.Index;
            }
        }

        for (int i = 1; i <= slotCount; i++)
        {
            if (!filled[i])
            {
                return i;
            }
        }

        return oldestIndex;
    }

    /// <summary>Можно ли перезаписать слот без подтверждения (авто/быстрое — да, ручное — нет).</summary>
    /// <param name="slot">Слот.</param>
    /// <returns><see langword="true"/> для автосохранений и быстрого слота.</returns>
    public static bool RequiresConfirmationToOverwrite(SaveSlotId slot) => !slot.IsOverwritableByAuto;
}