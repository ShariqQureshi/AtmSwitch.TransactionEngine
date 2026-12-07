-- High-Throughput ATM Transaction Query Optimization (SQL Server)
-- Demonstrates sargable range predicates + covering index design to eliminate key lookups
-- on multi-bank ATM fleet settlement & reconciliation queries.

CREATE NONCLUSTERED INDEX IX_AtmTransactions_Terminal_OccurredAt_Covering
ON dbo.AtmTransactions (TerminalId, OccurredAtUtc DESC)
INCLUDE (TransactionType, Amount, Currency, Status, CoreReferenceId);
GO

CREATE OR ALTER PROCEDURE dbo.usp_GetTerminalDailySettlementSummary
    @TerminalId NVARCHAR(32),
    @StartUtc   DATETIMEOFFSET(7),
    @EndUtc     DATETIMEOFFSET(7)
AS
BEGIN
    SET NOCOUNT ON;

    -- Sargable range filter avoids non-indexable functions like CAST(OccurredAtUtc AS DATE)
    SELECT
        t.TerminalId,
        t.TransactionType,
        t.Currency,
        COUNT_BIG(*) AS TransactionCount,
        SUM(t.Amount) AS TotalVolume
    FROM dbo.AtmTransactions AS t WITH (NOLOCK)
    WHERE t.TerminalId = @TerminalId
      AND t.OccurredAtUtc >= @StartUtc
      AND t.OccurredAtUtc < @EndUtc
      AND t.Status = 2 -- Settled / Dispensed
    GROUP BY
        t.TerminalId,
        t.TransactionType,
        t.Currency;
END;
GO
