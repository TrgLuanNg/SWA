use chrono::Utc;
use std::collections::HashMap;
use std::sync::Arc;
use tokio::sync::RwLock;

use crate::geohash_index::{
    DEFAULT_GEOHASH_PRECISION, compute_geohash, get_search_buckets, haversine_distance_km,
};
use crate::models::{
    DriverCandidateDto, DriverLocation, DriverLocationUpdateDto, MatchRequestDto, MatchResponseDto,
};

use scylla::client::session::Session;

#[derive(Default)]
pub struct SpatialIndex {
    bucket_to_drivers: HashMap<String, Vec<String>>,
    drivers: HashMap<String, DriverLocation>,
}

#[derive(Clone)]
pub struct MatchingEngine {
    state: Arc<RwLock<SpatialIndex>>,
    scylla_session: Option<Arc<Session>>,
}

impl MatchingEngine {
    pub fn new(scylla_session: Option<Arc<Session>>) -> Self {
        Self {
            state: Arc::new(RwLock::new(SpatialIndex::default())),
            scylla_session,
        }
    }

    pub async fn update_driver_location(
        &self,
        dto: DriverLocationUpdateDto,
    ) -> Result<DriverLocation, String> {
        let geohash_bucket = compute_geohash(dto.lat, dto.lng, DEFAULT_GEOHASH_PRECISION)?;
        let now = Utc::now().timestamp_millis();

        let mut lock = self.state.write().await;

        let old_bucket = lock
            .drivers
            .get(&dto.driver_id)
            .map(|d| d.geohash_bucket.clone());
        if let Some(old_bucket_str) = old_bucket {
            if old_bucket_str != geohash_bucket {
                if let Some(driver_list) = lock.bucket_to_drivers.get_mut(&old_bucket_str) {
                    driver_list.retain(|id| id != &dto.driver_id);
                }
            }
        }

        let bucket_list = lock
            .bucket_to_drivers
            .entry(geohash_bucket.clone())
            .or_default();
        if !bucket_list.contains(&dto.driver_id) {
            bucket_list.push(dto.driver_id.clone());
        }

        let prev_name = lock
            .drivers
            .get(&dto.driver_id)
            .and_then(|d| d.driver_name.clone());
        let prev_plate = lock
            .drivers
            .get(&dto.driver_id)
            .and_then(|d| d.license_plate.clone());
        let prev_rating = lock
            .drivers
            .get(&dto.driver_id)
            .map(|d| d.rating)
            .unwrap_or(4.9);
        let prev_tier = lock
            .drivers
            .get(&dto.driver_id)
            .map(|d| d.vehicle_tier.clone())
            .unwrap_or_else(|| "STANDARD_BIKE".to_string());
        let prev_avail = lock
            .drivers
            .get(&dto.driver_id)
            .map(|d| d.is_available)
            .unwrap_or(true);

        let location = DriverLocation {
            driver_id: dto.driver_id.clone(),
            driver_name: dto.driver_name.or(prev_name),
            license_plate: dto.license_plate.or(prev_plate),
            lat: dto.lat,
            lng: dto.lng,
            bearing: dto.bearing.unwrap_or(0.0),
            speed: dto.speed.unwrap_or(0.0),
            vehicle_tier: dto.vehicle_tier.unwrap_or(prev_tier),
            is_available: dto.is_available.unwrap_or(prev_avail),
            rating: dto.rating.unwrap_or(prev_rating),
            updated_at: now,
            geohash_bucket,
        };

        lock.drivers.insert(dto.driver_id, location.clone());

        if let Some(session) = &self.scylla_session {
            let session = Arc::clone(session);
            let loc = location.clone();
            tokio::spawn(async move {
                let bucket = loc.geohash_bucket.clone();
                let driver_id = loc.driver_id.clone();
                let tier = loc.vehicle_tier.clone();
                let lat = loc.lat;
                let lng = loc.lng;
                let bearing = loc.bearing;
                let speed = loc.speed;
                let is_available = loc.is_available;

                if let Err(e) = session.query_unpaged(
                    "INSERT INTO swa_matching.driver_locations_by_geohash (geohash_bucket, driver_id, vehicle_tier, lat, lng, bearing, speed, is_available, updated_at) VALUES (?, ?, ?, ?, ?, ?, ?, ?, toTimestamp(now()))",
                    (bucket.as_str(), driver_id.as_str(), tier.as_str(), lat, lng, bearing, speed, is_available),
                ).await {
                    tracing::warn!("Failed to persist driver location to ScyllaDB: {}", e);
                }

                if let Err(e) = session.query_unpaged(
                    "INSERT INTO swa_matching.driver_current_status (driver_id, geohash_bucket, vehicle_tier, lat, lng, is_available, updated_at) VALUES (?, ?, ?, ?, ?, ?, toTimestamp(now()))",
                    (driver_id.as_str(), bucket.as_str(), tier.as_str(), lat, lng, is_available),
                ).await {
                    tracing::warn!("Failed to persist driver status to ScyllaDB: {}", e);
                }
            });
        }

        Ok(location)
    }

