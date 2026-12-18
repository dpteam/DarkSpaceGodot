using System;
using DarkSpace.Core.Text;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Unit-тесты <see cref="UserText"/>: флаги и сериализация, цензура, заглушки, редактируемость
/// и асинхронная проверка через <see cref="ITextModerationChecker"/> без сети и Godot.
/// </summary>
public sealed class UserTextTests
{
    [Fact]
    public void Constructor_FromString_IsVerifiedSystemText()
    {
        var text = new UserText("Борт «Гестия»");

        Assert.Equal("Борт «Гестия»", text.Text);
        Assert.True(text.IsVerified);
        Assert.False(text.IsCensored);
        Assert.False(text.IsCheckInProgress);
        Assert.Equal("Борт «Гестия»", text.GetDisplayText());
        Assert.Equal(UserText.VerifiedFlag, text.Flags);
        Assert.True(text.IsEditable(new FakeChecker()));

        var empty = new UserText(null);
        Assert.Equal(string.Empty, empty.Text);
        Assert.True(empty.IsVerified);
        Assert.Equal(string.Empty, empty.GetDisplayText());
    }

    [Fact]
    public void SetUserString_ResetsVerification_AndSystemStringRestoresIt()
    {
        var text = new UserText("система");

        text.SetUserString("игрок");
        Assert.False(text.IsVerified);
        Assert.False(text.IsCensored);
        Assert.Equal(0, text.Flags);
        Assert.Equal("игрок", text.GetDisplayText());
        Assert.True(text.IsEditable());
        Assert.False(text.IsEditable(new FakeChecker()));

        text.SetSystemString("станция");
        Assert.True(text.IsVerified);
        Assert.Equal("станция", text.GetDisplayText());
        Assert.Equal(UserText.VerifiedFlag, text.Flags);

        // Пустой пользовательский текст модерировать нечего — сразу проверен.
        text.SetUserString("   ");
        Assert.True(text.IsVerified);
        Assert.Equal("   ", text.Text);
    }

    [Theory]
    [InlineData("Привет, мир")]
    [InlineData("ASCII only")]
    [InlineData("🛰️ станция «Мгла»")]
    [InlineData("漢字かな 한국어 e\u0301")]
    [InlineData("")]
    public void Serialization_RoundTripsFlagsAndText(string value)
    {
        var original = new UserText(value);

        byte[] bytes = original.ToBytes();
        Assert.Equal(UserText.VerifiedFlag, bytes[0]);

        var restored = UserText.FromBytes(bytes);
        Assert.Equal(original.Flags, restored.Flags);
        Assert.Equal(original.Text, restored.Text);
        Assert.Equal(original.GetDisplayText(), restored.GetDisplayText());
        Assert.True(restored.IsVerified);

        // Сериализация детерминирована: тот же вход — те же байты.
        Assert.Equal(bytes, restored.ToBytes());
    }

    [Fact]
    public void UnverifiedUserText_RoundTripsWithoutVerifiedFlag()
    {
        var text = new UserText("x");
        text.SetUserString("черновик");

        byte[] bytes = text.ToBytes();
        Assert.Equal(0, bytes[0]);

        var restored = UserText.FromBytes(bytes);
        Assert.False(restored.IsVerified);
        Assert.False(restored.IsCensored);
        Assert.Equal("черновик", restored.Text);
        Assert.Equal(bytes, restored.ToBytes());
    }

