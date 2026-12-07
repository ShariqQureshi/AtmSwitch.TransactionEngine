using AtmSwitch.Core.Models;
using AtmSwitch.Core.Services;

namespace AtmSwitch.Api.Adapters;

public sealed class SimulatedCoreBankingAdapter : ICoreBankingAdapter
{
    public Task<CoreBankingDebitResult> DebitAccountAsync(
        string accountReference,
        decimal amount,
        string currency,
        string terminalId,
        CancellationToken cancellationToken = default)
    {
        var reference = $"CBS-{Guid.NewGuid().ToString("N")[..10].ToUpperInvariant()}";
        return Task.FromResult(new CoreBankingDebitResult(true, reference));
    }

    public Task ReverseDebitAsync(string referenceId, string reason, CancellationToken cancellationToken = default)
        => Task.CompletedTask;
}

public sealed class SimulatedBiometricMatcher : IBiometricMatcher
{
    public bool VerifyTemplate(string customerId, string biometricTemplateHash)
        => !string.IsNullOrWhiteSpace(biometricTemplateHash) && biometricTemplateHash.StartsWith("BIO-", StringComparison.Ordinal);
}
