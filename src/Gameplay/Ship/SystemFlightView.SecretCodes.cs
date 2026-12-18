using DarkSpace.Core.Simulation.Missions;
using DarkSpace.UI.Overlays;
using Godot;

namespace DarkSpace.Gameplay.Ship;

// Подключение секретных кодов к полёту: мост/оверлей ставятся поверх того же мира (бесшовно,
// без смены сцены), а эффекты уходят в существующие системы — профиль косметики, тема оверлея,
// диагностический журнал, лента уведомлений смены и флаг «без достижений».
public partial class SystemFlightView
{
    private SecretCodeBridge? _secretCodes;

    /// <summary>
    /// Ставит мост секретных кодов в корень дерева и подключает ленту уведомлений смены в
    /// качестве получателя баннеров (косметика, тема, сообщения, игрушки).
    /// </summary>
    /// <remarks>
    /// Контекст (одиночная игра/сеть, блокировка ввода, песочница) мост вычисляет сам: полёт в
    /// сети не даёт вводить коды, а чат/пауза/диалоги не отбирают <c>F9</c>.
    /// </remarks>
    private void SetupSecretCodes()
    {
        _secretCodes = SecretCodeBridge.EnsureInstalled(this);
        _secretCodes.SetBanner(this, text => _runHud?.PushLocalToast(NoticeKind.Success, text));
        _secretCodes.Configure(
            GameContext.Session?.WorldSeed ?? _worldSeed,
            SecretCodeBridge.DefaultActorId,
            startNewWorld: true);
    }
}