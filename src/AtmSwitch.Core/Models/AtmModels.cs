namespace AtmSwitch.Core.Models;

public enum QrTokenStatus
{
    Active = 0,
    Redeemed = 1,
    Expired = 2,
    Reversed = 3
}

public enum TerminalHealthState
{
    Online = 0,
    Degraded = 1,
    Offline = 2
}

public sealed record QrWithdrawalToken(
    string TokenId,
    string AccountReference,
    decimal Amount,
    string Currency,
    DateTimeOffset ExpiresAtUtc,
    QrTokenStatus Status = QrTokenStatus.Active);

public sealed record BiometricVerificationResult(
    bool Verified,
    string Reason,
    int RemainingAttempts);

public sealed record CoreBankingDebitResult(
    bool Succeeded,
    string ReferenceId,
    string? FailureReason = null);

public sealed record AtmTerminalSnapshot(
    string TerminalId,
    string BankCode,
    TerminalHealthState State,
    int CashCassettePercentage,
    DateTimeOffset LastHeartbeatUtc);
