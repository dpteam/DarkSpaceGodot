using System;
using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.PhysicsTheory;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Инварианты кодекса теорий струн: полнота, пререквизиты, формулы и статьи.</summary>
public sealed class PhysicsTheoryCatalogTests
{
    [Fact]
    public void Catalog_AllDefinitionsAreValidAndUnique()
    {
        Assert.True(TheoryCatalog.Count >= 16);
        Assert.Equal(TheoryCatalog.Count, TheoryCatalog.All.Count);
        Assert.Equal(TheoryCatalog.Count, TheoryCatalog.ById.Count);

        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (TheoryDefinition theory in TheoryCatalog.All)
        {
            Assert.False(string.IsNullOrWhiteSpace(theory.Id));
            Assert.False(string.IsNullOrWhiteSpace(theory.Name));
            Assert.False(string.IsNullOrWhiteSpace(theory.Summary));
            Assert.False(string.IsNullOrWhiteSpace(theory.PlainExplanation));
            Assert.True(ids.Add(theory.Id), $"Дублирующийся id теории: {theory.Id}");
            Assert.True(Enum.IsDefined(typeof(TheoryBranch), theory.Branch));
            Assert.InRange(theory.Depth, 1, 5);
            Assert.InRange(theory.Complexity, 1, 5);
            Assert.NotEqual(TheoryLinkTarget.None, theory.Links);
            Assert.Equal(theory.UnderstandingLevels.Count, theory.MaxUnderstandingLevel + 1);

            for (int i = 0; i < theory.UnderstandingLevels.Count; i++)
            {
                TheoryUnderstandingLevel level = theory.UnderstandingLevels[i];
                Assert.Equal(i, level.Level);
                Assert.False(string.IsNullOrWhiteSpace(level.Title));
                Assert.False(string.IsNullOrWhiteSpace(level.Description));
            }

            Assert.True(theory.Observations.Count >= 2, theory.Id);
            Assert.True(theory.Formulas.Count >= 1, theory.Id);
            Assert.True(theory.LoreNotes.Count >= 1, theory.Id);
            Assert.True(theory.Risks.Count >= 2, theory.Id);
            Assert.True(theory.Articles.Count >= 1, theory.Id);

            foreach (string observation in theory.Observations)
            {
                Assert.False(string.IsNullOrWhiteSpace(observation), theory.Id);
            }

            foreach (string note in theory.LoreNotes)
            {
                Assert.False(string.IsNullOrWhiteSpace(note), theory.Id);
            }

            foreach (string risk in theory.Risks)
            {
                Assert.False(string.IsNullOrWhiteSpace(risk), theory.Id);
            }

            var articleIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (TheoryArticle article in theory.Articles)
            {
                Assert.False(string.IsNullOrWhiteSpace(article.Id));
                Assert.False(string.IsNullOrWhiteSpace(article.Title));
                Assert.True(article.Paragraphs.Count >= 1);
                Assert.True(articleIds.Add(article.Id), $"Дублирующаяся статья {article.Id} у {theory.Id}");
                foreach (string paragraph in article.Paragraphs)
                {
                    Assert.False(string.IsNullOrWhiteSpace(paragraph));
                }
            }
        }
    }

    [Fact]
    public void Catalog_ContainsAllRequiredTheories()
    {
        string[] required =
        {
            TheoryCatalog.StringTheoryId,
            TheoryCatalog.SuperstringTheoryId,
            TheoryCatalog.BosonicStringTheoryId,
            TheoryCatalog.HeteroticStringTheoryId,
            TheoryCatalog.StringFieldTheoryId,
            TheoryCatalog.QuantumStringTheoryId,
            TheoryCatalog.MTheoryId,
            TheoryCatalog.BraneTheoryId,
            TheoryCatalog.DBraneTheoryId,
            TheoryCatalog.HolographicPrincipleId,
            TheoryCatalog.CalabiYauSpaceId,
            TheoryCatalog.KacMoodyAlgebraId,
            TheoryCatalog.E8LieGroupId,
            TheoryCatalog.SupersymmetryId,
            TheoryCatalog.SupergravityId,
            TheoryCatalog.QuantumGravityId,
        };

        foreach (string id in required)
        {
            Assert.NotNull(TheoryCatalog.Find(id));
            Assert.True(TheoryCatalog.TryGet(id, out TheoryDefinition? theory));
            Assert.NotNull(theory);
            Assert.Equal(id, theory!.Id);
        }

        Assert.NotNull(TheoryCatalog.Find(TheoryCatalog.LoopQuantumGravityId));
        Assert.NotNull(TheoryCatalog.Find(TheoryCatalog.TheoryOfEverythingId));
    }

