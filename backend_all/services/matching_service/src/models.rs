use serde::{Deserialize, Serialize};

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct DriverLocation {
    pub driver_id: String,
    pub driver_name: Option<String>,
    pub license_plate: Option<String>,
    pub lat: f64,
    pub lng: f64,
    pub bearing: f64,
    pub speed: f64,
    pub vehicle_tier: String,
    pub is_available: bool,
    pub rating: f64,
    pub updated_at: i64,
    pub geohash_bucket: String,
}

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct DriverLocationUpdateDto {
    pub driver_id: String,
    pub driver_name: Option<String>,
    pub license_plate: Option<String>,
    pub lat: f64,
    pub lng: f64,
    pub bearing: Option<f64>,
    pub speed: Option<f64>,
    pub vehicle_tier: Option<String>,
    pub is_available: Option<bool>,
    pub rating: Option<f64>,
}

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct MatchRequestDto {
    pub trip_id: String,
    pub pickup_lat: f64,
    pub pickup_lng: f64,
    pub vehicle_tier: String,
    pub search_radius_km: Option<f64>,
    pub max_candidates: Option<usize>,
}

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct DriverCandidateDto {
    pub driver_id: String,
    pub driver_name: Option<String>,
    pub license_plate: Option<String>,
    pub lat: f64,
    pub lng: f64,
    pub distance_km: f64,
    pub estimated_eta_seconds: i32,
    pub rating: f64,
    pub vehicle_tier: String,
    pub geohash_bucket: String,
}

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct MatchResponseDto {
    pub success: bool,
    pub message: String,
    pub candidates: Vec<DriverCandidateDto>,
    pub selected_driver_id: Option<String>,
}

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct SetAvailabilityDto {
    pub driver_id: String,
    pub is_available: bool,
}

#[derive(Debug, Clone, Deserialize)]
pub struct ListDriversQuery {
    pub lat: Option<f64>,
    pub lng: Option<f64>,
    pub radius_km: Option<f64>,
    pub tier: Option<String>,
}

#[derive(Debug, Clone, Deserialize)]
pub struct ShortestPathRequestDto {
    pub from_lat: f64,
    pub from_lng: f64,
    pub to_lat: f64,
    pub to_lng: f64,
}

#[derive(Debug, Clone, Serialize)]
pub struct ShortestPathResponseDto {
    pub success: bool,
    pub distance_km: f64,
    pub duration_seconds: u32,
    pub polyline: Vec<[f64; 2]>,
    pub node_count: usize,
}
