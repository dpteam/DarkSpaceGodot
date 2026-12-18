namespace DarkSpace.Core.Interaction.MicroInteractions;

/// <summary>
/// Данные крошечной награды: вид, величина, стабильный id и готовая строка для тоста.
/// </summary>
/// <remarks>
/// Награда — это <b>данные и интент</b>, а не мутация мира: <see cref="MicroRewardKind.Consumable"/>
/// и <see cref="MicroRewardKind.Curio"/> применяет слой-владелец инвентаря/коллекций.
/// Настроение, косметика и социальные флаги живут в <see cref="MicroInteractionState"/>.
/// </remarks>
/// <param name="Kind">Вид награды.</param>
/// <param name="Amount">Величина (для настроения — очки, иначе 1).</param>
/// <param name="Id">Стабильный идентификатор предмета/флага/косметики.</param>
/// <param name="Text">Короткое человекочитаемое описание для тоста.</param>
public sealed record MicroInteractionReward(MicroRewardKind Kind, int Amount, string Id, string Text)
{
    /// <summary>Пустая награда (только флейвор).</summary>
    public static MicroInteractionReward None { get; } = new(MicroRewardKind.None, 0, string.Empty, string.Empty);

    /// <summary>Есть ли у награды механический/коллекционный след.</summary>
    public bool HasValue => Kind != MicroRewardKind.None;
}