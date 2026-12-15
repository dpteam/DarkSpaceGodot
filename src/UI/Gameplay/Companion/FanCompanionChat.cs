using DarkSpace.Core.Companion;

namespace DarkSpace.UI.Gameplay.Companion;

/// <summary>
/// Готовый к интеграции планировщик чата «Фаната Архитектора» для любого HUD (хаб станции,
/// полёт, <c>CrewOverlay</c>): обёртка над <see cref="FanCompanionChatScheduler"/> из чистого ядра.
/// </summary>
/// <remarks>
/// <para>
/// API: <see cref="FanCompanionChatScheduler.Pump"/> (вызывать каждый кадр с флагом активности),
/// <see cref="FanCompanionChatScheduler.Notify"/> (события: found/join/follow/combat/fuel_low/
/// supercruise/cascade/landing/docked/quiz), <see cref="FanCompanionChatScheduler.OnLine"/>
/// (готовая реплика, например первая фраза при вербовке), событие
/// <see cref="FanCompanionChatScheduler.LineEmitted"/> и свойства <c>CurrentLine</c> /
/// <c>CurrentLineAlpha</c> / <c>IsLineVisible</c>. Throttling: не чаще одной реплики раз в 8 с,
/// автоматическая болтовня раз в 18–45 с, жизнь строки 8 с с затуханием.
/// </para>
/// <para>
/// Класс не зависит от Godot-узлов: его можно держать в контроллере UI и подключать к
/// <c>CrewOverlay</c> как системное/локальное сообщение с префиксом «Фанат». Для автономного
/// показа без интеграции используйте <see cref="FanCompanionOverlay"/>.
/// </para>
/// </remarks>
public class FanCompanionChat : FanCompanionChatScheduler
{
    /// <summary>Создаёт чат с сидом 0 и встроенным генератором реплик.</summary>
    public FanCompanionChat()
    {
    }

    /// <summary>
    /// Создаёт чат с заданным сидом и (необязательно) своим генератором реплик.
    /// </summary>
    /// <param name="seed">Сид сессии/станции для расписания и текстов.</param>
    /// <param name="generator">Генератор реплик или <see langword="null"/> (встроенный).</param>
    public FanCompanionChat(ulong seed, MarkovTextGenerator? generator = null)
        : base(seed, generator)
    {
    }
}
