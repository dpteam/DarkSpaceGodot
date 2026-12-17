using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using DarkSpace.Core.Naming;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Реестр названий: уникальность, идемпотентность, JSON schema 1 и границы.</summary>
public sealed class StructureNameRegistryTests
{
    [Fact]
    public void Registry_TryRegister_ValidatesInputAndDuplicates()
    {
        var registry = new StructureNameRegistry(42UL);
        Assert.True(registry.TryRegister("station:1", StructureKind.Station, "Ржавая Станция", StructureNamePattern.AdjectiveKind));
        Assert.Equal(1, registry.Count);
        Assert.True(registry.TryGet("station:1", out StructureNameEntry? found));
        Assert.NotNull(found);
        Assert.Equal("Ржавая Станция", found!.Name);
        Assert.Equal(StructureKind.Station, found.Kind);
        Assert.True(registry.TryGetByName("  ржавая   станция ", out StructureNameEntry? byName));
        Assert.NotNull(byName);
        Assert.Equal("station:1", byName!.EntityId);
        Assert.True(registry.IsNameUsed("РЖАВАЯ СТАНЦИЯ"));
        Assert.True(registry.IsEntityRegistered(" station:1 "));

        Assert.False(registry.TryRegister("station:1", StructureKind.Station, "Другое Имя", StructureNamePattern.KindQuotedAlias));
        Assert.False(registry.TryRegister("station:2", StructureKind.Station, "ржавая станция", StructureNamePattern.KindQuotedAlias));
        Assert.False(registry.TryRegister(string.Empty, StructureKind.Station, "Третье Имя", StructureNamePattern.KindNumber));
        Assert.False(registry.TryRegister("   ", StructureKind.Station, "Третье Имя", StructureNamePattern.KindNumber));
        Assert.False(registry.TryRegister(new string('x', StructureNamingLimits.MaxEntityIdLength + 1), StructureKind.Station, "Третье Имя", StructureNamePattern.KindNumber));
        Assert.False(registry.TryRegister("station:3", StructureKind.Station, "  ", StructureNamePattern.KindNumber));
        Assert.False(registry.TryRegister("station:3", StructureKind.Station, "АБ", StructureNamePattern.KindNumber));
        Assert.False(registry.TryRegister("station:3", StructureKind.Station, new string('Я', StructureNamingLimits.MaxDisplayLength + 1), StructureNamePattern.KindNumber));
        Assert.False(registry.TryRegister("station:3", (StructureKind)999, "Третье Имя", StructureNamePattern.KindNumber));
        Assert.False(registry.TryRegister("station:3", StructureKind.Station, "Третье Имя", (StructureNamePattern)999));
        Assert.False(registry.IsNameUsed(string.Empty));
        Assert.False(registry.TryGet(string.Empty, out _));
        Assert.False(registry.TryGetByName(string.Empty, out _));
        Assert.Equal(1, registry.Count);

        Assert.True(registry.TryRegister("station:3", StructureKind.Station, "  Третье   Имя  ", StructureNamePattern.KindNumber));
        Assert.True(registry.TryGet("station:3", out StructureNameEntry? third));
        Assert.NotNull(third);
        Assert.Equal("Третье Имя", third!.Name);

        registry.Clear();
        Assert.Equal(0, registry.Count);
        Assert.Empty(registry.Entries);
        Assert.False(registry.IsNameUsed("Третье Имя"));
    }

    [Fact]
    public void Registry_Entries_AreReadOnlyViewAndPreserveOrder()
    {
        var registry = new StructureNameRegistry(7UL);
        registry.TryRegister("a", StructureKind.Building, "Первый Дом", StructureNamePattern.AdjectiveKind);
        registry.TryRegister("b", StructureKind.Farm, "Второй Амбар", StructureNamePattern.KindNumber);
        IReadOnlyList<StructureNameEntry> entries = registry.Entries;
        Assert.Equal(2, entries.Count);
        Assert.Equal("a", entries[0].EntityId);
        Assert.Equal("b", entries[1].EntityId);
        Assert.False(entries is List<StructureNameEntry>);
        Assert.IsAssignableFrom<IReadOnlyList<StructureNameEntry>>(entries);
    }