    [Fact]
    public void Catalog_PrerequisitesExistAndFormAcyclicGraph()
    {
        var state = new Dictionary<string, int>(StringComparer.Ordinal);

        void Visit(string id)
        {
            Assert.True(TheoryCatalog.TryGet(id, out TheoryDefinition? theory), $"Нет теории {id}");
            state.TryGetValue(id, out int current);
            if (current == 2)
            {
                return;
            }

            Assert.NotEqual(1, current);
            state[id] = 1;
            foreach (string prerequisite in theory!.Prerequisites)
            {
                Assert.NotEqual(id, prerequisite);
                Assert.True(TheoryCatalog.Find(prerequisite) is not null, $"{id} ссылается на {prerequisite}");
                Visit(prerequisite);
            }

            state[id] = 2;
        }

        foreach (TheoryDefinition theory in TheoryCatalog.All)
        {
            Visit(theory.Id);
        }

        Assert.Equal(TheoryCatalog.Count, state.Count);
    }

    [Fact]
    public void Catalog_FoundationalTheoriesHaveNoPrerequisites()
    {
        TheoryDefinition strings = TheoryCatalog.Get(TheoryCatalog.StringTheoryId);
        Assert.True(strings.IsFoundational);
        Assert.False(strings.HasPrerequisites);
        Assert.Empty(strings.Prerequisites);

        int foundational = TheoryCatalog.All.Count(theory => theory.IsFoundational);
        Assert.True(foundational >= 1);
        foreach (TheoryDefinition theory in TheoryCatalog.All)
        {
            if (theory.IsFoundational)
            {
                Assert.Empty(theory.Prerequisites);
            }
        }
    }

    [Fact]
    public void Catalog_LookupGetTryGetFind_BehaveDeterministically()
    {
        TheoryDefinition strings = TheoryCatalog.Get(TheoryCatalog.StringTheoryId);
        Assert.Same(strings, TheoryCatalog.All[0]);
        Assert.Same(strings, TheoryCatalog.Find(TheoryCatalog.StringTheoryId));
        Assert.True(TheoryCatalog.TryGet(TheoryCatalog.MTheoryId, out TheoryDefinition? mTheory));
        Assert.NotNull(mTheory);
        Assert.Equal(TheoryCatalog.MTheoryId, mTheory!.Id);
        Assert.Null(TheoryCatalog.Find("no-such-theory"));
        Assert.False(TheoryCatalog.TryGet("no-such-theory", out TheoryDefinition? missing));
        Assert.Null(missing);
        Assert.Throws<KeyNotFoundException>(() => TheoryCatalog.Get("no-such-theory"));
        Assert.Throws<ArgumentNullException>(() => TheoryCatalog.Get(null!));
        Assert.Throws<ArgumentNullException>(() => TheoryCatalog.Find(null!));
        Assert.Throws<ArgumentNullException>(() => TheoryCatalog.TryGet(null!, out _));
    }

    [Fact]
    public void Catalog_InBranch_ReturnsEveryTheoryExactlyOnceInCatalogOrder()
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        int total = 0;
        foreach (TheoryBranch branch in Enum.GetValues<TheoryBranch>())
        {
            IReadOnlyList<TheoryDefinition> theories = TheoryCatalog.InBranch(branch);
            total += theories.Count;
            int previousIndex = -1;
            foreach (TheoryDefinition theory in theories)
            {
                Assert.Equal(branch, theory.Branch);
                Assert.True(seen.Add(theory.Id), theory.Id);
                int index = IndexInCatalog(theory.Id);
                Assert.True(index > previousIndex, "Порядок ветки должен совпадать с каталогом.");
                previousIndex = index;
            }
        }

