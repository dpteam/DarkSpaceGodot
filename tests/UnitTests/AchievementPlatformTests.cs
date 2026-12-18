using System;
using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.Rewards;
using DarkSpace.Core.Rewards.Platform;
using DarkSpace.Core.Text;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты платформенного моста достижений: маска, маппинг, очередь и ошибки провайдера.</summary>
public sealed class AchievementPlatformTests
{
    [Fact]
    public void Catalog_DefaultMapsMainAchievements_ByStableIdsAndKeys()
    {
        AchievementPlatformCatalog catalog = AchievementPlatformCatalog.Default;
        AchievementDefinition[] main = AchievementCatalog.All
            .Where(definition => definition.Category == AchievementCategory.Main)
            .ToArray();

        Assert.InRange(AchievementPlatformCatalog.MaxAchievementCount, 30, 64);
        Assert.Equal(main.Length, catalog.Count);
        Assert.Equal(catalog.Count, catalog.Ids.Count);

        for (int index = 0; index < main.Length; index++)
        {
            string id = main[index].Id;
            Assert.Equal(id, catalog.GetId(index));
            Assert.True(catalog.TryGetIndex(id, out int resolved));
            Assert.Equal(index, resolved);

            uint stableKey = StableStringHash.Compute32(id);
            Assert.Equal(stableKey, catalog.GetStableKey(index));
            Assert.True(catalog.TryGetIndexByStableKey(stableKey, out int byKey));
            Assert.Equal(index, byKey);
        }

        Assert.False(catalog.TryGetIndex("unknown_achievement_id", out int unknown));
        Assert.Equal(-1, unknown);
        Assert.False(catalog.TryGetIndex(null, out _));
        Assert.False(catalog.TryGetIndexByStableKey(0u, out _));
    }

