using DarkSpace.Core.Curiosities;

namespace DarkSpace.Gameplay.Ship;

/// <summary>
/// Статический держатель сессии диковинок космоса на время работы игры.
/// </summary>
/// <remarks>
/// Журнал открытий переживает пересоздание сцены полёта (переход в меню и обратно) в рамках
/// одного мирового сида; при смене сида мира сессия сбрасывается. Диск/сейв не затрагиваются:
/// это лёгкая сессионная память, а не замена сейва v2.
/// </remarks>
public static class CuriosityRuntime
{
    private static CuriositySession? _session;

    /// <summary>Текущая сессия диковинок (создаётся лениво).</summary>
    public static CuriositySession Current => _session ??= new CuriositySession();

    /// <summary>
    /// Возвращает сессию для указанного мирового сида; при смене сида журнал и система сбрасываются.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    public static CuriositySession ForWorld(ulong worldSeed)
    {
        CuriositySession session = Current;
        if (!session.HasWorld || session.WorldSeed != worldSeed)
        {
            session.Reset(worldSeed);
        }

        return session;
    }

    /// <summary>Полностью сбрасывает сессию (например, при старте новой игры другим сидом).</summary>
    public static void Reset()
    {
        _session = null;
    }
}
