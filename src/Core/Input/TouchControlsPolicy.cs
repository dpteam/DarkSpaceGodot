using System;

namespace DarkSpace.Core.Input;

/// <summary>
/// Признаки платформы, от которых зависит автоподключение тач-оверлея: есть ли сенсорный экран,
/// мобильная ли сборка и не работаем ли мы в headless-рантайме (CI, сервер, smoke-тест).
/// </summary>
/// <param name="TouchscreenAvailable">Устройство сообщает о наличии сенсорного экрана.</param>
/// <param name="MobileFeature">Сборка помечена мобильной подсказкой платформы (Android/iOS).</param>
/// <param name="Headless">Рантайм без окна и дисплея (headless/server).</param>
public readonly record struct TouchPlatformInfo(
    bool TouchscreenAvailable,
    bool MobileFeature,
    bool Headless)
{
    /// <summary>Обычный ПК без тача: оверлей выключен, пока пользователь не включит его сам.</summary>
    public static TouchPlatformInfo Desktop => new(false, false, false);

    /// <summary>Портативное/мобильное устройство с тачем: оверлей подключается автоматически.</summary>
    public static TouchPlatformInfo TouchDevice => new(true, true, false);

    /// <summary>Headless-рантайм: оверлей не подключается никогда.</summary>
    public static TouchPlatformInfo HeadlessRuntime => new(false, false, true);

    /// <summary>Есть ли сенсорный ввод (экран или мобильная сборка).</summary>
    public bool HasTouch => TouchscreenAvailable || MobileFeature;

    /// <summary>Нужен ли тач-оверлей на этой платформе автоматически (без учёта выбора пользователя).</summary>
    public bool AutoAttach => !Headless && HasTouch;
}

/// <summary>
/// Снимок состояния экрана для выбора режима и видимости тач-оверлея: контекст ввода,
/// идёт ли прогулка по поверхности, поднята ли экранная клавиатура и в фокусе ли окно.
/// </summary>
/// <param name="Context">Вершина стека контекстов ввода.</param>
/// <param name="SurfaceWalking">Игрок вышел из корабля на поверхность (бесшовный мир).</param>
/// <param name="VirtualKeyboardVisible">Экранная клавиатура перекрывает нижнюю часть экрана.</param>
/// <param name="AppFocused">Окно приложения в фокусе.</param>
public readonly record struct TouchOverlayState(
    InputContext Context,
    bool SurfaceWalking,
    bool VirtualKeyboardVisible,
    bool AppFocused)
{
    /// <summary>Полёт в фокусе, клавиатуры нет — базовое состояние для оверлея.</summary>
    public static TouchOverlayState Flight => new(InputContext.Flight, false, false, true);

    /// <summary>Прогулка по поверхности в фокусе.</summary>
    public static TouchOverlayState SurfaceWalk => new(InputContext.Flight, true, false, true);

    /// <summary>Хаб станции в фокусе.</summary>
    public static TouchOverlayState Hub => new(InputContext.StationRoam, false, false, true);
}

/// <summary>
/// Чистые правила автоподключения тач-оверлея: когда его подключать, в каком режиме показывать
/// (полёт/поверхность/хаб) и когда прятать (модальные панели, экранная клавиатура, потеря фокуса).
/// </summary>
/// <remarks>
/// Без движка, времени и случайности: адаптер в UI-слое только собирает <see cref="TouchPlatformInfo"/>
/// и <see cref="TouchOverlayState"/> из реальных источников и применяет результат к оверлею.
/// </remarks>
public static class TouchControlsPolicy
{
    /// <summary>
    /// Действующие настройки оверлея: сохранённая секция <c>touchControls</c> или, если её ещё нет,
    /// авто-значение по платформе (тач — включён, ПК — выключен). Возвращается копия.
    /// </summary>
    /// <param name="saved">Секция из <c>settings.json</c> (<see langword="null"/> — не настроено).</param>
    /// <param name="platform">Признаки платформы.</param>
    /// <returns>Нормализованная копия настроек.</returns>
    public static TouchControlsSettings Resolve(TouchControlsSettings? saved, TouchPlatformInfo platform)
    {
        TouchControlsSettings settings = saved?.Clone()
            ?? new TouchControlsSettings { Enabled = platform.AutoAttach };
        settings.Normalize();
        return settings;
    }