    [Fact]
    public void GenerateUnique_IsIdempotentAndAvoidsCollisions()
    {
        const ulong Seed = 909UL;
        var registry = new StructureNameRegistry(Seed);
        StructureName first = StructureNameGenerator.GenerateUnique(Seed, StructureKind.Mine, "mine:7", registry);
        StructureName second = StructureNameGenerator.GenerateUnique(Seed, StructureKind.Mine, "mine:7", registry);
        Assert.Equal(first.Name, second.Name);
        Assert.Equal(first.Pattern, second.Pattern);
        Assert.Equal("mine:7", first.EntityId);
        Assert.Equal(1, registry.Count);
        Assert.True(registry.TryGet("mine:7", out StructureNameEntry? stored));
        Assert.Equal(first.Name, stored!.Name);

        StructureName predicted = StructureNameGenerator.Generate(Seed, StructureKind.Building, "collision-entity");
        Assert.True(registry.TryRegister("blocker", StructureKind.Building, predicted.Name, predicted.Pattern));
        StructureName resolved = StructureNameGenerator.GenerateUnique(Seed, StructureKind.Building, "collision-entity", registry);
        Assert.False(string.Equals(predicted.Name, resolved.Name, StringComparison.OrdinalIgnoreCase));
        Assert.True(resolved.Name.Length <= StructureNamingLimits.MaxDisplayLength);
        Assert.True(registry.IsNameUsed(resolved.Name));
        Assert.Equal(resolved.Name, StructureNameGenerator.GenerateUnique(Seed, StructureKind.Building, "collision-entity", registry).Name);

        StructureName numeric = StructureNameGenerator.GenerateUnique(Seed, StructureKind.Ship, 42UL, registry);
        Assert.Equal("entity:42", numeric.EntityId);
        Assert.True(registry.IsEntityRegistered("entity:42"));
        StructureName numericAgain = StructureNameGenerator.GenerateUnique(Seed, StructureKind.Ship, 42UL, registry);
        Assert.Equal(numeric.Name, numericAgain.Name);
    }

    [Fact]
    public void GenerateUnique_ManyEntities_RemainUniqueAndBounded()
    {
        const ulong Seed = 2026UL;
        var registry = new StructureNameRegistry(Seed);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int total = 0;
        foreach (StructureKind kind in StructureKindInfo.All)
        {
            for (int i = 0; i < 40; i++)
            {
                string id = string.Create(CultureInfo.InvariantCulture, $"world:{StructureKindInfo.Key(kind)}:{i}");
                StructureName item = StructureNameGenerator.GenerateUnique(Seed, kind, id, registry);
                Assert.True(item.Name.Length <= StructureNamingLimits.MaxDisplayLength);
                Assert.True(item.Name.Length >= StructureNamingLimits.MinDisplayLength);
                Assert.True(names.Add(item.Name), "Дубликат имени: " + item.Name);
                total++;
            }
        }

        Assert.Equal(total, registry.Count);
        Assert.Equal(total, names.Count);
    }

    [Fact]
    public void Registry_Json_RoundtripPreservesEntriesAndWorldSeed()
    {
        const ulong Seed = 0xDEADBEEFCAFEBABEUL;
        var registry = new StructureNameRegistry(Seed);
        registry.TryRegister("station:1", StructureKind.Station, "Ржавая Станция", StructureNamePattern.AdjectiveKind);
        registry.TryRegister("mega:9", StructureKind.Megastructure, "Пирамида «Почти»", StructureNamePattern.KindQuotedAlias);
        registry.TryRegister("dock:3", StructureKind.Station, "Док №17", StructureNamePattern.KindNumber);
        registry.TryRegister("temple:4", StructureKind.Temple, "Храм имени Уборщика", StructureNamePattern.KindDedication);

        string json = registry.ToJson();
        Assert.Contains("\"schemaVersion\": 1", json, StringComparison.Ordinal);
        Assert.Contains("\"contentVersion\": " + StructureNameCatalog.ContentVersion.ToString(CultureInfo.InvariantCulture), json, StringComparison.Ordinal);
        Assert.Contains("\"worldSeed\": " + Seed.ToString(CultureInfo.InvariantCulture), json, StringComparison.Ordinal);
        Assert.Contains("\"kind\": \"station\"", json, StringComparison.Ordinal);
        Assert.Contains("\"pattern\": \"kindQuotedAlias\"", json, StringComparison.Ordinal);

        StructureNameRegistry restored = StructureNameRegistry.FromJson(json);
        Assert.Equal(Seed, restored.WorldSeed);
        Assert.Equal(StructureNameCatalog.ContentVersion, restored.ContentVersion);
        Assert.Equal(StructureNameRegistry.CurrentSchemaVersion, restored.SchemaVersion);
        Assert.Equal(registry.Count, restored.Count);
        for (int i = 0; i < registry.Count; i++)
        {
            Assert.Equal(registry.Entries[i].EntityId, restored.Entries[i].EntityId);
            Assert.Equal(registry.Entries[i].Kind, restored.Entries[i].Kind);
            Assert.Equal(registry.Entries[i].Name, restored.Entries[i].Name);
            Assert.Equal(registry.Entries[i].Pattern, restored.Entries[i].Pattern);
        }

        Assert.Equal(json, restored.ToJson());
        Assert.True(StructureNameRegistry.TryFromJson(json, out StructureNameRegistry? parsed));
        Assert.NotNull(parsed);
        Assert.True(parsed!.TryGet("mega:9", out StructureNameEntry? mega));
        Assert.Equal("Пирамида «Почти»", mega!.Name);
        Assert.True(parsed.IsNameUsed("пирамида «почти»"));

        StructureName existing = StructureNameGenerator.GenerateUnique(Seed, StructureKind.Megastructure, "mega:9", restored);
        Assert.Equal("Пирамида «Почти»", existing.Name);
        Assert.Equal(StructureNamePattern.KindQuotedAlias, existing.Pattern);
        Assert.Equal(registry.Count, restored.Count);
    }

