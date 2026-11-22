use crate::edge_geometries::EDGE_SHAPES;
use crate::geohash_index::haversine_distance_km;
use crate::models::{ShortestPathRequestDto, ShortestPathResponseDto};
use routingkit_cch::{compute_order_degree, CCHMetric, CCHQuery, CCH};
use std::collections::HashMap;
use std::sync::Arc;

fn log_noop(_: &str) {}

#[derive(Clone, Debug)]
pub struct RoadNode {
    pub id: u32,
    #[allow(dead_code)]
    pub name: &'static str,
    pub lat: f64,
    pub lng: f64,
}

pub struct RoutingCchEngine {
    nodes: Vec<RoadNode>,
    metric: CCHMetric<'static>,
    edge_shapes: HashMap<(u32, u32), &'static [[f64; 2]]>,
}

unsafe impl Send for RoutingCchEngine {}
unsafe impl Sync for RoutingCchEngine {}

impl RoutingCchEngine {
    pub fn new() -> Arc<Self> {
        let nodes = vec![
            RoadNode {
                id: 0,
                name: "Ben Thanh Market",
                lat: 10.7725,
                lng: 106.6980,
            },
            RoadNode {
                id: 1,
                name: "Le Loi - Nam Ky Khoi Nghia",
                lat: 10.7740,
                lng: 106.6998,
            },
            RoadNode {
                id: 2,
                name: "Le Loi - Nguyen Hue",
                lat: 10.7750,
                lng: 106.7025,
            },
            RoadNode {
                id: 3,
                name: "Bach Dang Wharf",
                lat: 10.7735,
                lng: 106.7065,
            },
            RoadNode {
                id: 4,
                name: "Ham Nghi - Pasteur",
                lat: 10.7705,
                lng: 106.7010,
            },
            RoadNode {
                id: 5,
                name: "Tran Hung Dao - Nguyen Thai Hoc",
                lat: 10.7680,
                lng: 106.6945,
            },
            RoadNode {
                id: 6,
                name: "Pham Ngu Lao - De Tham (Bui Vien)",
                lat: 10.7675,
                lng: 106.6930,
            },
            RoadNode {
                id: 7,
                name: "City Hall (Le Thanh Ton)",
                lat: 10.7770,
                lng: 106.7015,
            },
            RoadNode {
                id: 8,
                name: "Notre Dame Cathedral",
                lat: 10.7798,
                lng: 106.6990,
            },
            RoadNode {
                id: 9,
                name: "Pasteur - Nguyen Thi Minh Khai",
                lat: 10.7820,
                lng: 106.6960,
            },
            RoadNode {
                id: 10,
                name: "Vo Thi Sau - Nam Ky Khoi Nghia",
                lat: 10.7875,
                lng: 106.6895,
            },
            RoadNode {
                id: 11,
                name: "Dien Bien Phu - Hai Ba Trung",
                lat: 10.7890,
                lng: 106.6940,
            },
            RoadNode {
                id: 12,
                name: "Hang Xanh Intersection",
                lat: 10.8010,
                lng: 106.7115,
            },
            RoadNode {
                id: 13,
                name: "Landmark 81 (Vinhomes Central Park)",
                lat: 10.7950,
                lng: 106.7218,
            },
            RoadNode {
                id: 14,
                name: "Bach Dang - Dinh Bo Linh",
                lat: 10.8080,
                lng: 106.7100,
            },
            RoadNode {
                id: 15,
                name: "Tran Hung Dao - Nguyen Van Cu",
                lat: 10.7600,
                lng: 106.6840,
            },
            RoadNode {
                id: 16,
                name: "Saigon University (An Duong Vuong)",
                lat: 10.7599,
                lng: 106.6822,
            },
            RoadNode {
                id: 17,
                name: "Nguyen Trai - Chau Van Liem (Cho Lon)",
                lat: 10.7530,
                lng: 106.6620,
            },
            RoadNode {
                id: 18,
                name: "Thu Thiem Tunnel (D2 Portal)",
                lat: 10.7700,
                lng: 106.7150,
            },
            RoadNode {
                id: 19,
                name: "Mai Chi Tho - Nguyen Co Thach (Thu Thiem)",
                lat: 10.7750,
                lng: 106.7180,
            },
            RoadNode {
                id: 20,
                name: "Thu Thiem 1 Bridge",
                lat: 10.7880,
                lng: 106.7190,
            },
            RoadNode {
                id: 21,
                name: "Nam Ky Khoi Nghia - Cong Ly Bridge",
                lat: 10.7930,
                lng: 106.6820,
            },
            RoadNode {
                id: 22,
                name: "Nguyen Van Troi - Hoang Van Thu",
                lat: 10.8015,
                lng: 106.6690,
            },
            RoadNode {
                id: 23,
                name: "Tan Son Nhat Airport (Truong Son)",
                lat: 10.8184,
                lng: 106.6588,
            },
            RoadNode {
                id: 24,
                name: "Cong Hoa - Hoang Hoa Tham",
                lat: 10.8030,
                lng: 106.6510,
            },
        ];

        let mut tail: Vec<u32> = Vec::new();
        let mut head: Vec<u32> = Vec::new();
        let mut weights: Vec<u32> = Vec::new();
        let mut edge_shapes: HashMap<(u32, u32), &'static [[f64; 2]]> = HashMap::new();

        for shape in EDGE_SHAPES {
            let u = shape.u;
            let v = shape.v;
            let weight = shape.distance_m.max(10);

            // Forward arc
            tail.push(u);
            head.push(v);
            weights.push(weight);
            edge_shapes.insert((u, v), shape.coords);

            // Backward arc
            tail.push(v);
            head.push(u);
            weights.push(weight);
        }

        let node_count = nodes.len() as u32;
        let order = compute_order_degree(node_count, &tail, &head);
        let cch = CCH::new(&order, &tail, &head, log_noop, false);

        let cch_box = Box::new(cch);
        let cch_ref: &'static CCH = Box::leak(cch_box);
        let metric = CCHMetric::new(cch_ref, weights);

        Arc::new(Self {
            nodes,
            metric,
            edge_shapes,
        })
    }

