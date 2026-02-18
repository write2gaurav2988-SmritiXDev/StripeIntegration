# Code Files Reference & End-to-End Workflow

> A complete guide to every source file in the StripeIntegration solution, what it does, and how data flows through the system during each operation.

---

## Table of Contents

1. [Solution at a Glance](#solution-at-a-glance)
2. [File-by-File Reference](#file-by-file-reference)
   - [Domain Layer](#domain-layer)
   - [Application Layer](#application-layer)
   - [Infrastructure Layer](#infrastructure-layer)
   - [API Layer](#api-layer)
   - [Tests](#tests)
3. [End-to-End Workflows](#end-to-end-workflows)
   - [Application Startup](#workflow-1-application-startup)
   - [User Registration](#workflow-2-user-registration)
   - [User Login](#workflow-3-user-login)
   - [One-Time Payment](#workflow-4-one-time-payment-via-stripe-checkout)
   - [Subscription Checkout](#workflow-5-subscription-checkout)
   - [Subscription Cancellation](#workflow-6-subscription-cancellation)
   - [Webhook Processing](#workflow-7-webhook-processing)
   - [Admin Queries](#workflow-8-admin-queries)
4. [Cross-Cutting Concerns](#cross-cutting-concerns)
5. [Dependency Map](#dependency-map)

---

## Solution at a Glance

```
56 source files across 5 projects, organized in 4 clean architecture layers:

 Domain (14 files)          — Entities, enums, interfaces, exceptions
 Application (17 files)     — DTOs, service interfaces, service implementations
 Infrastructure (13 files)  — EF Core, repositories, Stripe SDK wrapper, DI
 API (9 files)              — Controllers, middleware, startup
 Tests (6 files)            — Unit tests (xUnit + Moq + FluentAssertions)
```

---

## File-by-File Reference

### Domain Layer

> `src/StripeIntegration.Domain/` — Pure C#, zero external dependencies. Defines the business model and contracts.

#### Entities

| # | File | Purpose |
|---|------|---------|
| 1 | `Entities/BaseEntity.cs` | Abstract base class all entities inherit from. Provides `Id` (Guid, auto-generated), `CreatedAtUtc` (auto-set to UTC now), and `UpdatedAtUtc` (nullable, set on updates). |
| 2 | `Entities/User.cs` | Application user. Stores `Email`, `PasswordHash` (HMAC-SHA512), `FullName`, and `Role` (enum: User or Admin). Has navigation properties to `Customer` (one-to-one) and `AuditLogs` (one-to-many). |
| 3 | `Entities/Customer.cs` | Bridge between a local `User` and a Stripe Customer object. Stores `UserId`, `StripeCustomerId` (the `cus_` ID from Stripe), `Email`, and `PreferredCurrency` (defaults to `"cad"`). Has navigation properties to `Payments` and `Subscriptions`. |
| 4 | `Entities/Payment.cs` | Represents a one-time payment lifecycle. Tracks `StripeSessionId` (the `cs_` Checkout Session ID), `StripePaymentIntentId` (the `pi_` ID set by webhooks), `AmountInCents`, `Currency`, `Status` (enum), `Description`, and `FailureReason`. Linked to `Customer` via foreign key. |
| 5 | `Entities/Subscription.cs` | Represents a recurring subscription lifecycle. Tracks `StripeSubscriptionId`, `StripePriceId`, `Status` (enum), `CurrentPeriodStartUtc`/`EndUtc`, `CancelAtPeriodEnd`, and `CanceledAtUtc`. Linked to `Customer`. |
| 6 | `Entities/WebhookEvent.cs` | Records every inbound Stripe webhook for idempotent processing. Stores `StripeEventId` (unique), `EventType` (e.g., `checkout.session.completed`), `Status` (enum tracking processing state), `Payload` (raw JSON), `ErrorMessage`, `ProcessedAtUtc`, and `RetryCount`. |
| 7 | `Entities/AuditLog.cs` | Immutable audit trail entry. Once created, never updated. Records `UserId` (nullable for system actions), `Action` (enum), `EntityType`, `EntityId`, `Details` (JSON), `IpAddress`, and `CorrelationId`. |
| 8 | `Entities/IdempotencyKey.cs` | Prevents duplicate processing of webhook events. Stores a `Key` (typically the Stripe event ID) and an `ExpiresAtUtc` for cleanup. |

#### Enums

| # | File | Values | Purpose |
|---|------|--------|---------|
| 9 | `Enums/PaymentStatus.cs` | `Pending`, `Processing`, `Succeeded`, `Failed`, `Canceled`, `Refunded`, `RequiresAction` | Tracks payment state through its lifecycle. |
| 10 | `Enums/SubscriptionStatus.cs` | `Incomplete`, `IncompleteExpired`, `Trialing`, `Active`, `PastDue`, `Canceled`, `Unpaid`, `Paused` | Mirrors Stripe's subscription status values. |
| 11 | `Enums/UserRole.cs` | `User`, `Admin` | Two-role authorization model. Admin unlocks `/api/admin` endpoints. |
| 12 | `Enums/WebhookEventStatus.cs` | `Received`, `Processing`, `Processed`, `Failed`, `Skipped` | Tracks webhook event through the processing pipeline. |
| 13 | `Enums/AuditAction.cs` | `PaymentCreated`, `PaymentSucceeded`, `PaymentFailed`, `SubscriptionCreated`, `SubscriptionCanceled`, `SubscriptionUpdated`, `CustomerCreated`, `WebhookProcessed`, `UserRegistered` | Every auditable action in the system. |

#### Interfaces (Ports)

| # | File | Purpose |
|---|------|---------|
| 14 | `Interfaces/IRepository.cs` | Generic repository contract: `GetByIdAsync`, `GetAllAsync`, `AddAsync`, `UpdateAsync`, `DeleteAsync`. All Infrastructure repositories implement this. |
| 15 | `Interfaces/IUserRepository.cs` | Extends `IRepository<User>`. Adds `GetByEmailAsync(email)` for login/registration lookups. |
| 16 | `Interfaces/ICustomerRepository.cs` | Extends `IRepository<Customer>`. Adds `GetByStripeCustomerIdAsync` and `GetByUserIdAsync`. |
| 17 | `Interfaces/IPaymentRepository.cs` | Extends `IRepository<Payment>`. Adds `GetByStripeSessionIdAsync`, `GetByStripePaymentIntentIdAsync`, `GetByCustomerIdAsync`. |
| 18 | `Interfaces/ISubscriptionRepository.cs` | Extends `IRepository<Subscription>`. Adds `GetByStripeSubscriptionIdAsync`, `GetByCustomerIdAsync`. |
| 19 | `Interfaces/IWebhookEventRepository.cs` | Extends `IRepository<WebhookEvent>`. Adds `GetByStripeEventIdAsync`, `ExistsAsync(stripeEventId)`. |
| 20 | `Interfaces/IAuditLogRepository.cs` | Extends `IRepository<AuditLog>`. Adds `GetByUserIdAsync`, `GetByCorrelationIdAsync`. |
| 21 | `Interfaces/IIdempotencyKeyRepository.cs` | Extends `IRepository<IdempotencyKey>`. Adds `GetByKeyAsync`, `ExistsAsync(key)`, `CleanupExpiredAsync`. |
| 22 | `Interfaces/IUnitOfWork.cs` | Coordinates all 7 repositories under a single transaction boundary. Exposes each repo as a property and `SaveChangesAsync` / `Dispose`. |

#### Exceptions

| # | File | HTTP Status | Purpose |
|---|------|-------------|---------|
| 23 | `Exceptions/DomainException.cs` | 400 | Base exception with an `ErrorCode` property. All domain exceptions derive from it. |
| 24 | `Exceptions/EntityNotFoundException.cs` | 404 | Thrown when a lookup by ID or key returns null (e.g., customer not found for user). |
| 25 | `Exceptions/DuplicateEntityException.cs` | 409 | Thrown when creating an entity that already exists (e.g., registering with an existing email). |
| 26 | `Exceptions/PaymentProcessingException.cs` | 502 | Wraps Stripe API failures during payment/checkout operations. |
| 27 | `Exceptions/WebhookProcessingException.cs` | 400 | Wraps webhook signature verification or processing failures. |
| 28 | `Exceptions/AuthenticationException.cs` | 401 | Invalid credentials during login. |

---

### Application Layer

> `src/StripeIntegration.Application/` — Use-case orchestration. Depends only on Domain. Never touches Stripe SDK or EF Core directly.

#### DTOs (Data Transfer Objects)

| # | File | Records Defined | Purpose |
|---|------|-----------------|---------|
| 29 | `DTOs/AuthDtos.cs` | `RegisterRequest(Email, Password, FullName)`, `LoginRequest(Email, Password)`, `AuthResponse(Token, Email, Role, ExpiresAtUtc)` | Shapes for authentication request/response. |
| 30 | `DTOs/PaymentDtos.cs` | `CreateCheckoutSessionRequest(AmountInCents, Currency, ProductName, Description, Metadata)`, `CheckoutSessionResponse(SessionId, Url, PaymentId)`, `PaymentDto(Id, CustomerId, StripeSessionId, StripePaymentIntentId, AmountInCents, Currency, Status, Description, CreatedAtUtc)` | Shapes for payment operations. |
| 31 | `DTOs/SubscriptionDtos.cs` | `CreateSubscriptionCheckoutRequest(PriceId, TrialPeriodDays)`, `SubscriptionCheckoutResponse(SessionId, Url)`, `SubscriptionDto(Id, CustomerId, StripeSubscriptionId, StripePriceId, Status, ...)`, `CustomerDto(Id, UserId, StripeCustomerId, Email)` | Shapes for subscription operations. |
| 32 | `DTOs/WebhookDtos.cs` | `WebhookResult(Success, Message)` | Return shape from webhook processing. |
| 33 | `DTOs/CommonDtos.cs` | `ApiResponse<T>(Success, Data, Message)`, `ApiErrorResponse(Success, Error, Message, TraceId)` | Generic API envelope wrappers used by all controllers. |

#### Service Interfaces

| # | File | Methods | Purpose |
|---|------|---------|---------|
| 34 | `Interfaces/IPaymentService.cs` | `CreateCheckoutSessionAsync`, `GetPaymentAsync`, `GetPaymentsByCustomerAsync` | Contract for one-time payment operations. |
| 35 | `Interfaces/ISubscriptionService.cs` | `CreateSubscriptionCheckoutAsync`, `GetSubscriptionAsync`, `GetSubscriptionsByCustomerAsync`, `CancelSubscriptionAsync` | Contract for subscription lifecycle operations. |
| 36 | `Interfaces/IWebhookService.cs` | `ProcessWebhookAsync(payload, signature)` | Contract for webhook ingestion. |
| 37 | `Interfaces/IAuthService.cs` | `RegisterAsync`, `LoginAsync` | Contract for authentication. |
| 38 | `Interfaces/IAuditService.cs` | `LogAsync(userId, action, entityType, entityId, details, correlationId, ipAddress)` | Contract for audit trail writes. |
| 39 | `Interfaces/IStripeAdapter.cs` | `CreateOneTimeCheckoutSessionAsync`, `CreateSubscriptionCheckoutSessionAsync`, `CreateCustomerAsync`, `CancelSubscriptionAsync`, `ConstructAndVerifyEvent` | Adapter interface hiding the Stripe SDK. This is the boundary — nothing above this layer knows about Stripe types. |

#### Service Implementations

| # | File | What It Does |
|---|------|--------------|
| 40 | `Services/PaymentService.cs` | Implements `IPaymentService`. Looks up the customer for the requesting user, calls `IStripeAdapter` to create a Checkout Session, persists a `Payment` entity with `Pending` status, writes an audit log, and returns the Checkout URL. Query methods map `Payment` entities to `PaymentDto` records. |
| 41 | `Services/SubscriptionService.cs` | Implements `ISubscriptionService`. Similar to PaymentService but for subscriptions. On cancellation, calls `IStripeAdapter.CancelSubscriptionAsync`, updates the local `Subscription` entity to `Canceled` status with a timestamp, and writes an audit log. |
| 42 | `Services/WebhookService.cs` | Implements `IWebhookService`. The most complex service (~313 lines). Pipeline: **(1)** Verify signature via `IStripeAdapter.ConstructAndVerifyEvent` → **(2)** Check idempotency by querying `WebhookEvents` for the Stripe event ID → **(3)** Persist a `WebhookEvent` record with status `Received` → **(4)** Route by event type to one of 7 internal handlers → **(5)** Mark event as `Processed` or `Failed` → **(6)** Write audit log. Handlers: `HandleCheckoutSessionCompleted` (updates Payment or creates Subscription), `HandleInvoicePaid`, `HandleInvoicePaymentFailed`, `HandleSubscriptionUpdated`, `HandleSubscriptionDeleted`, `HandlePaymentIntentSucceeded`, `HandlePaymentIntentFailed`. |
| 43 | `Services/AuthService.cs` | Implements `IAuthService`. **Register**: validates email uniqueness, hashes password with HMAC-SHA512 (random salt), creates `User` entity, calls `IStripeAdapter.CreateCustomerAsync` to make a Stripe customer, persists a `Customer` entity linking the two, generates a JWT, writes audit log. **Login**: looks up user by email, verifies password hash, generates JWT. Token uses symmetric HMAC-SHA256 signing with claims for user ID, email, and role. |
| 44 | `Services/AuditService.cs` | Implements `IAuditService`. Creates an `AuditLog` entity with all provided fields, persists it via `IUnitOfWork`, and writes a structured log line via `ILogger`. |

---

### Infrastructure Layer

> `src/StripeIntegration.Infrastructure/` — Implements all interfaces defined in Domain and Application. This is where external libraries (EF Core, Stripe SDK) live.

#### Persistence

| # | File | What It Does |
|---|------|--------------|
| 45 | `Persistence/AppDbContext.cs` | EF Core `DbContext` with 7 `DbSet<>` properties. `OnModelCreating` configures everything via Fluent API: GUID primary keys, unique indexes on `User.Email`, `Customer.StripeCustomerId`, `Payment.StripeSessionId`, `Subscription.StripeSubscriptionId`, `WebhookEvent.StripeEventId`, `IdempotencyKey.Key`; enum-to-string conversions; max lengths; foreign key relationships (User↔Customer one-to-one, Customer→Payments/Subscriptions one-to-many, User→AuditLogs one-to-many). |
| 46 | `Persistence/Repositories/Repository.cs` | Generic EF Core repository implementing `IRepository<T>`. Provides `GetByIdAsync` (FindAsync), `GetAllAsync` (ToListAsync), `AddAsync` (AddAsync), `UpdateAsync` (stamps `UpdatedAtUtc`, calls Update), `DeleteAsync` (Remove). All operations go through the shared `AppDbContext`. |
| 47 | `Persistence/Repositories/UserRepository.cs` | Extends `Repository<User>`, implements `IUserRepository`. Adds `GetByEmailAsync` — `FirstOrDefaultAsync` where email matches. |
| 48 | `Persistence/Repositories/CustomerRepository.cs` | Extends `Repository<Customer>`, implements `ICustomerRepository`. Adds lookups by `StripeCustomerId` and by `UserId`. |
| 49 | `Persistence/Repositories/PaymentRepository.cs` | Extends `Repository<Payment>`, implements `IPaymentRepository`. Adds lookups by `StripeSessionId`, `StripePaymentIntentId`, and by `CustomerId` (returns list, ordered by `CreatedAtUtc` descending). |
| 50 | `Persistence/Repositories/SubscriptionRepository.cs` | Extends `Repository<Subscription>`, implements `ISubscriptionRepository`. Adds lookups by `StripeSubscriptionId` and by `CustomerId`. |
| 51 | `Persistence/Repositories/WebhookEventRepository.cs` | Extends `Repository<WebhookEvent>`, implements `IWebhookEventRepository`. Adds `GetByStripeEventIdAsync` and `ExistsAsync` (checks if any record with that Stripe event ID already exists). |
| 52 | `Persistence/Repositories/AuditLogRepository.cs` | Extends `Repository<AuditLog>`, implements `IAuditLogRepository`. Adds queries by `UserId` and `CorrelationId`, both ordered descending by `CreatedAtUtc`. |
| 53 | `Persistence/Repositories/IdempotencyKeyRepository.cs` | Extends `Repository<IdempotencyKey>`, implements `IIdempotencyKeyRepository`. Adds key lookup, existence check, and `CleanupExpiredAsync` (removes keys past their `ExpiresAtUtc`). |
| 54 | `Persistence/UnitOfWork.cs` | Implements `IUnitOfWork`. Lazy-instantiates all 7 concrete repository classes from a single shared `AppDbContext`. `SaveChangesAsync` delegates to the context. `Dispose` disposes the context. This is the transactional boundary — one `SaveChangesAsync` call persists all changes across all repositories atomically. |

#### Stripe SDK Wrapper

| # | File | What It Does |
|---|------|--------------|
| 55 | `Stripe/StripeAdapter.cs` | Implements `IStripeAdapter`. **The only file in the entire solution that references Stripe SDK types.** Sets `StripeConfiguration.ApiKey` from config in the constructor. Wraps: `SessionService.CreateAsync` (for both one-time and subscription checkout modes), `CustomerService.CreateAsync`, `SubscriptionService.CancelAsync`, and `EventUtility.ConstructEvent` (for webhook signature verification). All `StripeException`s are caught and re-thrown as domain `PaymentProcessingException` or `WebhookProcessingException`. |

#### Dependency Injection

| # | File | What It Does |
|---|------|--------------|
| 56 | `DependencyInjection.cs` | Static class with `AddInfrastructure(this IServiceCollection, IConfiguration)` extension method. Called from `Program.cs` to register everything: SQLite via `AddDbContext<AppDbContext>`, all 7 repositories as `Scoped`, `UnitOfWork` as `Scoped`, `StripeAdapter` as `Singleton`, and all 5 application services (`PaymentService`, `SubscriptionService`, `WebhookService`, `AuthService`, `AuditService`) as `Scoped`. |

---

### API Layer

> `StripeApp/` — The web host. Composes all layers, defines HTTP endpoints, and runs middleware.

#### Startup

| # | File | What It Does |
|---|------|--------------|
| 57 | `Program.cs` | Application entry point. **(1)** Bootstraps Serilog with structured console + rolling file output, enriched with `CorrelationId`. **(2)** Validates required config keys (`Stripe:SecretKey`, `Stripe:WebhookSecret`, `Jwt:Secret`). **(3)** Registers controllers, Swagger with Bearer JWT security definition, JWT authentication (HMAC-SHA256 symmetric key), and calls `AddInfrastructure` for all DI registrations. **(4)** Auto-creates the SQLite database via `EnsureCreatedAsync`. **(5)** Configures the middleware pipeline in order: CorrelationId → ExceptionHandler → RequestLogging → Authentication → Authorization → Controllers. **(6)** Maps a health-check root endpoint (`GET /`). |

#### Controllers

| # | File | Route | Auth | What It Does |
|---|------|-------|------|--------------|
| 58 | `Controllers/AuthController.cs` | `api/auth` | Anonymous (register, login); Authenticated (me) | **POST register**: validates request, delegates to `IAuthService.RegisterAsync`, returns JWT. **POST login**: delegates to `IAuthService.LoginAsync`, returns JWT. **GET me**: reads claims from the authenticated JWT and returns user profile. |
| 59 | `Controllers/PaymentsController.cs` | `api/payments` | Authenticated | **POST checkout**: extracts user ID from JWT claims, delegates to `IPaymentService.CreateCheckoutSessionAsync`, returns Checkout URL. **GET {id}**: retrieves a single payment. **GET by-customer/{customerId}**: lists all payments for a customer. **GET success / cancel**: simple redirect landing pages after Stripe Checkout. |
| 60 | `Controllers/SubscriptionsController.cs` | `api/subscriptions` | Authenticated | **POST checkout**: creates a subscription Checkout Session. **GET {id}**: retrieves a subscription. **GET by-customer/{customerId}**: lists subscriptions. **DELETE {id}**: cancels a subscription. **GET success / cancel**: redirect landing pages. |
| 61 | `Controllers/WebhooksController.cs` | `api/webhooks` | None (Stripe signature verified instead) | **POST /**: Reads the raw request body as a string (important — cannot use model binding because signature verification needs the exact bytes). Extracts the `Stripe-Signature` header. Delegates to `IWebhookService.ProcessWebhookAsync`. Always returns `200 OK` to prevent Stripe from retrying (even on processing errors). |
| 62 | `Controllers/AdminController.cs` | `api/admin` | Admin role required | **GET audit-logs**: queries `IUnitOfWork.AuditLogs.GetAllAsync()`, returns all audit entries. **GET webhook-events**: queries `IUnitOfWork.WebhookEvents.GetAllAsync()`. **GET users**: queries `IUnitOfWork.Users.GetAllAsync()`. All read-only. |

#### Middleware

| # | File | Pipeline Order | What It Does |
|---|------|----------------|--------------|
| 63 | `Middleware/CorrelationIdMiddleware.cs` | 1st (outermost) | Checks for an incoming `X-Correlation-ID` header. If present, reuses it; otherwise generates a new `Guid`. Pushes the value into Serilog's `LogContext` so every log line includes it. Also adds it to the response headers so clients can correlate requests. |
| 64 | `Middleware/GlobalExceptionHandlerMiddleware.cs` | 2nd | Wraps the entire request pipeline in a try/catch. Catches domain exceptions and maps them to HTTP status codes: `EntityNotFoundException` → 404, `DuplicateEntityException` → 409, `AuthenticationException` → 401, `PaymentProcessingException` → 502, `WebhookProcessingException` → 400, `DomainException` → 400, unknown exceptions → 500. Returns a standardized `ApiErrorResponse` JSON body. Hides exception details in non-Development environments. |
| 65 | `Middleware/RequestLoggingMiddleware.cs` | 3rd | Starts a `Stopwatch` before calling `next()`. After the response completes, logs a structured message with HTTP method, path, status code, elapsed milliseconds, and the correlation ID. |

---

### Tests

> `tests/StripeIntegration.Tests/` — xUnit tests using Moq for mocking and FluentAssertions for assertions.

| # | File | Tests | What It Verifies |
|---|------|-------|------------------|
| 66 | `Services/PaymentServiceTests.cs` | 4 | Checkout session creation (happy path with mocked Stripe adapter), customer-not-found throws `EntityNotFoundException`, payment lookup returns mapped DTO, payment not found returns null. |
| 67 | `Services/SubscriptionServiceTests.cs` | 4 | Subscription checkout creation, cancellation flow (calls Stripe + updates status + timestamps), not-found throws exception, subscription lookup returns mapped DTO. |
| 68 | `Services/WebhookServiceTests.cs` | 4 | Invalid signature returns failure, duplicate event ID returns "Already processed", `checkout.session.completed` event updates payment status to Succeeded, unhandled event type processes without error. |
| 69 | `Services/AuthServiceTests.cs` | 4 | Registration creates user + Stripe customer + returns JWT, duplicate email throws `DuplicateEntityException`, login with valid credentials returns JWT, invalid email throws `AuthenticationException`. |
| 70 | `Services/AuditServiceTests.cs` | 2 | Audit log is persisted with correct fields, null userId is accepted for system-level audit entries. |
| 71 | `Repositories/PaymentRepositoryTests.cs` | 3 | CRUD persistence using EF Core InMemory, query by Stripe session ID, query by customer ID returns all matching records. |

---

## End-to-End Workflows

### Workflow 1: Application Startup

```
dotnet run
    │
    ▼
Program.cs
    │
    ├─ 1. Create Serilog logger (console + file sinks)
    │
    ├─ 2. Validate configuration
    │     ├─ Stripe:SecretKey must exist
    │     ├─ Stripe:WebhookSecret must exist
    │     └─ Jwt:Secret must exist
    │
    ├─ 3. Register services
    │     ├─ AddControllers()
    │     ├─ AddSwaggerGen() with JWT bearer security
    │     ├─ AddAuthentication() + AddJwtBearer()
    │     │     └─ HMAC-SHA256, validates issuer/audience/lifetime
    │     └─ AddInfrastructure(config)     ← DependencyInjection.cs
    │           ├─ AddDbContext<AppDbContext> (SQLite)
    │           ├─ Register 7 repositories (Scoped)
    │           ├─ Register UnitOfWork (Scoped)
    │           ├─ Register StripeAdapter (Singleton)
    │           └─ Register 5 application services (Scoped)
    │
    ├─ 4. Build app
    │
    ├─ 5. Auto-create database
    │     └─ AppDbContext.Database.EnsureCreatedAsync()
    │           └─ Creates SQLite file + all tables from model
    │
    ├─ 6. Configure middleware pipeline (ORDER MATTERS)
    │     ├─ CorrelationIdMiddleware        ← runs first on every request
    │     ├─ GlobalExceptionHandlerMiddleware
    │     ├─ RequestLoggingMiddleware
    │     ├─ UseAuthentication()
    │     ├─ UseAuthorization()
    │     └─ MapControllers()
    │
    └─ 7. app.Run()  → Kestrel starts listening
```

---

### Workflow 2: User Registration

```
POST /api/auth/register
Body: { "email": "user@example.com", "password": "Pass123!", "fullName": "John" }
│
▼ CorrelationIdMiddleware — assigns X-Correlation-ID
▼ GlobalExceptionHandlerMiddleware — wraps in try/catch
▼ RequestLoggingMiddleware — starts stopwatch
▼ JWT Authentication — skipped (anonymous endpoint)
│
▼ AuthController.Register()
│   └─ Calls IAuthService.RegisterAsync(request)
│
▼ AuthService.RegisterAsync()                        ← Services/AuthService.cs
│
├─ 1. Check if email already exists
│     └─ IUnitOfWork.Users.GetByEmailAsync(email)
│           └─ UserRepository.GetByEmailAsync()      ← queries AppDbContext
│     If exists → throw DuplicateEntityException     → caught by middleware → 409
│
├─ 2. Hash password
│     └─ HMAC-SHA512 with random 64-byte salt
│     └─ Store as "salt:hash" in User.PasswordHash
│
├─ 3. Create User entity
│     └─ IUnitOfWork.Users.AddAsync(user)
│           └─ Repository<User>.AddAsync()           ← adds to DbContext change tracker
│
├─ 4. Save to get the User.Id
│     └─ IUnitOfWork.SaveChangesAsync()
│           └─ AppDbContext.SaveChangesAsync()        ← INSERT into Users table
│
├─ 5. Create Stripe customer
│     └─ IStripeAdapter.CreateCustomerAsync(email, fullName)
│           └─ StripeAdapter.CreateCustomerAsync()   ← Stripe SDK: CustomerService.CreateAsync()
│           └─ Returns "cus_XXXX"
│
├─ 6. Create Customer entity (links User ↔ Stripe)
│     └─ IUnitOfWork.Customers.AddAsync(customer)
│     └─ IUnitOfWork.SaveChangesAsync()              ← INSERT into Customers table
│
├─ 7. Generate JWT token
│     └─ Claims: sub=userId, email, role=User
│     └─ Signed with HMAC-SHA256 symmetric key
│     └─ Expires in configured hours (default 24)
│
├─ 8. Write audit log
│     └─ IAuditService.LogAsync(userId, UserRegistered, "User", userId)
│           └─ AuditService → IUnitOfWork.AuditLogs.AddAsync() → SaveChanges
│
└─ 9. Return AuthResponse(token, email, role, expiresAt)

▼ AuthController wraps in ApiResponse<AuthResponse> → 200 OK
▼ RequestLoggingMiddleware — logs "POST /api/auth/register 200 in 142ms"
```

---

### Workflow 3: User Login

```
POST /api/auth/login
Body: { "email": "user@example.com", "password": "Pass123!" }
│
▼ Middleware pipeline (same as above, anonymous)
│
▼ AuthController.Login()
│   └─ Calls IAuthService.LoginAsync(request)
│
▼ AuthService.LoginAsync()
│
├─ 1. Look up user by email
│     └─ IUnitOfWork.Users.GetByEmailAsync(email)
│     If not found → throw AuthenticationException    → middleware → 401
│
├─ 2. Verify password
│     └─ Extract salt from stored "salt:hash"
│     └─ Recompute HMAC-SHA512 with provided password
│     └─ Compare hashes
│     If mismatch → throw AuthenticationException     → middleware → 401
│
├─ 3. Generate JWT token (same as registration)
│
└─ 4. Return AuthResponse(token, email, role, expiresAt)
```

---

### Workflow 4: One-Time Payment via Stripe Checkout

```
POST /api/payments/checkout
Headers: Authorization: Bearer <JWT>
Body: { "amountInCents": 5000, "currency": "cad", "productName": "Widget", "description": "A widget" }
│
▼ Middleware pipeline
▼ JWT Authentication — validates token, extracts claims
│
▼ PaymentsController.CreateCheckout()
│   ├─ Extracts userId from JWT "sub" claim
│   └─ Calls IPaymentService.CreateCheckoutSessionAsync(userId, request)
│
▼ PaymentService.CreateCheckoutSessionAsync()        ← Services/PaymentService.cs
│
├─ 1. Look up customer for this user
│     └─ IUnitOfWork.Customers.GetByUserIdAsync(userId)
│     If not found → throw EntityNotFoundException   → middleware → 404
│
├─ 2. Create Stripe Checkout Session
│     └─ IStripeAdapter.CreateOneTimeCheckoutSessionAsync(
│           stripeCustomerId, amount, currency, productName, description,
│           metadata, successUrl, cancelUrl)
│           └─ StripeAdapter → Stripe SDK: SessionService.CreateAsync()
│                 ├─ Mode = "payment"
│                 ├─ LineItems with price_data (amount, currency, name)
│                 └─ Returns (sessionId: "cs_test_XXX", url: "https://checkout.stripe.com/...")
│
├─ 3. Create Payment entity
│     └─ Payment { CustomerId, StripeSessionId, AmountInCents, Currency, Status=Pending }
│     └─ IUnitOfWork.Payments.AddAsync(payment)
│     └─ IUnitOfWork.SaveChangesAsync()              ← INSERT into Payments table
│
├─ 4. Write audit log
│     └─ IAuditService.LogAsync(userId, PaymentCreated, "Payment", paymentId)
│
└─ 5. Return CheckoutSessionResponse(sessionId, url, paymentId)

▼ Controller returns 200 OK with { sessionId, url, paymentId }

─── Client-side ────────────────────────────────────────────
The client redirects the user's browser to the Checkout URL.
User enters test card 4242 4242 4242 4242 on Stripe's hosted page.
Stripe processes the payment and redirects to success/cancel URL.
Stripe also fires a webhook (see Workflow 7).
```

---

### Workflow 5: Subscription Checkout

```
POST /api/subscriptions/checkout
Headers: Authorization: Bearer <JWT>
Body: { "priceId": "price_XXXXX", "trialPeriodDays": null }
│
▼ Middleware + JWT auth
│
▼ SubscriptionsController.CreateCheckout()
│   └─ Calls ISubscriptionService.CreateSubscriptionCheckoutAsync(userId, request)
│
▼ SubscriptionService.CreateSubscriptionCheckoutAsync()
│
├─ 1. Look up customer (same as payment flow)
│
├─ 2. Create Stripe Checkout Session (subscription mode)
│     └─ IStripeAdapter.CreateSubscriptionCheckoutSessionAsync(
│           stripeCustomerId, priceId, successUrl, cancelUrl, trialPeriodDays)
│           └─ StripeAdapter → Stripe SDK: SessionService.CreateAsync()
│                 ├─ Mode = "subscription"
│                 └─ LineItems with existing Price ID
│
└─ 3. Return SubscriptionCheckoutResponse(sessionId, url)

─── After Stripe Checkout ──────────────────────────────────
Stripe fires checkout.session.completed webhook.
WebhookService creates the local Subscription entity (see Workflow 7).
Subsequent invoice.paid webhooks update the subscription period dates.
```

---

### Workflow 6: Subscription Cancellation

```
DELETE /api/subscriptions/{id}
Headers: Authorization: Bearer <JWT>
│
▼ Middleware + JWT auth
│
▼ SubscriptionsController.Cancel()
│   └─ Calls ISubscriptionService.CancelSubscriptionAsync(id)
│
▼ SubscriptionService.CancelSubscriptionAsync()
│
├─ 1. Look up subscription by ID
│     └─ IUnitOfWork.Subscriptions.GetByIdAsync(id)
│     If not found → throw EntityNotFoundException
│
├─ 2. Cancel at Stripe
│     └─ IStripeAdapter.CancelSubscriptionAsync(stripeSubscriptionId)
│           └─ StripeAdapter → Stripe SDK: SubscriptionService.CancelAsync()
│
├─ 3. Update local entity
│     └─ subscription.Status = Canceled
│     └─ subscription.CanceledAtUtc = DateTime.UtcNow
│     └─ IUnitOfWork.Subscriptions.UpdateAsync(subscription)
│     └─ IUnitOfWork.SaveChangesAsync()
│
├─ 4. Write audit log
│     └─ IAuditService.LogAsync(null, SubscriptionCanceled, ...)
│
└─ Return 204 No Content
```

---

### Workflow 7: Webhook Processing

This is the most complex flow — Stripe sends events asynchronously after payments, invoice charges, and subscription state changes.

```
POST /api/webhooks
Headers: Stripe-Signature: t=...,v1=...
Body: (raw JSON event payload from Stripe)
│
▼ CorrelationIdMiddleware — assigns correlation ID
▼ GlobalExceptionHandlerMiddleware
▼ No JWT auth (webhook endpoint is anonymous)
│
▼ WebhooksController.HandleWebhook()                 ← Controllers/WebhooksController.cs
│
├─ 1. Read raw body as string (not model-bound, because
│     signature verification needs the exact bytes)
│     └─ new StreamReader(Request.Body).ReadToEndAsync()
│
├─ 2. Extract Stripe-Signature header
│     └─ Request.Headers["Stripe-Signature"]
│
├─ 3. Delegate to service
│     └─ IWebhookService.ProcessWebhookAsync(payload, signature)
│
▼ WebhookService.ProcessWebhookAsync()               ← Services/WebhookService.cs
│
├─ STEP 1: Verify Signature
│     └─ IStripeAdapter.ConstructAndVerifyEvent(payload, signature, webhookSecret)
│           └─ StripeAdapter → Stripe SDK: EventUtility.ConstructEvent()
│           └─ Returns (stripeEventId, eventType, dataJson)
│     If signature invalid → return WebhookResult(false, "Signature verification failed")
│
├─ STEP 2: Idempotency Check
│     └─ IUnitOfWork.WebhookEvents.ExistsAsync(stripeEventId)
│     If already exists → return WebhookResult(true, "Already processed")
│
├─ STEP 3: Persist WebhookEvent Record
│     └─ Create WebhookEvent { StripeEventId, EventType, Status=Received, Payload }
│     └─ IUnitOfWork.WebhookEvents.AddAsync(webhookEvent)
│     └─ IUnitOfWork.SaveChangesAsync()
│
├─ STEP 4: Route to Handler (based on eventType)
│     │
│     ├─── "checkout.session.completed"
│     │     └─ HandleCheckoutSessionCompleted()
│     │           ├─ Parse JSON for session mode (payment vs subscription)
│     │           ├─ If mode=payment:
│     │           │     └─ Look up Payment by StripeSessionId
│     │           │     └─ Set Status=Succeeded, set StripePaymentIntentId
│     │           │     └─ UpdateAsync + SaveChangesAsync
│     │           └─ If mode=subscription:
│     │                 └─ Look up Customer by StripeCustomerId
│     │                 └─ Create Subscription entity { StripeSubscriptionId, StripePriceId, Status=Active }
│     │                 └─ AddAsync + SaveChangesAsync
│     │
│     ├─── "invoice.paid"
│     │     └─ HandleInvoicePaid()
│     │           └─ Look up Subscription by StripeSubscriptionId
│     │           └─ Update CurrentPeriodStartUtc / CurrentPeriodEndUtc
│     │           └─ Status = Active
│     │
│     ├─── "invoice.payment_failed"
│     │     └─ HandleInvoicePaymentFailed()
│     │           └─ Look up Subscription by StripeSubscriptionId
│     │           └─ Status = PastDue
│     │
│     ├─── "customer.subscription.updated"
│     │     └─ HandleSubscriptionUpdated()
│     │           └─ Sync status from Stripe's status string
│     │           └─ Update CancelAtPeriodEnd flag
│     │
│     ├─── "customer.subscription.deleted"
│     │     └─ HandleSubscriptionDeleted()
│     │           └─ Status = Canceled, set CanceledAtUtc
│     │
│     ├─── "payment_intent.succeeded"
│     │     └─ HandlePaymentIntentSucceeded()
│     │           └─ Look up Payment by StripePaymentIntentId
│     │           └─ Status = Succeeded
│     │
│     └─── "payment_intent.payment_failed"
│           └─ HandlePaymentIntentFailed()
│                 └─ Look up Payment by StripePaymentIntentId
│                 └─ Status = Failed, set FailureReason
│
├─ STEP 5: Update WebhookEvent Status
│     └─ webhookEvent.Status = Processed (or Failed if handler threw)
│     └─ webhookEvent.ProcessedAtUtc = DateTime.UtcNow
│     └─ IUnitOfWork.SaveChangesAsync()
│
├─ STEP 6: Audit Log
│     └─ IAuditService.LogAsync(null, WebhookProcessed, "WebhookEvent", stripeEventId)
│
└─ Return WebhookResult(true, "Processed")

▼ WebhooksController always returns 200 OK
   (even on failure — to prevent Stripe from retrying indefinitely)
```

---

### Workflow 8: Admin Queries

```
GET /api/admin/audit-logs
Headers: Authorization: Bearer <JWT with role=Admin>
│
▼ Middleware pipeline
▼ JWT Authentication — extracts claims
▼ Authorization — checks [Authorize(Roles = "Admin")]
│   If role != Admin → 403 Forbidden
│
▼ AdminController.GetAuditLogs()
│   └─ IUnitOfWork.AuditLogs.GetAllAsync()
│         └─ AuditLogRepository → AppDbContext.AuditLogs.ToListAsync()
│   └─ Maps entities to DTOs
│   └─ Returns 200 OK with ApiResponse<List<AuditLogDto>>
```

---

## Cross-Cutting Concerns

### How Correlation ID Flows Through the System

```
Incoming Request
    │
    ▼
CorrelationIdMiddleware
    ├─ Reads X-Correlation-ID header (or generates new GUID)
    ├─ Pushes into Serilog LogContext.PushProperty("CorrelationId", ...)
    ├─ Adds to Response headers
    │
    ▼
Every ILogger.Log* call in services automatically includes CorrelationId
    │
    ▼
RequestLoggingMiddleware logs it in the final request summary
    │
    ▼
AuditService.LogAsync() receives it as a parameter → stored in AuditLog entity
```

### How Exceptions Become HTTP Responses

```
Any service throws a domain exception
    │
    ▼
GlobalExceptionHandlerMiddleware catches it
    │
    ├─ EntityNotFoundException    → 404 Not Found
    ├─ DuplicateEntityException   → 409 Conflict
    ├─ AuthenticationException    → 401 Unauthorized
    ├─ PaymentProcessingException → 502 Bad Gateway
    ├─ WebhookProcessingException → 400 Bad Request
    ├─ DomainException (base)     → 400 Bad Request
    └─ Exception (unknown)        → 500 Internal Server Error
    │
    ▼
Returns standardized JSON:
{
  "success": false,
  "error": "ENTITY_NOT_FOUND",
  "message": "Customer not found",
  "traceId": "correlation-id-here"
}
```

### How the Unit of Work Coordinates Persistence

```
Service method called
    │
    ├─ IUnitOfWork.Customers.GetByUserIdAsync(...)    ← reads via repository
    ├─ IUnitOfWork.Payments.AddAsync(payment)          ← adds to change tracker
    ├─ IUnitOfWork.Payments.UpdateAsync(payment)       ← marks as modified
    │
    ▼
IUnitOfWork.SaveChangesAsync()
    │
    └─ AppDbContext.SaveChangesAsync()
         └─ All pending changes across ALL repositories
              are committed in a single database transaction
```

---

## Dependency Map

```
File depends on...

AuthController          → IAuthService
PaymentsController      → IPaymentService
SubscriptionsController → ISubscriptionService
WebhooksController      → IWebhookService
AdminController         → IUnitOfWork (direct read-only access)

AuthService         → IUnitOfWork, IStripeAdapter, IAuditService
PaymentService      → IUnitOfWork, IStripeAdapter, IAuditService
SubscriptionService → IUnitOfWork, IStripeAdapter, IAuditService
WebhookService      → IUnitOfWork, IStripeAdapter, IAuditService, IConfiguration
AuditService        → IUnitOfWork

UnitOfWork     → AppDbContext, all 7 Repository implementations
Repository<T>  → AppDbContext
StripeAdapter  → Stripe SDK (SessionService, CustomerService, SubscriptionService, EventUtility)
AppDbContext   → All Domain entities

Domain entities → nothing (pure C#)
Domain interfaces → Domain entities only
Application DTOs → nothing (pure records)
Application interfaces → Application DTOs, Domain enums
```

---

_All 56 source files working together to process payments through a clean, testable, auditable pipeline._