        Assert.Equal(TheoryCatalog.Count, total);
        Assert.Throws<ArgumentOutOfRangeException>(() => TheoryCatalog.InBranch((TheoryBranch)99));
    }

    [Fact]
    public void Catalog_FormulasAndConstants_AreSimplifiedFiniteData()
    {
        foreach (TheoryDefinition theory in TheoryCatalog.All)
        {
            foreach (TheoryFormula formula in theory.Formulas)
            {
                Assert.False(string.IsNullOrWhiteSpace(formula.Name));
                Assert.False(string.IsNullOrWhiteSpace(formula.Expression));
                Assert.False(string.IsNullOrWhiteSpace(formula.Note));
                foreach (TheoryConstant constant in formula.Constants)
                {
                    Assert.False(string.IsNullOrWhiteSpace(constant.Symbol));
                    Assert.False(string.IsNullOrWhiteSpace(constant.Unit));
                    Assert.False(string.IsNullOrWhiteSpace(constant.Note));
                    Assert.True(double.IsFinite(constant.Value), constant.Symbol);
                }
            }
        }

        Assert.Empty(TheoryFormula.NoConstants);
    }

    [Fact]
    public void Catalog_LinksMatchRequiredGameObjects()
    {
        TheoryDefinition strings = TheoryCatalog.Get(TheoryCatalog.StringTheoryId);
        Assert.True(strings.HasLink(TheoryLinkTarget.BlackHole));
        Assert.True(strings.HasLink(TheoryLinkTarget.Wormhole));
        Assert.True(strings.HasLink(TheoryLinkTarget.Engine));
        Assert.True(strings.HasLink(TheoryLinkTarget.Scanner));
        Assert.True(strings.HasLink(TheoryLinkTarget.Planemo));

        TheoryDefinition branes = TheoryCatalog.Get(TheoryCatalog.BraneTheoryId);
        Assert.True(branes.HasLink(TheoryLinkTarget.Brane));

        TheoryDefinition holography = TheoryCatalog.Get(TheoryCatalog.HolographicPrincipleId);
        Assert.True(holography.HasLink(TheoryLinkTarget.BlackHole));
        Assert.True(holography.HasLink(TheoryLinkTarget.Wormhole));

        TheoryDefinition everything = TheoryCatalog.Get(TheoryCatalog.TheoryOfEverythingId);
        Assert.True(everything.HasLink(TheoryLinkTarget.Brane));
        Assert.True(everything.HasLink(TheoryLinkTarget.Wormhole));
        Assert.True(everything.HasLink(TheoryLinkTarget.Megastructure));

        TheoryDefinition calabi = TheoryCatalog.Get(TheoryCatalog.CalabiYauSpaceId);
        Assert.True(calabi.HasLink(TheoryLinkTarget.Planemo));
    }

    [Fact]
    public void Catalog_ArticlesHaveReadableShape()
    {
        int articleCount = 0;
        foreach (TheoryDefinition theory in TheoryCatalog.All)
        {
            foreach (TheoryArticle article in theory.Articles)
            {
                articleCount++;
                Assert.True(article.Title.Length <= 120);
                Assert.InRange(article.Paragraphs.Count, 1, 8);
                foreach (string paragraph in article.Paragraphs)
                {
                    Assert.InRange(paragraph.Length, 20, 600);
                }

                Assert.NotNull(theory.FindArticle(article.Id));
            }
        }

        Assert.True(articleCount >= 18);
        Assert.Throws<ArgumentNullException>(() => TheoryCatalog.All[0].FindArticle(null!));
        Assert.Null(TheoryCatalog.All[0].FindArticle("no-such-article"));
    }

    [Fact]
    public void Catalog_PlainExplanationsStayPlain()
    {
        foreach (TheoryDefinition theory in TheoryCatalog.All)
        {
            Assert.DoesNotContain("=", theory.PlainExplanation, StringComparison.Ordinal);
            Assert.DoesNotContain("∫", theory.PlainExplanation, StringComparison.Ordinal);
            Assert.DoesNotContain("α′", theory.PlainExplanation, StringComparison.Ordinal);
            Assert.True(theory.PlainExplanation.Length >= 60, theory.Id);
        }
    }

    [Fact]
    public void Catalog_BranchAssignmentsMatchRoadmap()
    {
        Assert.Equal(TheoryBranch.Strings, TheoryCatalog.Get(TheoryCatalog.StringTheoryId).Branch);
        Assert.Equal(TheoryBranch.Superstrings, TheoryCatalog.Get(TheoryCatalog.SuperstringTheoryId).Branch);
        Assert.Equal(TheoryBranch.MTheory, TheoryCatalog.Get(TheoryCatalog.MTheoryId).Branch);
        Assert.Equal(TheoryBranch.Holography, TheoryCatalog.Get(TheoryCatalog.HolographicPrincipleId).Branch);
        Assert.Equal(TheoryBranch.QuantumGravity, TheoryCatalog.Get(TheoryCatalog.QuantumGravityId).Branch);
        Assert.Equal(
            TheoryBranch.QuantumGravity,
            TheoryCatalog.Get(TheoryCatalog.TheoryOfEverythingId).Branch);
    }

    [Fact]
    public void Catalog_UnderstandingLevelsIncreaseInDifficulty()
    {
        int previousMax = 0;
        foreach (TheoryDefinition theory in TheoryCatalog.All)
        {
            Assert.InRange(theory.MaxUnderstandingLevel, 3, 5);
            Assert.True(theory.MaxUnderstandingLevel >= previousMax - 1);
            previousMax = Math.Max(previousMax, theory.MaxUnderstandingLevel);
            string expectedLast = theory.MaxUnderstandingLevel >= 5 ? "Архитектор" : "Исследователь";
            Assert.Equal(expectedLast, theory.UnderstandingLevels[^1].Title);
        }
    }

    private static int IndexInCatalog(string id)
    {
        for (int i = 0; i < TheoryCatalog.All.Count; i++)
        {
            if (string.Equals(TheoryCatalog.All[i].Id, id, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }
}