    pub async fn set_driver_availability(
        &self,
        driver_id: &str,
        is_available: bool,
    ) -> Result<bool, String> {
        let mut lock = self.state.write().await;
        if let Some(driver) = lock.drivers.get_mut(driver_id) {
            driver.is_available = is_available;
            driver.updated_at = Utc::now().timestamp_millis();

            if let Some(session) = &self.scylla_session {
                let session = Arc::clone(session);
                let d_id = driver_id.to_string();
                tokio::spawn(async move {
                    let _ = session.query_unpaged(
                        "UPDATE swa_matching.driver_current_status SET is_available = ?, updated_at = toTimestamp(now()) WHERE driver_id = ?",
                        (is_available, d_id.as_str()),
                    ).await;
                });
            }

            Ok(true)
        } else {
            Err(format!("Driver {} not found", driver_id))
        }
    }

    pub async fn hydrate_from_scylla(&self) {
        if let Some(session) = &self.scylla_session {
            tracing::info!(
                "Hydrating matching engine cache from ScyllaDB driver_current_status..."
            );
            match session
                .query_unpaged(
                    "SELECT driver_id, geohash_bucket, vehicle_tier, lat, lng, is_available FROM swa_matching.driver_current_status",
                    &[],
                )
                .await
            {
                Ok(query_result) => {
                    if let Ok(rows) = query_result.into_rows_result() {
                        let mut count = 0;
                        if let Ok(typed_rows) = rows.rows::<(String, String, String, f64, f64, bool)>() {
                            for row in typed_rows.flatten() {
                                let (driver_id, geohash_bucket, vehicle_tier, lat, lng, is_available) = row;
                            let loc = DriverLocation {
                                driver_id: driver_id.clone(),
                                driver_name: None,
                                license_plate: None,
                                lat,
                                lng,
                                bearing: 0.0,
                                speed: 0.0,
                                vehicle_tier,
                                is_available,
                                rating: 4.9,
                                updated_at: Utc::now().timestamp_millis(),
                                geohash_bucket: geohash_bucket.clone(),
                            };
                            let mut lock = self.state.write().await;
                            let bucket_list = lock.bucket_to_drivers.entry(geohash_bucket).or_default();
                            if !bucket_list.contains(&driver_id) {
                                bucket_list.push(driver_id.clone());
                            }
                            lock.drivers.insert(driver_id, loc);
                            count += 1;
                        }
                    }
                        tracing::info!("Successfully hydrated {} drivers from ScyllaDB into RAM index", count);
                    }
                }
                Err(e) => {
                    tracing::warn!("Could not hydrate from ScyllaDB (table might be empty or initializing): {}", e);
                }
            }
        }
    }

