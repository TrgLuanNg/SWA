use axum::{
    Json, Router,
    extract::{Path, Query, State},
    http::StatusCode,
    response::IntoResponse,
    routing::{get, post},
};
use std::net::SocketAddr;
use tower_http::cors::{Any, CorsLayer};
use tracing::info;

mod edge_geometries;
mod engine;
mod geohash_index;
mod models;
mod routing_cch;
mod routing_osrm;

use engine::MatchingEngine;
use models::{
    DriverLocationUpdateDto, MatchRequestDto, SetAvailabilityDto, ShortestPathRequestDto,
};
use routing_cch::RoutingCchEngine;
use routing_osrm::OsrmRoutingEngine;
use std::sync::Arc;

#[derive(Clone)]
struct AppState {
    engine: MatchingEngine,
    routing_cch: Arc<RoutingCchEngine>,
    routing_osrm: Arc<OsrmRoutingEngine>,
}

#[tokio::main]
async fn main() {
    tracing_subscriber::fmt::init();

    let scylla_uri = std::env::var("SCYLLA_URI").unwrap_or_else(|_| "scylladb:9042".to_string());
    tracing::info!("Connecting to ScyllaDB at {}...", scylla_uri);
    let scylla_session = match scylla::client::session_builder::SessionBuilder::new()
        .known_node(&scylla_uri)
        .build()
        .await
    {
        Ok(session) => {
            tracing::info!("Connected to ScyllaDB cluster successfully");
            Some(std::sync::Arc::new(session))
        }
        Err(e) => {
            tracing::warn!(
                "Could not connect to ScyllaDB at {}: {}. Running in-memory mode.",
                scylla_uri,
                e
            );
            None
        }
    };

    let engine = MatchingEngine::new(scylla_session);
    engine.hydrate_from_scylla().await;

    let routing_cch = RoutingCchEngine::new();
    let osrm_url =
        std::env::var("OSRM_URL").unwrap_or_else(|_| "http://osrm-vietnam:5000".to_string());
    let routing_osrm = Arc::new(OsrmRoutingEngine::new(osrm_url));
    let state = AppState {
        engine: engine.clone(),
        routing_cch,
        routing_osrm,
    };

    let seed_demo = std::env::var("SEED_DEMO_DRIVERS")
        .map(|v| v == "1" || v.to_lowercase() == "true")
        .unwrap_or(false);

    if seed_demo {
        tracing::info!("SEED_DEMO_DRIVERS enabled: seeding mock drivers in District 1...");
        seed_initial_drivers(&engine).await;
    } else {
        tracing::info!(
            "Production mode active (SEED_DEMO_DRIVERS=false): awaiting live driver telemetry."
        );
    }

    let cors = CorsLayer::new()
        .allow_origin(Any)
        .allow_methods(Any)
        .allow_headers(Any);

    let app = Router::new()
        .route("/health", get(health_check))
        .route("/api/matching/match", post(handle_find_match))
        .route(
            "/api/matching/drivers/location",
            post(handle_update_location),
        )
        .route(
            "/api/matching/drivers/availability",
            post(handle_set_availability),
        )
        .route("/api/matching/drivers", get(handle_list_active_drivers))
        .route("/api/matching/drivers/{id}", get(handle_get_driver))
        .route(
            "/api/matching/routing/shortest-path",
            post(handle_shortest_path),
        )
        .route("/api/matching/routing/route", get(handle_shortest_path_get))
        .layer(cors)
        .with_state(state);

    let port = std::env::var("PORT").unwrap_or_else(|_| "5200".to_string());
    let addr: SocketAddr = format!("0.0.0.0:{}", port).parse().unwrap();
    info!("Matching Service listening on http://{}", addr);

    let listener = tokio::net::TcpListener::bind(addr).await.unwrap();
    axum::serve(listener, app).await.unwrap();
}

async fn health_check() -> impl IntoResponse {
    Json(serde_json::json!({
        "status": "healthy",
        "service": "matching_service",
        "spatial_index": "geohash-6",
        "routing_engine": "routingkit-cch",
        "timestamp": chrono::Utc::now().to_rfc3339()
    }))
}

async fn handle_find_match(
    State(state): State<AppState>,
    Json(payload): Json<MatchRequestDto>,
) -> impl IntoResponse {
    match state.engine.find_matches(payload).await {
        Ok(res) => (StatusCode::OK, Json(serde_json::to_value(res).unwrap())),
        Err(err) => (
            StatusCode::BAD_REQUEST,
            Json(serde_json::json!({ "success": false, "message": err })),
        ),
    }
}

async fn handle_update_location(
    State(state): State<AppState>,
    Json(payload): Json<DriverLocationUpdateDto>,
) -> impl IntoResponse {
    match state.engine.update_driver_location(payload).await {
        Ok(loc) => (StatusCode::OK, Json(serde_json::to_value(loc).unwrap())),
        Err(err) => (
            StatusCode::BAD_REQUEST,
            Json(serde_json::json!({ "error": err })),
        ),
    }
}

