use geohash::{Coord, encode, neighbors};

pub const DEFAULT_GEOHASH_PRECISION: usize = 6;

pub fn compute_geohash(lat: f64, lng: f64, precision: usize) -> Result<String, String> {
    encode(Coord { x: lng, y: lat }, precision)
        .map_err(|e| format!("Geohash encoding error: {:?}", e))
}

pub fn get_search_buckets(lat: f64, lng: f64, precision: usize) -> Result<Vec<String>, String> {
    let center = compute_geohash(lat, lng, precision)?;
    let mut buckets = vec![center.clone()];

    if let Ok(neigh) = neighbors(&center) {
        buckets.push(neigh.n);
        buckets.push(neigh.ne);
        buckets.push(neigh.e);
        buckets.push(neigh.se);
        buckets.push(neigh.s);
        buckets.push(neigh.sw);
        buckets.push(neigh.w);
        buckets.push(neigh.nw);
    }

    Ok(buckets)
}

pub fn haversine_distance_km(lat1: f64, lon1: f64, lat2: f64, lon2: f64) -> f64 {
    const EARTH_RADIUS_KM: f64 = 6371.0;

    let d_lat = (lat2 - lat1).to_radians();
    let d_lon = (lon2 - lon1).to_radians();

    let lat1_rad = lat1.to_radians();
    let lat2_rad = lat2.to_radians();

    let a =
        (d_lat / 2.0).sin().powi(2) + lat1_rad.cos() * lat2_rad.cos() * (d_lon / 2.0).sin().powi(2);

    let c = 2.0 * a.sqrt().atan2((1.0 - a).sqrt());
    EARTH_RADIUS_KM * c
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn test_geohash_encoding_and_neighbors() {
        let lat = 10.7769;
        let lng = 106.7009;

        let hash = compute_geohash(lat, lng, 6).expect("Valid geohash");
        assert_eq!(hash.len(), 6);

        let buckets = get_search_buckets(lat, lng, 6).expect("Valid 9 buckets");
        assert_eq!(buckets.len(), 9);
        assert!(buckets.contains(&hash));
    }

    #[test]
    fn test_haversine_distance() {
        let d = haversine_distance_km(10.7725, 106.6980, 10.7716, 106.7044);
        assert!(d > 0.5 && d < 1.5, "Distance should be ~0.7km");
    }
}