    [Fact]
    public void Registry_Json_RejectsInvalidJsonAndForeignSchemaVersion()
    {
        Assert.Throws<ArgumentNullException>(() => StructureNameRegistry.FromJson(null!));
        Assert.Throws<InvalidDataException>(() => StructureNameRegistry.FromJson(string.Empty));
        Assert.Throws<InvalidDataException>(() => StructureNameRegistry.FromJson("   "));
        Assert.Throws<InvalidDataException>(() => StructureNameRegistry.FromJson("{"));
        Assert.Throws<InvalidDataException>(() => StructureNameRegistry.FromJson("null"));
        Assert.Throws<InvalidDataException>(() => StructureNameRegistry.FromJson("{\"schemaVersion\": 2}"));
        Assert.Throws<InvalidDataException>(() => StructureNameRegistry.FromJson("{\"schemaVersion\": 1, \"entries\": [{\"entityId\":\"a\",\"kind\":\"unknownKind\",\"name\":\"Имя\",\"pattern\":\"kindNumber\"}]}"));

        Assert.False(StructureNameRegistry.TryFromJson(null, out StructureNameRegistry? registry));
        Assert.Null(registry);
        Assert.False(StructureNameRegistry.TryFromJson(string.Empty, out _));
        Assert.False(StructureNameRegistry.TryFromJson("{", out _));
        Assert.False(StructureNameRegistry.TryFromJson("{\"schemaVersion\": 99}", out _));
        Assert.True(StructureNameRegistry.TryFromJson("{\"schemaVersion\": 1, \"worldSeed\": 5, \"entries\": []}", out StructureNameRegistry? empty));
        Assert.NotNull(empty);
        Assert.Equal(5UL, empty!.WorldSeed);
        Assert.Equal(0, empty.Count);
    }

    [Fact]
    public void Registry_Json_NormalizesNullsDuplicatesInvalidEntriesAndLimits()
    {
        var document = new System.Text.StringBuilder();
        document.Append("{\"schemaVersion\":1,\"contentVersion\":0,\"worldSeed\":77,\"entries\":[");
        document.Append("{\"entityId\":\"a\",\"kind\":\"building\",\"name\":\"Первый Дом\",\"pattern\":\"adjectiveKind\"},");
        document.Append("null,");
        document.Append("{\"entityId\":\" a \",\"kind\":\"building\",\"name\":\"Другой Дом\",\"pattern\":\"adjectiveKind\"},");
        document.Append("{\"entityId\":\"b\",\"kind\":\"farm\",\"name\":\"  первый   дом \",\"pattern\":\"kindNumber\"},");
        document.Append("{\"entityId\":\"\",\"kind\":\"farm\",\"name\":\"Пустой Идентификатор\",\"pattern\":\"kindNumber\"},");
        document.Append("{\"entityId\":\"c\",\"kind\":\"farm\",\"name\":\"АБ\",\"pattern\":\"kindNumber\"},");
        document.Append("{\"entityId\":\"d\",\"kind\":\"farm\",\"name\":\"" + new string('Я', StructureNamingLimits.MaxDisplayLength + 1) + "\",\"pattern\":\"kindNumber\"},");
        document.Append("{\"entityId\":\"e\",\"kind\":\"ruin\",\"name\":\"  Старые   Руины  \",\"pattern\":\"kindOfGenitive\"}");
        document.Append("]}");

        StructureNameRegistry registry = StructureNameRegistry.FromJson(document.ToString());
        Assert.Equal(77UL, registry.WorldSeed);
        Assert.Equal(StructureNameCatalog.ContentVersion, registry.ContentVersion);
        Assert.Equal(2, registry.Count);
        Assert.Equal("a", registry.Entries[0].EntityId);
        Assert.Equal("Первый Дом", registry.Entries[0].Name);
        Assert.Equal("e", registry.Entries[1].EntityId);
        Assert.Equal("Старые Руины", registry.Entries[1].Name);

        var many = new System.Text.StringBuilder();
        many.Append("{\"schemaVersion\":1,\"worldSeed\":1,\"entries\":[");
        int extra = 5;
        for (int i = 0; i < StructureNamingLimits.MaxEntries + extra; i++)
        {
            if (i > 0)
            {
                many.Append(',');
            }

            many.Append("{\"entityId\":\"e" + i.ToString(CultureInfo.InvariantCulture)
                + "\",\"kind\":\"building\",\"name\":\"Дом №" + (i + 1).ToString(CultureInfo.InvariantCulture)
                + "\",\"pattern\":\"kindNumber\"}");
        }

        many.Append("]}");
        StructureNameRegistry full = StructureNameRegistry.FromJson(many.ToString());
        Assert.Equal(StructureNamingLimits.MaxEntries, full.Count);
        Assert.False(full.TryRegister("overflow", StructureKind.Building, "Лишний Дом", StructureNamePattern.KindNumber));
    }

