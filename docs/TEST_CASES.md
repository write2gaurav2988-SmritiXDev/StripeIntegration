# Test Cases — Detailed Explanation

> Full breakdown of every unit test in the StripeIntegration solution: what it tests, how it's set up, what it asserts, and why it matters.

---

## Table of Contents

1. [Test Architecture Overview](#test-architecture-overview)
2. [Testing Tools & Patterns](#testing-tools--patterns)
3. [PaymentServiceTests (4 tests)](#paymentservicetests)
4. [SubscriptionServiceTests (4 tests)](#subscriptionservicetests)
5. [WebhookServiceTests (4 tests)](#webhookservicetests)
6. [AuthServiceTests (4 tests)](#authservicetests)
7. [AuditServiceTests (2 tests)](#auditservicetests)
8. [PaymentRepositoryTests (3 tests)](#paymentrepositorytests)
9. [Test Summary Matrix](#test-summary-matrix)
10. [Running the Tests](#running-the-tests)

---

## Test Architecture Overview

```
tests/StripeIntegration.Tests/
│
├── Services/                          ← Mock-based unit tests
│   ├── PaymentServiceTests.cs         4 tests   Service layer: one-time payments
│   ├── SubscriptionServiceTests.cs    4 tests   Service layer: subscriptions
│   ├── WebhookServiceTests.cs         4 tests   Service layer: webhook pipeline
│   ├── AuthServiceTests.cs            4 tests   Service layer: registration & login
│   └── AuditServiceTests.cs           2 tests   Service layer: audit trail
│
└── Repositories/                      ← EF Core InMemory integration tests
    └── PaymentRepositoryTests.cs      3 tests   Data layer: CRUD & queries
                                      ──────
                                      21 total
```

### Two Testing Strategies Used

| Strategy | Used In | How It Works |
|----------|---------|--------------|
| **Mock-based unit tests** | All `Services/` tests | External dependencies (`IUnitOfWork`, `IStripeAdapter`, `IAuditService`) are replaced with Moq mock objects. Tests verify the service's logic in complete isolation — no database, no Stripe API. |
| **InMemory integration tests** | `Repositories/` tests | Uses EF Core's `UseInMemoryDatabase` provider to spin up a real (in-memory) database. Tests verify that repository queries and persistence work correctly against actual EF Core behavior. |

---

## Testing Tools & Patterns

### Libraries

| Library | Version | Purpose |
|---------|---------|---------|
| **xUnit** | latest | Test framework. `[Fact]` attribute marks test methods. Constructor = setup (runs before each test). |
| **Moq** | 4.20.72 | Creates mock implementations of interfaces. `Mock<T>.Setup()` configures behavior. `Mock<T>.Verify()` asserts calls were made. |
| **FluentAssertions** | 8.8.0 | Readable assertion syntax. `result.Should().NotBeNull()` instead of `Assert.NotNull(result)`. |
| **EF Core InMemory** | 9.0.2 | In-memory database provider for repository tests. Each test gets a unique database name to prevent cross-test contamination. |

### Common Patterns in These Tests

**Arrange-Act-Assert (AAA):** Every test follows this structure:
- **Arrange** — Set up mock behaviors and test data
- **Act** — Call the method being tested
- **Assert** — Verify the result and/or that expected interactions occurred

**System Under Test (`_sut`):** Every test class creates the service being tested in the constructor, injecting mocked dependencies. The `_sut` variable always refers to the real service class being exercised.

**`It.IsAny<T>()`:** Moq matcher meaning "accept any value of this type." Used when the exact argument value doesn't matter for the test.

**`It.Is<T>(predicate)`:** Moq matcher meaning "accept only values that match this condition." Used to verify that the service passed correct data to its dependencies.

---

## PaymentServiceTests

> **File:** `tests/StripeIntegration.Tests/Services/PaymentServiceTests.cs`
> **System Under Test:** `PaymentService`
> **Mocked Dependencies:** `IUnitOfWork`, `IStripeAdapter`, `IAuditService`, `ILogger<PaymentService>`

### Constructor Setup

Every test starts with fresh mocks. The `PaymentService` is constructed with all four mocked dependencies, ensuring complete isolation from the database and Stripe API.

---

### Test 1: `CreateCheckoutSessionAsync_ValidRequest_ReturnsSession`

**What it tests:** The happy-path flow of creating a one-time payment checkout session.

**Setup (Arrange):**
- Creates a fake `Customer` entity with a known `StripeCustomerId` (`"cus_test123"`)
- Mocks `IUnitOfWork.Customers.GetByUserIdAsync` to return this customer
- Mocks `IStripeAdapter.CreateOneTimeCheckoutSessionAsync` to return a fake session ID (`"cs_test_session_id"`) and URL
- Mocks `IUnitOfWork.Payments.AddAsync` to accept any `Payment` and return it
- Mocks `IUnitOfWork.SaveChangesAsync` to succeed

**Action (Act):**
- Calls `_sut.CreateCheckoutSessionAsync(userId, request)` with a $50.00 CAD request

**Verification (Assert):**
1. Result is not null
2. `SessionId` equals `"cs_test_session_id"` — the value returned by the mocked Stripe adapter
3. `Url` equals the Stripe Checkout URL
4. `PaymentId` is a non-empty GUID — proving a local Payment entity was created
5. **Verify:** `Payments.AddAsync` was called exactly once with a `Payment` where `AmountInCents == 5000`, `Currency == "cad"`, and `Status == Pending`
6. **Verify:** `SaveChangesAsync` was called exactly once — proving the payment was persisted

**Why it matters:** Confirms the service correctly orchestrates: customer lookup → Stripe API call → local entity creation → persistence. If any step is skipped or misordered, the test fails.

---

### Test 2: `CreateCheckoutSessionAsync_NoCustomer_ThrowsEntityNotFound`

**What it tests:** Error handling when the user doesn't have a linked Stripe customer.

**Setup:** Mocks `GetByUserIdAsync` to return `null` (no customer exists).

**Verification:** The method throws `EntityNotFoundException`. This is critical because a user must have a Stripe customer record before they can make payments — this test ensures the service enforces that rule rather than passing a null ID to Stripe.

**Why it matters:** Prevents a `NullReferenceException` from reaching Stripe and ensures a clean 404 HTTP response to the API caller.

---

### Test 3: `GetPaymentAsync_Exists_ReturnsDto`

**What it tests:** Retrieving a payment by ID and mapping the entity to a DTO.

**Setup:** Creates a `Payment` entity with `Status = Succeeded` and `AmountInCents = 2500`. Mocks the repository to return it.

**Verification:**
1. Result is not null
2. `Id` matches the source entity
3. `AmountInCents` is `2500`
4. `Status` is the string `"Succeeded"` — proving the enum was correctly converted to a string in the DTO

**Why it matters:** Ensures entity-to-DTO mapping logic works correctly, especially the enum-to-string conversion that the API consumers rely on.

---

### Test 4: `GetPaymentAsync_NotFound_ReturnsNull`

**What it tests:** Graceful handling when a payment ID doesn't exist.

**Setup:** Mocks `GetByIdAsync` to return `null`.

**Verification:** The result is `null` (not an exception). The controller can then return 404.

**Why it matters:** Confirms the service doesn't throw when a lookup misses — it returns null and lets the controller decide the HTTP response.

---

## SubscriptionServiceTests

> **File:** `tests/StripeIntegration.Tests/Services/SubscriptionServiceTests.cs`
> **System Under Test:** `SubscriptionService`
> **Mocked Dependencies:** `IUnitOfWork`, `IStripeAdapter`, `IAuditService`, `ILogger<SubscriptionService>`

---

### Test 1: `CreateSubscriptionCheckoutAsync_ValidRequest_ReturnsSession`

**What it tests:** Happy path for creating a subscription checkout session.

**Setup:**
- Creates a fake `Customer` with `StripeCustomerId = "cus_test456"`
- Mocks the Stripe adapter to return a subscription checkout session ID and URL
- Passes a request with `PriceId = "price_test123"`

**Verification:**
1. `SessionId` equals `"cs_sub_test_id"`
2. `Url` contains `"checkout.stripe.com"` — confirming the redirect URL comes from Stripe

**Why it matters:** Validates the subscription checkout flow — similar to the payment flow but uses Stripe's `subscription` mode instead of `payment` mode.

---

### Test 2: `CancelSubscriptionAsync_ExistingSubscription_CancelsSuccessfully`

**What it tests:** Full cancellation workflow — local entity update + Stripe API call.

**Setup:** Creates a `Subscription` entity with `Status = Active` and `StripeSubscriptionId = "sub_test789"`.

**Verification:**
1. **Verify:** `IStripeAdapter.CancelSubscriptionAsync("sub_test789")` was called exactly once — proving the service actually tells Stripe to cancel
2. **Verify:** `Subscriptions.UpdateAsync` was called with a subscription where:
   - `Status == Canceled` — local status updated
   - `CanceledAtUtc != null` — cancellation timestamp was set

**Why it matters:** Cancellation must happen in both places (Stripe + local DB). This test catches bugs where one side is updated but not the other, which would cause data inconsistency.

---

### Test 3: `CancelSubscriptionAsync_NotFound_ThrowsEntityNotFound`

**What it tests:** Attempting to cancel a subscription that doesn't exist.

**Setup:** Mocks repository to return `null`.

**Verification:** Throws `EntityNotFoundException`.

**Why it matters:** Prevents the service from calling `CancelSubscriptionAsync` on Stripe with a null ID, which would cause a confusing Stripe API error.

---

### Test 4: `GetSubscriptionAsync_Exists_ReturnsMappedDto`

**What it tests:** Entity-to-DTO mapping for subscriptions.

**Setup:** Creates a `Subscription` with `Status = Active` and `StripeSubscriptionId = "sub_test"`.

**Verification:**
1. `StripeSubscriptionId` equals `"sub_test"`
2. `Status` equals the string `"Active"` — enum-to-string mapping confirmed

**Why it matters:** Same as the payment DTO mapping test — ensures API consumers receive correctly formatted data.

---

## WebhookServiceTests

> **File:** `tests/StripeIntegration.Tests/Services/WebhookServiceTests.cs`
> **System Under Test:** `WebhookService`
> **Mocked Dependencies:** `IUnitOfWork`, `IStripeAdapter`, `IAuditService`, `ILogger<WebhookService>`, `IConfiguration`
>
> The `IConfiguration` is built from an in-memory dictionary with `Stripe:WebhookSecret = "whsec_test_secret"`.

These tests cover the most critical and complex service in the system — the webhook processing pipeline.

---

### Test 1: `ProcessWebhookAsync_InvalidSignature_ReturnsFailure`

**What it tests:** Step 1 of the pipeline — signature verification failure.

**Setup:** Mocks `ConstructAndVerifyEvent` to throw an `Exception("Invalid signature")` — simulating what happens when a webhook payload is tampered with or the signing secret is wrong.

**Verification:**
1. `result.Success` is `false`
2. `result.Message` contains `"Signature verification failed"`

**What does NOT happen:**
- No `WebhookEvent` record is created
- No payment/subscription entities are modified
- No audit log is written

**Why it matters:** This is a **security gate**. If signature verification fails, the webhook must be rejected immediately without any side effects. A real attacker could send fake webhook payloads to manipulate payment statuses — this test ensures the system blocks them.

---

### Test 2: `ProcessWebhookAsync_DuplicateEvent_ReturnsAlreadyProcessed`

**What it tests:** Step 2 of the pipeline — idempotency check.

**Setup:**
- Signature verification succeeds (returns event ID `"evt_test_123"`)
- `WebhookEvents.ExistsAsync("evt_test_123")` returns `true` — event was already processed

**Verification:**
1. `result.Success` is `true` — not an error, just a no-op
2. `result.Message` is exactly `"Already processed"`

**What does NOT happen:**
- No duplicate `WebhookEvent` record is created
- No payment/subscription entities are touched a second time

**Why it matters:** Stripe can send the same webhook multiple times (retries, network issues). Without idempotency, a payment could be marked as "Succeeded" twice, a subscription could be created twice, etc. This test ensures duplicate events are silently acknowledged.

---

### Test 3: `ProcessWebhookAsync_NewCheckoutCompleted_ProcessesSuccessfully`

**What it tests:** The complete happy path for a `checkout.session.completed` event (payment mode).

**Setup:**
- Signature verification succeeds → returns event ID, type `"checkout.session.completed"`, and JSON payload containing `session.id`, `mode: "payment"`, and `payment_intent: "pi_test123"`
- Idempotency check returns `false` (new event)
- `WebhookEvents.AddAsync` accepts the new event record
- A `Payment` entity with `Status = Pending` exists for the session ID
- `SaveChangesAsync` succeeds

**Verification:**
1. `result.Success` is `true`
2. `result.Message` is `"Processed"`
3. **Verify:** `Payments.UpdateAsync` was called exactly once with a payment where:
   - `Status == Succeeded` — payment status was updated from Pending
   - `StripePaymentIntentId == "pi_test123"` — the payment intent ID was extracted from the webhook JSON and saved

**Why it matters:** This is the test that proves the core business logic works: when Stripe confirms a payment, the system updates the local record. It also proves the webhook JSON is correctly parsed and the `payment_intent` field is extracted and stored.

---

### Test 4: `ProcessWebhookAsync_UnhandledEventType_ProcessesWithoutError`

**What it tests:** Graceful handling of webhook event types the system doesn't have a handler for.

**Setup:**
- Signature verification succeeds → event type is `"some.unknown.event"`
- Idempotency check returns `false` (new event)
- Event is persisted in `WebhookEvents`

**Verification:**
1. `result.Success` is `true` — the system doesn't crash on unknown events

**What does NOT happen:**
- No exceptions are thrown
- No payment/subscription entities are modified

**Why it matters:** In production, you may configure Stripe to send more event types than your code handles. The system must acknowledge these gracefully (return 200 to Stripe) without crashing. This test ensures forward compatibility.

---

## AuthServiceTests

> **File:** `tests/StripeIntegration.Tests/Services/AuthServiceTests.cs`
> **System Under Test:** `AuthService`
> **Mocked Dependencies:** `IUnitOfWork`, `IStripeAdapter`, `IAuditService`, `ILogger<AuthService>`, `IConfiguration`
>
> The `IConfiguration` provides JWT settings: a 48-character secret key, issuer/audience `"StripeIntegration"`, and 24-hour expiry.

---

### Test 1: `RegisterAsync_NewUser_ReturnsTokenAndCreatesCustomer`

**What it tests:** The complete registration flow — user creation + Stripe customer creation + JWT issuance.

**Setup:**
- `GetByEmailAsync("new@example.com")` returns `null` (email not taken)
- `Users.AddAsync` accepts the new user and returns it
- `IStripeAdapter.CreateCustomerAsync` returns `"cus_new_test123"`
- `Customers.AddAsync` accepts the new customer
- `SaveChangesAsync` succeeds

**Verification:**
1. `result.Token` is not null or empty — a JWT was generated
2. `result.Email` is `"new@example.com"` — matches the request
3. `result.Role` is `"User"` — default role for new registrations
4. `result.ExpiresAtUtc` is in the future — token has a valid expiration
5. **Verify:** `CreateCustomerAsync("new@example.com", "John Doe")` was called exactly once — proving a Stripe customer was created
6. **Verify:** `Customers.AddAsync` was called with a customer where `StripeCustomerId == "cus_new_test123"` — proving the Stripe ID was stored locally

**Why it matters:** Registration is a multi-step process (create user → hash password → create Stripe customer → link them → issue JWT). If any step fails silently, the user could end up with an account but no Stripe customer (can't make payments), or a Stripe customer but no local record (data leak). This test validates the entire chain.

---

### Test 2: `RegisterAsync_DuplicateEmail_ThrowsDuplicateEntity`

**What it tests:** Rejecting registration when the email is already taken.

**Setup:** `GetByEmailAsync("exists@example.com")` returns an existing `User` entity.

**Verification:** Throws `DuplicateEntityException`.

**What does NOT happen:**
- No password hashing
- No Stripe customer creation
- No database writes

**Why it matters:** Prevents duplicate accounts and wasted Stripe customer objects. The early-exit behavior is important — we don't want to create a Stripe customer and then fail on the database unique constraint.

---

### Test 3: `LoginAsync_ValidCredentials_ReturnsToken`

**What it tests:** Successful login with correct email and password.

**Setup (complex — tests the real hashing):**
1. First, calls `RegisterAsync` to create a user with a real HMAC-SHA512 password hash (using the actual hashing logic inside `AuthService`)
2. Captures the `User` object that was created during registration (including its `PasswordHash`)
3. Reconfigures the mock so `GetByEmailAsync` returns this captured user
4. Then calls `LoginAsync` with the same password

**Verification:**
1. `result.Token` is not null or empty — JWT was issued
2. `result.Email` is `"test@example.com"`

**Why it matters:** This test is deliberately realistic — it doesn't hardcode a password hash. Instead, it uses the service's own registration logic to create a hash, then verifies that the same service's login logic can verify it. This catches bugs in hash generation, salt handling, or comparison logic.

---

### Test 4: `LoginAsync_InvalidEmail_ThrowsAuthenticationException`

**What it tests:** Login with an email that doesn't exist.

**Setup:** `GetByEmailAsync("no@example.com")` returns `null`.

**Verification:** Throws `AuthenticationException`.

**Why it matters:** Ensures the system returns a clean authentication error rather than a `NullReferenceException` when trying to access the non-existent user's `PasswordHash`.

---

## AuditServiceTests

> **File:** `tests/StripeIntegration.Tests/Services/AuditServiceTests.cs`
> **System Under Test:** `AuditService`
> **Mocked Dependencies:** `IUnitOfWork`, `ILogger<AuditService>`

---

### Test 1: `LogAsync_PersistsAuditEntry`

**What it tests:** A complete audit log entry is created with all fields populated.

**Setup:** Mocks `AuditLogs.AddAsync` to accept any `AuditLog` and `SaveChangesAsync` to succeed.

**Action:** Calls `LogAsync` with all parameters: `userId`, `PaymentCreated` action, entity type `"Payment"`, entity ID `"pay_123"`, JSON details, correlation ID `"corr_abc"`, IP address `"127.0.0.1"`.

**Verification:**
1. **Verify:** `AuditLogs.AddAsync` was called exactly once with an `AuditLog` where:
   - `UserId` matches the provided user ID
   - `Action` is `PaymentCreated`
   - `EntityType` is `"Payment"`
   - `EntityId` is `"pay_123"`
   - `CorrelationId` is `"corr_abc"`
2. **Verify:** `SaveChangesAsync` was called exactly once — the audit log was persisted

**Why it matters:** Audit logs are essential for compliance and debugging. This test ensures every field flows through correctly from the service call to the database.

---

### Test 2: `LogAsync_NullUserId_StillPersists`

**What it tests:** Audit logs can be created without a user ID (for system-level events like webhook processing).

**Action:** Calls `LogAsync` with `userId: null` and action `WebhookProcessed`.

**Verification:**
1. **Verify:** `AuditLogs.AddAsync` was called with an `AuditLog` where `UserId == null` and `Action == WebhookProcessed`

**Why it matters:** Webhooks arrive from Stripe without a user context. The audit service must accept null user IDs without throwing. Without this test, a non-nullable assumption in the audit code could crash the webhook pipeline.

---

## PaymentRepositoryTests

> **File:** `tests/StripeIntegration.Tests/Repositories/PaymentRepositoryTests.cs`
> **System Under Test:** `PaymentRepository`
> **Database:** EF Core InMemory (new database per test via unique `Guid` name)
> **Implements `IDisposable`:** Disposes the `AppDbContext` after each test

These tests use a real EF Core `AppDbContext` with the InMemory provider. They verify that the repository's LINQ queries work correctly against actual EF Core behavior.

---

### Test 1: `AddAsync_ValidPayment_PersistsCorrectly`

**What it tests:** Creating a payment and reading it back by ID.

**Setup:**
1. Creates a `User` and `Customer` in the in-memory database (required by foreign key relationships)
2. Creates a `Payment` with `StripeSessionId = "cs_test_123"` and `AmountInCents = 5000`

**Action:**
1. Calls `_sut.AddAsync(payment)` to add to the change tracker
2. Calls `_context.SaveChangesAsync()` to persist
3. Calls `_sut.GetByIdAsync(payment.Id)` to read back

**Verification:**
1. Retrieved payment is not null — it was persisted
2. `StripeSessionId` is `"cs_test_123"` — data integrity maintained
3. `AmountInCents` is `5000` — numeric values stored correctly

**Why it matters:** Validates the full write-read cycle through EF Core. Catches issues with entity configuration (e.g., wrong primary key, missing DbSet, misconfigured relationships).

---

### Test 2: `GetByStripeSessionIdAsync_Exists_ReturnsPayment`

**What it tests:** The custom query method that looks up payments by Stripe Checkout Session ID.

**Setup:** Seeds a payment with `StripeSessionId = "cs_unique_session"` and `AmountInCents = 3000`.

**Action:** Calls `_sut.GetByStripeSessionIdAsync("cs_unique_session")`.

**Verification:**
1. Result is not null — the query found the payment
2. `AmountInCents` is `3000` — correct payment was returned

**Why it matters:** This query is used by `WebhookService` when processing `checkout.session.completed` events. If it doesn't work, webhooks can't update payment statuses. The test ensures the `FirstOrDefaultAsync` LINQ query against `StripeSessionId` works correctly.

---

### Test 3: `GetByCustomerIdAsync_ReturnsAllForCustomer`

**What it tests:** Querying all payments belonging to a specific customer.

**Setup:** Seeds two payments for the same customer (`cs_1` with $10.00 and `cs_2` with $20.00).

**Action:** Calls `_sut.GetByCustomerIdAsync(customer.Id)`.

**Verification:** The result list has exactly 2 items.

**Why it matters:** Validates the `Where(p => p.CustomerId == customerId)` query returns all matching records (not just the first). Used by the `GET /api/payments/by-customer/{id}` endpoint.

---

## Test Summary Matrix

| # | Test Class | Test Name | Type | Tests What | Expected Outcome |
|---|------------|-----------|------|------------|------------------|
| 1 | PaymentServiceTests | `CreateCheckoutSessionAsync_ValidRequest_ReturnsSession` | Mock | Happy path: checkout session creation | Returns session ID + URL, persists Payment with Pending status |
| 2 | PaymentServiceTests | `CreateCheckoutSessionAsync_NoCustomer_ThrowsEntityNotFound` | Mock | Error: no customer for user | Throws `EntityNotFoundException` |
| 3 | PaymentServiceTests | `GetPaymentAsync_Exists_ReturnsDto` | Mock | Payment lookup + entity→DTO mapping | Returns correctly mapped `PaymentDto` |
| 4 | PaymentServiceTests | `GetPaymentAsync_NotFound_ReturnsNull` | Mock | Payment lookup miss | Returns `null` (no exception) |
| 5 | SubscriptionServiceTests | `CreateSubscriptionCheckoutAsync_ValidRequest_ReturnsSession` | Mock | Happy path: subscription checkout | Returns session ID + URL |
| 6 | SubscriptionServiceTests | `CancelSubscriptionAsync_ExistingSubscription_CancelsSuccessfully` | Mock | Cancellation: Stripe + local DB | Calls Stripe cancel, updates status + timestamp |
| 7 | SubscriptionServiceTests | `CancelSubscriptionAsync_NotFound_ThrowsEntityNotFound` | Mock | Error: subscription doesn't exist | Throws `EntityNotFoundException` |
| 8 | SubscriptionServiceTests | `GetSubscriptionAsync_Exists_ReturnsMappedDto` | Mock | Subscription lookup + mapping | Returns correctly mapped `SubscriptionDto` |
| 9 | WebhookServiceTests | `ProcessWebhookAsync_InvalidSignature_ReturnsFailure` | Mock | Security: invalid signature | Returns `Success=false`, no side effects |
| 10 | WebhookServiceTests | `ProcessWebhookAsync_DuplicateEvent_ReturnsAlreadyProcessed` | Mock | Idempotency: duplicate event | Returns `Success=true, "Already processed"` |
| 11 | WebhookServiceTests | `ProcessWebhookAsync_NewCheckoutCompleted_ProcessesSuccessfully` | Mock | Full pipeline: checkout.session.completed | Updates Payment → Succeeded, stores PaymentIntentId |
| 12 | WebhookServiceTests | `ProcessWebhookAsync_UnhandledEventType_ProcessesWithoutError` | Mock | Forward compat: unknown event type | Returns `Success=true`, no crash |
| 13 | AuthServiceTests | `RegisterAsync_NewUser_ReturnsTokenAndCreatesCustomer` | Mock | Full registration: User + Stripe + JWT | Returns valid JWT, creates Stripe customer |
| 14 | AuthServiceTests | `RegisterAsync_DuplicateEmail_ThrowsDuplicateEntity` | Mock | Error: email already registered | Throws `DuplicateEntityException` |
| 15 | AuthServiceTests | `LoginAsync_ValidCredentials_ReturnsToken` | Mock | Login with real password hash verification | Returns valid JWT |
| 16 | AuthServiceTests | `LoginAsync_InvalidEmail_ThrowsAuthenticationException` | Mock | Error: email doesn't exist | Throws `AuthenticationException` |
| 17 | AuditServiceTests | `LogAsync_PersistsAuditEntry` | Mock | Audit log with all fields | All fields persisted, `SaveChangesAsync` called |
| 18 | AuditServiceTests | `LogAsync_NullUserId_StillPersists` | Mock | Audit log for system events | Null `UserId` accepted, entry persisted |
| 19 | PaymentRepositoryTests | `AddAsync_ValidPayment_PersistsCorrectly` | InMemory | Write + read-back via EF Core | Entity roundtrips correctly |
| 20 | PaymentRepositoryTests | `GetByStripeSessionIdAsync_Exists_ReturnsPayment` | InMemory | Custom query by Stripe session ID | Correct payment found |
| 21 | PaymentRepositoryTests | `GetByCustomerIdAsync_ReturnsAllForCustomer` | InMemory | List query by customer ID | All 2 matching payments returned |

---

## Running the Tests

### Run all tests

```bash
dotnet test
```

### Run with verbose output

```bash
dotnet test --verbosity normal
```

### Run a specific test class

```bash
dotnet test --filter "PaymentServiceTests"
dotnet test --filter "WebhookServiceTests"
```

### Run a specific test method

```bash
dotnet test --filter "CreateCheckoutSessionAsync_ValidRequest_ReturnsSession"
```

### Run only service tests (exclude repository tests)

```bash
dotnet test --filter "Namespace~Services"
```

### Run only repository tests

```bash
dotnet test --filter "Namespace~Repositories"
```

### Expected output (all passing)

```
Test summary: total: 21, failed: 0, succeeded: 21, skipped: 0
Build succeeded
```

---

_All 21 tests validate the system's behavior without making real API calls or using a real database._
