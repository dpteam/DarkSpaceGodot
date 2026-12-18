using System;
using System.Collections.Generic;
using DarkSpace.Core.Cheats.SecretCodes;
using DarkSpace.Core.Input;
using DarkSpace.Core.PlayerEditor;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.Gameplay;
using DarkSpace.UI.Gameplay;
using DarkSpace.UI.Input;
using DarkSpace.UI.Menus;
using DarkSpace.UI.Net;
using Godot;

namespace DarkSpace.UI.Overlays;

/// <summary>
/// Мост секретных кодов в полёт и хаб: ставит <see cref="SecretCodeOverlay"/> на корень дерева,
/// держит контекст допуска (одиночная игра/сеть, блокировка ввода, сид, актор) и безопасно
/// применяет эффекты-интенты через <see cref="SecretEffectRouting"/>.
/// </summary>
/// <remarks>
/// <para>
/// Оверлей — представление: он рисует буфер, подсказки и аудит, но не мутирует мир. Мост решает,
/// <em>куда</em> отдать эффект: косметика идёт в профиль пилота, тема — в акцент оверлея,
/// отладочный оверлей — в <see cref="DiagnosticsOverlay"/>, сообщения и игрушки — в тост/баннер
/// хоста, флаги песочницы — в запрос слою мира (сам мост песочницу не включает).
/// </para>
/// <para>
/// Правила: коды работают только в одиночной игре (в сети, включая хост, ядро отвечает
/// <see cref="SecretCodeDenialReason.MultiplayerNotAllowed"/>), а <c>F9</c> не отбирается у чата,
/// диалогов и паузы. Пока оверлей открыт, мост держит модальный контекст
/// (<see cref="InputContext.FlightModal"/> / <see cref="InputContext.StationModal"/>), чтобы буквы
/// кода не управляли кораблём. Состояние кодов живёт в памяти сессии и сбрасывается при смене мира.
/// </para>
/// <para>
/// Бесшовный мир: мост и оверлей — слои поверх того же мира, без подмены сцены и телепортов;
/// переключение полёт ↔ хаб лишь переустанавливает сид/актор и хост-баннер.
/// </para>
/// </remarks>
public partial class SecretCodeBridge : Node
{
    /// <summary>Слой CanvasLayer: выше игрового HUD (1..40), ниже диагностики (92) и PS1 (100).</summary>
    public const int LayerIndex = 91;

    /// <summary>Идентификатор актора по умолчанию (локальный пилот вне профиля).</summary>
    public const string DefaultActorId = "pilot";

    private const string LayerName = "SecretCodeLayer";
    private const string BridgeName = "SecretCodeBridge";
    private const string OverlayName = "SecretCodeOverlay";
    private const string LogCategory = "SecretCodes";

    private readonly List<string> _sandboxFlags = new();
    private readonly List<string> _toys = new();
    private readonly List<string> _cosmetics = new();
    private Node? _bannerOwner;
    private Action<string>? _bannerSink;
    private bool _modalPushed;
    private InputContext _modalContext;

    /// <summary>Единственный установленный мост или <see langword="null"/>.</summary>
    public static SecretCodeBridge? Instance { get; private set; }

    /// <summary>Оверлей секретных кодов (создаётся мостом).</summary>
    public SecretCodeOverlay Overlay { get; private set; } = null!;

    /// <summary>Активный каталог кодов.</summary>
    public SecretCodeCatalog Catalog => Overlay.Catalog;

    /// <summary>Идёт одиночная игра (в сети/кооперативе коды запрещены).</summary>
    public bool SinglePlayer { get; private set; } = true;

    /// <summary>Разрешены ли секретные коды настройками/политикой.</summary>
    public bool SecretCodesEnabled { get; set; } = true;

    /// <summary>Запрошенные флаги песочницы (контракт для слоя мира; мост её не включает).</summary>
    public IReadOnlyList<string> SandboxFlags => _sandboxFlags;

