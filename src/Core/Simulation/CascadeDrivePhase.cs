namespace DarkSpace.Core.Simulation;

/// <summary>Фаза внутрисистемного гиперпривода «Каскадёр».</summary>
public enum CascadeDrivePhase
{
    /// <summary>Привод готов к зарядке (вне кулдауна).</summary>
    Idle = 0,

    /// <summary>Зарядка 3.5 игровых секунд; отменяется командой с Engage = false (J).</summary>
    Charging = 1,

    /// <summary>Первая стадия каскадного транзита (подъём на высоту транзита).</summary>
    Stage1 = 2,

    /// <summary>Вторая стадия каскадного транзита (перенос на высоте транзита).</summary>
    Stage2 = 3,

    /// <summary>Третья стадия каскадного транзита (спуск к безопасной оболочке у цели).</summary>
    Stage3 = 4,

    /// <summary>Кулдаун после прыжка: повторная зарядка запрещена до истечения таймера.</summary>
    Cooldown = 5,
}
