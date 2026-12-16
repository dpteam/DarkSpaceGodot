namespace DarkSpace.Core.Factions;

/// <summary>Ключ системы, к которой привязано политическое событие или эффект.</summary>
/// <param name="GalaxyIndex">Индекс галактики (неотрицательный).</param>
/// <param name="SystemIndex">Индекс системы внутри галактики (неотрицательный).</param>
public readonly record struct FactionSystemKey(int GalaxyIndex, int SystemIndex)
{
    /// <summary>Упаковывает ключ в 64-битное значение для сидов и снимков.</summary>
    public ulong Pack() => FactionSeeds.PackSystem(GalaxyIndex, SystemIndex);

    /// <summary>Восстанавливает ключ из упакованного значения.</summary>
    /// <param name="packed">Упакованный ключ <see cref="Pack"/>.</param>
    public static FactionSystemKey FromPack(ulong packed)
        => new((int)(uint)(packed >> 32), (int)(uint)packed);

    /// <summary>Проверяет, что индексы галактики и системы неотрицательны.</summary>
    public bool IsValid => GalaxyIndex >= 0 && SystemIndex >= 0;

    /// <summary>Возвращает человекочитаемую метку вида <c>G0:S12</c>.</summary>
    public override string ToString()
        => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"G{GalaxyIndex}:S{SystemIndex}");
}
