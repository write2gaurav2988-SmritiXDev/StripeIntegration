# Stripe Prerequisites & API Key Setup

> This guide walks you through creating a Stripe account, obtaining **test** (sandbox) API keys, configuring webhooks locally, and — when ready — obtaining **live** (production) keys.

---

## Table of Contents

1. [Create a Stripe Account](#1-create-a-stripe-account)
2. [Obtain Test API Keys](#2-obtain-test-api-keys)
3. [Configure Webhook Signing Secret (Local Dev)](#3-configure-webhook-signing-secret-local-dev)
4. [Create a Test Price / Product](#4-create-a-test-price--product)
5. [Test Card Numbers](#5-test-card-numbers)
6. [Go Live — Production Keys](#6-go-live--production-keys)
7. [Key Differences: Test vs Live](#7-key-differences-test-vs-live)
8. [Environment Variable Reference](#8-environment-variable-reference)
9. [Troubleshooting](#9-troubleshooting)

---

## 1. Create a Stripe Account

1. Go to [https://dashboard.stripe.com/register](https://dashboard.stripe.com/register).
2. Enter your **email**, **full name**, and a **password**.
3. Verify your email address via the confirmation link Stripe sends you.
4. You now have a Stripe account with **Test mode** enabled by default — no credit card or business information is required to start testing.

> ℹ️ You do **not** need to activate your account or provide business details to use Test mode.

---

## 2. Obtain Test API Keys

Test keys let you make API calls against Stripe's sandbox. No real money moves.

### Step-by-step

1. Log in to the [Stripe Dashboard](https://dashboard.stripe.com/).
2. In the top-right corner, confirm the **"Test mode"** toggle is **ON** (the dashboard header will show an orange "TEST DATA" banner).
3. Navigate to **Developers → API keys**
   - Direct link: [https://dashboard.stripe.com/test/apikeys](https://dashboard.stripe.com/test/apikeys)
4. You will see two keys:

| Key Type          | Prefix       | Where to Use                         |
|-------------------|--------------|--------------------------------------|
| **Publishable key** | Starts with `pk_test` | Client-side (browser / mobile app)   |
| **Secret key**      | Starts with `sk_test` | Server-side only (**never expose**)  |

5. Click **"Reveal test key"** next to the Secret key to copy it.

### Add keys to the project

Edit `StripeApp/appsettings.Development.json`:

```json
{
  "Stripe": {
    "SecretKey": "<your-stripe-secret-key>",
    "PublishableKey": "<your-stripe-publishable-key>",
    "WebhookSecret": "<your-webhook-signing-secret>"
  }
}
```

Or set them as environment variables (recommended for any shared/deployed environment):

```bash
# PowerShell
$env:Stripe__SecretKey = "<your-stripe-secret-key>"
$env:Stripe__PublishableKey = "<your-stripe-publishable-key>"

# Bash / macOS / Linux
export Stripe__SecretKey="<your-stripe-secret-key>"
export Stripe__PublishableKey="<your-stripe-publishable-key>"
```

### Restricted keys (optional, advanced)

For tighter security, you can create **Restricted API keys** that only have access to specific Stripe resources:

1. On the API keys page, click **"Create restricted key"**.
2. Give it a name (e.g., `stripe-integration-demo`).
3. Grant permissions for: Checkout Sessions (write), Customers (write), Subscriptions (write), Payment Intents (read), Webhook Endpoints (read).
4. Click **"Create key"** and copy the `rk_test_...` value.

---

## 3. Configure Webhook Signing Secret (Local Dev)

Stripe sends webhook events (payment confirmations, subscription changes, etc.) to a public URL. During local development, you use the **Stripe CLI** to forward events to `localhost`.

### Install the Stripe CLI

| Platform   | Command                                                    |
|------------|------------------------------------------------------------|
| **Windows** | `winget install Stripe.StripeCLI` or download from [GitHub releases](https://github.com/stripe/stripe-cli/releases) |
| **macOS**   | `brew install stripe/stripe-cli/stripe`                    |
| **Linux**   | `curl -s https://packages.stripe.dev/api/security/keypair/stripe-cli-gpg/public | gpg --dearmor \| sudo tee /usr/share/keyrings/stripe.gpg` then `apt install stripe` |

### Authenticate the CLI

```bash
stripe login
```

This opens a browser window. Confirm the pairing code and the CLI is linked to your Stripe account.

### Forward webhooks to localhost

```bash
stripe listen --forward-to https://localhost:5001/api/webhooks
```

The CLI will output a **webhook signing secret**:

```
> Ready! Your webhook signing secret is whsec_1234567890abcdef... (^C to quit)
```

Copy this `whsec_...` value into your config:

```json
{
  "Stripe": {
    "WebhookSecret": "whsec_1234567890abcdef..."
  }
}
```

### Trigger test events manually

```bash
stripe trigger checkout.session.completed
stripe trigger invoice.paid
stripe trigger customer.subscription.deleted
```

---

## 4. Create a Test Price / Product

To test subscriptions, you need a **Price ID** (`price_...`). You can create one in the dashboard or via CLI.

### Via Dashboard

1. Go to [https://dashboard.stripe.com/test/products](https://dashboard.stripe.com/test/products).
2. Click **"+ Add product"**.
3. Fill in:
   - **Name**: e.g., `Pro Plan`
   - **Pricing model**: Recurring
   - **Price**: e.g., `$29.00 CAD / month`
4. Click **"Save product"**.
5. On the product page, copy the **Price ID** (starts with `price_`).

### Via Stripe CLI

```bash
stripe products create --name="Pro Plan"
# Note the prod_XXXXX ID

stripe prices create \
  --product=prod_XXXXX \
  --unit-amount=2900 \
  --currency=cad \
  --recurring[interval]=month
# Note the price_XXXXX ID
```

Use this `price_XXXXX` value in the `POST /api/subscriptions/checkout` request body.

---

## 5. Test Card Numbers

Stripe provides special card numbers for testing different scenarios. **No real charges are made.**

| Card Number            | Scenario                      | CVC     | Expiry         |
|------------------------|-------------------------------|---------|----------------|
| `4242 4242 4242 4242`  | ✅ Successful payment          | Any 3   | Any future date |
| `4000 0000 0000 9995`  | ❌ Declined (insufficient funds)| Any 3   | Any future date |
| `4000 0000 0000 0002`  | ❌ Declined (generic)           | Any 3   | Any future date |
| `4000 0000 0000 3220`  | 🔐 Requires 3D Secure 2        | Any 3   | Any future date |
| `4000 0025 0000 3155`  | 🔐 Requires authentication      | Any 3   | Any future date |
| `4000 0000 0000 0341`  | ❌ Attaching card fails          | Any 3   | Any future date |

**For all test cards:**
- Use any 3-digit **CVC** (e.g., `123`)
- Use any **future expiry date** (e.g., `12/34`)
- Use any **billing postal code** (e.g., `M5V 2T6`)

Full list: [https://docs.stripe.com/testing#cards](https://docs.stripe.com/testing#cards)

---

## 6. Go Live — Production Keys

> ⚠️ **This demo repository is designed for Test mode only.** The steps below are included for completeness. Do **not** use live keys with this demo without adding production-grade security, error handling, and compliance measures.

### Prerequisites for activation

Before Stripe grants you live keys, you must **activate your account**:

1. Go to [https://dashboard.stripe.com/account/onboarding](https://dashboard.stripe.com/account/onboarding).
2. Provide:
   - **Business information** — legal name, address, tax ID (e.g., Canadian BN)
   - **Business representative** — personal details of the account holder
   - **Bank account** — where Stripe deposits your payouts (Canadian bank account for CAD)
   - **Business website / product description** — what you sell
3. Stripe reviews your submission (usually instant for standard accounts, may take 1–2 business days).
4. Once approved, your account is activated.

### Obtain live keys

1. Toggle **"Test mode"** to **OFF** in the Stripe Dashboard (the orange banner disappears).
2. Navigate to **Developers → API keys**
   - Direct link: [https://dashboard.stripe.com/apikeys](https://dashboard.stripe.com/apikeys)
3. You will see:

| Key Type          | Prefix       |
|-------------------|--------------|
| **Publishable key** | `pk_live_`   |
| **Secret key**      | `sk_live_`   |

4. Click **"Reveal live key"** to copy the secret key.

### Create a live webhook endpoint

Instead of the CLI, you register a permanent webhook URL:

1. Go to **Developers → Webhooks** → [https://dashboard.stripe.com/webhooks](https://dashboard.stripe.com/webhooks).
2. Click **"+ Add endpoint"**.
3. Enter your **production URL**: `https://yourdomain.com/api/webhooks`
4. Select events to listen for:
   - `checkout.session.completed`
   - `invoice.paid`
   - `invoice.payment_failed`
   - `customer.subscription.updated`
   - `customer.subscription.deleted`
   - `payment_intent.succeeded`
   - `payment_intent.payment_failed`
5. Click **"Add endpoint"**.
6. On the endpoint detail page, click **"Reveal"** under **Signing secret** to get the live `whsec_...`.

### Production checklist

Before going live, ensure you have:

- [ ] HTTPS enforced on all endpoints
- [ ] Secret key stored in a vault (Azure Key Vault, AWS Secrets Manager, etc.) — never in source code
- [ ] Webhook signature verification enabled (already implemented in this demo)
- [ ] Idempotency handling for webhooks (already implemented)
- [ ] Error monitoring (Sentry, Application Insights, etc.)
- [ ] Logging with PII redaction (never log full card numbers or secret keys)
- [ ] Stripe's PCI SAQ-A compliance confirmed (Checkout handles card data, so you qualify for SAQ-A)
- [ ] Refund and dispute handling implemented
- [ ] Customer support email configured in Stripe Dashboard
- [ ] Receipt emails enabled in Stripe Dashboard → Settings → Emails

---

## 7. Key Differences: Test vs Live

| Aspect                | Test Mode (secret key prefix: `sk_test`)  | Live Mode (secret key prefix: `sk_live`)  |
|-----------------------|-----------------------------------------|--------------------------------------|
| Real money            | ❌ No charges are made                  | ✅ Real charges to real cards         |
| Card numbers          | Only test cards work                    | Only real cards work                 |
| Webhooks              | Stripe CLI forwarding or test endpoints | Production URLs only                 |
| Payouts               | Simulated                               | Real bank transfers                  |
| Account activation    | Not required                            | Required (business + bank info)      |
| Rate limits           | More lenient                            | Standard (25 req/sec reads, 100 writes) |
| Dashboard data        | Separate test data silo                 | Separate live data silo              |

> 💡 Test and Live modes have **completely separate** data. Customers, payments, and subscriptions created in test mode do not appear in live mode and vice versa.

---

## 8. Environment Variable Reference

| Variable                  | Description                              | Example                          |
|---------------------------|------------------------------------------|----------------------------------|
| `Stripe__SecretKey`       | Stripe API secret key                    | `<your-secret-key>`              |
| `Stripe__PublishableKey`  | Stripe publishable key                   | `<your-publishable-key>`         |
| `Stripe__WebhookSecret`   | Webhook signing secret                   | `whsec_abc123...`                |
| `Jwt__Secret`             | JWT HMAC signing key (≥32 chars)         | `MySuperSecretKey123!@#...`      |
| `Jwt__Issuer`             | JWT issuer claim                         | `StripeIntegration`              |
| `Jwt__Audience`           | JWT audience claim                       | `StripeIntegration`              |
| `Jwt__ExpiryHours`        | Token validity in hours                  | `24`                             |
| `ConnectionStrings__DefaultConnection` | Database connection string    | `Data Source=stripe.db`          |

> The `__` (double underscore) separator maps to `:` in `appsettings.json` (standard .NET configuration provider behavior).

---

## 9. Troubleshooting

### "No such price: price_XXXXX"
You're using a Price ID from a different mode (test vs live) or it doesn't exist. Verify you created the product/price in the correct mode.

### "No signatures found matching the expected signature"
- Your `WebhookSecret` doesn't match the one the Stripe CLI printed. Re-run `stripe listen` and update the secret.
- If using a dashboard-created endpoint, make sure you copied the signing secret from the **endpoint detail page**, not the API keys page.

### "Invalid API Key provided"
- Confirm you're using your secret key (not publishable key) for server-side calls.
- Confirm the key hasn't been rolled/revoked in the dashboard.

### Stripe CLI won't connect
- Run `stripe login` again to re-authenticate.
- Check your firewall/proxy isn't blocking outbound WebSocket connections to Stripe.

### Webhook events not arriving
- Ensure the Stripe CLI is running: `stripe listen --forward-to https://localhost:5001/api/webhooks`
- Confirm your app is actually running and accepting HTTPS on port 5001.
- Check the Stripe CLI terminal output for forwarding errors.

### "Stripe-Signature header is missing"
- This means something other than Stripe (or the Stripe CLI) is calling your webhook endpoint. Only Stripe should call `/api/webhooks`.

---

_This document is for the StripeIntegration demo project. Always use **Test mode** with this codebase._