    [Fact]
    public void Catalog_CustomSet_TruncatesByCapacity_AndRejectsDuplicates()
    {
        AchievementPlatformCatalog custom = AchievementPlatformCatalog.Create(
            new[] { "alpha", "beta", "gamma" },
            capacity: 2);

        Assert.Equal(2, custom.Count);
        Assert.True(custom.TryGetIndex("alpha", out _));
        Assert.False(custom.TryGetIndex("gamma", out _));

        Assert.Throws<ArgumentException>(() => AchievementPlatformCatalog.Create(
            new[] { "alpha", "alpha" },
            capacity: 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => AchievementPlatformCatalog.Create(
            new[] { "alpha" },
            capacity: AchievementPlatformCatalog.MaxAchievementCount + 1));
    }

    [Fact]
    public void Bits_MarkClearAndMaskRoundTrip_AreStable()
    {
        var catalog = AchievementPlatformCatalog.Create(new[] { "a", "b", "c", "d" });
        var bits = new EarnedAchievementBits(catalog);

        Assert.True(bits.MarkEarned("b"));
        Assert.True(bits.MarkEarned(3));
        Assert.False(bits.MarkEarned("b"));
        Assert.False(bits.MarkEarned("unknown"));
        Assert.False(bits.MarkEarned(-1));
        Assert.False(bits.IsEarned("unknown"));
        Assert.False(bits.IsEarned(99));

        Assert.True(bits.IsEarned("b"));
        Assert.Equal(2, bits.EarnedCount);
        Assert.Equal(new[] { "b", "d" }, bits.GetEarnedIds());
        Assert.Equal("0101", bits.ToBitString());

        EarnedAchievementBits restored = EarnedAchievementBits.FromMask(bits.ToMask(), catalog);
        Assert.Equal(bits.ToBitString(), restored.ToBitString());
        Assert.Equal(bits.ToMask(), restored.ToMask());

        Assert.True(bits.Clear(3));
        Assert.False(bits.Clear(3));
        Assert.False(bits.IsEarned(3));
    }

    [Fact]
    public void Bits_TryParse_IsSafeForNullEmptyInvalidAndLongInput()
    {
        var catalog = AchievementPlatformCatalog.Create(new[] { "a", "b", "c", "d" });

        Assert.True(EarnedAchievementBits.TryParse(null, catalog, out EarnedAchievementBits? empty, out string? noError));
        Assert.NotNull(empty);
        Assert.Null(noError);
        Assert.Equal("0000", empty!.ToBitString());

        Assert.True(EarnedAchievementBits.TryParse(" 0101 ", catalog, out EarnedAchievementBits? parsed, out _));
        Assert.Equal("0101", parsed!.ToBitString());

        bool invalid = EarnedAchievementBits.TryParse("01x1", catalog, out EarnedAchievementBits? invalidBits, out string? error);
        Assert.False(invalid);
        Assert.Null(invalidBits);
        Assert.NotNull(error);

        bool longInput = EarnedAchievementBits.TryParse("111111", catalog, out EarnedAchievementBits? truncated, out _);
        Assert.True(longInput);
        Assert.Equal("1111", truncated!.ToBitString());
    }

    [Fact]
    public void Queue_AllowsTenConcurrent_RejectsEleventh_AndFreesSlotAfterUpdate()
    {
        var provider = new FakeProvider();
        var queue = new AchievementSubmissionQueue(provider);
        Assert.True(queue.Catalog.Count >= AchievementSubmissionQueue.MaxConcurrentAwards + 1);

        for (int index = 0; index < AchievementSubmissionQueue.MaxConcurrentAwards; index++)
        {
            Assert.Equal(AchievementSubmitResult.Accepted, queue.BeginAward(index));
        }

        Assert.Equal(AchievementSubmissionQueue.MaxConcurrentAwards, queue.PendingCount);
        Assert.Equal(AchievementSubmissionQueue.MaxConcurrentAwards, queue.SubmittedCount);
        Assert.Equal(0, queue.RejectedCount);

        int overflowIndex = AchievementSubmissionQueue.MaxConcurrentAwards;
        Assert.Equal(AchievementSubmitResult.QueueFull, queue.BeginAward(overflowIndex));
        Assert.Equal(AchievementSubmissionQueue.MaxConcurrentAwards, queue.PendingCount);
        Assert.Equal(0, queue.Update());

        provider.Complete(3);
        Assert.Equal(1, queue.Update());
        Assert.Equal(AchievementSubmissionQueue.MaxConcurrentAwards - 1, queue.PendingCount);
        Assert.True(queue.Earned.IsEarned(3));
        Assert.Equal(1, queue.CompletedCount);
        Assert.Equal(AchievementSubmitResult.Accepted, queue.BeginAward(overflowIndex));
    }

    [Fact]
    public void Queue_RejectsDuplicatesAndAlreadyEarned()
    {
        var provider = new FakeProvider();
        var queue = new AchievementSubmissionQueue(provider);
        string id = queue.Catalog.GetId(0);

        Assert.Equal(AchievementSubmitResult.Accepted, queue.BeginAward(id, gameSecond: 42));
        Assert.Equal(AchievementSubmitResult.Duplicate, queue.BeginAward(id));
        Assert.Equal(AchievementSubmitResult.UnknownAchievement, queue.BeginAward("unknown_achievement_id"));
        Assert.Equal(1, queue.PendingCount);

        provider.Complete(0);
        Assert.Equal(1, queue.Update());
        Assert.True(queue.Earned.IsEarned(id));
        Assert.Equal(AchievementSubmitResult.AlreadyEarned, queue.BeginAward(id));
        Assert.Equal(0, queue.PendingCount);

        AchievementAward pending = provider.Begun[0];
        Assert.Equal(0, pending.Index);
        Assert.Equal(id, pending.Id);
        Assert.Equal(42, pending.GameSecond);
    }

    [Fact]
    public void Queue_ProviderErrorsDoNotBreakQueue_AndFreeSlots()
    {
        var provider = new FakeProvider();
        var queue = new AchievementSubmissionQueue(provider);

        provider.ThrowOnBegin(1);
        Assert.Equal(AchievementSubmitResult.ProviderError, queue.BeginAward(1));
        Assert.Equal(0, queue.PendingCount);
        Assert.Equal(1, queue.ErrorCount);
        Assert.NotNull(queue.LastError);

        provider.RejectBegin(2);
        Assert.Equal(AchievementSubmitResult.ProviderRejected, queue.BeginAward(2));
        Assert.Equal(0, queue.PendingCount);

        Assert.Equal(AchievementSubmitResult.Accepted, queue.BeginAward(3));
        Assert.Equal(AchievementSubmitResult.Accepted, queue.BeginAward(4));
        provider.ThrowOnPoll(3);
        provider.Complete(4);

        Assert.Equal(1, queue.Update());
        Assert.Equal(0, queue.PendingCount);
        Assert.Equal(1, queue.CompletedCount);
        Assert.Equal(1, queue.FailedCount);
        Assert.True(queue.Earned.IsEarned(4));
        Assert.False(queue.Earned.IsEarned(3));
        Assert.Equal("PollAward", queue.LastError!.Split('(')[0]);

        // Очередь жива после исключений: новый слот принимается и завершается.
        provider.Complete(5);
        Assert.Equal(AchievementSubmitResult.Accepted, queue.BeginAward(5));
        Assert.Equal(1, queue.Update());
        Assert.True(queue.Earned.IsEarned(5));
    }

    [Fact]
    public void Queue_CallbackReceivesCompletedBatchOnce_AndSurvivesCallbackErrors()
    {
        var provider = new FakeProvider();
        var queue = new AchievementSubmissionQueue(provider);
        var viaCallback = new List<EarnedAchievement>();
        int events = 0;
        queue.Callback = earned => viaCallback.AddRange(earned);
        queue.AchievementsEarned += earned => events += earned.Count;

        queue.BeginAward(0);
        queue.BeginAward(1);
        queue.BeginAward(2);
        provider.Complete(0);
        provider.Complete(2);

        Assert.Equal(2, queue.Update());
        Assert.Equal(2, viaCallback.Count);
        Assert.Equal(new[] { queue.Catalog.GetId(0), queue.Catalog.GetId(2) }, viaCallback.Select(e => e.Id));
        Assert.Equal(new[] { 0, 2 }, viaCallback.Select(e => e.Index));
        Assert.Equal(2, events);

        queue.Callback = _ => throw new InvalidOperationException("callback");
        provider.Complete(1);
        Assert.Equal(1, queue.Update());
        Assert.True(queue.Earned.IsEarned(1));
        Assert.Equal(1, queue.ErrorCount);
        Assert.Equal(0, queue.PendingCount);
    }

    [Fact]
    public void Queue_SameCallsGiveSameBitMask()
    {
        string first = RunScenario();
        string second = RunScenario();
        Assert.Equal(first, second);
    }

    [Fact]
    public void Bridge_PushesUnlockedAchievements_AndSkipsDuplicates()
    {
        var service = new AchievementService();
        service.RecordMissionCompleted(count: 5, gameSecond: 10);

        var provider = new FakeProvider();
        var queue = new AchievementSubmissionQueue(provider);

        int accepted = AchievementPlatformBridge.PushUnlocked(queue, service, gameSecond: 10);
        Assert.True(accepted >= 2);
        Assert.Contains(queue.GetPendingAwards(), award => award.Id == "contract_first");
        Assert.Contains(queue.GetPendingAwards(), award => award.Id == "contract_five");

        // Пока заявки в полёте, повторный мост не дублирует их.
        Assert.Equal(0, AchievementPlatformBridge.PushUnlocked(queue, service, gameSecond: 10));

        foreach (AchievementAward award in queue.GetPendingAwards())
        {
            provider.Complete(award.Index);
        }

        Assert.Equal(accepted, queue.Update());
        Assert.True(queue.Earned.IsEarned("contract_first"));
        Assert.True(queue.Earned.IsEarned("contract_five"));

        // После подтверждения достижения уже не отправляются повторно.
        Assert.Equal(0, AchievementPlatformBridge.PushUnlocked(queue, service, gameSecond: 10));
    }

    private static string RunScenario()
    {
        var provider = new FakeProvider();
        var queue = new AchievementSubmissionQueue(provider);
        var results = new List<AchievementSubmitResult>();
        for (int index = 0; index < 12; index++)
        {
            results.Add(queue.BeginAward(index, gameSecond: index));
        }

        provider.Complete(2);
        provider.Complete(7);
        provider.Fail(9);
        queue.Update();
        provider.Complete(0);
        queue.Update();

        return string.Join(
            ",",
            results.Select(result => result.ToString())) + "|" + queue.Earned.ToBitString();
    }

    private sealed class FakeProvider : IAchievementPlatformProvider
    {
        private readonly Dictionary<int, AchievementAwardStatus> _statuses = new();
        private readonly HashSet<int> _beginThrows = new();
        private readonly HashSet<int> _pollThrows = new();
        private readonly HashSet<int> _rejects = new();

        public List<AchievementAward> Begun { get; } = new();

        public void Complete(int index) => _statuses[index] = AchievementAwardStatus.Completed;

        public void Fail(int index) => _statuses[index] = AchievementAwardStatus.Failed;

        public void ThrowOnBegin(int index) => _beginThrows.Add(index);

        public void ThrowOnPoll(int index) => _pollThrows.Add(index);

        public void RejectBegin(int index) => _rejects.Add(index);

        public bool BeginAward(AchievementAward award)
        {
            if (_beginThrows.Contains(award.Index))
            {
                throw new InvalidOperationException("begin failed");
            }

            if (_rejects.Contains(award.Index))
            {
                return false;
            }

            Begun.Add(award);
            _statuses.TryAdd(award.Index, AchievementAwardStatus.Pending);
            return true;
        }

        public AchievementAwardStatus PollAward(AchievementAward award)
        {
            if (_pollThrows.Contains(award.Index))
            {
                throw new InvalidOperationException("poll failed");
            }

            return _statuses.TryGetValue(award.Index, out AchievementAwardStatus status)
                ? status
                : AchievementAwardStatus.Pending;
        }
    }
}