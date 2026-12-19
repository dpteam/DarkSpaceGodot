namespace DarkSpace.Core.UI;

/// <summary>
/// Единый порядок CanvasLayer для HUD и модалок в логической сетке 640×480.
/// </summary>
/// <remarks>
/// <para>
/// Слои были рассыпаны константами по владельцам: HUD хаба жил на 10, аркада и панели
/// хаба — на 20, карточка компаньона — на 23, и поэтому карточка пета рисовалась поверх
/// панели аркады. Модель собирает порядок в одном месте: фоновый HUD всегда ниже модалок,
/// вложенная модалка (питомник) — выше панелей хаба, а служебные слои (пауза, инструменты,
/// варп, PS1-эффекты) — ещё выше.
/// </para>
/// <para>
/// Правило для новых оверлеев: постоянный HUD — до <see cref="Onboarding"/>, любые панели,
/// перехватывающие ввод, — от <see cref="StationModal"/> и выше. Ни один фоновый HUD
/// не должен ставиться выше модального слоя.
/// </para>
/// </remarks>
public static class HudLayerOrder
{
    /// <summary>Фоновый HUD мира/хаба (карточки станции, подсказки, чат).</summary>
    public const int WorldHud = 10;

    /// <summary>Постоянные HUD-карточки поверх фонового HUD, но под онбордингом и модалками.</summary>
    public const int WorldHudCard = 11;

    /// <summary>Интерфейс прогулки внутри корабля.</summary>
    public const int ShipInterior = 12;

    /// <summary>Карточки онбординга/обучения: выше фонового HUD, ниже модалок.</summary>
    public const int Onboarding = 19;

    /// <summary>Модальные панели хаба: диалог, рынок, карта, путеводитель, аркада, стол аркады.</summary>
    public const int StationModal = 20;

    /// <summary>Вложенная модалка поверх панелей хаба (панель питомника).</summary>
    public const int StationModalPanel = 24;

    /// <summary>Пауза в доке, экран рангов и прочие системные меню.</summary>
    public const int Pause = 30;

    /// <summary>Пауза внутри корабля (перекрывает интерфейс интерьера).</summary>
    public const int InteriorPause = 31;

    /// <summary>Инструментальные оверлеи: тач-управление, дневник, фоторежим.</summary>
    public const int Tools = 40;

    /// <summary>Варп-переход и прочие полноэкранные переходы.</summary>
    public const int Warp = 90;

    /// <summary>Пост-эффекты (PS1-развёртка), всегда сверху.</summary>
    public const int Effects = 100;
}