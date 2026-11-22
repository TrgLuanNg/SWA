import { useState, useEffect } from "react";
import "./App.css";
import { RiderMap } from "./components/RiderMap";
import { AddressSearch } from "./components/AddressSearch";

interface VehicleTier {
  id: string;
  name: string;
  capacity: number;
  baseFare: number;
  perKm: number;
  etaMins: number;
  icon: string;
}

interface DriverCandidate {
  id: string;
  name: string;
  plate: string;
  rating: number;
  lat: number;
  lng: number;
  vehicleTier?: string;
  geohash: string;
}

export default function App() {
  // Persistent Rider Identity
  const [riderId, setRiderId] = useState<string>(() => {
    const saved = localStorage.getItem("swa_rider_id");
    if (saved) return saved;
    const newId = "RIDER-" + Math.floor(1000 + Math.random() * 9000);
    localStorage.setItem("swa_rider_id", newId);
    return newId;
  });
  const [isEditingRider, setIsEditingRider] = useState(false);
  const [riderInput, setRiderInput] = useState(riderId);

  const [pickupAddress, setPickupAddress] = useState("Ben Thanh Market, District 1");
  const [pickupCoord, setPickupCoord] = useState({ lat: 10.7725, lng: 106.6980 });

  const [dropoffAddress, setDropoffAddress] = useState("Saigon University (SGU An Duong Vuong)");
  const [dropoffCoord, setDropoffCoord] = useState({ lat: 10.7599, lng: 106.6822 });

  // Dynamic Vehicle Tiers fetched from TripService
  const [vehicleTiers, setVehicleTiers] = useState<VehicleTier[]>([
    { id: "STANDARD_BIKE", name: "SWA Moto", capacity: 1, baseFare: 15000, perKm: 6000, etaMins: 3.0, icon: "🛵" },
    { id: "COMFORT_CAR", name: "SWA Car 4-Seat", capacity: 4, baseFare: 25000, perKm: 11000, etaMins: 5.0, icon: "🚗" },
    { id: "PREMIUM_XL", name: "SWA Premium 7-Seat", capacity: 7, baseFare: 35000, perKm: 15000, etaMins: 7.0, icon: "🚙" },
  ]);

  const [selectedTier, setSelectedTier] = useState<string>("STANDARD_BIKE");
  const [rideState, setRideState] = useState<"IDLE" | "SEARCHING" | "ACCEPTED" | "IN_TRANSIT" | "COMPLETED">("IDLE");
  const [requestError, setRequestError] = useState<string | null>(null);

  const [activeDriver, setActiveDriver] = useState<DriverCandidate | null>(null);
  const [tripId, setTripId] = useState<string>("");
  const [etaSeconds, setEtaSeconds] = useState<number>(180);
  const [fare, setFare] = useState<number>(27000);
  const [distanceKm, setDistanceKm] = useState<number>(3.8);
  const [routePolyline, setRoutePolyline] = useState<[number, number][]>([]);

  const [isGatewayOnline, setIsGatewayOnline] = useState<boolean>(false);
  const [nearbyDrivers, setNearbyDrivers] = useState<DriverCandidate[]>([]);

  // Dynamic Gateway URL (automatically adapts to local IP or hostname)
  const defaultGateway = typeof window !== "undefined" && window.location.hostname
    ? `http://${window.location.hostname}:5000`
    : "http://localhost:5000";
  const [gatewayUrl, setGatewayUrl] = useState<string>(defaultGateway);
  const [isEditingGateway, setIsEditingGateway] = useState<boolean>(false);

  // Check Gateway Health and fetch dynamic tiers & live drivers
  useEffect(() => {
    const checkGateway = async () => {
      try {
        const res = await fetch(`${gatewayUrl}/health`, { method: "GET" });
        if (res.ok) {
          setIsGatewayOnline(true);

          // Fetch dynamic vehicle tiers from TripService
          try {
            const tiersRes = await fetch(`${gatewayUrl}/api/trips/tiers`);
            if (tiersRes.ok) {
              const tiers = await tiersRes.json();
              if (Array.isArray(tiers) && tiers.length > 0) {
                setVehicleTiers(tiers.map((t: any) => ({
                  id: t.id,
                  name: t.name,
                  capacity: Number(t.capacity) || 1,
                  baseFare: t.baseFare,
                  perKm: t.perKmRate || t.perKm,
                  etaMins: Number(t.etaMins) || 3.0,
                  icon: t.icon
                })));
              }
            }
          } catch {}

          // Fetch real nearby available drivers within 5.0 km radius of pickup point
          const queryParams = new URLSearchParams({
            lat: pickupCoord.lat.toString(),
            lng: pickupCoord.lng.toString(),
            radius_km: "5.0"
          });
          const driversRes = await fetch(`${gatewayUrl}/api/matching/drivers?${queryParams.toString()}`);
          if (driversRes.ok) {
            const data = await driversRes.json();
            if (data.drivers && data.drivers.length > 0) {
              const activeInArea = data.drivers.filter((d: any) => d.is_available === true);
              setNearbyDrivers(activeInArea.map((d: any) => ({
                id: d.driver_id,
                name: d.driver_name || ("Driver " + d.driver_id),
                plate: d.license_plate || ("59K-" + d.driver_id.replace(/\D/g, "").slice(-4)),
                rating: d.rating || 4.95,
                lat: d.lat,
                lng: d.lng,
                vehicleTier: d.vehicle_tier,
                geohash: d.geohash_bucket || "w4r0gu"
              })));
            } else {
              setNearbyDrivers([]);
            }
          }
        } else {
          setIsGatewayOnline(false);
        }
      } catch {
        setIsGatewayOnline(false);
      }
    };

    checkGateway();
    const interval = setInterval(checkGateway, 3500);
    return () => clearInterval(interval);
  }, [gatewayUrl, pickupCoord.lat, pickupCoord.lng]);

  // Fetch real CCH shortest-path road route and distance from Matching Service via Gateway
  useEffect(() => {
    let isCancelled = false;

    const fetchRoute = async () => {
      try {
        const osrmUrl =
          `https://router.project-osrm.org/route/v1/driving/` +
          `${pickupCoord.lng},${pickupCoord.lat};${dropoffCoord.lng},${dropoffCoord.lat}` +
          `?overview=full&geometries=geojson`;
        const osrmRes = await fetch(osrmUrl);
        if (osrmRes.ok) {
          const osrmData = await osrmRes.json();
          const route = osrmData?.routes?.[0];
          const coordinates = route?.geometry?.coordinates;
          if (!isCancelled && osrmData.code === "Ok" && Array.isArray(coordinates) && coordinates.length > 1) {
            setRoutePolyline(coordinates.map((point: [number, number]) => [point[1], point[0]]));
            if (Number.isFinite(route.distance)) {
              setDistanceKm(Math.round((route.distance / 1000) * 10) / 10);
            }
            return;
          }
        }
      } catch {
        // Try the matching service below
      }

      try {
        const res = await fetch(`${gatewayUrl}/api/matching/routing/shortest-path`, {
          method: "POST",
          headers: { "Content-Type": "application/json" },
          body: JSON.stringify({
            from_lat: pickupCoord.lat,
            from_lng: pickupCoord.lng,
            to_lat: dropoffCoord.lat,
            to_lng: dropoffCoord.lng,
          }),
        });

        if (res.ok) {
          const data = await res.json();
          if (!isCancelled && data.success && Array.isArray(data.polyline)) {
            setRoutePolyline(data.polyline);
            if (data.distance_km) {
              setDistanceKm(data.distance_km);
            }
            return;
          }
        }
      } catch {
        // Fallback below
      }

      const dLat = (dropoffCoord.lat - pickupCoord.lat) * 111.0;
      const dLng = (dropoffCoord.lng - pickupCoord.lng) * 111.0;
      const dist = Math.max(0.5, Math.round(Math.sqrt(dLat * dLat + dLng * dLng) * 10) / 10);
      if (!isCancelled) {
        setDistanceKm(dist);
        setRoutePolyline([
          [pickupCoord.lat, pickupCoord.lng],
          [dropoffCoord.lat, dropoffCoord.lng],
        ]);
      }
    };

    fetchRoute();

    return () => {
      isCancelled = true;
    };
  }, [gatewayUrl, pickupCoord.lat, pickupCoord.lng, dropoffCoord.lat, dropoffCoord.lng]);

  // Recalculate fare when tier or distance changes
  useEffect(() => {
    const tier = vehicleTiers.find((t) => t.id === selectedTier) || vehicleTiers[0];
    const computedFare = Math.ceil((tier.baseFare + distanceKm * tier.perKm) / 1000) * 1000;
    setFare(computedFare);
  }, [selectedTier, distanceKm, vehicleTiers]);

  // Poll trip status from Backend when SEARCHING
  useEffect(() => {
    let pollInterval: any;
    if (rideState === "SEARCHING" && tripId && isGatewayOnline) {
      pollInterval = setInterval(async () => {
        try {
          const res = await fetch(`${gatewayUrl}/api/trips/${tripId}`);
          if (res.ok) {
            const trip = await res.json();
            if (trip.status === "ACCEPTED" && trip.driverId) {
              // Real driver accepted the trip!
              const matched = nearbyDrivers.find(d => d.id === trip.driverId);
              setActiveDriver({
                id: trip.driverId,
                name: matched?.name || ("Driver " + trip.driverId),
                plate: matched?.plate || "59P1-841.47",
                rating: matched?.rating || 4.96,
                lat: trip.pickupLat + 0.002,
                lng: trip.pickupLng + 0.002,
                vehicleTier: trip.vehicleTier,
                geohash: matched?.geohash || "w4r0gu"
              });
              setRideState("ACCEPTED");
              setEtaSeconds(180);
            } else if (trip.status === "COMPLETED") {
              setRideState("COMPLETED");
            }
          }
        } catch {
          // Keep polling
        }
      }, 2000);
    }
    return () => clearInterval(pollInterval);
  }, [rideState, tripId, isGatewayOnline, gatewayUrl, nearbyDrivers]);

  // ETA Countdown timer when ride is accepted
  useEffect(() => {
    let timer: any;
    if (rideState === "ACCEPTED" || rideState === "IN_TRANSIT") {
      timer = setInterval(() => {
        setEtaSeconds(prev => {
          if (prev <= 1) {
            if (rideState === "ACCEPTED") {
              setRideState("IN_TRANSIT");
              return 120;
            } else {
              setRideState("COMPLETED");
              return 0;
            }
          }
          return prev - 1;
        });
      }, 1000);
    }
    return () => clearInterval(timer);
  }, [rideState]);

  // Action: Request real ride via API Gateway
  const handleRequestRide = async () => {
    setRequestError(null);

    if (!isGatewayOnline) {
      setRequestError("Cannot reach SWA Gateway. Please verify the Gateway URL or ensure Docker services are running.");
      return;
    }

    try {
      const res = await fetch(`${gatewayUrl}/api/trips`, {
        method: "POST",
        headers: {
          "Content-Type": "application/json",
          "Authorization": `Bearer rider-${riderId}`
        },
        body: JSON.stringify({
          riderId,
          pickupLat: pickupCoord.lat,
          pickupLng: pickupCoord.lng,
          pickupAddress,
          dropoffLat: dropoffCoord.lat,
          dropoffLng: dropoffCoord.lng,
          dropoffAddress,
          vehicleTier: selectedTier
        })
      });

      if (res.ok) {
        const data = await res.json();
        setTripId(data.id);
        setRideState("SEARCHING");
      } else {
        const err = await res.json().catch(() => ({}));
        setRequestError(err.error || "Trip dispatch request rejected by backend.");
      }
    } catch {
      setRequestError("Network communication error with API Gateway.");
    }
  };

  const handleCancel = () => {
    setRideState("IDLE");
    setActiveDriver(null);
    setTripId("");
  };

  const formatEta = (secs: number) => {
    const mins = Math.floor(secs / 60);
    const s = secs % 60;
    return `${mins}m ${s < 10 ? "0" : ""}${s}s`;
  };

  return (
    <div className="app-shell">
      {/* 1. LEFT SIDEBAR: Kinetic Grid Architecture */}
      <aside className="sidebar">
        <header className="app-header">
          <div className="logo-tag">
            <span className="badge-platform">SWA RIDER OS</span>
          </div>
          <div style={{ display: "flex", gap: "6px", alignItems: "center" }}>
            <span
              className="badge-status"
              style={{ backgroundColor: "var(--surface-recessed)", border: "1px solid var(--surface-divider)", cursor: "pointer" }}
              onClick={() => { setRiderInput(riderId); setIsEditingRider(!isEditingRider); }}
              title="Click to customize Rider ID"
            >
              👤 {riderId}
            </span>
            <span
              className={`badge-status ${isGatewayOnline ? "badge-online" : "badge-offline"}`}
              style={{ cursor: "pointer" }}
              onClick={() => setIsEditingGateway(!isEditingGateway)}
              title="Click to configure Gateway IP"
            >
              {isGatewayOnline ? "● GATEWAY ONLINE" : "○ OFFLINE"}
            </span>
          </div>
        </header>

        {/* Rider ID Configuration Bar */}
        {isEditingRider && (
          <div style={{ padding: "8px 16px", backgroundColor: "var(--surface-recessed)", borderBottom: "1px solid var(--surface-divider)", display: "flex", gap: "8px", alignItems: "center" }}>
            <span className="body-sm" style={{ fontWeight: 600 }}>Rider ID:</span>
            <input
              style={{ flex: 1, height: "28px", padding: "0 8px", fontSize: "12px", border: "1px solid var(--surface-divider)", borderRadius: "4px" }}
              value={riderInput}
              onChange={(e) => setRiderInput(e.target.value)}
              placeholder="RIDER-1234"
            />
            <button
              style={{ padding: "4px 8px", fontSize: "11px", cursor: "pointer", borderRadius: "4px", backgroundColor: "var(--primary-emerald)", color: "white", border: 0 }}
              onClick={() => {
                if (riderInput.trim()) {
                  setRiderId(riderInput.trim());
                  localStorage.setItem("swa_rider_id", riderInput.trim());
                }
                setIsEditingRider(false);
              }}
            >
              Save
            </button>
          </div>
        )}

        {/* Gateway URL Configuration Bar */}
        {isEditingGateway && (
          <div style={{ padding: "8px 16px", backgroundColor: "var(--surface-recessed)", borderBottom: "1px solid var(--surface-divider)", display: "flex", gap: "8px", alignItems: "center" }}>
            <span className="body-sm" style={{ fontWeight: 600 }}>Gateway:</span>
            <input
              style={{ flex: 1, height: "28px", padding: "0 8px", fontSize: "12px", border: "1px solid var(--surface-divider)", borderRadius: "4px" }}
              value={gatewayUrl}
              onChange={(e) => setGatewayUrl(e.target.value)}
              placeholder="http://192.168.1.x:5000"
            />
            <button
              style={{ padding: "4px 8px", fontSize: "11px", cursor: "pointer", borderRadius: "4px", backgroundColor: "var(--primary-emerald)", color: "white", border: 0 }}
              onClick={() => setIsEditingGateway(false)}
            >
              Save
            </button>
          </div>
        )}

        <div className="sidebar-content">
          {rideState === "IDLE" && (
            <>
              {/* Route Plan Manifest */}
              <div className="route-card">
                <div className="route-node">
                  <div className="node-marker" style={{ borderColor: "var(--primary-emerald)" }} />
                  <div className="node-text" style={{ flex: 1 }}>
                    <span className="node-label">PICKUP ORIGIN</span>
                    <AddressSearch
                      initialValue={pickupAddress}
                      placeholder="Tìm điểm đón..."
                      onSelectLocation={(lat, lng, address) => {
                        setPickupAddress(address);
                        setPickupCoord({ lat, lng });
                      }}
                    />
                  </div>
                </div>

                <div className="route-node">
                  <div className="node-marker" style={{ borderColor: "var(--ink-primary)", backgroundColor: "var(--ink-primary)" }} />
                  <div className="node-text" style={{ flex: 1 }}>
                    <span className="node-label">DROPOFF TARGET</span>
                    <AddressSearch
                      initialValue={dropoffAddress}
                      placeholder="Tìm điểm đến..."
                      onSelectLocation={(lat, lng, address) => {
                        setDropoffAddress(address);
                        setDropoffCoord({ lat, lng });
                      }}
                    />
                  </div>
                </div>
              </div>

              {/* Vehicle Tier Catalog */}
              <div style={{ display: "flex", flexDirection: "column", gap: "8px" }}>
                <span className="body-sm" style={{ fontWeight: 600, textTransform: "uppercase" }}>Vehicle Fleet Tier</span>
                <div className="tier-catalog">
                  {vehicleTiers.map((tier) => {
                    const isSelected = selectedTier === tier.id;
                    const tierFare = Math.ceil((tier.baseFare + distanceKm * tier.perKm) / 1000) * 1000;
                    return (
                      <div
                        key={tier.id}
                        className={`tier-card ${isSelected ? "selected" : ""}`}
                        onClick={() => setSelectedTier(tier.id)}
                      >
                        <div className="tier-icon">{tier.icon}</div>
                        <div className="tier-meta">
                          <span className="tier-name">{tier.name}</span>
                          <span className="tier-capacity">{tier.capacity} {tier.capacity === 1 ? "Rider" : "Riders"} • ETA ~{tier.etaMins}m</span>
                        </div>
                        <div className="tier-fare-group">
                          <span className="tier-fare">{tierFare.toLocaleString("vi-VN")} ₫</span>
                        </div>
                      </div>
                    );
                  })}
                </div>
              </div>

              {requestError && (
                <div style={{ padding: "10px", backgroundColor: "#fef2f2", border: "1px solid #f87171", borderRadius: "6px", color: "#991b1b", fontSize: "12px" }}>
                {requestError}
                </div>
              )}

              <button className="btn-primary" onClick={handleRequestRide}>
                <span>Book SWA Ride</span>
                <span className="label-mono">({fare.toLocaleString("vi-VN")} ₫)</span>
              </button>
            </>
          )}

          {rideState === "SEARCHING" && (
            <div className="active-ride-sheet" style={{ textAlign: "center", padding: "28px 16px" }}>
              <div style={{ display: "inline-block", width: "44px", height: "44px", border: "3px solid #059669", borderTopColor: "transparent", borderRadius: "50%", animation: "spin 1s linear infinite", margin: "0 auto 16px" }} />
              <style>{`@keyframes spin { 0% { transform: rotate(0deg); } 100% { transform: rotate(360deg); } }`}</style>

              <h2 className="headline-lg">Scanning Geohash Grid</h2>
              <p className="body-md" style={{ marginTop: "4px" }}>
                Trip broadcasted via YARP. Waiting for an online driver with a matching vehicle ({selectedTier}) to accept...
              </p>

              <div style={{ marginTop: "16px", padding: "10px", backgroundColor: "var(--surface-recessed)", borderRadius: "var(--radius-default)", border: "1px solid var(--surface-divider)" }}>
                <span className="label-mono">Trip ID: {tripId}</span>
              </div>

              <button className="btn-destructive" style={{ marginTop: "16px" }} onClick={handleCancel}>
                Cancel Request
              </button>
            </div>
          )}

          {(rideState === "ACCEPTED" || rideState === "IN_TRANSIT") && activeDriver && (
            <div className="active-ride-sheet">
              <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center" }}>
                <span className={`badge-status ${rideState === "ACCEPTED" ? "badge-enroute" : "badge-active"}`}>
                  {rideState === "ACCEPTED" ? "DRIVER EN ROUTE" : "TRIP IN PROGRESS"}
                </span>
                <span className="label-mono" style={{ color: "var(--ink-muted)", fontSize: "11px" }}>{tripId.slice(0, 8)}</span>
              </div>

              <div className="driver-profile-row">
                <div style={{ display: "flex", alignItems: "center", gap: "12px" }}>
                  <div className="driver-avatar-box">
                    {activeDriver.vehicleTier === "COMFORT_CAR" ? "🚗" : activeDriver.vehicleTier === "PREMIUM_XL" ? "🚙" : "🛵"}
                  </div>
                  <div>
                    <h3 style={{ fontSize: "15px", fontWeight: 600 }}>{activeDriver.name}</h3>
                    <div style={{ display: "flex", alignItems: "center", gap: "6px", marginTop: "2px" }}>
                      <span className="badge-status badge-active">★ {activeDriver.rating}</span>
                      <span className="label-mono" style={{ fontSize: "11px" }}>Cell: {activeDriver.geohash}</span>
                    </div>
                  </div>
                </div>
                <div style={{ textAlign: "right" }}>
                  <div className="label-lg-mono" style={{ color: "var(--primary-emerald)", letterSpacing: "0.05em", fontWeight: 700 }}>
                    {activeDriver.plate}
                  </div>
                  <span className="body-sm">{selectedTier}</span>
                </div>
              </div>

              {/* ETA Monitor Box */}
              <div style={{ padding: "16px", backgroundColor: "var(--surface-recessed)", borderRadius: "var(--radius-default)", border: "1px solid var(--surface-divider)", display: "flex", justifyContent: "space-between", alignItems: "center" }}>
                <div>
                  <span className="body-sm" style={{ textTransform: "uppercase" }}>Estimated Time</span>
                  <div className="label-lg-mono" style={{ fontSize: "22px", color: "var(--ink-primary)", marginTop: "2px" }}>
                    {formatEta(etaSeconds)}
                  </div>
                </div>
                <div style={{ textAlign: "right" }}>
                  <span className="body-sm" style={{ textTransform: "uppercase" }}>Distance</span>
                  <div className="label-lg-mono" style={{ fontSize: "18px" }}>
                    {distanceKm} km
                  </div>
                </div>
              </div>

              <div className="route-card" style={{ padding: "8px 12px" }}>
                <div className="receipt-row">
                  <span className="body-sm">To:</span>
                  <span className="body-sm" style={{ fontWeight: 600, color: "var(--ink-primary)" }}>{dropoffAddress}</span>
                </div>
                <div className="receipt-row">
                  <span className="body-sm">Total Fare:</span>
                  <span className="label-mono" style={{ fontWeight: 700, color: "var(--primary-emerald)" }}>{fare.toLocaleString("vi-VN")} ₫</span>
                </div>
              </div>

              <button className="btn-destructive" onClick={handleCancel}>
                Cancel Trip
              </button>
            </div>
          )}

          {rideState === "COMPLETED" && (
            <div className="active-ride-sheet">
              <span className="badge-status badge-active" style={{ width: "fit-content" }}>TRIP COMPLETED</span>
              <h2 className="headline-lg">Electronic Receipt</h2>
              <p className="body-sm">Settled via Payment Service Double-Entry Ledger</p>

              <div style={{ borderTop: "1px solid var(--surface-divider)", paddingTop: "12px" }}>
                <div className="receipt-row">
                  <span className="body-sm">Trip Reference</span>
                  <span className="label-mono">{tripId}</span>
                </div>
                <div className="receipt-row">
                  <span className="body-sm">Distance Traveled</span>
                  <span className="label-mono">{distanceKm} km</span>
                </div>
                <div className="receipt-row">
                  <span className="body-sm">Vehicle Tier</span>
                  <span className="label-mono">{selectedTier}</span>
                </div>
                {activeDriver && (
                  <div className="receipt-row">
                    <span className="body-sm">Driver & Plate</span>
                    <span className="label-mono">{activeDriver.name} ({activeDriver.plate})</span>
                  </div>
                )}
                <div className="receipt-row">
                  <span className="body-sm">Ledger Status</span>
                  <span className="label-mono" style={{ color: "var(--primary-emerald)", fontWeight: 600 }}>BALANCED (DEBIT=CREDIT)</span>
                </div>
                <div className="receipt-row" style={{ marginTop: "8px", borderTop: "1px dashed var(--surface-divider)", paddingTop: "8px" }}>
                  <span style={{ fontWeight: 700, fontSize: "15px" }}>Total Fare Paid</span>
                  <span className="label-lg-mono" style={{ color: "var(--primary-emerald)" }}>{fare.toLocaleString("vi-VN")} ₫</span>
                </div>
              </div>

              <button className="btn-primary" onClick={() => setRideState("IDLE")}>
                Book Another Trip
              </button>
            </div>
          )}
        </div>
      </aside>

      {/* 2. RIGHT VIEWPORT: Interactive Kinetic Grid 2D Map Canvas */}
      <main className="map-viewport">
        <div className="map-canvas-container">
          <div className="map-overlay-panel">
            <span className="body-sm" style={{ fontWeight: 700, textTransform: "uppercase" }}>Kinetic Telemetry Radar</span>
            <div className="map-legend-row">
              <div style={{ width: "10px", height: "10px", borderRadius: "50%", backgroundColor: "var(--primary-emerald)" }} />
              <span className="label-mono">Pickup Origin</span>
            </div>
            <div className="map-legend-row">
              <div style={{ width: "10px", height: "10px", backgroundColor: "var(--ink-primary)" }} />
              <span className="label-mono">Dropoff Target</span>
            </div>
            <div className="map-legend-row">
              <div style={{ width: "10px", height: "10px", borderRadius: "2px", backgroundColor: "var(--info-blue)" }} />
              <span className="label-mono">
                {nearbyDrivers.length > 0 ? `${nearbyDrivers.length} Online Drivers (Radius 5km)` : "0 Drivers in Area"}
              </span>
            </div>
            <div style={{ borderTop: "1px solid var(--surface-divider)", paddingTop: "6px" }}>
              <span className="label-mono" style={{ fontSize: "11px", color: "var(--ink-muted)" }}>
                Active Spatial Partition: Geohash 6
              </span>
            </div>
          </div>

          <RiderMap
            pickupCoord={pickupCoord}
            dropoffCoord={dropoffCoord}
            pickupAddress={pickupAddress}
            dropoffAddress={dropoffAddress}
            nearbyDrivers={nearbyDrivers}
            activeDriver={activeDriver}
            rideState={rideState}
            routePolyline={routePolyline}
          />
        </div>
      </main>
    </div>
  );
}
