using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using DarkSpace.Core.Data.Save;

namespace DarkSpace.UI.Gameplay.Hub;

/// <summary>
/// Предложение записи из точки сохранения хаба: решение политики, метаданные слотов и слот под курсором.
/// </summary>
/// <param name="Decision">Можно ли писать сейчас (бой/сеть/критическое состояние) и что сказать при отказе.</param>
/// <param name="Slots">Слоты для панели (ручные и быстрое сохранение).</param>
/// <param name="Suggested">Слот, на котором стоит курсор при открытии.</param>
public sealed record HubSaveOffer(
    SaveDecision Decision,
    IReadOnlyList<SaveSlotMetadata> Slots,
    SaveSlotId Suggested);

/// <summary>Результат записи слота из точки сохранения хаба.</summary>
/// <param name="Saved">Запись прошла успешно.</param>
/// <param name="Note">Строка для футера панели (результат/ошибка/отказ).</param>
/// <param name="Slots">Обновлённые метаданные слотов (пусто, если запись не удалась).</param>
public sealed record HubSaveReport(bool Saved, string Note, IReadOnlyList<SaveSlotMetadata> Slots)
{
    /// <summary>Неудачная запись с пояснением.</summary>
    /// <param name="note">Причина для игрока.</param>
    public static HubSaveReport Failed(string note) => new(false, note, Array.Empty<SaveSlotMetadata>());
}

/// <summary>
/// Мост «хаб → интегратор» для точек сохранения: хаб не знает про мир и файлы, он лишь просит
/// список слотов и запись выбранного слота, а сам вызов выполняет вид полёта (или другой хост).
/// </summary>
/// <remarks>
/// Предрейсовый хаб (главное меню) мост не передаёт: там смена ещё не началась, и точка честно
/// отвечает тостом «сохранение появится после старта смены» вместо пустого слота.
/// </remarks>
public sealed class HubSaveBridge
{
    private readonly Func<SaveSitePlan, Task<HubSaveOffer>> _offer;
    private readonly Func<SaveSitePlan, SaveSlotId, Task<HubSaveReport>> _save;

    /// <summary>Создаёт мост из двух асинхронных операций интегратора.</summary>
    /// <param name="offer">Готовит список слотов и решение политики для открытия панели.</param>
    /// <param name="save">Пишет выбранный слот и возвращает обновлённый список.</param>
    /// <exception cref="ArgumentNullException">Любой из делегатов равен <see langword="null"/>.</exception>
    public HubSaveBridge(
        Func<SaveSitePlan, Task<HubSaveOffer>> offer,
        Func<SaveSitePlan, SaveSlotId, Task<HubSaveReport>> save)
    {
        ArgumentNullException.ThrowIfNull(offer);
        ArgumentNullException.ThrowIfNull(save);
        _offer = offer;
        _save = save;
    }

    /// <summary>Готовит предложение записи для точки сохранения.</summary>
    /// <param name="plan">План точки (подпись/причина/настроение).</param>
    public Task<HubSaveOffer> OfferAsync(SaveSitePlan plan) => _offer(plan);

    /// <summary>Пишет выбранный слот для точки сохранения.</summary>
    /// <param name="plan">План точки (подпись/причина/настроение).</param>
    /// <param name="slot">Слот назначения.</param>
    public Task<HubSaveReport> SaveAsync(SaveSitePlan plan, SaveSlotId slot) => _save(plan, slot);
}