async fn handle_set_availability(
    State(state): State<AppState>,
    Json(payload): Json<SetAvailabilityDto>,
) -> impl IntoResponse {
    match state
        .engine
        .set_driver_availability(&payload.driver_id, payload.is_available)
        .await
    {
        Ok(_) => (
            StatusCode::OK,
            Json(
                serde_json::json!({ "success": true, "driver_id": payload.driver_id, "is_available": payload.is_available }),
            ),
        ),
        Err(err) => (
            StatusCode::NOT_FOUND,
            Json(serde_json::json!({ "error": err })),
        ),
    }
}

async fn handle_get_driver(
    State(state): State<AppState>,
    Path(driver_id): Path<String>,
) -> impl IntoResponse {
    if let Some(driver) = state.engine.get_driver_location(&driver_id).await {
        (StatusCode::OK, Json(serde_json::to_value(driver).unwrap()))
    } else {
        (
            StatusCode::NOT_FOUND,
            Json(serde_json::json!({ "error": "Driver not found" })),
        )
    }
}

async fn handle_list_active_drivers(
    State(state): State<AppState>,
    Query(query): Query<models::ListDriversQuery>,
) -> impl IntoResponse {
    let drivers = state
        .engine
        .list_active_drivers_nearby(query.lat, query.lng, query.radius_km, query.tier)
        .await;
    Json(serde_json::json!({
        "total": drivers.len(),
        "drivers": drivers
    }))
}

async fn handle_shortest_path(
    State(state): State<AppState>,
    Json(payload): Json<ShortestPathRequestDto>,
) -> impl IntoResponse {
    if let Some(res) = state.routing_osrm.route(&payload).await {
        return (StatusCode::OK, Json(serde_json::to_value(res).unwrap()));
    }
    let res = state.routing_cch.find_shortest_path(payload);
    (StatusCode::OK, Json(serde_json::to_value(res).unwrap()))
}

#[derive(serde::Deserialize)]
pub struct ShortestPathQuery {
    pub from_lat: f64,
    pub from_lng: f64,
    pub to_lat: f64,
    pub to_lng: f64,
}

async fn handle_shortest_path_get(
    State(state): State<AppState>,
    Query(query): Query<ShortestPathQuery>,
) -> impl IntoResponse {
    let req = ShortestPathRequestDto {
        from_lat: query.from_lat,
        from_lng: query.from_lng,
        to_lat: query.to_lat,
        to_lng: query.to_lng,
    };
    if let Some(res) = state.routing_osrm.route(&req).await {
        return (StatusCode::OK, Json(serde_json::to_value(res).unwrap()));
    }
    let res = state.routing_cch.find_shortest_path(req);
    (StatusCode::OK, Json(serde_json::to_value(res).unwrap()))
}

async fn seed_initial_drivers(engine: &MatchingEngine) {
    let seeds = vec![
        DriverLocationUpdateDto {
            driver_id: "DRV-8411".to_string(),
            driver_name: Some("Nguyen Van A".to_string()),
            license_plate: Some("59P1-841.47".to_string()),
            lat: 10.7765,
            lng: 106.7010,
            bearing: Some(45.0),
            speed: Some(28.0),
            vehicle_tier: Some("STANDARD_BIKE".to_string()),
            is_available: Some(true),
            rating: Some(4.96),
        },
        DriverLocationUpdateDto {
            driver_id: "DRV-8412".to_string(),
            driver_name: Some("Tran Thi B".to_string()),
            license_plate: Some("59K2-999.01".to_string()),
            lat: 10.7715,
            lng: 106.6985,
            bearing: Some(180.0),
            speed: Some(20.0),
            vehicle_tier: Some("STANDARD_BIKE".to_string()),
            is_available: Some(true),
            rating: Some(4.88),
        },
        DriverLocationUpdateDto {
            driver_id: "DRV-8413".to_string(),
            driver_name: Some("Le Van C".to_string()),
            license_plate: Some("51H-567.89".to_string()),
            lat: 10.7740,
            lng: 106.7030,
            bearing: Some(315.0),
            speed: Some(32.0),
            vehicle_tier: Some("COMFORT_CAR".to_string()),
            is_available: Some(true),
            rating: Some(4.92),
        },
        DriverLocationUpdateDto {
            driver_id: "DRV-8414".to_string(),
            driver_name: Some("Pham Minh D".to_string()),
            license_plate: Some("51K-888.99".to_string()),
            lat: 10.7810,
            lng: 106.6990,
            bearing: Some(90.0),
            speed: Some(25.0),
            vehicle_tier: Some("PREMIUM_XL".to_string()),
            is_available: Some(true),
            rating: Some(4.98),
        },
    ];

    for s in seeds {
        let _ = engine.update_driver_location(s).await;
    }
}
