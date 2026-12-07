using AtmSwitch.Core.Models;
using AtmSwitch.Core.Services;
using Microsoft.AspNetCore.Mvc;

namespace AtmSwitch.Api.Controllers;

public sealed record IssueQrRequest(string AccountReference, decimal Amount, string Currency, int TtlSeconds = 180);
public sealed record RedeemQrRequest(string TokenId, string TerminalId, bool HardwareDispenseSucceeded = true);
public sealed record BiometricVerifyRequest(string CustomerId, string BiometricTemplateHash);

[ApiController]
[Route("api/v1/atm")]
public sealed class AtmController : ControllerBase
{
    private readonly AtmTransactionCoordinator _coordinator;

    public AtmController(AtmTransactionCoordinator coordinator)
    {
        _coordinator = coordinator;
    }

    [HttpPost("qr/issue")]
    public IActionResult IssueQr([FromBody] IssueQrRequest request)
    {
        var token = _coordinator.IssueQrToken(
            request.AccountReference,
            request.Amount,
            request.Currency,
            TimeSpan.FromSeconds(request.TtlSeconds));
        return Ok(token);
    }

    [HttpPost("qr/redeem")]
    public async Task<IActionResult> RedeemQr([FromBody] RedeemQrRequest request, CancellationToken cancellationToken)
    {
        var result = await _coordinator.RedeemQrWithdrawalAsync(
            request.TokenId,
            request.TerminalId,
            request.HardwareDispenseSucceeded,
            cancellationToken);

        return result.Succeeded
            ? Ok(new { result.Succeeded, result.Message, result.CoreReferenceId })
            : BadRequest(new { result.Succeeded, result.Message, result.CoreReferenceId });
    }

    [HttpPost("biometric/verify")]
    public IActionResult VerifyBiometric([FromBody] BiometricVerifyRequest request)
    {
        var result = _coordinator.VerifyBiometric(request.CustomerId, request.BiometricTemplateHash);
        return result.Verified ? Ok(result) : Unauthorized(result);
    }

    [HttpPost("fleet/health-summary")]
    public IActionResult SummarizeFleet([FromBody] IReadOnlyCollection<AtmTerminalSnapshot> terminals)
        => Ok(AtmTransactionCoordinator.SummarizeFleetHealth(terminals));
}
