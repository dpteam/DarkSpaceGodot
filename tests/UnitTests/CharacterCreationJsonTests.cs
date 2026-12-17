using System;
using System.IO;
using DarkSpace.Core.CharacterCreation;
using DarkSpace.Core.Professions;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class CharacterCreationJsonTests : IDisposable
{
    private readonly string _directory;

    public CharacterCreationJsonTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "darkspace-character-setup-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_directory))
            {
                Directory.Delete(_directory, recursive: true);
            }
        }
        catch (IOException)
        {
            // Временный каталог тестов не должен ронять прогон.
        }
    }

    [Fact]
    public void Json_RoundTripPreservesAllFields()
    {
        var setup = new NewGameSetup
        {
            Nickname = "  Анна  ",
            Profession = ProfessionKind.Medic,
            Mode = NewGameMode.Creative,
            Difficulty = PlannedDifficulty.Survival,
            AcceptNicknameBonus = false,
        };

        string json = CharacterCreationJson.ToJson(setup);
        NewGameSetup restored = CharacterCreationJson.FromJson(json);
        Assert.Equal("Анна", restored.Nickname);
        Assert.Equal(ProfessionKind.Medic, restored.Profession);
        Assert.Equal(NewGameMode.Creative, restored.Mode);
        Assert.Equal(PlannedDifficulty.Survival, restored.Difficulty);
        Assert.False(restored.AcceptNicknameBonus);
        Assert.Equal(NewGameSetup.CurrentSchemaVersion, restored.SchemaVersion);
    }

    [Fact]
    public void Json_IsDeterministicCamelCaseAndUsesStringEnums()
    {
        var setup = new NewGameSetup
        {
            Nickname = "DartPower",
            Profession = ProfessionKind.Mechanic,
            Mode = NewGameMode.Creative,
            Difficulty = PlannedDifficulty.Hard,
            AcceptNicknameBonus = true,
        };

        string first = CharacterCreationJson.ToJson(setup);
        string second = CharacterCreationJson.ToJson(setup);
        Assert.Equal(first, second);
        Assert.Contains("\"schemaVersion\": 1", first);
        Assert.Contains("\"nickname\": \"DartPower\"", first);
        Assert.Contains("\"profession\": \"mechanic\"", first);
        Assert.Contains("\"mode\": \"creative\"", first);
        Assert.Contains("\"difficulty\": \"hard\"", first);
        Assert.Contains("\"acceptNicknameBonus\": true", first);
    }

    [Fact]
    public void Json_MissingFieldsUseDefaultsAndUnknownFieldsAreIgnored()
    {
        var setup = CharacterCreationJson.FromJson("{\"schemaVersion\":1,\"futureField\":123}");
        Assert.Equal(NicknameRules.DefaultNickname, setup.Nickname);
        Assert.Equal(ProfessionKind.Pilot, setup.Profession);
        Assert.Equal(NewGameMode.Default, setup.Mode);
        Assert.Equal(PlannedDifficulty.Normal, setup.Difficulty);
        Assert.False(setup.AcceptNicknameBonus);
        Assert.Empty(setup.Validate());
    }

    [Theory]
    [InlineData("")]
    [InlineData("{ broken json")]
    [InlineData("[]")]
    public void Json_BrokenInputRejectedByTryAndFromJson(string json)
    {
        Assert.False(CharacterCreationJson.TryFromJson(json, out NewGameSetup? setup));
        Assert.Null(setup);
        Assert.Throws<InvalidDataException>(() => CharacterCreationJson.FromJson(json));
    }

    [Fact]
    public void Json_FutureOrNegativeSchemaRejected()
    {
        Assert.False(CharacterCreationJson.TryFromJson("{\"schemaVersion\":2}", out _));
        Assert.False(CharacterCreationJson.TryFromJson("{\"schemaVersion\":-1}", out _));
        Assert.Throws<InvalidDataException>(() => CharacterCreationJson.FromJson("{\"schemaVersion\":2}"));
    }

    [Theory]
    [InlineData("{\"schemaVersion\":1,\"profession\":\"wizard\"}")]
    [InlineData("{\"schemaVersion\":1,\"mode\":\"godmode\"}")]
    public void Json_UnknownEnumValuesRejected(string json)
    {
        Assert.False(CharacterCreationJson.TryFromJson(json, out _));
        Assert.Throws<InvalidDataException>(() => CharacterCreationJson.FromJson(json));
    }

    [Fact]
    public void Json_SchemaZeroMigratesToCurrentWithDefaults()
    {
        NewGameSetup setup = CharacterCreationJson.FromJson("{\"schemaVersion\":0,\"nickname\":\"  Старый  \"}");
        Assert.Equal(NewGameSetup.CurrentSchemaVersion, setup.SchemaVersion);
        Assert.Equal("Старый", setup.Nickname);
        Assert.Equal(ProfessionKind.Pilot, setup.Profession);
        Assert.Equal(NewGameMode.Default, setup.Mode);
        Assert.Equal(PlannedDifficulty.Normal, setup.Difficulty);
        Assert.Empty(setup.Validate());
    }

    [Fact]
    public void Json_LegacyAppearanceOnlyProfileMigratesToDefaultSetup()
    {
        const string legacyProfile =
            "{\"schemaVersion\":1,\"shape\":0,\"bodyScale\":1,\"primaryColor\":\"#FFC773\",\"crossId\":\"cross_atheist\"}";
        NewGameSetup setup = CharacterCreationJson.FromLegacyProfileJson(legacyProfile);
        Assert.Equal(NicknameRules.DefaultNickname, setup.Nickname);
        Assert.Equal(ProfessionKind.Pilot, setup.Profession);
        Assert.Equal(NewGameMode.Default, setup.Mode);
        Assert.Equal(PlannedDifficulty.Normal, setup.Difficulty);
        Assert.Empty(setup.Validate());
    }

    [Fact]
    public void Json_ProfileWithAdditiveCharacterSetupBlockIsRead()
    {
        const string profile =
            "{\"schemaVersion\":1,\"shape\":0,\"characterSetup\":{\"schemaVersion\":1,\"nickname\":\"Иван\",\"profession\":\"mechanic\",\"mode\":\"creative\",\"difficulty\":\"hard\",\"acceptNicknameBonus\":false}}";
        NewGameSetup setup = CharacterCreationJson.FromLegacyProfileJson(profile);
        Assert.Equal("Иван", setup.Nickname);
        Assert.Equal(ProfessionKind.Mechanic, setup.Profession);
        Assert.Equal(NewGameMode.Creative, setup.Mode);
        Assert.Equal(PlannedDifficulty.Hard, setup.Difficulty);
        Assert.Equal(NicknameRules.DefaultNickname, CharacterCreationJson.FromLegacyProfileJson("{ broken").Nickname);
        Assert.Equal(NicknameRules.DefaultNickname, CharacterCreationJson.FromLegacyProfileJson(null).Nickname);
    }

    [Fact]
    public void FileStore_LoadsDefaultThenSavesAtomicallyAfterDebounce()
    {
        string path = Path.Combine(_directory, "character_setup.json");
        var store = new CharacterSetupFileStore(path);
        store.Load();
        Assert.True(store.Loaded);
        Assert.False(store.Dirty);
        Assert.Equal(NicknameRules.DefaultNickname, store.Current.Nickname);

        var changed = new NewGameSetup { Nickname = "  Иван ", Profession = ProfessionKind.Cook, Mode = NewGameMode.Creative };
        store.Replace(changed);
        Assert.True(store.Dirty);
        Assert.Equal("Иван", store.Current.Nickname);
        Assert.NotSame(changed, store.Current);

        store.Tick(0.1);
        Assert.False(File.Exists(path));
        store.Tick(1.0);
        Assert.True(File.Exists(path));
        Assert.False(store.Dirty);
        Assert.False(File.Exists(path + ".tmp"));

        var reopened = new CharacterSetupFileStore(path);
        reopened.Load();
        Assert.Equal("Иван", reopened.Current.Nickname);
        Assert.Equal(ProfessionKind.Cook, reopened.Current.Profession);
        Assert.Equal(NewGameMode.Creative, reopened.Current.Mode);
    }

    [Fact]
    public void FileStore_CorruptFileLoadsDefaultAndCanBeOverwritten()
    {
        string path = Path.Combine(_directory, "character_setup.json");
        File.WriteAllText(path, "{ broken json");
        var store = new CharacterSetupFileStore(path);
        store.Load();
        Assert.Equal(NicknameRules.DefaultNickname, store.Current.Nickname);
        Assert.Equal(ProfessionKind.Pilot, store.Current.Profession);
        Assert.False(store.Dirty);

        store.Current.SelectProfession(ProfessionKind.Medic);
        store.MarkDirty();
        Assert.True(store.SaveNow());
        Assert.False(File.Exists(path + ".tmp"));

        var reopened = new CharacterSetupFileStore(path);
        reopened.Load();
        Assert.Equal(ProfessionKind.Medic, reopened.Current.Profession);
    }

    [Fact]
    public void FileStore_SaveFailureReturnsFalseWithoutThrowing()
    {
        string blockedPath = Path.Combine(_directory, "blocked.json");
        Directory.CreateDirectory(blockedPath);
        var store = new CharacterSetupFileStore(blockedPath);
        store.Replace(new NewGameSetup { Nickname = "Тест" });
        Assert.False(store.SaveNow());
        Assert.False(File.Exists(blockedPath + ".tmp"));
        Assert.True(store.Dirty);
    }
}
