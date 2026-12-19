using System;
using System.Collections.Generic;
using DarkSpace.Core.Pets;
using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Регрессии HUD-карточки компаньона: слой ниже модалок (аркада/диалог/рынок/карта/пауза/
/// настройки/путеводитель/фото/инвентарь), политика видимости (скрыть под панелью и вернуть
/// после закрытия), раскладка в сетке 640×480 и текстовые бюджеты («F11 питомник» целиком,
/// без «F11 пит…»).
/// </summary>
public sealed class CombatPetHudLayoutTests
{
    [Fact]
    public void Layers_CardBelowEveryModal_PanelAboveHubPanels()
    {
        int card = HudLayerOrder.WorldHudCard;

        // Карточка — фон: выше HUD мира, ниже онбординга и любой модалки.
        Assert.True(HudLayerOrder.WorldHud < card);
        Assert.True(card < HudLayerOrder.Onboarding);
        Assert.True(card < HudLayerOrder.StationModal);
        Assert.True(card < HudLayerOrder.StationModalPanel);
        Assert.True(card < HudLayerOrder.Pause);
        Assert.True(card < HudLayerOrder.InteriorPause);
        Assert.True(card < HudLayerOrder.Tools);
        Assert.True(card < HudLayerOrder.Warp);
        Assert.True(card < HudLayerOrder.Effects);

        // Панель питомника — вложенная модалка: выше панелей хаба и аркады.
        Assert.True(HudLayerOrder.StationModalPanel > HudLayerOrder.StationModal);
    }

    [Fact]
    public void StationFrame_StaysInScreenAndAvoidsStationHudZones()
    {
        PetLayoutRect frame = PetCompanionHudLayout.Frame(PetHudPlacement.Station);
        Assert.True(frame.Width > 0f && frame.Height > 0f);
        Assert.True(frame.IsInside(PetCompanionHudLayout.Screen), "Карточка пета выходит за кадр 640×480.");

        foreach (HudRect zone in HudLayoutZones.AllStation)
        {
            var hud = new PetLayoutRect(zone.X, zone.Y, zone.Width, zone.Height);
            Assert.False(frame.Intersects(hud), $"Карточка пета перекрывает зону хаба {zone}.");
        }
    }

    [Fact]
    public void SurfaceFrame_StaysInScreenAndAvoidsPersistentSurfaceHud()
    {
        PetLayoutRect frame = PetCompanionHudLayout.Frame(PetHudPlacement.Surface);
        Assert.True(frame.IsInside(PetCompanionHudLayout.Screen), "Карточка пета выходит за кадр 640×480.");

        // Карточка последствий событий неба (SurfaceSkyConsequence) — кратковременная плашка
        // поверх того же места; её существующая раскладка не меняется этой задачей.
        var transient = new List<HudRect> { HudLayoutZones.SurfaceSkyConsequence };
        foreach (HudRect zone in HudLayoutZones.AllSurface)
        {
            if (transient.Contains(zone))
            {
                continue;
            }

            var hud = new PetLayoutRect(zone.X, zone.Y, zone.Width, zone.Height);
            Assert.False(frame.Intersects(hud), $"Карточка пета перекрывает зону поверхности {zone}.");
        }
    }

    [Fact]
    public void Placements_AreDistinctAndScreenBounded()
    {
        PetLayoutRect station = PetCompanionHudLayout.Frame(PetHudPlacement.Station);
        PetLayoutRect surface = PetCompanionHudLayout.Frame(PetHudPlacement.Surface);
        Assert.NotEqual(station, surface);
        Assert.True(station.IsInside(PetCompanionHudLayout.Screen));
        Assert.True(surface.IsInside(PetCompanionHudLayout.Screen));
        Assert.Throws<ArgumentOutOfRangeException>(() => PetCompanionHudLayout.Frame((PetHudPlacement)99));
    }

    [Fact]
    public void Rows_StayInsideCard_AndBarsFitTextWidth()
    {
        foreach (PetHudPlacement placement in new[] { PetHudPlacement.Station, PetHudPlacement.Surface })
        {
            PetLayoutRect frame = PetCompanionHudLayout.Frame(placement);
            float previous = 0f;
            foreach (PetCompanionCardRow row in Enum.GetValues<PetCompanionCardRow>())
            {
                float baseline = PetCompanionHudLayout.Baseline(row);
                Assert.True(baseline > previous, $"Строка {row} должна идти ниже предыдущей.");
                Assert.True(baseline > 0f && baseline <= frame.Height, $"Строка {row} выходит за карточку.");
                previous = baseline;
            }

            Assert.Throws<ArgumentOutOfRangeException>(() => PetCompanionHudLayout.Baseline((PetCompanionCardRow)99));

            // Текст и полосы потребностей не вылезают за правый край карточки.
            float textRight = frame.X + PetCompanionHudLayout.TextInsetX + PetCompanionHudLayout.TextWidth;
            Assert.True(textRight <= frame.Right, "Текст карточки выходит за правый край.");
            float barsRight = frame.X + PetCompanionHudLayout.TextInsetX
                + (PetCompanionHudLayout.BarW * 2f) + PetCompanionHudLayout.BarGap;
            Assert.True(barsRight <= frame.Right, "Полосы потребностей выходят за правый край.");

            // Заголовок и подпись настроения делят одну строку и не перекрываются.
            float titleRight = PetCompanionHudLayout.TextWidth - PetCompanionHudLayout.MoodW - PetCompanionHudLayout.MoodGap;
            Assert.True(titleRight > 0f, "Под имя питомца не остаётся места.");
        }
    }

    [Fact]
    public void HotkeyAndHintStrings_FitCardWidthWithoutEllipsis()
    {
        foreach (bool gamepad in new[] { false, true })
        {
            foreach (bool summoned in new[] { false, true })
            {
                AssertFits(PetCompanionHudText.Hotkeys(gamepad));
                AssertFits(PetCompanionHudText.SummonHint(gamepad, summoned));
            }

            AssertFits(PetCompanionHudText.NoPetHotkeys(gamepad));
        }

        // Регресс скриншота: «F11 питомник» печатается целиком.
        Assert.Contains("F11 питомник", PetCompanionHudText.Hotkeys(gamepad: false), StringComparison.Ordinal);
        Assert.Contains("питомник", PetCompanionHudText.Hotkeys(gamepad: true), StringComparison.Ordinal);
    }

    [Fact]
    public void StatusLine_KeepsSpecialAndFoodOnOneShortRow()
    {
        string ready = PetCompanionHudText.StatusLine(specialReady: true, special01: 1.0, food: 7);
        Assert.Equal("ОСОБАЯ: готова · ЕДА 7", ready);
        AssertFits(ready);

        string cooling = PetCompanionHudText.StatusLine(specialReady: false, special01: 0.424, food: 0);
        Assert.Equal("ОСОБАЯ: 42% · ЕДА 0", cooling);
        AssertFits(cooling);

        // Некорректные данные не должны ломать строку (NaN/∞ и отрицательная еда).
        string sanitized = PetCompanionHudText.StatusLine(specialReady: false, special01: double.NaN, food: -3);
        Assert.Equal("ОСОБАЯ: 0% · ЕДА 0", sanitized);
    }

    [Fact]
    public void Policy_HidesCardForAnyModalOrPanel()
    {
        // Всё спокойно — карточка видна.
        Assert.True(PetCompanionHudPolicy.ShouldShowCard(hasData: true, simulating: true, modalOpen: false, panelOpen: false));

        // Аркада, диалог, рынок, карта, пауза, настройки, путеводитель, фото, инвентарь.
        Assert.False(PetCompanionHudPolicy.ShouldShowCard(hasData: true, simulating: true, modalOpen: true, panelOpen: false));

        // Панель питомника.
        Assert.False(PetCompanionHudPolicy.ShouldShowCard(hasData: true, simulating: true, modalOpen: false, panelOpen: true));

        // Нет данных, симуляция на паузе, окно не в фокусе.
        Assert.False(PetCompanionHudPolicy.ShouldShowCard(hasData: false, simulating: true, modalOpen: false, panelOpen: false));
        Assert.False(PetCompanionHudPolicy.ShouldShowCard(hasData: true, simulating: false, modalOpen: false, panelOpen: false));
        Assert.False(PetCompanionHudPolicy.ShouldShowCard(hasData: true, simulating: true, modalOpen: false, panelOpen: false, appFocused: false));
    }

    [Fact]
    public void Policy_CardReturnsAfterPanelCloses()
    {
        // Открыли аркаду — карточка спряталась.
        Assert.False(PetCompanionHudPolicy.ShouldShowCard(hasData: true, simulating: true, modalOpen: true, panelOpen: false));

        // Закрыли — вернулась (без «залипания» скрытого состояния).
        Assert.True(PetCompanionHudPolicy.ShouldShowCard(hasData: true, simulating: true, modalOpen: false, panelOpen: false));

        // Открыли/закрыли питомник — та же история.
        Assert.False(PetCompanionHudPolicy.ShouldShowCard(hasData: true, simulating: true, modalOpen: true, panelOpen: true));
        Assert.True(PetCompanionHudPolicy.ShouldShowCard(hasData: true, simulating: true, modalOpen: false, panelOpen: false));
    }

    private static void AssertFits(string text)
    {
        Assert.False(string.IsNullOrWhiteSpace(text));
        Assert.True(
            PetCompanionHudLayout.FitsSingleLine(text, PetCompanionHudLayout.SmallFont),
            $"Строка «{text}» не влезает в карточку пета ({PetCompanionHudLayout.TextWidth:0} px) и обрежется.");
    }
}