    /// <summary>Относится ли контекст к полётной части бесшовного мира (космос, посадка, прогулка, интерьер).</summary>
    /// <param name="context">Контекст ввода.</param>
    /// <returns><see langword="true"/> для полётных контекстов.</returns>
    public static bool IsFlightFamily(InputContext context) => context switch
    {
        InputContext.Flight or InputContext.FlightLanding or InputContext.FlightModal
            or InputContext.PhotoMode or InputContext.ShipInterior => true,
        _ => false,
    };

    /// <summary>
    /// Выбирает режим оверлея по контексту: прогулка по поверхности важнее полёта, хаб — это
    /// <see cref="InputContext.StationRoam"/> и площадка старта.
    /// </summary>
    /// <param name="context">Контекст ввода.</param>
    /// <param name="surfaceWalking">Идёт ли прогулка по поверхности.</param>
    /// <param name="mode">Режим оверлея.</param>
    /// <returns><see langword="true"/>, если в этом контексте оверлею есть что показывать.</returns>
    public static bool TryResolveMode(InputContext context, bool surfaceWalking, out TouchControlsMode mode)
    {
        // Модальные панели (пауза, сводка, палитра, фоторежим) перекрывают экран: оверлею там нечего делать.
        if (context.IsModal())
        {
            mode = TouchControlsMode.Flight;
            return false;
        }

        if (surfaceWalking && IsFlightFamily(context))
        {
            mode = TouchControlsMode.Surface;
            return true;
        }

        switch (context)
        {
            case InputContext.Flight:
            case InputContext.FlightLanding:
            case InputContext.ShipInterior:
                mode = TouchControlsMode.Flight;
                return true;
            case InputContext.StationRoam:
            case InputContext.StationLaunch:
                mode = TouchControlsMode.Hub;
                return true;
            default:
                // Меню, переходы, интро, модальные панели: оверлею нечего дублировать.
                mode = TouchControlsMode.Flight;
                return false;
        }
    }

    /// <summary>Режим оверлея для снимка состояния или <see langword="null"/>, если показывать нечего.</summary>
    /// <param name="state">Снимок состояния экрана.</param>
    /// <returns>Режим или <see langword="null"/>.</returns>
    public static TouchControlsMode? ModeFor(in TouchOverlayState state)
        => TryResolveMode(state.Context, state.SurfaceWalking, out TouchControlsMode mode) ? mode : null;

    /// <summary>
    /// Разрешено ли вообще показывать оверлей в этом состоянии: окно в фокусе, экранная
    /// клавиатура убрана, вершина стека не модальная.
    /// </summary>
    /// <param name="state">Снимок состояния экрана.</param>
    /// <returns><see langword="true"/>, если ничто не требует спрятать оверлей.</returns>
    public static bool IsOverlayAllowed(in TouchOverlayState state)
        => state.AppFocused
            && !state.VirtualKeyboardVisible
            && !state.Context.IsModal();

    /// <summary>
    /// Итоговое решение: подключать и показывать ли оверлей (учитывает настройку, платформу
    /// и текущее состояние экрана).
    /// </summary>
    /// <param name="state">Снимок состояния экрана.</param>
    /// <param name="settings">Сохранённая секция настроек (<see langword="null"/> — авто по платформе).</param>
    /// <param name="platform">Признаки платформы.</param>
    /// <returns><see langword="true"/>, если оверлей должен быть активен.</returns>
    public static bool ShouldActivate(
        in TouchOverlayState state,
        TouchControlsSettings? settings,
        TouchPlatformInfo platform)
        => ShouldActivate(state, Resolve(settings, platform).Enabled, platform);

    /// <summary>
    /// То же решение по уже разрешённому признаку «включено» — без выделения копии настроек
    /// (используется покадрово адаптером).
    /// </summary>
    /// <param name="state">Снимок состояния экрана.</param>
    /// <param name="enabled">Оверлей включён пользователем (или авто-значением платформы).</param>
    /// <param name="platform">Признаки платформы.</param>
    /// <returns><see langword="true"/>, если оверлей должен быть активен.</returns>
    public static bool ShouldActivate(in TouchOverlayState state, bool enabled, TouchPlatformInfo platform)
        => enabled
            && !platform.Headless
            && IsOverlayAllowed(state)
            && TryResolveMode(state.Context, state.SurfaceWalking, out _);
}