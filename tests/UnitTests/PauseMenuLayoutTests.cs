using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты сетки меню паузы: список пунктов и строка описания всегда остаются внутри панели,
/// описание не наезжает на линию футера и на строку клавиш, а подписи влезают в свои плашки.
/// </summary>
public sealed class PauseMenuLayoutTests
{
    /// <summary>Максимальный реальный список: все пункты паузы полёта (13 штук).</summary>
    private const int FullFlightItemCount = 13;

    [Fact]
    public void FullFlightList_KeepsDescriptionAboveFooter()
    {
        // Регрессия: при полном списке (продолжить, сохранить, загрузить, настройки, путеводитель,
        // дневник, достижения, ранги, розыск, журнал, завершение смены, выход, выход из игры)
        // старая сетка ставила описание на 435 px при линии футера 424 px — текст ложился на
        // строку клавиш. Модель обязана оставить описание выше линии с зазором.
        PauseMenuMetrics metrics = PauseMenuLayout.Compute(FullFlightItemCount);

        Assert.True(metrics.ShowDescription);
        Assert.True(
            metrics.DescriptionBaseline <= metrics.FooterLineY - 2f,
            $"описание на {metrics.DescriptionBaseline} при линии футера {metrics.FooterLineY}");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(6)]
    [InlineData(9)]
    [InlineData(10)]
    [InlineData(11)]
    [InlineData(12)]
    [InlineData(13)]
    [InlineData(14)]
    public void Layout_AlwaysFitsInsidePanelAndAboveFooter(int itemCount)
    {
        PauseMenuMetrics metrics = PauseMenuLayout.Compute(itemCount);

        // Панель не выходит за кадр 480 и не вырождается.
        Assert.InRange(metrics.PanelHeight, 1f, PauseMenuLayout.MaxPanelHeight);
        Assert.True(
            metrics.PanelHeight >= PauseMenuLayout.ItemsTopOffset + PauseMenuLayout.FooterReserve,
            "панель короче шапки и футера");

        // Пункты: шаг и высота в разумных пределах, прямоугольники не слипаются.
        Assert.InRange(metrics.ItemStride, PauseMenuLayout.MinStride, PauseMenuLayout.DefaultStride);
        Assert.InRange(metrics.ItemBoxHeight, PauseMenuLayout.MinItemBoxHeight, PauseMenuLayout.ItemHeight);
        Assert.True(metrics.ItemBoxHeight < metrics.ItemStride, "рамки пунктов слиплись");

        // Подпись пункта (шрифт 12) должна помещаться внутри его плашки.
        Assert.True(metrics.ItemBaseline >= 9f, $"базовая линия {metrics.ItemBaseline} слишком высокая");
        Assert.True(
            metrics.ItemBaseline <= metrics.ItemBoxHeight - 2f,
            $"подпись на {metrics.ItemBaseline} не влезает в плашку {metrics.ItemBoxHeight}");

        // Нижний край последнего пункта всегда выше линии футера.
        float lastBottom = metrics.ItemBottom(itemCount - 1);
        Assert.True(
            lastBottom <= metrics.FooterLineY,
            $"последний пункт кончается на {lastBottom}, линия футера {metrics.FooterLineY}");

        if (metrics.ShowDescription)
        {
            Assert.True(
                metrics.DescriptionBaseline <= metrics.FooterLineY - 2f,
                "описание налезает на линию футера");
            if (itemCount > 0)
            {
                Assert.True(
                    lastBottom <= metrics.DescriptionBaseline - PauseMenuLayout.DescriptionGap,
                    "список пунктов налезает на строку описания");
            }
        }
        else
        {
            Assert.Equal(0f, metrics.DescriptionBaseline);
        }
    }

    [Theory]
    [InlineData(15)]
    [InlineData(18)]
    [InlineData(24)]
    public void DegenerateLongList_StillStaysInsidePanel(int itemCount)
    {
        // Такого списка в игре нет, но и тогда пункты не должны уезжать за футер.
        PauseMenuMetrics metrics = PauseMenuLayout.Compute(itemCount);

        Assert.InRange(metrics.PanelHeight, 1f, PauseMenuLayout.MaxPanelHeight);
        Assert.True(metrics.ItemBoxHeight < metrics.ItemStride);
        Assert.True(metrics.ItemBottom(itemCount - 1) <= metrics.FooterLineY);
        Assert.False(metrics.ShowDescription);
    }

    [Fact]
    public void ShortLists_KeepRoomyRows()
    {
        // До девяти пунктов уплотнять нечего: шаг и высота — просторные, описание рисуется.
        PauseMenuMetrics metrics = PauseMenuLayout.Compute(9);

        Assert.Equal(PauseMenuLayout.DefaultStride, metrics.ItemStride, 3);
        Assert.Equal(PauseMenuLayout.ItemHeight, metrics.ItemBoxHeight, 3);
        Assert.True(metrics.ShowDescription);
        Assert.Equal(20f, metrics.ItemBaseline, 3);
    }

    [Fact]
    public void LongLists_CompactInsteadOfOverflowing()
    {
        // 13 пунктов: строки уплотняются, но описание всё ещё помещается над футером.
        PauseMenuMetrics full = PauseMenuLayout.Compute(FullFlightItemCount);
        PauseMenuMetrics shortList = PauseMenuLayout.Compute(5);

        Assert.True(full.ItemStride < shortList.ItemStride);
        Assert.True(full.ItemBoxHeight < shortList.ItemBoxHeight);
        Assert.True(full.ShowDescription);
    }

    [Fact]
    public void AbsurdlyLongList_DropsOptionalDescriptionButKeepsItemsInside()
    {
        PauseMenuMetrics metrics = PauseMenuLayout.Compute(18);

        Assert.False(metrics.ShowDescription);
        Assert.True(metrics.ItemBottom(17) <= metrics.FooterLineY);
    }

    [Fact]
    public void NegativeCount_IsTreatedAsEmpty()
    {
        PauseMenuMetrics negative = PauseMenuLayout.Compute(-5);
        PauseMenuMetrics empty = PauseMenuLayout.Compute(0);

        Assert.Equal(empty, negative);
        Assert.Equal(
            PauseMenuLayout.ItemsTopOffset + negative.ItemBoxHeight,
            negative.ItemBottom(-1),
            3);
    }
}