using System;
using DarkSpace.Core.Companion;
using DarkSpace.Core.Data;
using DarkSpace.Core.Utils;
using Godot;

namespace DarkSpace.Gameplay.Companion;

/// <summary>
/// Контроллер встречи с «Фанатом Архитектора» на станции: по редкому детерминированному
/// спавну <see cref="FanCompanionState.TryFindAtStation"/> прячет <see cref="FanCompanionView"/>
/// в тайнике, следит за близостью игрока, по взаимодействию вербует фаната (первая смешная
/// реплика через <see cref="Spoke"/>), после чего фанат следует за игроком.
/// </summary>
/// <remarks>
/// <para>
/// Не изменяет <c>StationHubView</c> и другие существующие файлы: интегратор добавляет
/// <see cref="FanCompanionEncounter"/> дочерним узлом к хабу (в начале координат станции),
/// вызывает <see cref="Configure"/> при входе на станцию и каждый кадр —
/// <see cref="UpdatePlayer"/>. Для взаимодействия по <c>E</c> интегратор либо добавляет
/// точку <c>npc:fan</c> в хаб (см. <c>docs/fan-companion.md</c>), либо вызывает
/// <see cref="Interact"/> при <see cref="CanInteract"/>.
/// </para>
/// <para>
/// Все случайности детерминированы от <c>(worldSeed, systemIndex)</c>; событий/сети внутри нет.
/// </para>
/// </remarks>
public partial class FanCompanionEncounter : Node3D
{
    /// <summary>Радиус взаимодействия/подсказки с фанатом, метры.</summary>
    public const float InteractRadius = 2.4f;

    /// <summary>Подпись промпта до вербовки (без клавиши).</summary>
    public const string RecruitPrompt = "Познакомиться: фанат Архитектора";

    /// <summary>Подпись промпта после вербовки (без клавиши).</summary>
    public const string TalkPrompt = "Поговорить с фанатом";

    private MarkovTextGenerator? _generator;
    private ulong _seed;
    private bool _configured;
    private bool _needsRecruitedPlacement;
    private Vector3 _lastPlayerPosition;
    private float _lastPlayerYaw;
    private bool _hasLastPlayer;

    /// <summary>Фанат сказал реплику (текст для чата/оверлея; подписчик решает, куда её вывести).</summary>
    public event Action<string>? Spoke;

    /// <summary>Фанат успешно завербован (по событию <see cref="Interact"/> рядом с ним).</summary>
    public event Action? Recruited;

    /// <summary>Тайник фаната раскрыт при <see cref="Configure"/> (редкий спавн сработал).</summary>
    public event Action<FanHideout>? Discovered;

    /// <summary>Состояние фаната (флаги «найден»/«завербован», тайник, снимок для сохранения).</summary>
    public FanCompanionState State { get; private set; } = new();

    /// <summary>Процедурная 3D-модель фаната (создаётся лениво в <see cref="Configure"/>).</summary>
    public FanCompanionView? View { get; private set; }

    /// <summary>Тайник, в котором фанат ждёт игрока (или <see langword="null"/>).</summary>
    public FanHideout? Hideout { get; private set; }

    /// <summary>Присутствует ли фанат на станции (сработал спавн или он уже завербован).</summary>
    public bool IsPresent { get; private set; }

    /// <summary>Завербован ли фанат (ходит за игроком).</summary>
    public bool IsRecruited => State.Recruited;

    /// <summary>Игрок сейчас в радиусе взаимодействия <see cref="InteractRadius"/>.</summary>
    public bool IsNear { get; private set; }

    /// <summary>Можно ли взаимодействовать с фанатом прямо сейчас (<see cref="IsPresent"/> и <see cref="IsNear"/>).</summary>
    public bool CanInteract => IsPresent && IsNear;

    /// <summary>Подпись промпта без клавиши (пусто, если взаимодействие недоступно).</summary>
    public string CurrentPrompt { get; private set; } = string.Empty;

    /// <summary>Готовая подсказка в стиле хаба (например, «[E] Познакомиться: фанат Архитектора»).</summary>
    public string PromptText => CanInteract ? $"[E] {CurrentPrompt}" : string.Empty;