    /// <summary>Запрошенные игрушки (контракт для слоя мира; мост их не спавнит).</summary>
    public IReadOnlyList<string> SpawnedToys => _toys;

    /// <summary>Выданные секретными кодами ключи косметики.</summary>
    public IReadOnlyList<string> Cosmetics => _cosmetics;

    /// <summary>Тема акцента, включённая кодом.</summary>
    public SecretCodeTheme Theme { get; private set; } = SecretCodeTheme.Default;

    /// <summary>Мировой сид текущего контекста (для аудита и подсказок).</summary>
    public ulong WorldSeed { get; private set; }

    /// <summary>Идентификатор актора текущего контекста (для аудита).</summary>
    public string ActorId { get; private set; } = DefaultActorId;

    /// <summary>Помечен ли прогресс достижений как затронутый читом.</summary>
    public bool AchievementsDisabled => Overlay.State.AchievementsDisabled;

    /// <summary>Активна ли песочница: режим старта или запрошенный кодом флаг.</summary>
    public bool SandboxActive => (GameContext.CurrentStartPlan?.IsSandbox ?? false) || _sandboxFlags.Count > 0;

    /// <summary>
    /// Гарантирует наличие моста и оверлея в корне дерева и возвращает мост.
    /// </summary>
    /// <param name="context">Любой узел в дереве (полёт, хаб, меню).</param>
    /// <returns>Существующий или только что созданный мост.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="context"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">Узел вне дерева Godot.</exception>
    public static SecretCodeBridge EnsureInstalled(Node context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (Instance is { } existing && GodotObject.IsInstanceValid(existing))
        {
            return existing;
        }

        Node? root = context.GetTree()?.Root;
        if (root is null)
        {
            throw new InvalidOperationException("Мост секретных кодов нельзя создать вне дерева Godot.");
        }

        var layer = new CanvasLayer { Name = LayerName, Layer = LayerIndex };
        var bridge = new SecretCodeBridge { Name = BridgeName };
        bridge.Setup();
        layer.AddChild(bridge);
        Instance = bridge;
        // Хост может ещё добавлять детей в _Ready: вставку в корень откладываем на ближайший кадр.
        root.CallDeferred(Node.MethodName.AddChild, layer);
        return bridge;
    }

    /// <summary>
    /// Настраивает контекст мира: сид и актор. Смена сида означает новый мир — состояние кодов
    /// (найденное, переключатели, флаг достижений) сбрасывается, чтобы не тянуть чит в новый забег.
    /// </summary>
    /// <param name="worldSeed">Мировой сид активного мира.</param>
    /// <param name="actorId">Идентификатор пилота для аудита (пустой → <see cref="DefaultActorId"/>).</param>
    /// <param name="startNewWorld">
    /// Начинается новый забег/мир: состояние кодов и эффектов сбрасывается независимо от сида.
    /// Переходы внутри сессии (полёт ↔ хаб) передают <see langword="false"/>.
    /// </param>
    public void Configure(ulong worldSeed, string actorId = DefaultActorId, bool startNewWorld = false)
    {
        bool newWorld = startNewWorld || worldSeed != WorldSeed;
        ActorId = string.IsNullOrWhiteSpace(actorId) ? DefaultActorId : actorId.Trim();
        WorldSeed = worldSeed;
        Overlay.Configure(newWorld ? null : Overlay.State, worldSeed, ActorId);
        if (newWorld)
        {
            ResetAppliedEffects();
        }
    }

    /// <summary>
    /// Назначает получателя коротких баннеров/тостов хоста (полёт — лента уведомлений, хаб — плашка).
    /// </summary>
    /// <param name="owner">Узел-владелец подписки; после его освобождения баннер отключается.</param>
    /// <param name="sink">Приёмник текста (может быть <see langword="null"/>, чтобы отключить).</param>
    public void SetBanner(Node owner, Action<string>? sink)
    {
        _bannerOwner = owner;
        _bannerSink = sink;
    }

