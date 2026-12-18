using DarkSpace.UI.Overlays;

namespace DarkSpace.Gameplay.Station;

// Подключение секретных кодов к хабу: тот же мир, та же клавиша F9 и тот же мост, что в полёте.
// Хаб — одиночная локация (сетевого режима у него нет), поэтому контекст допуска остаётся
// одиночным; баннером служит плашка хаба.
public partial class StationHubView
{
    private SecretCodeBridge? _secretCodes;

    /// <summary>
    /// Ставит мост секретных кодов поверх хаба и привязывает плашку хаба к баннерам эффектов.
    /// </summary>
    /// <param name="worldSeed">Мировой сид активного мира (для аудита и подсказок).</param>
    private void ConfigureSecretCodes(ulong worldSeed)
    {
        _secretCodes = SecretCodeBridge.EnsureInstalled(this);
        _secretCodes.SetBanner(this, ShowBanner);
        _secretCodes.Configure(worldSeed, SecretCodeBridge.DefaultActorId);
    }
}