    [Fact]
    public void CensoredText_HidesAndDoesNotSerializeContent()
    {
        var text = new UserText("x");
        text.SetUserString("секретный текст");
        var checker = new FakeChecker();
        Assert.True(text.BeginCheck(checker));

        checker.Complete(TextModerationResult.Rejected);

        Assert.True(text.IsCensored);
        Assert.False(text.IsVerified);
        Assert.Equal(string.Empty, text.Text);
        Assert.Equal(UserText.CensoredPlaceholder, text.GetDisplayText());
        Assert.False(text.IsEditable());
        Assert.False(text.IsEditable(new FakeChecker()));

        byte[] bytes = text.ToBytes();
        Assert.Single(bytes);
        Assert.Equal(UserText.CensoredFlag, bytes[0]);
        Assert.Equal(string.Empty, text.SerializedText);

        var restored = UserText.FromBytes(bytes);
        Assert.True(restored.IsCensored);
        Assert.Equal(string.Empty, restored.Text);
        Assert.Equal(UserText.CensoredPlaceholder, restored.GetDisplayText());
        Assert.Equal(bytes, restored.ToBytes());

        // Текст, переданный вместе с флагом цензуры, отбрасывается.
        var ignored = UserText.FromFlags(UserText.CensoredFlag, "секрет");
        Assert.True(ignored.IsCensored);
        Assert.Equal(string.Empty, ignored.Text);
        Assert.Equal(string.Empty, ignored.SerializedText);
    }

    [Fact]
    public void Flags_AreIndependentBits()
    {
        var both = UserText.FromFlags(UserText.VerifiedFlag | UserText.CensoredFlag, "текст");
        Assert.True(both.IsVerified);
        Assert.True(both.IsCensored);
        Assert.Equal(string.Empty, both.Text);
        Assert.Equal(UserText.VerifiedFlag | UserText.CensoredFlag, both.Flags);

        // Неизвестные старшие биты игнорируются (совместимость вперёд).
        var unknown = UserText.FromFlags(0b1000_0000, "текст");
        Assert.Equal(0, unknown.Flags);
        Assert.Equal("текст", unknown.Text);
    }

    [Fact]
    public void Callback_CompletesCheck_AndVerifiesText()
    {
        var text = new UserText("x");
        text.SetUserString("qwerty");
        var checker = new FakeChecker();

        Assert.True(text.BeginCheck(checker));
        Assert.Equal(1, checker.BeginCount);
        Assert.Same(text, checker.Target);
        Assert.True(text.IsCheckInProgress);
        Assert.Equal(UserText.PendingPlaceholder, text.GetDisplayText());
        Assert.False(text.IsEditable(checker));

        // Вторая проверка поверх идущей не запускается.
        Assert.False(text.BeginCheck(checker));
        Assert.Equal(1, checker.BeginCount);

        checker.Complete(TextModerationResult.Approved);

        Assert.False(text.IsCheckInProgress);
        Assert.True(text.IsVerified);
        Assert.False(text.IsCensored);
        Assert.Equal("qwerty", text.GetDisplayText());
        Assert.True(text.IsEditable(checker));

        // Повторный/поздний callback уже ничего не меняет.
        checker.CompleteStale(TextModerationResult.Rejected);
        Assert.False(text.IsCensored);
        Assert.Equal("qwerty", text.Text);
    }

    [Fact]
    public void UndecidedCheck_LeavesTextVisibleButUnverified()
    {
        var text = new UserText("x");
        text.SetUserString("спорный");
        var checker = new FakeChecker();
        Assert.True(text.BeginCheck(checker));

        checker.Complete(TextModerationResult.Undecided);

        Assert.False(text.IsCheckInProgress);
        Assert.False(text.IsVerified);
        Assert.False(text.IsCensored);
        Assert.Equal("спорный", text.GetDisplayText());
        Assert.True(text.IsEditable());
        Assert.Equal(0, text.Flags);
    }

    [Fact]
    public void OfflineChecker_NeverStartsCheck_AndKeepsTextEditable()
    {
        var text = new UserText("x");
        text.SetUserString("офлайн");

        Assert.False(text.BeginCheck(OfflineModerationChecker.Instance));
        Assert.False(text.BeginCheck(new FakeChecker(online: false)));
        Assert.False(text.IsCheckInProgress);
        Assert.Equal("офлайн", text.GetDisplayText());
        Assert.True(text.IsEditable(OfflineModerationChecker.Instance));
        Assert.True(text.IsEditable());
    }

