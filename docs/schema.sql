-- =====================================================
-- Stripe Integration Demo - Database Schema (SQLite)
-- Generated from EF Core model definitions
-- This file is for REFERENCE ONLY.
-- EF Core auto-creates the database via EnsureCreatedAsync()
-- =====================================================

-- Users table: application users with JWT auth
CREATE TABLE IF NOT EXISTS "Users" (
    "Id"            TEXT NOT NULL PRIMARY KEY,
    "Email"         TEXT NOT NULL,
    "PasswordHash"  TEXT NOT NULL,
    "FullName"      TEXT NOT NULL,
    "Role"          TEXT NOT NULL DEFAULT 'User',
    "CreatedAtUtc"  TEXT NOT NULL DEFAULT (datetime('now')),
    "UpdatedAtUtc"  TEXT NULL
);
CREATE UNIQUE INDEX "IX_Users_Email" ON "Users" ("Email");

-- Customers table: links Users to Stripe customer objects
CREATE TABLE IF NOT EXISTS "Customers" (
    "Id"                TEXT NOT NULL PRIMARY KEY,
    "UserId"            TEXT NOT NULL,
    "StripeCustomerId"  TEXT NOT NULL,
    "Email"             TEXT NOT NULL,
    "CreatedAtUtc"      TEXT NOT NULL DEFAULT (datetime('now')),
    "UpdatedAtUtc"      TEXT NULL,
    FOREIGN KEY ("UserId") REFERENCES "Users" ("Id") ON DELETE CASCADE
);
CREATE UNIQUE INDEX "IX_Customers_StripeCustomerId" ON "Customers" ("StripeCustomerId");
CREATE UNIQUE INDEX "IX_Customers_UserId" ON "Customers" ("UserId");

-- Payments table: one-time payment records
CREATE TABLE IF NOT EXISTS "Payments" (
    "Id"                     TEXT NOT NULL PRIMARY KEY,
    "CustomerId"             TEXT NOT NULL,
    "StripeSessionId"        TEXT NOT NULL,
    "StripePaymentIntentId"  TEXT NULL,
    "AmountInCents"          INTEGER NOT NULL,
    "Currency"               TEXT NOT NULL DEFAULT 'cad',
    "Status"                 TEXT NOT NULL DEFAULT 'Pending',
    "Description"            TEXT NULL,
    "FailureReason"          TEXT NULL,
    "CreatedAtUtc"           TEXT NOT NULL DEFAULT (datetime('now')),
    "UpdatedAtUtc"           TEXT NULL,
    FOREIGN KEY ("CustomerId") REFERENCES "Customers" ("Id") ON DELETE CASCADE
);
CREATE UNIQUE INDEX "IX_Payments_StripeSessionId" ON "Payments" ("StripeSessionId");
CREATE INDEX "IX_Payments_CustomerId" ON "Payments" ("CustomerId");

-- Subscriptions table: recurring billing records
CREATE TABLE IF NOT EXISTS "Subscriptions" (
    "Id"                      TEXT NOT NULL PRIMARY KEY,
    "CustomerId"              TEXT NOT NULL,
    "StripeSubscriptionId"    TEXT NOT NULL,
    "StripePriceId"           TEXT NOT NULL,
    "Status"                  TEXT NOT NULL DEFAULT 'Incomplete',
    "CurrentPeriodStartUtc"   TEXT NULL,
    "CurrentPeriodEndUtc"     TEXT NULL,
    "CancelAtPeriodEnd"       INTEGER NOT NULL DEFAULT 0,
    "CanceledAtUtc"           TEXT NULL,
    "CreatedAtUtc"            TEXT NOT NULL DEFAULT (datetime('now')),
    "UpdatedAtUtc"            TEXT NULL,
    FOREIGN KEY ("CustomerId") REFERENCES "Customers" ("Id") ON DELETE CASCADE
);
CREATE UNIQUE INDEX "IX_Subscriptions_StripeSubscriptionId" ON "Subscriptions" ("StripeSubscriptionId");
CREATE INDEX "IX_Subscriptions_CustomerId" ON "Subscriptions" ("CustomerId");

-- WebhookEvents table: idempotent Stripe webhook event log
CREATE TABLE IF NOT EXISTS "WebhookEvents" (
    "Id"             TEXT NOT NULL PRIMARY KEY,
    "StripeEventId"  TEXT NOT NULL,
    "EventType"      TEXT NOT NULL,
    "Status"         TEXT NOT NULL DEFAULT 'Received',
    "Payload"        TEXT NULL,
    "ErrorMessage"   TEXT NULL,
    "ProcessedAtUtc" TEXT NULL,
    "CreatedAtUtc"   TEXT NOT NULL DEFAULT (datetime('now')),
    "UpdatedAtUtc"   TEXT NULL
);
CREATE UNIQUE INDEX "IX_WebhookEvents_StripeEventId" ON "WebhookEvents" ("StripeEventId");

-- AuditLogs table: full audit trail for compliance
CREATE TABLE IF NOT EXISTS "AuditLogs" (
    "Id"             TEXT NOT NULL PRIMARY KEY,
    "UserId"         TEXT NULL,
    "Action"         TEXT NOT NULL,
    "EntityType"     TEXT NOT NULL,
    "EntityId"       TEXT NULL,
    "Details"        TEXT NULL,
    "IpAddress"      TEXT NULL,
    "CorrelationId"  TEXT NULL,
    "CreatedAtUtc"   TEXT NOT NULL DEFAULT (datetime('now')),
    "UpdatedAtUtc"   TEXT NULL
);
CREATE INDEX "IX_AuditLogs_UserId" ON "AuditLogs" ("UserId");
CREATE INDEX "IX_AuditLogs_CorrelationId" ON "AuditLogs" ("CorrelationId");

-- IdempotencyKeys table: prevents duplicate processing
CREATE TABLE IF NOT EXISTS "IdempotencyKeys" (
    "Id"             TEXT NOT NULL PRIMARY KEY,
    "Key"            TEXT NOT NULL,
    "CreatedAtUtc"   TEXT NOT NULL DEFAULT (datetime('now')),
    "UpdatedAtUtc"   TEXT NULL
);
CREATE UNIQUE INDEX "IX_IdempotencyKeys_Key" ON "IdempotencyKeys" ("Key");
