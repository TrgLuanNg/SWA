-- PostgreSQL initialization for Payment Service only.
CREATE DATABASE swa_payment_db;

-- Connect to swa_payment_db and setup Ledger Schema
\c swa_payment_db;
CREATE EXTENSION IF NOT EXISTS "uuid-ossp";

CREATE TABLE IF NOT EXISTS accounts (
    id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    account_number VARCHAR(32) UNIQUE NOT NULL,
    name VARCHAR(128) NOT NULL,
    type VARCHAR(32) NOT NULL, -- ASSET, LIABILITY, EQUITY, REVENUE, EXPENSE
    balance NUMERIC(14, 2) NOT NULL DEFAULT 0.00,
    currency VARCHAR(8) NOT NULL DEFAULT 'VND',
    created_at TIMESTAMP WITH TIME ZONE DEFAULT CURRENT_TIMESTAMP
);

-- idempotency
CREATE TABLE IF NOT EXISTS journal_entries (
    id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    idempotency_key VARCHAR(128) UNIQUE NOT NULL,
    reference_id VARCHAR(128), -- trip_id or transaction_id
    description TEXT NOT NULL,
    created_at TIMESTAMP WITH TIME ZONE DEFAULT CURRENT_TIMESTAMP
);

CREATE TABLE IF NOT EXISTS postings (
    id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    journal_entry_id UUID NOT NULL REFERENCES journal_entries(id) ON DELETE CASCADE,
    account_id UUID NOT NULL REFERENCES accounts(id),
    amount NUMERIC(14, 2) NOT NULL,
    direction VARCHAR(8) NOT NULL, -- DEBIT, CREDIT
    created_at TIMESTAMP WITH TIME ZONE DEFAULT CURRENT_TIMESTAMP
);

CREATE INDEX IF NOT EXISTS idx_postings_account_id ON postings(account_id);
CREATE INDEX IF NOT EXISTS idx_journal_entries_reference_id ON journal_entries(reference_id);

-- Seed System Default Accounts
INSERT INTO accounts (account_number, name, type, balance, currency) VALUES
('1010', 'Asset:PlatformBank', 'ASSET', 100000000.00, 'VND'),
('2010', 'Liability:RiderWalletPool', 'LIABILITY', 0.00, 'VND'),
('2020', 'Liability:DriverPayablePool', 'LIABILITY', 0.00, 'VND'),
('4010', 'Revenue:PlatformCommission', 'REVENUE', 0.00, 'VND')
ON CONFLICT (account_number) DO NOTHING;
