using DarkSpace.Core.Data;
using DarkSpace.Core.Data.Save;
using DarkSpace.Core.Inventory;
using DarkSpace.Core.Surface;

namespace DarkSpace.Core.Simulation;

/// <summary>Состояние вылазки одного корабля. Прогулка и расход скафандра идут по часам симуляции.</summary>
internal sealed class Expedition
{
    private readonly Dictionary<ulong, ulong> _depletedSites;
    private readonly SurfacePresence _presence = new();
    private SurfaceLayout? _site;
    private double _planetTemperature;
    private SurfaceWalkInput _movement;
    private EnvironmentProfile? _environment;
    private ulong _collectedMask;
    private long _revision;
    private ExpeditionSnapshot? _snapshot;

    internal InventorySystem Items { get; }
    internal bool Outside => _presence.IsWalking;

    internal Expedition(ExpeditionSaveState? saved)
    {
        _depletedSites = saved is null ? new() : new(saved.DepletedSites);
        Items = saved is null ? StarterKit.CreateNewGame() : InventorySystem.FromSave(saved.Inventory);
        Items.Survival.AirConverterActive = false;
        Items.Survival.SuitSealed = true;
        if (saved is null)
        {
            // Стартовые слоты: мультитул, аптечка, батарея и резервный баллон.
            for (int slot = 0; slot < PlayerInventory.QuickSlotCount; slot++)
            {
                Items.Personal.EquipQuickSlot(slot, slot);
            }
        }
    }

    internal ExpeditionSaveState Save() => new()
    {
        Inventory = Items.CaptureSave(),
        DepletedSites = new(_depletedSites),
    };

    internal ExpeditionSnapshot Capture()
    {
        // Содержимое слотов неизменно между командами, не копируем его на каждом тике прогулки.
        if (_snapshot is null)
        {
            PlayerInventory pack = Items.Personal;
            _snapshot = new ExpeditionSnapshot(
                ContainerSnapshot.From(pack.Container), ContainerSnapshot.From(Items.ShipHold),
                Array.AsReadOnly(pack.QuickSlots.ToArray()), pack.ActiveToolSlot, pack.ActiveToolMode,
                SurvivalSnapshot.From(Items.Survival), Outside, default, _environment, _collectedMask, _revision);
        }

        if (!Outside)
        {
            return _snapshot;
        }

        SurfaceWalker walker = _presence.Walker;
        return _snapshot with
        {
            Survival = SurvivalSnapshot.From(Items.Survival),
            Walker = new WalkerSnapshot(walker.X, walker.Y, walker.Z, walker.FacingYaw,
                walker.HorizontalSpeed, walker.VelocityY, walker.Grounded),
            Environment = _environment,
        };
    }

    internal void Changed()
    {
        _revision++;
        _snapshot = null;
    }

    internal void Land(PlanetData planet, LandingSnapshot landing)
    {
        _site = SurfaceLayoutGenerator.Create(planet.Seed, planet.Type, landing.SurfaceGravityG,
            landing.SiteSeed, landing.SiteKind);
        _planetTemperature = planet.TemperatureCelsius;
        _collectedMask = _depletedSites.GetValueOrDefault(landing.SiteSeed);
        _presence.ResetExploration();
        for (int i = 0; i < _site.Points.Count; i++)
        {
            if ((_collectedMask & (1UL << i)) != 0)
            {
                _presence.Exploration.MarkCollected(_site.Points[i].Id);
            }
        }

        _snapshot = null;
    }

    internal void LeaveSite()
    {
        EndWalk();
        _site = null;
        _collectedMask = 0;
        _snapshot = null;
    }

    internal bool TryExitShip()
    {
        if (_site is null || !_presence.EnterWalk(_site))
        {
            return false;
        }

        _snapshot = null;
        return true;
    }

    internal bool TryBoard()
    {
        if (_site is null || _presence.FindCandidate(_site) is not { Kind: SurfaceInteractKind.Ship })
        {
            return false;
        }

        EndWalk();
        return true;
    }

    internal void EndWalk()
    {
        if (!_presence.ExitWalk())
        {
            return;
        }

        _movement = default;
        _environment = null;
        SurvivalState suit = Items.Survival;
        suit.AirConverterActive = false;
        suit.SuitSealed = true;
        suit.OxygenSeconds = suit.MaxOxygenSeconds;
        suit.SuitEnergy = suit.MaxSuitEnergy;
        suit.BodyTemperatureC = SurvivalState.NormalBodyTemperatureC;
        Changed();
    }

    internal void BeginNextRun()
    {
        Items.Survival.Health = SurvivalState.MaxHealthValue;
        Items.Survival.RadiationDose = 0;
        Items.Survival.ContaminationBq = 0;
        Changed();
    }

    internal void SetMovement(SurfaceWalkInput input)
    {
        if (!Outside || !double.IsFinite(input.CameraYaw)
            || !double.IsFinite(input.MoveX) || !double.IsFinite(input.MoveForward))
        {
            return;
        }

        // Несколько кадров ввода могут прийти до одного тика, прыжок не должен затеряться.
        _movement = input with
        {
            MoveX = Math.Clamp(input.MoveX, -1, 1),
            MoveForward = Math.Clamp(input.MoveForward, -1, 1),
            JumpPressed = input.JumpPressed || _movement.JumpPressed,
        };
    }

    internal SurvivalTickResult Advance(double time, double dt)
    {
        SurfaceLayout site = _site!;
        _presence.Step(site, _movement, dt);
        _movement = _movement with { JumpPressed = false };
        EnvironmentProfile ambient = EnvironmentTable.Resolve(
            site.PlanetType, _planetTemperature, site.GravityG, site.SiteSeed, time);
        SurfaceWalker pilot = _presence.Walker;
        SuitHazardGear gear = SurfaceHazardModel.DetectGear(Items.Personal.Container);
        SurfaceHazardState hazard = SurfaceHazardModel.Evaluate(
            ambient,
            site,
            pilot.X,
            pilot.Z,
            Items.Survival,
            gear);
        // В снимок и в тик идёт локальный профиль: у лавы жарче, у кислоты токсичнее, у разлива радиация выше.
        _environment = hazard.Environment;
        SurvivalChemistryState chemistry = SurvivalChemistry.Evaluate(
            _environment, Items.Survival, gear, Items.Personal.Slots);
        SurvivalTickResult result = Items.TickSurvival(_environment, dt, site.SiteSeed, hazard, chemistry);
        if (result.Evacuated)
        {
            EndWalk();
        }

        return result;
    }

    internal InventoryResult Collect(int index)
    {
        if (_site is null || (uint)index >= (uint)_site.Points.Count
            || _presence.FindCandidate(_site) is not { Collectible: true } target
            || target.Id != _site.Points[index].Id)
        {
            return InventoryResult.Fail(InventoryErrorCode.InvalidParameter, "Подойдите ближе к доступной находке.");
        }

        SurfaceYield yield = SurfaceYield.Resolve(_site, index);
        InventoryResult result = yield.TryCollect(Items);
        if (result.Success)
        {
            _presence.Exploration.MarkCollected(target.Id);
            _collectedMask |= 1UL << index;
            _depletedSites[_site.SiteSeed] = _collectedMask;
        }

        return result;
    }
}
