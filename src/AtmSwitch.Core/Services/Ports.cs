using AtmSwitch.Core.Models;

namespace AtmSwitch.Core.Services;

public interface ICoreBankingAdapter
{
    Task<CoreBankingDebitResult> DebitAccountAsync(
        string accountReference,
        decimal amount,
        string currency,
        string terminalId,
        CancellationToken cancellationToken = default);

    Task ReverseDebitAsync(
        string referenceId,
        string reason,
        CancellationToken cancellationToken = default);
}

public interface IBiometricMatcher
{
    bool VerifyTemplate(string customerId, string biometricTemplateHash);
}
