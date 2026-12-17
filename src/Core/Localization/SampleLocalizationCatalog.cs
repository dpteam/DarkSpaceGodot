namespace DarkSpace.Core.Localization;

/// <summary>
/// Демонстрационный каталог ключевых фраз UI и игры на RU / EN / LT / PL.
/// </summary>
/// <remarks>
/// Phase 1 не мигрирует существующие захардкоженные строки: каталог служит эталоном
/// формата, образцом для переводов сообществом, источником данных для панели-превью
/// и фикстурой unit-тестов. Каталог детерминирован и содержит все формы множественного
/// числа, требуемые правилами каждого языка.
/// </remarks>
public static class SampleLocalizationCatalog
{
    /// <summary>Создаёт новый экземпляр демонстрационного каталога.</summary>
    /// <returns>Каталог с образцами фраз RU/EN/LT/PL.</returns>
    public static LocalizationCatalog Create()
    {
        var builder = new LocalizationCatalogBuilder();

        AddAll(builder, "menu.start", "Начать", "Start", "Pradėti", "Rozpocznij");
        AddAll(builder, "menu.continue", "Продолжить", "Continue", "Tęsti", "Kontynuuj");
        AddAll(builder, "menu.new_game", "Новая игра", "New Game", "Naujas žaidimas", "Nowa gra");
        AddAll(builder, "menu.load_game", "Загрузить игру", "Load Game", "Įkelti žaidimą", "Wczytaj grę");
        AddAll(builder, "menu.settings", "Настройки", "Settings", "Nustatymai", "Ustawienia");
        AddAll(builder, "menu.language", "Язык", "Language", "Kalba", "Język");
        AddAll(builder, "menu.quit", "Выход", "Quit", "Išeiti", "Wyjście");

        AddAll(builder, "pause.title", "ПАУЗА", "PAUSED", "PAUZĖ", "PAUZA");
        AddAll(builder, "pause.resume", "Продолжить", "Resume", "Tęsti", "Wznów");

        AddAll(builder, "hud.fuel", "Топливо", "Fuel", "Kuras", "Paliwo");
        AddAll(builder, "hud.hull", "Корпус", "Hull", "Korpusas", "Kadłub");
        AddAll(builder, "hud.credits", "Кредиты", "Credits", "Kreditai", "Kredyty");
        AddAll(builder, "hud.speed", "Скорость", "Speed", "Greitis", "Prędkość");
        AddAll(builder, "hud.target", "Цель", "Target", "Taikinys", "Cel");
        AddAll(builder, "hud.danger_heat", "ПЕРЕГРЕВ", "OVERHEAT", "PERKARŠTIS", "PRZEGRZANIE");
        AddAll(builder, "hud.low_fuel", "МАЛО ТОПЛИВА", "LOW FUEL", "MAŽAI KURO", "MAŁO PALIWA");

        AddAll(builder, "station.dock", "Стыковка", "Dock", "Dokavimas", "Dokowanie");
        AddAll(builder, "station.undock", "Отстыковка", "Undock", "Išplaukimas", "Odcumowanie");
        AddAll(builder, "station.trade", "Торговля", "Trade", "Prekyba", "Handel");
        AddAll(
            builder,
            "station.mission_board",
            "Доска заказов",
            "Mission Board",
            "Užsakymų lenta",
            "Tablica zleceń");

        AddAll(builder, "guide.title", "Путеводитель", "Guide", "Vadovas", "Przewodnik");
        AddAll(
            builder,
            "dialog.greeting",
            "Добро пожаловать на станцию, пилот.",
            "Welcome to the station, pilot.",
            "Sveiki atvykę į stotį, pilotai.",
            "Witaj na stacji, pilocie.");
        AddAll(builder, "save.saved", "Игра сохранена.", "Game saved.", "Žaidimas įrašytas.", "Gra zapisana.");
        AddAll(builder, "travel.eta", "Прибытие через {0} с.", "Arrival in {0} s.", "Atvykimas po {0} s.", "Przybycie za {0} s.");
        AddAll(builder, "trade.buy", "Купить", "Buy", "Pirkti", "Kup");
        AddAll(builder, "trade.sell", "Продать", "Sell", "Parduoti", "Sprzedaj");
        AddAll(builder, "pilot.reputation", "Репутация", "Reputation", "Reputacija", "Reputacja");
        AddAll(builder, "cargo.title", "Трюм", "Cargo Hold", "Krovinio skyrius", "Ładownia");
        AddAll(builder, "cargo.units", "{0} ед.", "{0} units", "{0} vnt.", "{0} jedn.");
        AddAll(builder, "ship.name", "Корабль: {0}", "Ship: {0}", "Laivas: {0}", "Statek: {0}");
        AddAll(builder, "system.arrived", "Система {0} — {1}", "System {0} — {1}", "Sistema {0} — {1}", "System {0} — {1}");
        AddAll(builder, "radio.signal_lost", "Сигнал потерян.", "Signal lost.", "Signalas prarastas.", "Sygnał utracony.");
        AddAll(builder, "settings.apply", "Применить", "Apply", "Taikyti", "Zastosuj");
        AddAll(builder, "settings.back", "Назад", "Back", "Atgal", "Wstecz");
        AddAll(builder, "common.yes", "Да", "Yes", "Taip", "Tak");
        AddAll(builder, "common.no", "Нет", "No", "Ne", "Nie");
        AddAll(builder, "common.close", "Закрыть", "Close", "Uždaryti", "Zamknij");
        AddAll(builder, "common.cancel", "Отмена", "Cancel", "Atšaukti", "Anuluj");
        AddAll(builder, "space.scan_result", "Сканирование завершено.", "Scan complete.", "Skenavimas baigtas.", "Skanowanie zakończone.");
        AddAll(builder, "mission.accepted", "Задание принято: {0}", "Mission accepted: {0}", "Užsakymas priimtas: {0}", "Misja przyjęta: {0}");

        AddPlurals(
            builder,
            "hud.ships_count",
            ru: ("{0} корабль", "{0} корабля", "{0} кораблей", "{0} корабля"),
            en: ("{0} ship", null, null, "{0} ships"),
            lt: ("{0} laivas", "{0} laivai", "{0} laivo", "{0} laivų"),
            pl: ("{0} statek", "{0} statki", "{0} statków", "{0} statku"));

        AddPlurals(
            builder,
            "cargo.crates_count",
            ru: ("{0} контейнер", "{0} контейнера", "{0} контейнеров", "{0} контейнера"),
            en: ("{0} crate", null, null, "{0} crates"),
            lt: ("{0} konteineris", "{0} konteineriai", "{0} konteinerio", "{0} konteinerių"),
            pl: ("{0} kontener", "{0} kontenery", "{0} kontenerów", "{0} kontenera"));

        AddPlurals(
            builder,
            "station.days_remaining",
            ru: ("{0} день", "{0} дня", "{0} дней", "{0} дня"),
            en: ("{0} day", null, null, "{0} days"),
            lt: ("{0} diena", "{0} dienos", "{0} dienos", "{0} dienų"),
            pl: ("{0} dzień", "{0} dni", "{0} dni", "{0} dnia"));

        AddPlurals(
            builder,
            "mission.beacons",
            ru: ("{0} маяк", "{0} маяка", "{0} маяков", "{0} маяка"),
            en: ("{0} beacon", null, null, "{0} beacons"),
            lt: ("{0} švyturys", "{0} švyturiai", "{0} švyturio", "{0} švyturių"),
            pl: ("{0} boja", "{0} boje", "{0} boi", "{0} boi"));

        return builder.Build();
    }