    pub async fn find_matches(&self, req: MatchRequestDto) -> Result<MatchResponseDto, String> {
        let radius_km = req.search_radius_km.unwrap_or(5.0);
        let max_candidates = req.max_candidates.unwrap_or(5);

        let search_buckets =
            get_search_buckets(req.pickup_lat, req.pickup_lng, DEFAULT_GEOHASH_PRECISION)?;

        let lock = self.state.read().await;
        let mut candidates = Vec::new();

        for bucket in &search_buckets {
            if let Some(driver_ids) = lock.bucket_to_drivers.get(bucket) {
                for driver_id in driver_ids {
                    if let Some(driver) = lock.drivers.get(driver_id) {
                        if !driver.is_available {
                            continue;
                        }

                        if !driver.vehicle_tier.eq_ignore_ascii_case(&req.vehicle_tier) {
                            continue;
                        }

                        let distance_km = haversine_distance_km(
                            req.pickup_lat,
                            req.pickup_lng,
                            driver.lat,
                            driver.lng,
                        );

                        if distance_km <= radius_km {
                            let eta_seconds = ((distance_km / 25.0) * 3600.0).max(60.0) as i32;

                            candidates.push(DriverCandidateDto {
                                driver_id: driver.driver_id.clone(),
                                driver_name: driver.driver_name.clone(),
                                license_plate: driver.license_plate.clone(),
                                lat: driver.lat,
                                lng: driver.lng,
                                distance_km: (distance_km * 100.0).round() / 100.0,
                                estimated_eta_seconds: eta_seconds,
                                rating: driver.rating,
                                vehicle_tier: driver.vehicle_tier.clone(),
                                geohash_bucket: driver.geohash_bucket.clone(),
                            });
                        }
                    }
                }
            }
        }

        candidates.sort_by(|a, b| {
            a.distance_km
                .partial_cmp(&b.distance_km)
                .unwrap_or(std::cmp::Ordering::Equal)
                .then(
                    b.rating
                        .partial_cmp(&a.rating)
                        .unwrap_or(std::cmp::Ordering::Equal),
                )
        });

        candidates.truncate(max_candidates);

        let selected = candidates.first().map(|c| c.driver_id.clone());
        let found = !candidates.is_empty();

        Ok(MatchResponseDto {
            success: found,
            message: if found {
                format!(
                    "Found {} matching drivers in nearby geohash cells",
                    candidates.len()
                )
            } else {
                "No available drivers found within radius".to_string()
            },
            candidates,
            selected_driver_id: selected,
        })
    }

    pub async fn get_driver_location(&self, driver_id: &str) -> Option<DriverLocation> {
        let lock = self.state.read().await;
        lock.drivers.get(driver_id).cloned()
    }

    pub async fn list_active_drivers_nearby(
        &self,
        lat: Option<f64>,
        lng: Option<f64>,
        radius_km: Option<f64>,
        tier: Option<String>,
    ) -> Vec<DriverLocation> {
        let lock = self.state.read().await;
        let now = Utc::now().timestamp_millis();
        let max_stale_ms = 30_000;

        lock.drivers
            .values()
            .filter(|d| {
                if !d.is_available {
                    return false;
                }
                if now - d.updated_at > max_stale_ms {
                    return false;
                }
                if let Some(ref t) = tier {
                    if !d.vehicle_tier.eq_ignore_ascii_case(t) {
                        return false;
                    }
                }
                if let (Some(center_lat), Some(center_lng)) = (lat, lng) {
                    let r = radius_km.unwrap_or(5.0);
                    let dist = haversine_distance_km(center_lat, center_lng, d.lat, d.lng);
                    if dist > r {
                        return false;
                    }
                }
                true
            })
            .cloned()
            .collect()
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[tokio::test]
    async fn test_matching_engine_lifecycle() {
        let engine = MatchingEngine::new(None);

        engine
            .update_driver_location(DriverLocationUpdateDto {
                driver_id: "driver-001".to_string(),
                driver_name: Some("Driver One".to_string()),
                license_plate: Some("59P1-111.11".to_string()),
                lat: 10.7760,
                lng: 106.7015,
                bearing: Some(90.0),
                speed: Some(30.0),
                vehicle_tier: Some("STANDARD_BIKE".to_string()),
                is_available: Some(true),
                rating: Some(4.95),
            })
            .await
            .expect("Driver 1 update");

        engine
            .update_driver_location(DriverLocationUpdateDto {
                driver_id: "driver-002".to_string(),
                driver_name: Some("Driver Two".to_string()),
                license_plate: Some("59K2-222.22".to_string()),
                lat: 10.7900,
                lng: 106.7150,
                bearing: Some(180.0),
                speed: Some(25.0),
                vehicle_tier: Some("STANDARD_BIKE".to_string()),
                is_available: Some(true),
                rating: Some(4.80),
            })
            .await
            .expect("Driver 2 update");

        let match_res = engine
            .find_matches(MatchRequestDto {
                trip_id: "trip-test-01".to_string(),
                pickup_lat: 10.7725,
                pickup_lng: 106.6980,
                vehicle_tier: "STANDARD_BIKE".to_string(),
                search_radius_km: Some(5.0),
                max_candidates: Some(3),
            })
            .await
            .expect("Match query");

        assert!(match_res.success);
        assert!(!match_res.candidates.is_empty());
        assert_eq!(match_res.selected_driver_id, Some("driver-001".to_string()));
    }
}
