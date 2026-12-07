using AtmSwitch.Core.Models;
using AtmSwitch.Core.Services;
using Moq;
using NUnit.Framework;

namespace AtmSwitch.Tests;

[TestFixture]
public sealed class AtmTransactionCoordinatorTests
{
    private Mock<ICoreBankingAdapter> _coreBankingMock = null!;
    private Mock<IBiometricMatcher> _biometricMock = null!;
    private FakeTimeProvider _timeProvider = null!;
    private AtmTransactionCoordinator _sut = null!;

    [SetUp]
    public void SetUp()
    {
        _coreBankingMock = new Mock<ICoreBankingAdapter>();
        _biometricMock = new Mock<IBiometricMatcher>();
        _timeProvider = new FakeTimeProvider(new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero));
        _sut = new AtmTransactionCoordinator(_coreBankingMock.Object, _biometricMock.Object, _timeProvider);
    }

    [Test]
    public async Task RedeemQrWithdrawal_ValidToken_DispensesCashAndBlocksReuse()
    {
        _coreBankingMock
            .Setup(x => x.DebitAccountAsync("ACC-100", 5000m, "PKR", "ATM-KHI-01", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CoreBankingDebitResult(true, "CBS-REF-1"));

        var token = _sut.IssueQrToken("ACC-100", 5000m, "PKR", TimeSpan.FromMinutes(3));
        var first = await _sut.RedeemQrWithdrawalAsync(token.TokenId, "ATM-KHI-01");
        var replay = await _sut.RedeemQrWithdrawalAsync(token.TokenId, "ATM-KHI-01");

        Assert.That(first.Succeeded, Is.True);
        Assert.That(first.CoreReferenceId, Is.EqualTo("CBS-REF-1"));
        Assert.That(replay.Succeeded, Is.False);
        Assert.That(replay.Message, Does.Contain("Redeemed"));
    }

    [Test]
    public async Task RedeemQrWithdrawal_HardwareFault_AutomaticallyReversesCoreDebit()
    {
        _coreBankingMock
            .Setup(x => x.DebitAccountAsync("ACC-200", 2000m, "PKR", "ATM-LHE-02", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CoreBankingDebitResult(true, "CBS-REF-2"));

        var token = _sut.IssueQrToken("ACC-200", 2000m, "PKR", TimeSpan.FromMinutes(3));
        var result = await _sut.RedeemQrWithdrawalAsync(token.TokenId, "ATM-LHE-02", hardwareDispenseSucceeded: false);

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.Message, Does.Contain("automatically reversed"));
        _coreBankingMock.Verify(
            x => x.ReverseDebitAsync("CBS-REF-2", It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Test]
    public async Task RedeemQrWithdrawal_ExpiredToken_RejectsWithoutCoreBankingCall()
    {
        var token = _sut.IssueQrToken("ACC-300", 1000m, "PKR", TimeSpan.FromMinutes(2));
        _timeProvider.Advance(TimeSpan.FromMinutes(3));

        var result = await _sut.RedeemQrWithdrawalAsync(token.TokenId, "ATM-ISB-05");

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.Message, Does.Contain("expired"));
        _coreBankingMock.Verify(
            x => x.DebitAccountAsync(It.IsAny<string>(), It.IsAny<decimal>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Test]
    public void VerifyBiometric_ThreeConsecutiveFailures_LocksCustomerProfile()
    {
        _biometricMock.Setup(x => x.VerifyTemplate("CUST-1", It.IsAny<string>())).Returns(false);

        var attempt1 = _sut.VerifyBiometric("CUST-1", "BAD-1");
        var attempt2 = _sut.VerifyBiometric("CUST-1", "BAD-2");
        var attempt3 = _sut.VerifyBiometric("CUST-1", "BAD-3");
        var attempt4 = _sut.VerifyBiometric("CUST-1", "BIO-VALID");

        Assert.That(attempt1.RemainingAttempts, Is.EqualTo(2));
        Assert.That(attempt2.RemainingAttempts, Is.EqualTo(1));
        Assert.That(attempt3.RemainingAttempts, Is.EqualTo(0));
        Assert.That(attempt4.Verified, Is.False);
        Assert.That(attempt4.Reason, Does.Contain("locked"));
    }

    private sealed class FakeTimeProvider : TimeProvider
    {
        private DateTimeOffset _utcNow;
        public FakeTimeProvider(DateTimeOffset initialUtc) => _utcNow = initialUtc;
        public override DateTimeOffset GetUtcNow() => _utcNow;
        public void Advance(TimeSpan delta) => _utcNow = _utcNow.Add(delta);
    }
}
