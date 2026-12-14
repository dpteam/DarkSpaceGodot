namespace DarkSpace.Core.Simulation;

/// <summary>
/// Команда включения или выключения детерминированного суперкруиза.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Engage"/> = <see langword="false"/> всегда выключает активный суперкруиз и не тратит топливо.
/// Включение разрешено только вне тормозного конверта любого тела (0.04444 AU для MaxSpeed = 0.02,
/// см. <see cref="DarkSpace.Core.Systems.Orbital.StarSystemModel.SpeedLimitAt"/>), не в доке/на планете/в посадке,
/// при остатке топлива &gt; 0 и в режиме <see cref="FlightMode.EliteAligned"/>.
/// </para>
/// <para>
/// Суперкруиз V2 — игровая абстракция ядра: 1.0 AU/с, разгон 4.0 AU/с², расход 0.05 массы/с;
/// автоторможение по кривой √(MaxSpeed² + 2·a_sc·(c − c_norm)) и автосброс на границе c_norm
/// (без скачка перегрузки), при нуле топлива. Обычная физика и <c>Newtonian</c> не меняются.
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