    [Fact]
    public void Registry_RespectsMaxEntriesAndRejectsInvalidUniqueRequests()
    {
        const ulong Seed = 31UL;
        var registry = new StructureNameRegistry(Seed);
        for (int i = 0; i < StructureNamingLimits.MaxEntries; i++)
        {
            string id = "fill:" + i.ToString(CultureInfo.InvariantCulture);
            StructureName item = StructureNameGenerator.GenerateUnique(Seed, StructureKind.Tower, id, registry);
            Assert.True(item.Name.Length <= StructureNamingLimits.MaxDisplayLength);
        }

        Assert.Equal(StructureNamingLimits.MaxEntries, registry.Count);
        Assert.Throws<InvalidOperationException>(
            () => StructureNameGenerator.GenerateUnique(Seed, StructureKind.Tower, "one-too-many", registry));

        StructureName existing = StructureNameGenerator.GenerateUnique(Seed, StructureKind.Tower, "fill:0", registry);
        Assert.True(existing.Name.Length > 0);
        Assert.Equal(StructureNamingLimits.MaxEntries, registry.Count);

        var small = new StructureNameRegistry(Seed);
        Assert.Throws<ArgumentNullException>(() => StructureNameGenerator.GenerateUnique(Seed, StructureKind.Building, null!, small));
        Assert.Throws<ArgumentNullException>(() => StructureNameGenerator.GenerateUnique(Seed, StructureKind.Building, "id", null!));
        Assert.Throws<ArgumentException>(() => StructureNameGenerator.GenerateUnique(Seed, StructureKind.Building, string.Empty, small));
        Assert.Throws<ArgumentException>(() => StructureNameGenerator.GenerateUnique(Seed, StructureKind.Building, "   ", small));
        Assert.Throws<ArgumentException>(
            () => StructureNameGenerator.GenerateUnique(Seed, StructureKind.Building, new string('x', StructureNamingLimits.MaxEntityIdLength + 1), small));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => StructureNameGenerator.GenerateUnique(Seed, (StructureKind)999, "id", small));
        Assert.Equal(0, small.Count);
    }

    [Fact]
    public void Service_UsesRegistryAndDeterministicPreview()
    {
        const ulong Seed = 808UL;
        var service = new StructureNamingService(Seed);
        Assert.Equal(Seed, service.WorldSeed);
        Assert.Equal(Seed, service.Registry.WorldSeed);
        StructureName first = service.NameFor(StructureKind.Habitat, "habitat:1");
        StructureName second = service.NameFor(StructureKind.Habitat, "habitat:1");
        Assert.Equal(first.Name, second.Name);
        Assert.Equal(1, service.Registry.Count);

        StructureName numeric = service.NameFor(StructureKind.Station, 15UL);
        Assert.Equal("entity:15", numeric.EntityId);
        Assert.Equal(2, service.Registry.Count);

        IReadOnlyList<StructureNamePreview> preview = service.Preview(StructureKind.Factory, 8, 1);
        Assert.Equal(8, preview.Count);
        Assert.Equal(2, service.Registry.Count);
        foreach (StructureNamePreview item in preview)
        {
            Assert.Equal(StructureKind.Factory, item.Kind);
            Assert.True(item.Name.Length <= StructureNamingLimits.MaxDisplayLength);
        }

        IReadOnlyList<StructureNamePreview> all = service.Preview(null, 13);
        Assert.Equal(13, all.Count);
        for (int i = 0; i < 13; i++)
        {
            Assert.Equal(StructureKindInfo.All[i], all[i].Kind);
        }

        var mismatched = new StructureNameRegistry(Seed + 1);
        Assert.Throws<ArgumentException>(() => new StructureNamingService(Seed, mismatched));

        string json = service.Registry.ToJson();
        StructureNameRegistry restored = StructureNameRegistry.FromJson(json);
        var restoredService = new StructureNamingService(Seed, restored);
        StructureName rehydrated = restoredService.NameFor(StructureKind.Habitat, "habitat:1");
        Assert.Equal(first.Name, rehydrated.Name);
    }
}
