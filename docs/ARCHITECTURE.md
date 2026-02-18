# Stripe Integration Demo — Architecture & Developer Guide

> **Environment**: .NET 9 · C# · Stripe TEST/SANDBOX mode · Currency: CAD · SQLite

---

## Table of Contents

1. [Architecture Overview](#architecture-overview)
2. [Project Structure](#project-structure)
3. [Dependency Graph](#dependency-graph)
4. [Flow Diagrams](#flow-diagrams)
5. [Developer Setup](#developer-setup)
6. [API Reference](#api-reference)
7. [Webhook Processing](#webhook-processing)
8. [Testing](#testing)
9. [Scalability Evolution Plan](#scalability-evolution-plan)

---

## Architecture Overview

This solution follows **Clean / Hexagonal Architecture** with strict layer isolation:

```
┌──────────────────────────────────────────────────────────────┐
│                     API  (StripeApp)                          │
│  Controllers · Middleware · Program.cs · Configuration       │
├──────────────────────────────────────────────────────────────┤
│              Application  (StripeIntegration.Application)    │
│  Service Interfaces · DTOs · Service Implementations         │
├──────────────────────────────────────────────────────────────┤
│           Infrastructure  (StripeIntegration.Infrastructure) │
│  EF Core · Repositories · Stripe SDK Adapter · DI Config    │
├──────────────────────────────────────────────────────────────┤
│                Domain  (StripeIntegration.Domain)            │
│  Entities · Enums · Interfaces (Ports) · Exceptions          │
└──────────────────────────────────────────────────────────────┘
```

**Key Principles:**
- Domain layer has **zero** external dependencies
- Application layer depends only on Domain
- Infrastructure implements interfaces defined in Domain/Application
- API layer composes everything via Dependency Injection
- Stripe SDK is wrapped behind `IStripeAdapter` — only `StripeAdapter.cs` touches Stripe types

---

## Project Structure

```
StripeIntegration/
├── StripeIntegration.sln
├── StripeApp/                          # API Layer (Web Host)
│   ├── Controllers/
│   │   ├── AuthController.cs           # Register, Login, Me
│   │   ├── PaymentsController.cs       # One-time payment checkout
│   │   ├── SubscriptionsController.cs  # Subscription lifecycle
│   │   ├── WebhooksController.cs       # Stripe webhook endpoint
│   │   └── AdminController.cs          # Admin-only audit/events
│   ├── Middleware/
│   │   ├── CorrelationIdMiddleware.cs   # X-Correlation-ID propagation
│   │   ├── GlobalExceptionHandlerMiddleware.cs
│   │   └── RequestLoggingMiddleware.cs
│   ├── Program.cs                      # Full startup config
│   ├── appsettings.json
│   └── appsettings.Development.json
│
├── src/
│   ├── StripeIntegration.Domain/       # Core Business Logic
│   │   ├── Entities/                   # BaseEntity, User, Customer, Payment, etc.
│   │   ├── Enums/                      # PaymentStatus, SubscriptionStatus, etc.
│   │   ├── Exceptions/                 # Domain-specific exceptions
│   │   └── Interfaces/                 # Repository + UoW contracts
│   │
│   ├── StripeIntegration.Application/  # Use Cases & Orchestration
│   │   ├── DTOs/                       # Request/Response data shapes
│   │   ├── Interfaces/                 # Service + adapter contracts
│   │   └── Services/                   # PaymentService, WebhookService, etc.
│   │
│   └── StripeIntegration.Infrastructure/ # External Concerns
│       ├── Persistence/
│       │   ├── AppDbContext.cs          # EF Core Fluent API config
│       │   ├── Repositories/           # Generic + concrete repos
│       │   └── UnitOfWork.cs
│       ├── Stripe/
│       │   └── StripeAdapter.cs        # Stripe SDK wrapper
│       └── DependencyInjection.cs      # IServiceCollection extensions
│
├── tests/
│   └── StripeIntegration.Tests/        # Unit Tests (xUnit + Moq + FluentAssertions)
│       ├── Services/
│       │   ├── PaymentServiceTests.cs
│       │   ├── SubscriptionServiceTests.cs
│       │   ├── WebhookServiceTests.cs
│       │   ├── AuthServiceTests.cs
│       │   └── AuditServiceTests.cs
│       └── Repositories/
│           └── PaymentRepositoryTests.cs
│
└── docs/
    ├── ARCHITECTURE.md                 # ← You are here
    └── schema.sql                      # Standalone DDL reference
```

---

## Dependency Graph

```
                    StripeApp  (API)
                   /          \
                  /            \
    Application ──────────► Domain
         │                     ▲
         │                     │
    Infrastructure ────────────┘
         │
         ├── EF Core SQLite
         ├── Stripe.net SDK
         └── Serilog
```

**NuGet Packages per Layer:**

| Layer          | Key Packages                                          |
|----------------|-------------------------------------------------------|
| Domain         | _(none — pure C#)_                                    |
| Application    | System.IdentityModel.Tokens.Jwt, Logging abstractions |
| Infrastructure | Stripe.net, EF Core SQLite, Serilog                   |
| API            | JWT Bearer Auth, Swashbuckle (Swagger)                |
| Tests          | xUnit, Moq, FluentAssertions, EF Core InMemory       |

---

## Flow Diagrams

### One-Time Payment (Stripe Checkout)

```
  Client                 API                  PaymentService           Stripe
    │                     │                        │                     │
    │  POST /api/payments │                        │                     │
    │  /checkout          │                        │                     │
    │────────────────────►│                        │                     │
    │                     │  CreateCheckoutSession  │                     │
    │                     │───────────────────────►│                     │
    │                     │                        │  Create Checkout     │
    │                     │                        │  Session (one-time) │
    │                     │                        │────────────────────►│
    │                     │                        │◄────────────────────│
    │                     │                        │  (session_id, url)  │
    │                     │◄───────────────────────│                     │
    │  { url, session_id }│                        │                     │
    │◄────────────────────│                        │                     │
    │                     │                        │                     │
    │  Redirect to url ──►│ ── Stripe Checkout ──►│                     │
    │                     │                        │                     │
    │                     │        Webhook: checkout.session.completed   │
    │                     │◄────────────────────────────────────────────│
    │                     │  Verify sig, update    │                     │
    │                     │  payment status        │                     │
    │                     │───────────────────────►│                     │
    │                     │                        │  Payment.Status =   │
    │                     │                        │  Succeeded           │
```

### Subscription Lifecycle

```
  Client               API               SubscriptionService        Stripe
    │                    │                       │                     │
    │ POST /api/subs     │                       │                     │
    │ /checkout          │                       │                     │
    │───────────────────►│                       │                     │
    │                    │  CreateSubCheckout    │                     │
    │                    │──────────────────────►│                     │
    │                    │                       │  Create Checkout     │
    │                    │                       │  Session (sub mode) │
    │                    │                       │────────────────────►│
    │                    │                       │◄────────────────────│
    │◄───────────────────│◄──────────────────────│                     │
    │                    │                       │                     │
    │  (Customer pays via Stripe Checkout UI)    │                     │
    │                    │                       │                     │
    │                    │  Webhook: checkout.session.completed         │
    │                    │◄────────────────────────────────────────────│
    │                    │  → Create/update Subscription record        │
    │                    │                       │                     │
    │                    │  Webhook: invoice.paid │                    │
    │                    │◄────────────────────────────────────────────│
    │                    │  → Update period dates │                    │
    │                    │                       │                     │
    │ DELETE /api/subs   │                       │                     │
    │ /{id}              │                       │                     │
    │───────────────────►│  CancelSubscription   │                     │
    │                    │──────────────────────►│                     │
    │                    │                       │  Cancel at Stripe   │
    │                    │                       │────────────────────►│
    │                    │                       │◄────────────────────│
    │                    │                       │  Status = Canceled  │
```

### Webhook Processing Pipeline

```
  Stripe                  WebhooksController           WebhookService
    │                          │                            │
    │  POST /api/webhooks      │                            │
    │  + Stripe-Signature hdr  │                            │
    │─────────────────────────►│                            │
    │                          │  Read raw body             │
    │                          │  Extract signature         │
    │                          │  ProcessWebhookAsync       │
    │                          │───────────────────────────►│
    │                          │                            │
    │                          │         ┌──────────────────┤
    │                          │         │ 1. Verify sig    │
    │                          │         │    (StripeAdapter)│
    │                          │         │ 2. Check         │
    │                          │         │    idempotency   │
    │                          │         │    (event ID)    │
    │                          │         │ 3. Parse event   │
    │                          │         │    type          │
    │                          │         │ 4. Route to      │
    │                          │         │    handler       │
    │                          │         │ 5. Persist       │
    │                          │         │    WebhookEvent  │
    │                          │         │ 6. Audit log     │
    │                          │         └──────────────────┤
    │                          │◄───────────────────────────│
    │  200 OK                  │                            │
    │◄─────────────────────────│                            │
```

---

## Developer Setup

### Prerequisites

- [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0)
- [Stripe CLI](https://stripe.com/docs/stripe-cli) (for webhook forwarding)
- A [Stripe TEST account](https://dashboard.stripe.com/test/dashboard) (free)

### 1. Clone & Build

```bash
git clone <repo-url>
cd StripeIntegration
dotnet build
```

### 2. Configure Stripe Keys

Edit `StripeApp/appsettings.Development.json`:

```json
{
  "Stripe": {
    "SecretKey": "sk_test_YOUR_KEY_HERE",
    "PublishableKey": "pk_test_YOUR_KEY_HERE",
    "WebhookSecret": "whsec_YOUR_SECRET_HERE"
  }
}
```

> ⚠️ **NEVER** use live keys. This demo is TEST/SANDBOX ONLY.

### 3. Configure JWT Secret

The default dev secret is in `appsettings.Development.json`. For production, use environment variables:

```bash
export Jwt__Secret="YourSuperSecretKey_AtLeast32Characters!"
```

### 4. Run the Application

```bash
cd StripeApp
dotnet run
```

The API starts at `https://localhost:5001` (or `http://localhost:5000`).

Open Swagger UI: `https://localhost:5001/swagger`

### 5. Forward Stripe Webhooks (Local Dev)

In a separate terminal:

```bash
stripe listen --forward-to https://localhost:5001/api/webhooks
```

Copy the webhook signing secret (`whsec_...`) to your config.

### 6. Run Tests

```bash
dotnet test
```

---

## API Reference

### Authentication

| Method | Endpoint           | Auth Required | Description          |
|--------|--------------------|---------------|----------------------|
| POST   | /api/auth/register | No            | Register new user    |
| POST   | /api/auth/login    | No            | Login, receive JWT   |
| GET    | /api/auth/me       | Yes           | Current user profile |

### Payments

| Method | Endpoint                | Auth Required | Description               |
|--------|-------------------------|---------------|---------------------------|
| POST   | /api/payments/checkout  | Yes           | Create checkout session   |
| GET    | /api/payments/{id}      | Yes           | Get payment by ID         |
| GET    | /api/payments/success   | No            | Post-checkout success page|
| GET    | /api/payments/cancel    | No            | Post-checkout cancel page |

### Subscriptions

| Method | Endpoint                     | Auth Required | Description                |
|--------|------------------------------|---------------|----------------------------|
| POST   | /api/subscriptions/checkout  | Yes           | Create sub checkout session|
| GET    | /api/subscriptions/{id}      | Yes           | Get subscription by ID     |
| DELETE | /api/subscriptions/{id}      | Yes           | Cancel subscription        |
| GET    | /api/subscriptions/success   | No            | Post-checkout success page |
| GET    | /api/subscriptions/cancel    | No            | Post-checkout cancel page  |

### Webhooks

| Method | Endpoint       | Auth Required | Description              |
|--------|----------------|---------------|--------------------------|
| POST   | /api/webhooks  | No*           | Stripe webhook receiver  |

_*Secured by Stripe signature verification, not JWT._

### Admin

| Method | Endpoint                   | Auth Required | Description              |
|--------|----------------------------|---------------|--------------------------|
| GET    | /api/admin/audit-logs      | Yes (Admin)   | View audit trail         |
| GET    | /api/admin/webhook-events  | Yes (Admin)   | View webhook event log   |
| GET    | /api/admin/users           | Yes (Admin)   | List all users           |

### Example: Complete Payment Flow (cURL)

```bash
# 1. Register
curl -X POST https://localhost:5001/api/auth/register \
  -H "Content-Type: application/json" \
  -d '{"email":"demo@example.com","password":"Demo1234!","fullName":"Demo User"}'

# Response: { "token": "eyJhbG...", "email": "demo@example.com", ... }

# 2. Create payment checkout (use token from step 1)
curl -X POST https://localhost:5001/api/payments/checkout \
  -H "Content-Type: application/json" \
  -H "Authorization: Bearer eyJhbG..." \
  -d '{"amountInCents":5000,"currency":"cad","productName":"Widget","description":"Premium Widget"}'

# Response: { "sessionId": "cs_test_...", "url": "https://checkout.stripe.com/...", "paymentId": "..." }

# 3. Open the URL in a browser → complete payment with test card 4242 4242 4242 4242

# 4. Check payment status
curl https://localhost:5001/api/payments/{paymentId} \
  -H "Authorization: Bearer eyJhbG..."
```

### Stripe Test Cards

| Card Number          | Scenario          |
|----------------------|-------------------|
| 4242 4242 4242 4242  | Success           |
| 4000 0000 0000 9995  | Declined          |
| 4000 0000 0000 0341  | Attach fails      |
| 4000 0025 0000 3155  | Requires 3D Secure|

---

## Webhook Processing

### Handled Event Types

| Stripe Event                         | Action                                      |
|--------------------------------------|---------------------------------------------|
| `checkout.session.completed`         | Update Payment → Succeeded, or create Sub   |
| `invoice.paid`                       | Update Subscription period dates             |
| `invoice.payment_failed`             | Mark Subscription as PastDue                 |
| `customer.subscription.updated`      | Sync subscription status from Stripe         |
| `customer.subscription.deleted`      | Mark Subscription as Canceled                |
| `payment_intent.succeeded`           | Update Payment status → Succeeded            |
| `payment_intent.payment_failed`      | Update Payment status → Failed + reason      |

### Idempotency

Every webhook event is checked against the `WebhookEvents` table by Stripe Event ID before processing. Duplicate events return `200 OK` with `"Already processed"` — no side effects.

### Signature Verification

All webhook payloads are verified using `Stripe.EventUtility.ConstructEvent()` with the `whsec_` signing secret before any processing occurs.

---

## Testing

### Test Architecture

```
Unit Tests (StripeIntegration.Tests)
├── Services/                  # Mock-based tests
│   ├── PaymentServiceTests    # Checkout creation, payment queries
│   ├── SubscriptionServiceTests # Sub checkout, cancellation
│   ├── WebhookServiceTests    # Sig verification, idempotency, routing
│   ├── AuthServiceTests       # Registration, login, JWT generation
│   └── AuditServiceTests      # Audit log persistence
└── Repositories/              # EF Core InMemory-based tests
    └── PaymentRepositoryTests # CRUD, query by session/customer
```

### Running Tests

```bash
dotnet test                           # Run all tests
dotnet test --filter "PaymentService" # Run specific test class
dotnet test --verbosity detailed      # Verbose output
```

---

## Scalability Evolution Plan

This demo uses simplifications appropriate for learning/demo purposes. Here's how each concern would evolve for production:

### Phase 1: Current Demo

| Concern        | Current                              |
|----------------|--------------------------------------|
| Database       | SQLite (file-based, auto-created)    |
| Auth           | JWT with symmetric HMAC-SHA256       |
| Webhook Queue  | Synchronous in-process               |
| Logging        | Serilog → Console + File             |
| Hosting        | Single instance Kestrel              |

### Phase 2: Production-Ready

| Concern        | Evolution                              |
|----------------|----------------------------------------|
| Database       | PostgreSQL / SQL Server with migrations |
| Auth           | ASP.NET Identity + OAuth2/OIDC          |
| Webhook Queue  | Background queue (Channel / Hangfire)   |
| Logging        | Serilog → Seq / Elasticsearch          |
| Hosting        | Docker container behind reverse proxy  |
| Caching        | Redis for idempotency keys              |
| Rate Limiting  | ASP.NET Rate Limiter middleware         |

### Phase 3: Distributed / Cloud

| Concern        | Evolution                                |
|----------------|------------------------------------------|
| Database       | Read replicas + connection pooling        |
| Webhook Queue  | RabbitMQ / Azure Service Bus              |
| Hosting        | Kubernetes with horizontal scaling        |
| Auth           | Centralized Identity Provider (Keycloak)  |
| Observability  | OpenTelemetry → Jaeger + Prometheus      |
| Secrets        | Azure Key Vault / AWS Secrets Manager     |

---

## Configuration Reference

| Setting                  | Description                          | Default               |
|--------------------------|--------------------------------------|-----------------------|
| `Stripe:SecretKey`       | Stripe API secret key (sk_test_...)  | _(required)_          |
| `Stripe:PublishableKey`  | Stripe publishable key (pk_test_...) | _(required)_          |
| `Stripe:WebhookSecret`   | Webhook signing secret (whsec_...)   | _(required)_          |
| `Jwt:Secret`             | HMAC-SHA256 signing key (≥32 chars)  | _(required)_          |
| `Jwt:Issuer`             | JWT issuer claim                     | StripeIntegration     |
| `Jwt:Audience`           | JWT audience claim                   | StripeIntegration     |
| `Jwt:ExpiryHours`        | Token validity period                | 24                    |
| `ConnectionStrings:DefaultConnection` | SQLite connection string  | Data Source=stripe.db |
| `Serilog:*`              | Structured logging configuration     | See appsettings.json  |

---

_Built as a learning resource. Do NOT use Stripe live keys with this demo._
