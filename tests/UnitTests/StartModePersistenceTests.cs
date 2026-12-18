using DarkSpace.Core.CharacterCreation;
using DarkSpace.Core.Data.Save;
using DarkSpace.Core.Navigation;
using DarkSpace.Core.Professions;
using DarkSpace.Core.Sandbox;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты сохранения режима старта: креатив/песочница должна переживать сейв и «Продолжить»,
/// а старые сейвы без блока старта — безопасно грузиться как обычная игра.
/// </summary>
public sealed class StartModePersistenceTests : IDisposable
{
    private const ulong Seed = 0xC0FFEE1234567890UL;

    private readonly string _directory;

    public StartModePersistenceTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "darkspace-start-mode-" + Guid.NewGuid().ToString("N"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    /// <summary>
    /// Креатив: блок старта пишется в сейв и после загрузки восстанавливает песочницу, права
    /// (бесплатные покупки, техника, телепорт) и креативную навигацию.
    /// </summary>
    [Fact]
    public void CreativeSave_RestoresSandboxPlanAndRights()
    {
        NewGameStartPlan original = BuildPlan(NewGameMode.Creative, ProfessionKind.Mechanic);
        SaveGame save = CreativeSave(original);
        SaveGame loaded = RoundTrip(save);

        NewGameStartPlan restored = Assert.IsType<NewGameStartPlan>(
            StartSetupPersistence.RestorePlan(loaded.StartSetup, loaded.World.WorldSeed));

        Assert.True(restored.IsCreative);
        Assert.True(restored.IsSandbox);
        Assert.Equal(SandboxMode.On, restored.Sandbox.Mode);
        Assert.True(restored.Sandbox.Active);
        Assert.Equal(SandboxSaveSpace.Namespace, restored.SaveNamespace);
        Assert.Equal(SandboxSaveSpace.SlotPrefix, restored.SaveSlotPrefix);
        Assert.False(restored.AchievementsEnabled);
        Assert.Empty(restored.Sandbox.Validate());
        Assert.Empty(CharacterCreationService.ValidateStartPlan(restored));

        // Права и гейты: свободные покупки/техника/телепорт и полная изоляция прогресса.
        Assert.True(restored.Sandbox.Rules.Allows(SandboxFeature.FreePurchases));
        Assert.True(restored.Sandbox.Rules.Allows(SandboxFeature.AllShipsAndModules));
        Assert.True(restored.Sandbox.Rules.Allows(SandboxFeature.Teleport));
        Assert.True(restored.Sandbox.Isolation.IsFullyIsolated);

        // Детерминизм: идентификатор песочной сессии не зависит от поездки через JSON.
        Assert.Equal(original.Sandbox.SessionId, restored.Sandbox.SessionId);

        // Именно этот предикат использует полёт для креативной карты/варп-переходов.
        Assert.True(NavigationContextRules.ResolveCreativeMode(null, restored));
        Assert.Equal(ProfessionKind.Mechanic, restored.Setup.Profession);
    }

    /// <summary>Обычный старт тоже переживает сейв, но песочницу не включает.</summary>
    [Fact]
    public void DefaultSave_RestoresNormalPlanWithoutSandbox()
    {
        NewGameStartPlan original = BuildPlan(NewGameMode.Default, ProfessionKind.Cook);
        SaveGame loaded = RoundTrip(CreativeSave(original));

        NewGameStartPlan restored = Assert.IsType<NewGameStartPlan>(
            StartSetupPersistence.RestorePlan(loaded.StartSetup, loaded.World.WorldSeed));

        Assert.False(restored.IsCreative);
        Assert.False(restored.IsSandbox);
        Assert.Equal(SandboxMode.Off, restored.Sandbox.Mode);
        Assert.True(restored.AchievementsEnabled);
        Assert.Equal(string.Empty, restored.SaveSlotPrefix);
        Assert.False(NavigationContextRules.ResolveCreativeMode(null, restored));
        Assert.False(StartSetupPersistence.IsSandbox(loaded.StartSetup));
    }

    /// <summary>Старый сейв без поля <c>StartSetup</c> — безопасный дефолт «обычная игра».</summary>
    [Fact]
    public void OldSaveWithoutStartSetup_UsesSafeNormalDefault()
    {
        SaveGame? legacy = SaveSerializer.FromJson("""
            {"Version":2,"Metadata":{"PlayerName":"Старый"},"Player":{"Credits":500},"World":{"WorldSeed":42}}
            """);
        SaveGame migrated = SaveMigrations.Migrate(Assert.IsType<SaveGame>(legacy));

        Assert.Null(migrated.StartSetup);
        Assert.Null(StartSetupPersistence.RestorePlan(migrated.StartSetup, migrated.World.WorldSeed));
        Assert.False(StartSetupPersistence.IsSandbox(migrated.StartSetup));

        SaveSlotMetadata meta = SaveSlotMetadata.From(SaveSlotId.Manual(1), migrated);
        Assert.False(meta.Sandbox);
        Assert.Equal("обычный", meta.ModeLabel);
    }

    /// <summary>Повреждённый или будущий блок старта не мешает загрузке и не включает песочницу.</summary>
    [Theory]
    [InlineData("{ это не json")]
    [InlineData("{\"schemaVersion\":99,\"nickname\":\"Креатив\",\"mode\":\"creative\"}")]
    public void BrokenOrFutureStartSetup_FallsBackToNormalDefault(string blockedJson)
    {
        SaveGame save = SaveGame.CreateNew("Пилот", Seed);
        save.StartSetup = blockedJson;

        SaveGame loaded = RoundTrip(save);

        Assert.Null(StartSetupPersistence.RestorePlan(loaded.StartSetup, loaded.World.WorldSeed));
        Assert.False(StartSetupPersistence.IsSandbox(loaded.StartSetup));
    }

    /// <summary>Схема сейва не меняется: блок старта аддитивный, старый JSON читается как есть.</summary>
    [Fact]
    public void StartSetup_IsAdditiveWithoutSchemaBump()
    {
        SaveGame plain = SaveGame.CreateNew("Пилот", Seed);
        string json = SaveSerializer.ToJson(plain);
        Assert.DoesNotContain("StartSetup", json, StringComparison.Ordinal);
        Assert.Equal(2, SaveGame.CurrentVersion);
        Assert.Null(Assert.IsType<SaveGame>(SaveSerializer.FromJson(json)).StartSetup);

        SaveGame creative = CreativeSave(BuildPlan(NewGameMode.Creative, ProfessionKind.Pilot));
        string creativeJson = SaveSerializer.ToJson(creative);
        Assert.Contains("StartSetup", creativeJson, StringComparison.Ordinal);
        Assert.Contains($"\"Version\": {SaveGame.CurrentVersion}", creativeJson, StringComparison.Ordinal);
    }

    /// <summary>
    /// Панель слотов показывает режим: каталог читает флаг песочницы из самого сейва,
    /// поэтому «Продолжить» и список слотов не расходятся.
    /// </summary>
    [Fact]
    public async Task SlotCatalog_ReportsCreativeModeForSavedSlot()
    {
        var catalog = new SaveSlotCatalog(new SaveManager(_directory, maxBackups: 2));
        await catalog.SaveAsync(
            SaveSlotId.Manual(1),
            CreativeSave(BuildPlan(NewGameMode.Creative, ProfessionKind.Pilot)));

        SaveSlotMetadata meta = await catalog.InspectAsync(SaveSlotId.Manual(1));
        Assert.True(meta.CanLoad);
        Assert.True(meta.Sandbox);
        Assert.Equal("креатив", meta.ModeLabel);

        IReadOnlyList<SaveSlotMetadata> slots = await catalog.ListAsync();
        SaveSlotMetadata listed = Assert.Single(slots, slot => slot.Slot.Equals(SaveSlotId.Manual(1)));
        Assert.True(listed.Sandbox);

        SaveLoadResult loaded = await catalog.LoadAsync(SaveSlotId.Manual(1));
        Assert.Equal(SaveLoadStatus.Loaded, loaded.Status);
        NewGameStartPlan restored = Assert.IsType<NewGameStartPlan>(
            StartSetupPersistence.RestorePlan(loaded.Save!.StartSetup, loaded.Save.World.WorldSeed));
        Assert.True(restored.IsSandbox);
    }

    /// <summary>Без плана старта блок не пишется: сеть и служебные сессии остаются обычными.</summary>
    [Fact]
    public void Capture_WithoutPlan_ReturnsNull()
    {
        Assert.Null(StartSetupPersistence.Capture(null));
    }

    private static NewGameStartPlan BuildPlan(NewGameMode mode, ProfessionKind profession)
        => CharacterCreationService.BuildStartPlan(
            new NewGameSetup { Nickname = "Тестовый Пилот", Profession = profession, Mode = mode },
            Seed);

    private static SaveGame CreativeSave(NewGameStartPlan plan)
    {
        SaveGame save = SaveGame.CreateNew(plan.PlayerName, Seed);
        save.StartSetup = StartSetupPersistence.Capture(plan);
        return save;
    }

    private static SaveGame RoundTrip(SaveGame save)
        => SaveMigrations.Migrate(Assert.IsType<SaveGame>(SaveSerializer.FromJson(SaveSerializer.ToJson(save))));
}