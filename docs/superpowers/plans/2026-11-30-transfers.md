# Havale ve Idempotency-Key Implementation Plan

**Goal:** IBAN ile hesaplar arası havale ve yatırma/çekme/havalede zorunlu `Idempotency-Key`; frontend'de havale dialogu ve güvenli tekrar deneme.

**Architecture:** Havale `Account.TransferTo` ile domain'de, `TransferService` ile tek DB işleminde (iki hesap Id sırasıyla `FOR UPDATE`) yapılır. Idempotency, `idempotency_keys` tablosuna aynı işlem içinde `INSERT ... ON CONFLICT DO NOTHING` ile anahtar alarak çalışır; kayıtlı `TransactionDto` JSON'u tekrarlarda döner.

**Tech Stack:** .NET 8, EF Core 8 + Npgsql, FluentValidation, xUnit + Testcontainers, React + TypeScript, Playwright for .NET.

**Spec:** `docs/superpowers/specs/2026-11-30-transfers-design.md`

## Global Constraints

- Hata kodları: `7560` alıcı yok (404), `7561` aynı hesap (400), `7562` para birimi farklı (409), `7563` anahtar farklı istek (422).
- Mesajlar spec §5.1'deki metinlerle birebir.
- Açıklama en çok 140 karakter; anahtar en çok 100 yazdırılabilir ASCII karakter (0x21–0x7E).
- Başlık adları: `Idempotency-Key` (istek), `Idempotent-Replayed: true` (tekrar cevabı).
- Framework/paket yükseltmesi yok. Yorumlar Türkçe, mevcut stil.
- Yeni migration adı: `AddTransfersAndIdempotency`.

## Review Focus

1. Aynı anahtarla paralel iki istek → tek hareket, ikisi de 200 (biri `Idempotent-Replayed`). Test: Task 3 `Deposit_SameKeyConcurrently_MovesMoneyOnce`.
2. A→B ve B→A paralel havaleler → deadlock yok, toplam bakiye korunur. Test: Task 4 `Transfer_OppositeDirectionsConcurrently_NoDeadlockAndTotalKept`.
3. Hata alan isteğin anahtarı tekrar kullanılabilir (yetersiz bakiye sonrası para yatırıp aynı anahtarla tekrar). Test: Task 3 `Withdraw_FailedRequestKeyCanBeRetried`.
4. `100` ve `100.00` aynı istek sayılır (tekrar, 422 değil). Test: Task 3 `Deposit_SameKeyEquivalentAmount_Replays`.
5. Aynı anahtar farklı işlemde (yatırma anahtarı ile çekme) → 422. Test: Task 3 `SameKeyOnDifferentOperation_Returns422`.

---

### Task 1: Domain — havale

**Files:**
- Modify: `src/NovaBank.Domain/Accounts/AccountTransactionType.cs`, `AccountTransaction.cs`, `Account.cs`
- Create: `src/NovaBank.Domain/Accounts/TransferResult.cs`
- Test: `tests/NovaBank.Domain.Tests/AccountTests.cs`

**Interfaces — Produces:**
- `AccountTransactionType.TransferOut`, `TransferIn`
- `AccountTransaction.TransferId: Guid?`, `CounterpartyIban: Iban?`, `Description: string?`
- `Account.MaxDescriptionLength = 140`
- `Account.TransferTo(Account to, decimal amount, string? description, DateTimeOffset now): TransferResult`
- `enum TransferStatus { Succeeded, InsufficientBalance, MaxBalanceExceeded }`; `sealed record TransferResult(TransferStatus Status, AccountTransaction? Outgoing, AccountTransaction? Incoming)`

