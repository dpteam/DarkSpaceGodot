using Godot;

namespace DarkSpace.UI.Widgets;

/// <summary>
/// Процедурная анимация «загрузки» внутри опасной кнопки: полоса заполняется слева направо,
/// по ней бегут PS1-полосы, у головы — яркий маркер, снизу — тонкая шкала прогресса.
/// Внешних ассетов нет; вызывается из <c>_Draw</c> панели поверх фона кнопки.
/// </summary>
public static class DangerButtonFx
{
    private const float StripeSpeed = 18f;
    private const float StripePhase = 16f;

    /// <summary>
    /// Рисует анимированное заполнение кулдауна в прямоугольнике <paramref name="rect"/>.
    /// </summary>
    /// <param name="canvas">Рисующий Control (обычно <c>this</c> в <c>_Draw</c>).</param>
    /// <param name="rect">Прямоугольник кнопки.</param>
    /// <param name="progress01">Прогресс 0..1.</param>
    /// <param name="timeSeconds">Накопленное время анимации, с (для бегущих полос).</param>
    /// <param name="accent">Акцентный цвет уровня/опасности.</param>
    /// <param name="inset">Отступ от краёв кнопки, px.</param>
    public static void DrawCooldownFill(
        CanvasItem canvas,
        Rect2 rect,
        float progress01,
        float timeSeconds,
        Color accent,
        float inset = 2f)
    {
        Rect2 inner = rect.Grow(-inset);
        if (inner.Size.X <= 0.5f || inner.Size.Y <= 0.5f)
        {
            return;
        }

        float progress = Mathf.Clamp(progress01, 0f, 1f);
        // Затемнённая «подложка загрузки» — видно, что кнопка занята, даже на 0%.
        canvas.DrawRect(inner, new Color(accent.R * 0.18f, accent.G * 0.18f, accent.B * 0.18f, 0.55f));

        float fillWidth = inner.Size.X * progress;
        if (fillWidth > 0.5f)
        {
            // Базовый полупрозрачный слой заполнения.
            canvas.DrawRect(
                new Rect2(inner.Position, new Vector2(fillWidth, inner.Size.Y)),
                new Color(accent.R, accent.G, accent.B, 0.26f));

            // Бегущие вертикальные полосы (эффект «загрузки»/PS1-штриховки), обрезаны по fillWidth.
            float stripeWidth = Mathf.Clamp(inner.Size.Y * 0.36f, 2f, 7f);
            float step = stripeWidth * 2f;
            if (step > 0.5f)
            {
                float offset = Mathf.PosMod(timeSeconds * StripeSpeed, step);
                for (float x = -step + offset; x < fillWidth; x += step)
                {
                    float left = Mathf.Max(0f, x);
                    float right = Mathf.Min(fillWidth, x + stripeWidth);
                    if (right - left <= 0.2f)
                    {
                        continue;
                    }

                    canvas.DrawRect(
                        new Rect2(inner.Position.X + left, inner.Position.Y, right - left, inner.Size.Y),
                        new Color(accent.R, accent.G, accent.B, 0.30f));
                }
            }

            // Светящаяся голова прогресса.
            float headWidth = Mathf.Min(2.5f, fillWidth);
            canvas.DrawRect(
                new Rect2(inner.Position.X + fillWidth - headWidth, inner.Position.Y, headWidth, inner.Size.Y),
                accent);
        }

        // Тонкая шкала прогресса внизу кнопки.
        float barHeight = Mathf.Min(3f, inner.Size.Y);
        var track = new Rect2(inner.Position.X, inner.Position.Y + inner.Size.Y - barHeight, inner.Size.X, barHeight);
        canvas.DrawRect(track, new Color(0f, 0f, 0f, 0.5f));
        if (fillWidth > 0.5f)
        {
            canvas.DrawRect(new Rect2(track.Position, new Vector2(fillWidth, barHeight)), accent);
        }
    }

    /// <summary>Подпись занятой кнопки: «ПОДОЖДИТЕ 42%» (или заданный префикс + процент).</summary>
    public static string BusyLabel(string prefix, int percent)
    {
        int clamped = Mathf.Clamp(percent, 0, 100);
        return string.IsNullOrEmpty(prefix) ? $"{clamped}%" : $"{prefix} {clamped}%";
    }
}