    /// <inheritdoc />
    public override void _Ready()
    {
        Setup();
        Instance = this;
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (Overlay is null)
        {
            return;
        }

        SinglePlayer = NetSession.Instance is null || NetSession.Instance.Mode == NetSessionMode.Off;
        SyncModalContext(Overlay.IsOpen);
        Overlay.SinglePlayer = SinglePlayer;
        Overlay.SecretCodesEnabled = SecretCodesEnabled;
        Overlay.InputBlocked = !AllowsFlightInput();
        Overlay.SandboxActive = SandboxActive;
        Overlay.WorldSeed = WorldSeed;
        Overlay.ActorId = ActorId;
        Overlay.AccentTheme = Theme;
        // Флаг «без достижений» — часть состояния кодов: замораживаем прогресс ровно пока он стоит.
        Achievements.Suppressed = Overlay.State.AchievementsDisabled;
    }

    private void Setup()
    {
        if (Overlay is not null)
        {
            return;
        }

        Overlay = new SecretCodeOverlay { Name = OverlayName };
        Overlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(Overlay);
        Overlay.RedemptionResolved += OnRedemptionResolved;
        // Контекст (сеть/блокировка ввода) должен обновляться и на паузе, когда мир заморожен.
        ProcessMode = ProcessModeEnum.Always;
    }

    private void OnRedemptionResolved(SecretCodeRedemption redemption)
    {
        if (redemption is null || !redemption.Accepted || redemption.Effect is null)
        {
            return;
        }

        SecretEffectCommand command = SecretEffectRouting.Route(redemption.Effect, BuildContext());
        if (!command.IsAllowed)
        {
            Log.Info(LogCategory, $"Эффект «{redemption.CodeId}» не применён: {command.Reason}.");
            return;
        }

        string banner = Apply(command);
        if (banner.Length > 0)
        {
            ShowBanner(banner);
        }
    }

    private SecretCodeContext BuildContext() => new()
    {
        IsSinglePlayer = SinglePlayer,
        SecretCodesEnabled = SecretCodesEnabled,
        InputBlocked = !AllowsFlightInput(),
        SandboxActive = SandboxActive,
        WorldSeed = WorldSeed,
        ActorId = ActorId,
    };

    private string Apply(SecretEffectCommand command)
    {
        switch (command.Target)
        {
            case SecretEffectTarget.Cosmetic:
                return ApplyCosmetic(command);
            case SecretEffectTarget.Theme:
                Theme = SecretCodeThemes.FromKey(command.Key);
                Log.Info(LogCategory, $"Тема интерфейса: {command.Key}.");
                return "ТЕМА: " + SecretCodeThemes.Title(Theme);
            case SecretEffectTarget.DebugOverlay:
                return ApplyDebugOverlay(command);
            case SecretEffectTarget.SandboxFlag:
                Remember(_sandboxFlags, command.Key);
                Log.Info(LogCategory, $"Запрошен флаг песочницы: {command.Key}.");
                return "ФЛАГ ПЕСОЧНИЦЫ: " + command.Key;
            case SecretEffectTarget.Message:
                return command.Text;
            case SecretEffectTarget.Toy:
                Remember(_toys, command.Key);
                Log.Info(LogCategory, $"Запрошена игрушка: {command.Key}.");
                return "ИГРУШКА: " + command.Key;
            default:
                return string.Empty;
        }
    }

    private string ApplyCosmetic(SecretEffectCommand command)
    {
        SecretCosmeticItem? item = SecretCosmeticsCatalog.Find(command.Key);
        if (item is null)
        {
            Log.Info(LogCategory, $"Косметика «{command.Key}» неизвестна каталогу — эффект пропущен.");
            return "КОСМЕТИКА: ключ не найден";
        }

        SecretAcquireResult result = PlayerProfileStore.AcquireSecret(item.Key);
        if (result == SecretAcquireResult.Unknown)
        {
            return "КОСМЕТИКА: " + item.Title + " (не выдана)";
        }

        Remember(_cosmetics, item.Key);
        Log.Info(LogCategory, $"Косметика по коду: «{item.Title}» ({item.Key}), {result}.");
        return result == SecretAcquireResult.Duplicate
            ? "КОСМЕТИКА УЖЕ ЕСТЬ: " + item.Title
            : "КОСМЕТИКА: " + item.Title + " · надень в редакторе пилота";
    }