- [ ] **Step 1: Failing tests** in `AccountTests.cs`:
  - `TransferTo_MovesMoneyAndCreatesLinkedPair`: A 100 → B 0, 30.50, "Kira": A 69.50, B 30.50; `Outgoing.Type==TransferOut`, `Incoming.Type==TransferIn`, same non-empty `TransferId`, `Outgoing.CounterpartyIban==B.Iban`, `Incoming.CounterpartyIban==A.Iban`, `BalanceAfter` 69.50 / 30.50, `Description=="Kira"` on both, `AccountId`s correct.
  - `TransferTo_WhitespaceDescription_StoresNull` ("  " → null) and trims (" Kira " → "Kira").
  - `TransferTo_MoreThanBalance_ReturnsInsufficientAndChangesNothing`.
  - `TransferTo_PastReceiverMaxBalance_ReturnsMaxBalanceExceededAndChangesNothing` — B'yi sınıra getirmek için test-only `AccountWithBalance(decimal)` yardımcısı `Balance`'ı reflection ile ayarlar (mevcut test dosyasında böyle bir yardımcı varsa onu kullan).
  - Throws: closed sender/receiver → `InvalidOperationException`; same account → `InvalidOperationException`; currency mismatch → `InvalidOperationException`; amount 0 / 0.001 → `ArgumentOutOfRangeException`; 141-char description → `ArgumentOutOfRangeException`.
- [ ] **Step 2:** `dotnet test tests/NovaBank.Domain.Tests` → FAIL (compile).
- [ ] **Step 3:** Implement. `AccountTransaction.Create` gains optional `transferId, counterparty, description` params. Description normalized: trim, empty → null.
- [ ] **Step 4:** Domain tests PASS.

### Task 2: Persistence — sütunlar ve idempotency tablosu

**Files:**
- Modify: `AccountTransactionConfiguration.cs`, `NovaBankDbContext.cs`
- Create: `src/NovaBank.Infrastructure/Persistence/IdempotencyRecord.cs` (Key, RequestHash, ResponseJson?, CreatedAt), `Configurations/IdempotencyRecordConfiguration.cs`, migration `AddTransfersAndIdempotency`
- Modify: `AccountRepository.cs` + `IAccountRepository.cs`: `Task<Account?> FindByIbanAsync(Iban iban, CancellationToken)`

**Interfaces — Produces:** table `idempotency_keys(key varchar(100) PK, request_hash varchar(64) not null, response_json text null, created_at timestamptz not null)`; `account_transactions.transfer_id uuid null` (index `ix_account_transactions_transfer_id`), `counterparty_iban varchar(26) null` (Iban conversion), `description varchar(140) null`.

- [ ] **Step 1:** Configure, `dotnet ef migrations add AddTransfersAndIdempotency --project src/NovaBank.Infrastructure --startup-project src/NovaBank.Api --output-dir Persistence/Migrations`; inspect Up/Down (only add columns/index/table).
- [ ] **Step 2:** `dotnet ef migrations has-pending-model-changes ...` → no changes. Full backend test suite still green (existing integration tests apply the migration).

### Task 3: Idempotency (yatırma/çekme)

**Files:**
- Create (Application/Common): `IIdempotencyStore.cs`, `IdempotencyGuard.cs`, `IdempotentResult.cs`, `IdempotencyErrors.cs`
- Create (Infrastructure): `Persistence/IdempotencyStore.cs`; register in DI
- Create (Api): `Http/IdempotencyKeyHeader.cs` (validation), helper in `ApiControllerBase`
- Modify: `TransactionService.cs`, `TransactionsController.cs`, `ErrorCodes.cs` (`IdempotencyKeyReused = "7563"`), `GlobalExceptionHandler.cs` (7563 → 422)
- Test: `TransactionTests.cs` (helpers send key; new `IdempotencyTests.cs`), `AppFixture.cs` E2E `DepositAsync` sends key

**Interfaces — Produces:**
- `IIdempotencyStore`:
  - `Task<bool> TryClaimAsync(string key, string requestHash, DateTimeOffset now, CancellationToken)` — raw `INSERT ... ON CONFLICT (key) DO NOTHING`; true if inserted. Requires open transaction.
  - `Task<(string RequestHash, string? ResponseJson)> GetAsync(string key, CancellationToken)`
  - `Task CompleteAsync(string key, string responseJson, CancellationToken)` — raw UPDATE.
- `IdempotentResult<T>(T Value, bool Replayed)`
- `IdempotencyGuard(IIdempotencyStore, TimeProvider)`:
  - `static string Hash(string operation, Guid accountId, params string?[] parts)` — SHA-256 hex (lowercase) of `operation|accountId|part1|...`
  - `Task<IdempotentResult<TransactionDto>?> ClaimAsync(string key, string hash, CancellationToken)` — null when newly claimed; replay result when same hash; throws `IdempotencyErrors.Reused()` (7563, "Bu Idempotency-Key farklı bir istekte kullanılmış.") when different.
  - `Task CompleteAsync(string key, TransactionDto dto, CancellationToken)`
