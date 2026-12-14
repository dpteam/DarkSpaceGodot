namespace DarkSpace.Core.Simulation;

/// <summary>
/// Команда включения или выключения детерминированного суперкруиза.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Engage"/> = <see langword="false"/> всегда выключает активный суперкруиз и не тратит топливо.
/// Включение разрешено только вне 16-SU тормозного конверта любого тела (см.
/// <see cref="DarkSpace.Core.Systems.Orbital.StarSystemModel.SpeedLimitAt"/>), не в доке/на планете,
/// при остатке топлива &gt; 0 и в режиме <see cref="FlightMode.EliteAligned"/>.
/// </para>
/// <para>
/// Суперкруиз — игровая абстракция ядра: 200 SU/с, разгон 40 SU/с², расход 0.05 массы/с;
/// автосброс на границе конверта и при нуле топлива. Обычная физика и <c>Newtonian</c> не меняются.
/// </para>
/// </remarks>
/// <param name="PlayerId">Идентификатор игрока.</param>
/// <param name="Sequence">Порядковый номер команды.</param>
/// <param name="Engage"><see langword="true"/> — включить, <see langword="false"/> — выключить.</param>
public sealed record SetSupercruiseCommand(int PlayerId, long Sequence, bool Engage) : IGameCommand
{
    /// <inheritdoc />
    public CommandType Type => CommandType.SetSupercruise;
}
