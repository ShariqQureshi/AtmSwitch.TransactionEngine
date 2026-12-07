# AtmSwitch.TransactionEngine

A **.NET 8** self-service ATM transaction switch simulator inspired by enterprise multi-bank ATM fleet operations—demonstrating **single-use QR cash withdrawal**, **biometric customer authentication with lockout protection**, **compensating core-banking reversals**, and **SQL Server covering-index query optimization**.

---

## Transaction & Reversal Flow

```mermaid
sequenceDiagram
    participant Mobile as Banking App
    participant Switch as AtmSwitch Coordinator
    participant Core as Core Banking Adapter
    participant ATM as ATM Dispenser

    Mobile->>Switch: Issue QR Token (TTL = 3m)
    ATM->>Switch: Redeem QR Token
    Switch->>Core: DebitAccountAsync()
    Core-->>Switch: Approved (CBS-REF)
    alt Cash Dispensed
        Switch-->>ATM: Mark Token Redeemed
    else Dispenser Hardware Fault
        Switch->>Core: ReverseDebitAsync(CBS-REF)
        Switch-->>ATM: Mark Token Reversed
    end
```

---

## Key Highlights
- **Single-Use & TTL-Enforced QR Tokens:** Prevents replay and expired token cash-out.
- **Compensating Reversal Safety:** Automatically issues a core-banking reversal if ATM cash dispenser hardware fails after account debit.
- **Biometric Lockout Policy:** Protects customer accounts by locking verification after 3 consecutive mismatches.
- **SQL Server Tuning Sample (`sql/01_optimized_transaction_queries.sql`):** Sargable date-range predicates paired with a covering `INCLUDE` index to eliminate key lookups on high-volume reconciliation queries.

---

## Quick Start
```bash
dotnet test
dotnet run --project src/AtmSwitch.Api
```
