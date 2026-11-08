-- Initialize ScyllaDB Keyspace and Tables for Matching Service
CREATE KEYSPACE IF NOT EXISTS swa_matching
WITH replication = {'class': 'SimpleStrategy', 'replication_factor': 1};

USE swa_matching;

-- Table partitioned by Geohash bucket (e.g. 6 chars length ~ 1.2km)
CREATE TABLE IF NOT EXISTS swa_matching.driver_locations_by_geohash (
    geohash_bucket text,
    driver_id text,
    vehicle_tier text,
    lat double,
    lng double,
    bearing double,
    speed double,
    is_available boolean,
    updated_at timestamp,
    PRIMARY KEY ((geohash_bucket), driver_id)
);

-- Fast lookup table to find a driver's current geohash bucket
CREATE TABLE IF NOT EXISTS swa_matching.driver_current_status (
    driver_id text PRIMARY KEY,
    geohash_bucket text,
    vehicle_tier text,
    lat double,
    lng double,
    is_available boolean,
    updated_at timestamp
);