    /// <summary>Возвращает число ключей демонстрационного каталога.</summary>
    public static int KeyCount => Create().Count;

    private static void AddAll(
        LocalizationCatalogBuilder builder,
        string key,
        string ru,
        string en,
        string lt,
        string pl)
    {
        builder.AddText(key, GameLanguage.Ru, ru);
        builder.AddText(key, GameLanguage.En, en);
        builder.AddText(key, GameLanguage.Lt, lt);
        builder.AddText(key, GameLanguage.Pl, pl);
    }

    private static void AddPlurals(
        LocalizationCatalogBuilder builder,
        string key,
        (string One, string? Few, string? Many, string Other) ru,
        (string One, string? Few, string? Many, string Other) en,
        (string One, string? Few, string? Many, string Other) lt,
        (string One, string? Few, string? Many, string Other) pl)
    {
        AddPluralLanguage(builder, key, GameLanguage.Ru, ru);
        AddPluralLanguage(builder, key, GameLanguage.En, en);
        AddPluralLanguage(builder, key, GameLanguage.Lt, lt);
        AddPluralLanguage(builder, key, GameLanguage.Pl, pl);
    }

    private static void AddPluralLanguage(
        LocalizationCatalogBuilder builder,
        string key,
        GameLanguage language,
        (string One, string? Few, string? Many, string Other) forms)
    {
        builder.AddPlural(key, language, PluralCategory.One, forms.One);
        if (forms.Few is not null)
        {
            builder.AddPlural(key, language, PluralCategory.Few, forms.Few);
        }

        if (forms.Many is not null)
        {
            builder.AddPlural(key, language, PluralCategory.Many, forms.Many);
        }

        builder.AddPlural(key, language, PluralCategory.Other, forms.Other);
    }
}