- Amount part normalized as `amount.ToString("0.00", CultureInfo.InvariantCulture)`.
- `TransactionService.DepositAsync/WithdrawAsync(Guid accountId, string idempotencyKey, MoveMoneyRequest, CancellationToken) : Task<IdempotentResult<TransactionDto>>`; operations `"deposit"`, `"withdraw"`.
- API: `[FromHeader(Name = "Idempotency-Key")] string? idempotencyKey`; `IdempotencyKeyHeader.Validate(string?)` throws `ValidationException` with property `"Idempotency-Key"`:
  - null/empty/whitespace → "Idempotency-Key başlığı zorunludur."
  - >100 or char outside 0x21–0x7E → "Idempotency-Key en çok 100 karakter olmalı ve yalnızca harf, rakam ve işaret içermelidir."
  - `ValidationErrorResponse.ToJsonPath` must keep `Idempotency-Key` as is (camelCase gives "idempotency-Key"; tests assert key `"Idempotency-Key"` → add exemption for names containing '-').
- `ApiControllerBase.IdempotentOk<T>(IdempotentResult<T>, string message)` sets `Idempotent-Replayed: true` when replayed.
- Header is validated before body validator.

- [ ] **Step 1: Failing tests** (`IdempotencyTests.cs`, own `DatabaseApiFixture`):
  - `Deposit_WithoutKey_Returns400` for missing, `""`, 101 chars, `"a b"`, `"ğ"`; errors key `Idempotency-Key`; balance unchanged.
  - `Deposit_SameKeyTwice_MovesMoneyOnce`: second 200, same `id`, header `Idempotent-Replayed: true`, balance 10, 1 transaction; first response has no such header.
  - `Deposit_SameKeyEquivalentAmount_Replays` (`10` then `10.00`).
  - `Deposit_SameKeyDifferentAmount_Returns422` (7563, title text).
  - `SameKeyOnDifferentOperation_Returns422` (deposit key reused on withdraw), and same key on another account → 422.
  - `Withdraw_FailedRequestKeyCanBeRetried`: withdraw 50 on 0 → 409; deposit 100 (other key); withdraw 50 same key → 200 not replayed.
  - `Deposit_SameKeyConcurrently_MovesMoneyOnce`: 10 parallel same key → all 200, exactly one non-replayed, balance 10, 1 transaction.
  - Update `TransactionTests` helpers to send `Guid.NewGuid()` key; add `PostJsonAsync(path, json, idempotencyKey)` overload in `JsonHttpExtensions`. Unreadable body tests keep 400.
- [ ] **Step 2:** Run → FAIL.
- [ ] **Step 3:** Implement. In `MoveAsync`: Begin → `ClaimAsync` (return replay) → existing logic → `CompleteAsync` → Commit.
- [ ] **Step 4:** Full backend suite PASS. E2E `AppFixture.DepositAsync` sends key.

### Task 4: Havale endpoint'i

**Files:**
- Create (Application/Transfers): `TransferRequest.cs`, `TransferRequestValidator.cs`, `TransferService.cs`, `TransferErrors.cs`
- Modify: `ErrorCodes.cs` (`RecipientNotFound="7560"`, `SameAccountTransfer="7561"`, `CurrencyMismatch="7562"`), `GlobalExceptionHandler.cs` (7560→404, 7562→409), `TransactionDto.cs` (+`TransferId`, `CounterpartyIban` string?, `Description`), `DependencyInjection.cs`
- Create (Api): `Controllers/TransfersController.cs`
- Test: `tests/NovaBank.Application.Tests/Transfers/TransferRequestValidatorTests.cs`, `tests/NovaBank.Api.IntegrationTests/TransferTests.cs`

