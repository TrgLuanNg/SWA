use crate::models::{ShortestPathRequestDto, ShortestPathResponseDto};
use tracing::{info, warn};

pub struct OsrmRoutingEngine {
    local_url: String,
    fallback_url: String,
    client: reqwest::Client,
}

impl OsrmRoutingEngine {
    pub fn new(local_url: String) -> Self {
        info!("Initializing OSRM Vietnam Routing Engine with primary URL: {}", local_url);
        Self {
            local_url,
            fallback_url: "https://router.project-osrm.org".to_string(),
            client: reqwest::Client::builder()
                .timeout(std::time::Duration::from_secs(6))
                .build()
                .unwrap_or_default(),
        }
    }

    /// Query OSRM Vietnam for the exact OpenStreetMap road shortest path
    pub async fn route(&self, req: &ShortestPathRequestDto) -> Option<ShortestPathResponseDto> {
        // 1. Try local OSRM Vietnam container first
        if let Some(res) = self.query_osrm_endpoint(&self.local_url, req).await {
            return Some(res);
        }

        // 2. Try online OSRM OpenStreetMap routing fallback (covering 100% of Vietnam)
        if let Some(res) = self.query_osrm_endpoint(&self.fallback_url, req).await {
            return Some(res);
        }

        None
    }

    async fn query_osrm_endpoint(&self, base_url: &str, req: &ShortestPathRequestDto) -> Option<ShortestPathResponseDto> {
        let url = format!(
            "{}/route/v1/driving/{},{};{},{}?overview=full&geometries=geojson",
            base_url, req.from_lng, req.from_lat, req.to_lng, req.to_lat
        );

        match self.client.get(&url).send().await {
            Ok(resp) if resp.status().is_success() => {
                if let Ok(data) = resp.json::<serde_json::Value>().await {
                    if data["code"].as_str() == Some("Ok") {
                        if let Some(first_route) = data["routes"].as_array().and_then(|r| r.first()) {
                            let distance_meters = first_route["distance"].as_f64().unwrap_or(0.0);
                            let duration_seconds = first_route["duration"].as_f64().unwrap_or(60.0) as u32;
                            let distance_km = (distance_meters / 100.0).round() / 10.0;

                            let mut polyline = Vec::new();
                            if let Some(coords) = first_route["geometry"]["coordinates"].as_array() {
                                for pt in coords {
                                    if let (Some(lng), Some(lat)) = (
                                        pt.get(0).and_then(|v| v.as_f64()),
                                        pt.get(1).and_then(|v| v.as_f64()),
                                    ) {
                                        polyline.push([lat, lng]);
                                    }
                                }
                            }

                            if !polyline.is_empty() {
                                let node_count = polyline.len();
                                return Some(ShortestPathResponseDto {
                                    success: true,
                                    distance_km: distance_km.max(0.1),
                                    duration_seconds,
                                    polyline,
                                    node_count,
                                });
                            }
                        }
                    }
                }
            }
            Err(err) => {
                warn!("OSRM routing request to {} failed: {}. Trying fallback.", base_url, err);
            }
            _ => {}
        }

        None
    }
}