    private string ApplyDebugOverlay(SecretEffectCommand command)
    {
        // В сети и при заблокированном вводе маршрутизатор уже отклонил команду, поэтому здесь
        // переключаем штатный диагностический журнал (он сам решает про паузу мира).
        DiagnosticsOverlay overlay = DiagnosticsOverlay.EnsureInstalled(Overlay);
        if (command.Enabled)
        {
            overlay.Open();
        }
        else
        {
            overlay.Close();
        }

        Log.Info(LogCategory, $"Отладочный оверлей: {(command.Enabled ? "вкл" : "выкл")}.");
        return command.Enabled ? "ОТЛАДОЧНЫЙ ОВЕРЛЕЙ: ВКЛ" : "ОТЛАДОЧНЫЙ ОВЕРЛЕЙ: ВЫКЛ";
    }

    private void ResetAppliedEffects()
    {
        Theme = SecretCodeTheme.Default;
        _sandboxFlags.Clear();
        _toys.Clear();
        _cosmetics.Clear();
        Achievements.Suppressed = false;
        Log.Info(LogCategory, "Новый мир: состояние секретных кодов и эффектов сброшено.");
    }

    private void ShowBanner(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        if (_bannerSink is not null && _bannerOwner is not null && GodotObject.IsInstanceValid(_bannerOwner))
        {
            _bannerSink(text);
            return;
        }

        // Хост ушёл из дерева (полёт → меню): подписку не держим, чтобы не звать мёртвый узел.
        _bannerSink = null;
        _bannerOwner = null;
    }

    private static void Remember(List<string> values, string key)
    {
        for (int i = 0; i < values.Count; i++)
        {
            if (string.Equals(values[i], key, StringComparison.Ordinal))
            {
                return;
            }
        }

        values.Add(key);
    }

    private bool AllowsFlightInput()
    {
        if (Controls.Instance is null)
        {
            return true;
        }

        InputContext current = Controls.Current;
        if (_modalPushed && current == _modalContext)
        {
            // Свой модальный контекст не должен запрещать ввод кодов: он лишь гасит полёт/хаб.
            return true;
        }

        return current is InputContext.Flight or InputContext.FlightLanding
            or InputContext.ShipInterior or InputContext.StationRoam;
    }

    private void SyncModalContext(bool isOpen)
    {
        if (Controls.Instance is null)
        {
            _modalPushed = false;
            return;
        }

        if (isOpen && _modalPushed && !Controls.Contains(_modalContext))
        {
            // Смена сцены/Reset очистили стек: наш контекст потерян, не считаем его активным.
            _modalPushed = false;
        }

        if (isOpen && !_modalPushed)
        {
            InputContext current = Controls.Current;
            if (current is not (InputContext.Flight or InputContext.FlightLanding
                or InputContext.ShipInterior or InputContext.StationRoam))
            {
                return;
            }

            // Оверлей открыт — временно гасим управление кораблём/прогулкой тем же типом
            // модального контекста, что используют штатные панели (иначе буквы кода = тяга).
            _modalContext = current == InputContext.StationRoam
                ? InputContext.StationModal
                : InputContext.FlightModal;
            Controls.Push(_modalContext);
            _modalPushed = true;
            return;
        }

        if (!isOpen && _modalPushed)
        {
            // Поверх могла лечь чужая пауза (F3): снимаем только когда наш контекст снова верхний.
            if (Controls.In(_modalContext))
            {
                Controls.Pop(_modalContext);
            }

            if (!Controls.Contains(_modalContext))
            {
                _modalPushed = false;
            }
        }
    }
}