    /// <summary>Мировой сид, переданный в <see cref="Configure"/>.</summary>
    public ulong WorldSeed { get; private set; }

    /// <summary>Индекс системы, переданный в <see cref="Configure"/> (-1 до настройки).</summary>
    public int SystemIndex { get; private set; } = -1;

    /// <inheritdoc />
    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
    }

    /// <summary>
    /// Настраивает встречу на станции: создаёт/настраивает модель, проверяет редкий спавн
    /// (или восстанавливает уже завербованного фаната) и прячет его в детерминированном тайнике.
    /// Повторный вызов (например, на другой станции) пересоздаёт состояние встречи без потери
    /// переданного <paramref name="state"/>; если <paramref name="state"/> не передан, используется
    /// собственный <see cref="State"/> (сбрасывается при новом Configure без состояния).
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="systemIndex">Индекс системы (≥ 0).</param>
    /// <param name="state">Внешнее состояние фаната (из сессии/сохранения) или <see langword="null"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="systemIndex"/> отрицателен.</exception>
    public void Configure(ulong worldSeed, int systemIndex, FanCompanionState? state = null)
    {
        if (systemIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(systemIndex), systemIndex, "Индекс системы не может быть отрицательным.");
        }

        WorldSeed = worldSeed;
        SystemIndex = systemIndex;
        State = state ?? new FanCompanionState();
        _seed = SeedHelper.Combine(worldSeed, SeedHelper.FromString("fan-companion-encounter"), unchecked((ulong)(uint)systemIndex));
        _generator = new MarkovTextGenerator();
        _configured = true;
        _needsRecruitedPlacement = false;
        _hasLastPlayer = false;
        IsNear = false;
        CurrentPrompt = string.Empty;

        EnsureView();
        FanCompanionView view = View!;
        view.Configure(_seed);

        Hideout = State.Hideout;
        if (State.Recruited)
        {
            IsPresent = true;
            _needsRecruitedPlacement = true;
            view.Show();
            return;
        }

        FanHideout? found = State.TryFindAtStation(worldSeed, systemIndex);
        if (found != null)
        {
            Hideout = found;
            IsPresent = true;
            view.PlaceAt(ToGodot(found.Position), found.YawRadians);
            view.Show();
            Discovered?.Invoke(found);
        }
        else
        {
            IsPresent = false;
            view.Hide();
        }
    }

    /// <summary>
    /// Обновляет позицию игрока: двигает фаната следом (если завербован), обновляет близость
    /// и подпись промпта. Вызывать каждый кадр из <c>_Process</c> интегратора (в прогулке по станции).
    /// </summary>
    /// <param name="playerPosition">Позиция игрока в локальных координатах станции.</param>
    /// <param name="playerFacingYaw">Направление взгляда игрока (радианы; в хабе обычно <c>CameraYaw + π</c>).</param>
    /// <param name="delta">Шаг времени, секунды.</param>
    public void UpdatePlayer(Vector3 playerPosition, float playerFacingYaw, double delta)
    {
        if (!_configured || View == null)
        {
            return;
        }

        _lastPlayerPosition = playerPosition;
        _lastPlayerYaw = playerFacingYaw;
        _hasLastPlayer = true;

        if (!IsPresent)
        {
            IsNear = false;
            CurrentPrompt = string.Empty;
            return;
        }

        if (State.Recruited)
        {
            if (_needsRecruitedPlacement)
            {
                PlaceBehindPlayer(playerPosition, playerFacingYaw);
                _needsRecruitedPlacement = false;
            }

            View.FollowTick(playerPosition, playerFacingYaw, delta);
            IsNear = PlanarDistanceSquared(playerPosition, View.FollowPosition) <= InteractRadius * InteractRadius;
            CurrentPrompt = IsNear ? TalkPrompt : string.Empty;
        }
        else if (Hideout != null)
        {
            IsNear = PlanarDistanceSquared(playerPosition, ToGodot(Hideout.Position)) <= InteractRadius * InteractRadius;
            CurrentPrompt = IsNear ? RecruitPrompt : string.Empty;
        }
        else
        {
            IsNear = false;
            CurrentPrompt = string.Empty;
        }
    }

    /// <summary>
    /// Взаимодействие с фанатом (клавиша <c>E</c> рядом с ним). До вербовки: вербует фаната,
    /// поднимает <see cref="Spoke"/> с первой репликой (контекст <c>found</c>) и <see cref="Recruited"/>,
    /// после чего фанат начинает следовать за игроком. После вербовки: фанат отвечает репликой
    /// (контекст <c>quiz</c>) через <see cref="Spoke"/>. Вне радиуса/без спавна — <see langword="false"/>.
    /// </summary>
    /// <returns><see langword="true"/>, если взаимодействие состоялось.</returns>
    public bool Interact()
    {
        if (!CanInteract || View == null || _generator == null)
        {
            return false;
        }

        if (!State.Recruited)
        {
            if (!State.Recruit())
            {
                return false;
            }

            Hideout = State.Hideout;
            _needsRecruitedPlacement = false;
            if (_hasLastPlayer)
            {
                PlaceBehindPlayer(_lastPlayerPosition, _lastPlayerYaw);
            }
            else
            {
                View.PlaceAt(View.FollowPosition);
            }

            CurrentPrompt = TalkPrompt;
            string line = _generator.ReactTo(FanEventTags.Found, _seed);
            Spoke?.Invoke(line);
            Recruited?.Invoke();
            return true;
        }

        string talk = _generator.ReactTo(FanEventTags.Quiz, _seed);
        Spoke?.Invoke(talk);
        return true;
    }

    /// <summary>
    /// Сгенерировать реплику фаната на произвольный контекст (<see cref="FanEventTags"/>) и
    /// поднять <see cref="Spoke"/>; возвращает текст. Удобно для событий полёта/станции
    /// (топливо, суперкруиз, Каскадёр, посадка, стыковка, случайная болтовня).
    /// </summary>
    /// <param name="eventTag">Тег события или алиас.</param>
    /// <returns>Готовая реплика.</returns>
    public string React(string eventTag)
    {
        _generator ??= new MarkovTextGenerator();
        string line = _generator.ReactTo(eventTag, _seed);
        Spoke?.Invoke(line);
        return line;
    }

    /// <summary>
    /// Сразу поставить завербованного фаната за спиной игрока (например, после загрузки
    /// сохранения или входа в хаб с уже завербованным фанатом, до первого <see cref="UpdatePlayer"/>).
    /// </summary>
    /// <param name="playerPosition">Позиция игрока.</param>
    /// <param name="playerFacingYaw">Направление взгляда игрока.</param>
    public void PlaceRecruitedAt(Vector3 playerPosition, float playerFacingYaw)
    {
        if (!_configured || View == null || !State.Recruited)
        {
            return;
        }

        IsPresent = true;
        _needsRecruitedPlacement = false;
        PlaceBehindPlayer(playerPosition, playerFacingYaw);
    }

    private void EnsureView()
    {
        if (View != null)
        {
            return;
        }

        View = new FanCompanionView { Name = "FanCompanionView" };
        AddChild(View);
    }

    private void PlaceBehindPlayer(Vector3 playerPosition, float playerFacingYaw)
    {
        if (View == null)
        {
            return;
        }

        float forwardX = Mathf.Sin(playerFacingYaw);
        float forwardZ = Mathf.Cos(playerFacingYaw);
        float rightX = Mathf.Cos(playerFacingYaw);
        float rightZ = -Mathf.Sin(playerFacingYaw);
        float back = View.FollowDistance;
        Vector3 anchor = new(
            playerPosition.X - (forwardX * back) + (rightX * -FanCompanionView.FollowSideOffset),
            playerPosition.Y,
            playerPosition.Z - (forwardZ * back) + (rightZ * -FanCompanionView.FollowSideOffset));
        float lookYaw = Mathf.Atan2(playerPosition.X - anchor.X, playerPosition.Z - anchor.Z);
        View.PlaceAt(anchor, lookYaw);
    }

    private static float PlanarDistanceSquared(Vector3 a, Vector3 b)
    {
        float dx = a.X - b.X;
        float dz = a.Z - b.Z;
        return (dx * dx) + (dz * dz);
    }

    private static Vector3 ToGodot(Vector3D position) => new((float)position.X, (float)position.Y, (float)position.Z);
}
