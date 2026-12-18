namespace DarkSpace.Core.Rendering.ShaderPresets;

/// <summary>Режим прозрачности пресета (семантика Serious Engine).</summary>
public enum ShaderAlphaMode
{
    /// <summary>Непрозрачный слой без смешивания.</summary>
    Opaque = 0,

    /// <summary>Непрозрачный слой с отсечением по альфе (alpha test/scissor, PS1-стиль).</summary>
    AlphaScissor = 1,

    /// <summary>Аддитивное смешивание: <c>SRC_ALPHA, ONE</c>, без записи глубины.</summary>
    BlendAdd = 2,

    /// <summary>Альфа-смешивание: <c>SRC_ALPHA, INV_SRC_ALPHA</c>, без записи глубины.</summary>
    BlendAlpha = 3,

    /// <summary>Слой не рисуется вообще (Serious Invisible).</summary>
    None = 4,
}