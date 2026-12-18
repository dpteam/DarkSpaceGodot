using System;

namespace DarkSpace.Core.UI;

/// <summary>
/// Чистая политика компактной плашки станционного чата: плашка живёт, пока в <b>активном</b>
/// канале есть что показать, и не висит пустой рамкой над пустым каналом.
/// </summary>
/// <remarks>
/// <para>
/// Причина бага: на входе в хаб <c>HubChatOverlay</c> пишет системную строку в канал «Система»,
/// а активным остаётся «Общий». Старая проверка смотрела на суммарное непрочитанное
/// (<see cref="DarkSpace.Core.Chat.ChatModel.UnreadTotal"/>), поэтому карточка «ЧАТ · ОБЩИЙ»
/// оставалась на экране без единой строки — большая пустая рамка. Политика требует строки
/// именно активного канала; непрочитанное другого канала видно на вкладке в раскрытой панели.
/// </para>
/// <para>
/// Часы не читаются: «сколько секунд прошло» передаёт вид, поэтому поведение детерминировано и
/// проверяется unit-тестами без запуска движка.
/// </para>
/// </remarks>
public static class HubChatCompactPolicy
{
    /// <summary>
    /// Показывать ли компактную плашку чата в этом кадре.
    /// </summary>
    /// <param name="minimalHud">Включён минимальный режим HUD (все ambient-плашки скрыты).</param>
    /// <param name="autoHideAmbient">Включено авто-скрытие ambient-строк в настройках HUD.</param>
    /// <param name="ambientIdleSeconds">Порог тишины из настроек, секунды.</param>
    /// <param name="activeMessageCount">Сколько сообщений в активном канале (0 — плашки нет).</param>
    /// <param name="activeUnread">Сколько непрочитанных именно в активном канале.</param>
    /// <param name="secondsSinceLastMessage">Секунды с последнего сообщения активного канала.</param>
    /// <returns><see langword="true"/>, если в плашке есть хотя бы одна строка для рисования.</returns>
    public static bool ShouldShowCompact(
        bool minimalHud,
        bool autoHideAmbient,
        int ambientIdleSeconds,
        int activeMessageCount,
        int activeUnread,
        double secondsSinceLastMessage)
    {
        if (minimalHud || activeMessageCount <= 0)
        {
            return false;
        }

        if (activeUnread > 0 || !autoHideAmbient)
        {
            return true;
        }

        double idle = double.IsFinite(secondsSinceLastMessage) ? Math.Max(0.0, secondsSinceLastMessage) : 0.0;
        int threshold = Math.Clamp(
            ambientIdleSeconds,
            HudSettings.MinAmbientIdleSeconds,
            HudSettings.MaxAmbientIdleSeconds);
        return idle < threshold;
    }
}