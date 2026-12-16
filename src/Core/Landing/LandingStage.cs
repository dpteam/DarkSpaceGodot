namespace DarkSpace.Core.Landing;

/// <summary>Наблюдаемая стадия посадки/взлёта для HUD и подсказок (выводится из <see cref="Simulation.LandingPhase"/> и прогресса).</summary>
public enum LandingStage
{
    /// <summary>Корабль не садится и не взлетает.</summary>
    None = 0,

    /// <summary>Заход на посадку (Descent 0–2 с): 3D-подход к планете и выравнивание по площадке.</summary>
    Approach = 1,

    /// <summary>Вход в атмосферу (Descent 2–4 с): нагрев обшивки, дымка/облака/горизонт.</summary>
    Entry = 2,

    /// <summary>Снижение (Descent 4–6.5 с): высота 25 → 1.5 км, рельеф и площадка.</summary>
    Descent = 3,

    /// <summary>Касание (Descent 6.5–8 с): выравнивание и контакт с площадкой.</summary>
    Touchdown = 4,

    /// <summary>Корабль на поверхности планеты.</summary>
    Landed = 5,

    /// <summary>Отрыв от поверхности (Takeoff 0–1 с).</summary>
    Liftoff = 6,

    /// <summary>Набор высоты (Takeoff 1–2.5 с).</summary>
    Ascent = 7,

    /// <summary>Выход на орбиту (Takeoff 2.5–4 с).</summary>
    Exit = 8,
}