    [Fact]
    public void OfflineChecker_IgnoresBeginAndEnd()
    {
        var text = new UserText("текст");

        OfflineModerationChecker.Instance.BeginCheck(text, _ => throw new InvalidOperationException("нельзя"));
        OfflineModerationChecker.Instance.EndCheck(text);

        Assert.False(OfflineModerationChecker.Instance.IsOnline);
        Assert.True(text.IsVerified);
    }

    [Fact]
    public void EndCheck_CancelsPendingCheck_AndIgnoresLateCallback()
    {
        var text = new UserText("x");
        text.SetUserString("первый");
        var checker = new FakeChecker();

        Assert.True(text.BeginCheck(checker));
        text.EndCheck();

        Assert.Equal(1, checker.EndCount);
        Assert.False(text.IsCheckInProgress);
        Assert.Equal("первый", text.GetDisplayText());

        checker.CompleteStale(TextModerationResult.Rejected);
        Assert.False(text.IsCensored);
        Assert.False(text.IsVerified);

        // Повторная отмена без идущей проверки — без побочных эффектов.
        text.EndCheck();
        Assert.Equal(1, checker.EndCount);
    }

    [Fact]
    public void ChangingText_CancelsStaleCheck()
    {
        var text = new UserText("x");
        text.SetUserString("первый");
        var checker = new FakeChecker();
        Assert.True(text.BeginCheck(checker));

        text.SetUserString("второй");
        Assert.Equal(1, checker.EndCount);
        Assert.False(text.IsCheckInProgress);

        // Ответ на старый текст не должен цензурировать новый.
        checker.CompleteStale(TextModerationResult.Rejected);
        Assert.False(text.IsCensored);
        Assert.Equal("второй", text.Text);
        Assert.Equal("второй", text.GetDisplayText());
    }

    [Fact]
    public void InvalidArguments_AreReported()
    {
        var text = new UserText("x");

        Assert.Throws<ArgumentNullException>(() => text.BeginCheck(null!));
        Assert.Throws<ArgumentException>(() => UserText.FromBytes(ReadOnlySpan<byte>.Empty));
    }

    [Fact]
    public void IdenticalInputs_ProduceIdenticalBytes()
    {
        var first = RunScenario();
        var second = RunScenario();

        Assert.Equal(first, second);
    }

    private static byte[] RunScenario()
    {
        var checker = new FakeChecker();
        var text = new UserText("x");
        text.SetUserString("детерминированный текст 🛰️");
        Assert.True(text.BeginCheck(checker));
        checker.Complete(TextModerationResult.Approved);
        return text.ToBytes();
    }

    /// <summary>
    /// Детерминированный проверяющий для тестов: вердикт выдаёт только явный вызов
    /// <see cref="Complete"/>, без таймеров и потоков.
    /// </summary>
    private sealed class FakeChecker : ITextModerationChecker
    {
        private Action<TextModerationResult>? _completed;
        private Action<TextModerationResult>? _lastCompleted;

        public FakeChecker(bool online = true)
        {
            IsOnline = online;
        }

        public bool IsOnline { get; set; }

        public int BeginCount { get; private set; }

        public int EndCount { get; private set; }

        public UserText? Target { get; private set; }

        public void BeginCheck(UserText target, Action<TextModerationResult> completed)
        {
            Target = target;
            _completed = completed;
            _lastCompleted = completed;
            BeginCount++;
        }

        public void EndCheck(UserText target)
        {
            EndCount++;
            _completed = null;
        }

        /// <summary>Завершает проверку текущим вердиктом.</summary>
        public void Complete(TextModerationResult result) => _completed?.Invoke(result);

        /// <summary>Вызывает последний callback даже после отмены — имитация позднего ответа.</summary>
        public void CompleteStale(TextModerationResult result) => _lastCompleted?.Invoke(result);
    }
}
