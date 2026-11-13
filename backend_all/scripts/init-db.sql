-- Initialize databases for Distributed Ride-Hailing Platform
CREATE DATABASE swa_trip_db;
CREATE DATABASE swa_payment_db;

-- Connect to swa_trip_db and setup PostGIS extension
\c swa_trip_db;
CREATE EXTENSION IF NOT EXISTS "uuid-ossp";
CREATE EXTENSION IF NOT EXISTS "postgis";

-- Schema for Trip Service
CREATE TABLE IF NOT EXISTS trips (
    id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    rider_id VARCHAR(64) NOT NULL,
    driver_id VARCHAR(64),
    status VARCHAR(32) NOT NULL DEFAULT 'REQUESTED',
    pickup_lat DOUBLE PRECISION NOT NULL,
    pickup_lng DOUBLE PRECISION NOT NULL,
    pickup_address TEXT NOT NULL,
    dropoff_lat DOUBLE PRECISION NOT NULL,
    dropoff_lng DOUBLE PRECISION NOT NULL,
    dropoff_address TEXT NOT NULL,
    vehicle_tier VARCHAR(32) NOT NULL DEFAULT 'STANDARD_BIKE',
    estimated_fare NUMERIC(12, 2) NOT NULL DEFAULT 0.00,
    final_fare NUMERIC(12, 2),
    distance_km DOUBLE PRECISION NOT NULL DEFAULT 0.0,
    duration_mins INT NOT NULL DEFAULT 0,
    created_at TIMESTAMP WITH TIME ZONE DEFAULT CURRENT_TIMESTAMP,
    updated_at TIMESTAMP WITH TIME ZONE DEFAULT CURRENT_TIMESTAMP,
    version INT NOT NULL DEFAULT 1
);

CREATE TABLE IF NOT EXISTS trip_events (
    id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    trip_id UUID NOT NULL REFERENCES trips(id) ON DELETE CASCADE,
    previous_status VARCHAR(32),
    new_status VARCHAR(32) NOT NULL,
    actor_id VARCHAR(64) NOT NULL,
    reason TEXT,
    created_at TIMESTAMP WITH TIME ZONE DEFAULT CURRENT_TIMESTAMP
);

CREATE INDEX IF NOT EXISTS idx_trips_rider_id ON trips(rider_id);
CREATE INDEX IF NOT EXISTS idx_trips_driver_id ON trips(driver_id);
CREATE INDEX IF NOT EXISTS idx_trips_status ON trips(status);

-- Table for Vehicle Tiers
CREATE TABLE IF NOT EXISTS vehicle_tiers (
    id VARCHAR(32) PRIMARY KEY,
    name VARCHAR(64) NOT NULL,
    capacity INT NOT NULL,
    base_fare NUMERIC(12, 2) NOT NULL,
    per_km_rate NUMERIC(12, 2) NOT NULL,
    eta_mins DOUBLE PRECISION NOT NULL,
    icon VARCHAR(16) NOT NULL DEFAULT ''
);

INSERT INTO vehicle_tiers (id, name, capacity, base_fare, per_km_rate, eta_mins, icon) VALUES
('STANDARD_BIKE', 'SWA Moto', 1, 15000.00, 6000.00, 3.0, '🛵'),
('COMFORT_CAR', 'SWA Car 4-Seat', 4, 25000.00, 11000.00, 5.0, '🚗'),
('PREMIUM_XL', 'SWA Premium 7-Seat', 7, 35000.00, 15000.00, 7.0, '🚙')
ON CONFLICT (id) DO NOTHING;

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
