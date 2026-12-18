namespace DarkSpace.Core.Rendering.ShaderPresets;

/// <summary>Отсечение грани при отрисовке пресета.</summary>
public enum ShaderCullMode
{
    /// <summary>Отсекать задние грани (обычная непрозрачная геометрия).</summary>
    Back = 0,

    /// <summary>
    /// Не отсекать: <c>render_mode cull_disabled</c> плюс <c>discard</c> для задних граней,
    /// когда <c>double_sided</c> выключен в рантайме.
    /// </summary>
    None = 1,

    /// <summary>
    /// Две проходки (задние, затем передние) — резерв для случая, когда <c>discard</c> внутри
    /// шейдера недоступен. Для рантайм-переключения двусторонности не используется.
    /// </summary>
    TwoPass = 2,
}