**Interfaces:**
- `TransferRequest(string? ToIban, decimal Amount, string? Description)`; `static string NormalizeIban(string?)` (remove whitespace, upper-invariant).
- Validator messages: `toIban` → "Geçerli bir IBAN girin."; `amount` → existing amount message; `description` → "Açıklama en çok 140 karakter olabilir."
- `TransferService.TransferAsync(Guid fromAccountId, string idempotencyKey, TransferRequest, CancellationToken): Task<IdempotentResult<TransactionDto>>` — operation `"transfer"`, hash parts: normalized IBAN, amount "0.00", trimmed description. Flow exactly as spec §4.2 (lock order `Id.CompareTo`).
- Errors: `TransferErrors.RecipientNotFound()` "Alıcı hesap bulunamadı.", `SameAccount()` "Aynı hesaba havale yapılamaz.", `CurrencyMismatch()` "Hesapların para birimi farklı.", `RecipientClosed()` (7556) "Alıcı hesap kapalı.", `RecipientMaxBalanceExceeded()` (7559) "Alıcı hesap bakiyesi üst sınırı aşılır."
- `POST api/accounts/{accountId:guid}/transfers` → `IdempotentOk(result, "Havale yapıldı.")`.

- [ ] **Step 1: Failing tests:**
  - Validator: valid; IBAN with spaces/lowercase valid; null/empty/bad checksum/`DE...` invalid; amount rules; description 140 ok, 141 invalid, null ok.
  - Integration: `Transfer_MovesMoneyAndRecordsBothSides` (response fields, both balances, both lists show TransferOut/TransferIn with counterparty IBAN + description); each error row in spec §5.1 with balances unchanged and no rows; `Transfer_SameKeyTwice_MovesOnce`; `Transfer_OppositeDirectionsConcurrently_NoDeadlockAndTotalKept` (A,B 1000 each, 20×A→B 10 and 20×B→A 10 in parallel, all 200, balances 1000/1000, ledgers consistent); `Transfer_Concurrently_NeverOverdraws` (A 75, 20×10 → 7 ok). `AssertLedgerMatchesBalanceAsync` counts `TransferIn` as +.
- [ ] **Step 2:** Run → FAIL. **Step 3:** Implement. **Step 4:** Full backend suite PASS.
- [ ] **Step 5: Commit** backend: `feat: add transfers and idempotency keys`.

### Task 5: Frontend + E2E

**Files:**
- Modify: `frontend/src/api/client.ts` (`idempotencyKey?: string` option → header), `novabank.ts` (`deposit/withdraw(id, amount, key)`, `transfer(id, {toIban, amount, description}, key)`), `types.ts`
- Create: `frontend/src/hooks/useIdempotencyKey.ts` — `useIdempotencyKey(...deps): string` new `crypto.randomUUID()` when deps change.
- Modify: `Feedback.tsx` `Uncertain` gains optional `onRetry` → "Tekrar dene" button; `MoneyDialog.tsx` uses key + retry.
- Create: `frontend/src/components/TransferDialog.tsx`; Modify `AccountDetail.tsx` ("Havale" button, disabled if closed or balance 0), `TransactionList.tsx`, `styles.css` as needed.
- Test: `tests/NovaBank.E2E.Tests/TransferTests.cs`, update `CustomerPageTests` uncertain tests.

**Behavior pinned:**
- Uncertain view text stays; adds "Tekrar dene" (primary) next to "Hareketleri kontrol et".
- TransferDialog labels: "Alıcı IBAN", "Tutar", "Açıklama (isteğe bağlı)"; submit "Havale yap"; success toast "Havale yapıldı."; local IBAN check after removing spaces: `/^TR\d{24}$/` else "IBAN TR ile başlayan 26 karakter olmalı."; description counter "n/140".
- List: "Giden havale" (−) / "Gelen havale" (+), second line `formatIban(counterpartyIban)` and description.

- [ ] **Step 1: Failing E2E tests:** `Transfer_BetweenCustomers_ShowsOnBothSides`; `Transfer_InsufficientBalance_ShowsMessage` ("Bakiye yetersiz."); `Transfer_UnknownIban_ShowsFieldOrFormError` ("Alıcı hesap bulunamadı."); `Transfer_ButtonDisabledWhenBalanceZero`; `Deposit_WhenResponseIsLost_RetryDoesNotDuplicate` (abort after fetch, click "Tekrar dene" → balance 10, one transaction).
- [ ] **Step 2:** `npm run build` + `npm run lint` in frontend; E2E on chromium → FAIL then implement → PASS; run firefox + webkit.
- [ ] **Step 3: Commit** frontend: `feat: add transfer screen and safe retry`.
