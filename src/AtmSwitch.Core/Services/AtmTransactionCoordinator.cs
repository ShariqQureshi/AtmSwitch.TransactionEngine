using System.Collections.Concurrent;
using AtmSwitch.Core.Models;

namespace AtmSwitch.Core.Services;

/// <summary>
/// Coordinates self-service ATM transactions including single-use QR cash withdrawals,
/// biometric customer authentication with lockout protection, and automatic core-banking reversals.
/// </summary>
public sealed class AtmTransactionCoordinator
{
    private const int MaxBiometricFailures = 3;

    private readonly ICoreBankingAdapter _coreBanking;
    private readonly IBiometricMatcher _biometricMatcher;
    private readonly TimeProvider _timeProvider;

    private readonly ConcurrentDictionary<string, QrWithdrawalToken> _qrTokens = new();
    private readonly ConcurrentDictionary<string, int> _biometricFailures = new();

    public AtmTransactionCoordinator(
        ICoreBankingAdapter coreBanking,
        IBiometricMatcher biometricMatcher,
        TimeProvider? timeProvider = null)
    {
        _coreBanking = coreBanking;
        _biometricMatcher = biometricMatcher;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public QrWithdrawalToken IssueQrToken(string accountReference, decimal amount, string currency, TimeSpan ttl)
    {
        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Withdrawal amount must be positive.");

        var token = new QrWithdrawalToken(
            $"QR-{Guid.NewGuid().ToString("N")[..10].ToUpperInvariant()}",
            accountReference,
            decimal.Round(amount, 2),
            currency.Trim().ToUpperInvariant(),
            _timeProvider.GetUtcNow().Add(ttl));

        _qrTokens[token.TokenId] = token;
        return token;
    }

    public BiometricVerificationResult VerifyBiometric(string customerId, string biometricTemplateHash)
    {
        var currentFailures = _biometricFailures.GetValueOrDefault(customerId, 0);
        if (currentFailures >= MaxBiometricFailures)
            return new BiometricVerificationResult(false, "Biometric profile temporarily locked after repeated failures.", 0);

        if (_biometricMatcher.VerifyTemplate(customerId, biometricTemplateHash))
        {
            _biometricFailures.TryRemove(customerId, out _);
            return new BiometricVerificationResult(true, "Verified", MaxBiometricFailures);
        }

        var updatedFailures = _biometricFailures.AddOrUpdate(customerId, 1, (_, existing) => existing + 1);
        var remaining = Math.Max(0, MaxBiometricFailures - updatedFailures);
        var reason = remaining == 0 ? "Biometric profile locked." : "Biometric mismatch.";
        return new BiometricVerificationResult(false, reason, remaining);
    }

    public async Task<(bool Succeeded, string Message, string? CoreReferenceId)> RedeemQrWithdrawalAsync(
        string tokenId,
        string terminalId,
        bool hardwareDispenseSucceeded = true,
        CancellationToken cancellationToken = default)
    {
        if (!_qrTokens.TryGetValue(tokenId, out var token))
            return (false, "QR token not found.", null);

        var now = _timeProvider.GetUtcNow();
        if (token.Status != QrTokenStatus.Active)
            return (false, $"QR token already {token.Status}.", null);

        if (now > token.ExpiresAtUtc)
        {
            _qrTokens[tokenId] = token with { Status = QrTokenStatus.Expired };
            return (false, "QR token has expired.", null);
        }

        var debitResult = await _coreBanking.DebitAccountAsync(
            token.AccountReference,
            token.Amount,
            token.Currency,
            terminalId,
            cancellationToken);

        if (!debitResult.Succeeded)
            return (false, debitResult.FailureReason ?? "Core banking declined debit.", null);

        if (!hardwareDispenseSucceeded)
        {
            await _coreBanking.ReverseDebitAsync(debitResult.ReferenceId, "ATM dispenser hardware fault", cancellationToken);
            _qrTokens[tokenId] = token with { Status = QrTokenStatus.Reversed };
            return (false, "Hardware dispense failed; core banking debit automatically reversed.", debitResult.ReferenceId);
        }

        _qrTokens[tokenId] = token with { Status = QrTokenStatus.Redeemed };
        return (true, "Cash dispensed successfully.", debitResult.ReferenceId);
    }

    public static object SummarizeFleetHealth(IEnumerable<AtmTerminalSnapshot> terminals)
    {
        var list = terminals.ToList();
        return new
        {
            TotalTerminals = list.Count,
            Online = list.Count(t => t.State == TerminalHealthState.Online),
            Degraded = list.Count(t => t.State == TerminalHealthState.Degraded),
            Offline = list.Count(t => t.State == TerminalHealthState.Offline),
            LowCashAlerts = list.Count(t => t.CashCassettePercentage < 20)
        };
    }
}
