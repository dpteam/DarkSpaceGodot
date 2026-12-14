namespace DarkSpace.Core.Simulation;

/// <summary>Тип посадочной площадки.</summary>
public enum LandingSiteKind
{
    /// <summary>Открытый грунт на поверхности планеты.</summary>
    OpenGround = 0,

    /// <summary>Платформа над водой (для водных миров без суши рядом).</summary>
    Pad = 1,
}