    pub fn snap_to_nearest_node(&self, lat: f64, lng: f64) -> u32 {
        let mut best_node = 0;
        let mut best_dist = f64::MAX;

        for node in &self.nodes {
            let dist = haversine_distance_km(lat, lng, node.lat, node.lng);
            if dist < best_dist {
                best_dist = dist;
                best_node = node.id;
            }
        }

        best_node
    }

    pub fn find_shortest_path(&self, req: ShortestPathRequestDto) -> ShortestPathResponseDto {
        let direct_dist =
            haversine_distance_km(req.from_lat, req.from_lng, req.to_lat, req.to_lng);
        let duration_sec = ((direct_dist / 30.0) * 3600.0).max(60.0) as u32;

        // CCH is an embedded demo graph, not an authoritative road network.
        // Do not report its generated shape as a real route. The API callers
        // can use the straight endpoints as a visual fallback instead.
        if direct_dist > 50.0 {
            return ShortestPathResponseDto {
                success: false,
                distance_km: (direct_dist * 10.0).round() / 10.0,
                duration_seconds: duration_sec,
                polyline: vec![[req.from_lat, req.from_lng], [req.to_lat, req.to_lng]],
                node_count: 0,
            };
        }

        let source_node = self.snap_to_nearest_node(req.from_lat, req.from_lng);
        let target_node = self.snap_to_nearest_node(req.to_lat, req.to_lng);

        if source_node == target_node {
            let direct_dist =
                haversine_distance_km(req.from_lat, req.from_lng, req.to_lat, req.to_lng);
            let duration_sec = ((direct_dist / 30.0) * 3600.0).max(60.0) as u32;
            let polyline = vec![
                [req.from_lat, req.from_lng],
                [
                    self.nodes[source_node as usize].lat,
                    self.nodes[source_node as usize].lng,
                ],
                [req.to_lat, req.to_lng],
            ];
            return ShortestPathResponseDto {
                success: true,
                distance_km: (direct_dist * 10.0).round() / 10.0,
                duration_seconds: duration_sec,
                polyline,
                node_count: 1,
            };
        }

        let mut query = CCHQuery::new(&self.metric);
        query.add_source(source_node, 0);
        query.add_target(target_node, 0);

        let result = query.run();
        let path_nodes = result.node_path();

        if path_nodes.is_empty() {
            let direct_dist =
                haversine_distance_km(req.from_lat, req.from_lng, req.to_lat, req.to_lng);
            return ShortestPathResponseDto {
                success: true,
                distance_km: (direct_dist * 10.0).round() / 10.0,
                duration_seconds: ((direct_dist / 30.0) * 3600.0).max(60.0) as u32,
                polyline: vec![[req.from_lat, req.from_lng], [req.to_lat, req.to_lng]],
                node_count: 0,
            };
        }

        let mut polyline: Vec<[f64; 2]> = Vec::new();

        let mut push_pt = |pt: [f64; 2]| {
            if let Some(last) = polyline.last() {
                let dlat = (last[0] - pt[0]).abs();
                let dlng = (last[1] - pt[1]).abs();
                if dlat < 0.00002 && dlng < 0.00002 {
                    return;
                }
            }
            polyline.push(pt);
        };

        // User start coordinate
        push_pt([req.from_lat, req.from_lng]);

        if path_nodes.len() == 1 {
            let n = path_nodes[0] as usize;
            if let Some(node) = self.nodes.get(n) {
                push_pt([node.lat, node.lng]);
            }
        } else {
            for i in 0..path_nodes.len().saturating_sub(1) {
                let u = path_nodes[i];
                let v = path_nodes[i + 1];

                if let Some(coords) = self.edge_shapes.get(&(u, v)) {
                    for &pt in *coords {
                        push_pt(pt);
                    }
                } else if let Some(coords) = self.edge_shapes.get(&(v, u)) {
                    for &pt in coords.iter().rev() {
                        push_pt(pt);
                    }
                } else {
                    if let Some(u_node) = self.nodes.get(u as usize) {
                        push_pt([u_node.lat, u_node.lng]);
                    }
                    if let Some(v_node) = self.nodes.get(v as usize) {
                        push_pt([v_node.lat, v_node.lng]);
                    }
                }
            }
        }

        // User destination coordinate
        push_pt([req.to_lat, req.to_lng]);

        let mut total_road_meters = 0.0;
        for i in 0..polyline.len().saturating_sub(1) {
            let p1 = polyline[i];
            let p2 = polyline[i + 1];
            total_road_meters += haversine_distance_km(p1[0], p1[1], p2[0], p2[1]) * 1000.0;
        }

        let distance_km = ((total_road_meters / 100.0).round()) / 10.0;
        let duration_seconds = ((distance_km / 30.0) * 3600.0).max(120.0) as u32;

        ShortestPathResponseDto {
            success: true,
            distance_km: distance_km.max(0.5),
            duration_seconds,
            polyline,
            node_count: path_nodes.len(),
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn test_cch_engine_shortest_path() {
        let engine = RoutingCchEngine::new();

        // Ben Thanh Market -> Landmark 81
        let req = ShortestPathRequestDto {
            from_lat: 10.7725,
            from_lng: 106.6980,
            to_lat: 10.7950,
            to_lng: 106.7218,
        };

        let res = engine.find_shortest_path(req);
        println!("Ben Thanh -> Landmark 81: {} road shape points, {} km", res.polyline.len(), res.distance_km);
        assert!(res.success);
        assert!(res.distance_km > 0.0);
        assert!(res.polyline.len() > 100);
        assert!(res.node_count > 0);
    }
}
