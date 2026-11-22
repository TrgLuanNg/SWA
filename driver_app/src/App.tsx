import { useState, useEffect } from "react";
import "./App.css";
import { DriverMap } from "./components/DriverMap";
import { AddressSearch } from "./components/AddressSearch";

interface DriverProfile {
  driverId: string;
  driverName: string;
  licensePlate: string;
  vehicleTier: "STANDARD_BIKE" | "COMFORT_CAR" | "PREMIUM_XL";
  lat: number;
  lng: number;
}

interface RideOffer {
  tripId: string;
  riderName: string;
  pickupAddress: string;
  dropoffAddress: string;
  distanceKm: number;
  grossFare: number;
  netEarnings: number;
  pickupLat: number;
  pickupLng: number;
  dropoffLat: number;
  dropoffLng: number;
}

const PRESET_SPAWNS = [
  { label: "Ben Thanh Market (D1)", lat: 10.7725, lng: 106.6980 },
  { label: "Landmark 81 (Binh Thanh)", lat: 10.7950, lng: 106.7218 },
  { label: "Tan Son Nhat Airport", lat: 10.8184, lng: 106.6588 },
  { label: "Saigon University (D5)", lat: 10.7599, lng: 106.6822 },
  { label: "Thu Thiem Urban Area (D2)", lat: 10.7750, lng: 106.7180 },
];

export default function App() {
  // Load persistent Driver Profile or create unique initial profile
  const [profile, setProfile] = useState<DriverProfile>(() => {
    const saved = localStorage.getItem("swa_driver_profile");
    if (saved) {
      try { return JSON.parse(saved); } catch {}
    }
    const randId = "DRV-" + Math.floor(1000 + Math.random() * 9000);
    return {
      driverId: randId,
      driverName: "Nguyen Van A",
      licensePlate: "59P1-" + Math.floor(100 + Math.random() * 900) + "." + Math.floor(10 + Math.random() * 90),
      vehicleTier: "STANDARD_BIKE",
      lat: 10.7745,
      lng: 106.6995
    };
  });

  const [isEditingProfile, setIsEditingProfile] = useState<boolean>(false);
  const [profileDraft, setProfileDraft] = useState<DriverProfile>(profile);

  const [isOnline, setIsOnline] = useState<boolean>(true);
  const [dutyState, setDutyState] = useState<"IDLE" | "OFFER_RECEIVED" | "TO_PICKUP" | "IN_TRANSIT" | "COMPLETED">("IDLE");

  // Dynamic Gateway URL (automatically adapts to local IP or hostname)
  const defaultGateway = typeof window !== "undefined" && window.location.hostname
    ? `http://${window.location.hostname}:5000`
    : "http://localhost:5000";
  const [gatewayUrl, setGatewayUrl] = useState<string>(defaultGateway);
  const [isGatewayOnline, setIsGatewayOnline] = useState<boolean>(false);
  const [isEditingGateway, setIsEditingGateway] = useState<boolean>(false);

  // Telemetry state (streamed to Matching Service / Kafka)
  const [telemetry, setTelemetry] = useState({
    lat: profile.lat,
    lng: profile.lng,
    speedKmH: 28,
    bearingDeg: 45,
    geohash: "w4r0gu",
    gpsStatus: "LOCK (9 Sats)"
  });

  // Financial Wallet & Ledger state (queried from Payment Service)
  const [walletBalance, setWalletBalance] = useState<number>(0);
  const [completedTripsToday, setCompletedTripsToday] = useState<number>(0);

  // Active or incoming offer
  const [offer, setOffer] = useState<RideOffer | null>(null);
  const [countdown, setCountdown] = useState<number>(15);
  const [routePolyline, setRoutePolyline] = useState<[number, number][]>([]);

  // Fetch real CCH road route for navigation when offer is active
  useEffect(() => {
    let isCancelled = false;

    if (!offer) {
      setRoutePolyline([]);
      return;
    }

    const fetchNavigationRoute = async () => {
        let fromLat = profile.lat;
        let fromLng = profile.lng;
        let toLat = offer.pickupLat;
        let toLng = offer.pickupLng;

        if (dutyState === "IN_TRANSIT") {
          fromLat = offer.pickupLat;
          fromLng = offer.pickupLng;
          toLat = offer.dropoffLat;
          toLng = offer.dropoffLng;
        }

      try {
        const osrmUrl =
          `https://router.project-osrm.org/route/v1/driving/` +
          `${fromLng},${fromLat};${toLng},${toLat}` +
          `?overview=full&geometries=geojson`;
        const osrmRes = await fetch(osrmUrl);
        if (osrmRes.ok) {
          const osrmData = await osrmRes.json();
          const coordinates = osrmData?.routes?.[0]?.geometry?.coordinates;
          if (!isCancelled && osrmData.code === "Ok" && Array.isArray(coordinates) && coordinates.length > 1) {
            setRoutePolyline(coordinates.map((point: [number, number]) => [point[1], point[0]]));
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
            from_lat: fromLat,
            from_lng: fromLng,
            to_lat: toLat,
            to_lng: toLng,
          }),
        });

        if (res.ok) {
          const data = await res.json();
          if (!isCancelled && data.success && Array.isArray(data.polyline)) {
            setRoutePolyline(data.polyline);
            return;
          }
        }
      } catch {
        // Fallback straight line
      }

      if (!isCancelled && offer) {
        if (dutyState === "IN_TRANSIT") {
          setRoutePolyline([
            [offer.pickupLat, offer.pickupLng],
            [offer.dropoffLat, offer.dropoffLng],
          ]);
        } else {
          setRoutePolyline([
            [profile.lat, profile.lng],
            [offer.pickupLat, offer.pickupLng],
          ]);
        }
      }
    };

    fetchNavigationRoute();

    return () => {
      isCancelled = true;
    };
  }, [offer, dutyState, profile.lat, profile.lng, gatewayUrl]);

  // Save profile changes
  const handleSaveProfile = () => {
    setProfile(profileDraft);
    localStorage.setItem("swa_driver_profile", JSON.stringify(profileDraft));
    setTelemetry(prev => ({ ...prev, lat: profileDraft.lat, lng: profileDraft.lng }));
    setIsEditingProfile(false);
  };

  // Instant relocation via Nominatim search or Map Click (stored to RAM + ScyllaDB)
  const handleRelocateLocation = (newLat: number, newLng: number, _address?: string) => {
    const updated = { ...profile, lat: newLat, lng: newLng };
    setProfile(updated);
    setProfileDraft(updated);
    localStorage.setItem("swa_driver_profile", JSON.stringify(updated));
    setTelemetry(prev => ({ ...prev, lat: newLat, lng: newLng }));

    fetch(`${gatewayUrl}/api/matching/drivers/location`, {
      method: "POST",
      headers: {
        "Content-Type": "application/json",
        "Authorization": `Bearer driver-${profile.driverId}`
      },
      body: JSON.stringify({
        driver_id: profile.driverId,
        driver_name: profile.driverName,
        license_plate: profile.licensePlate,
        lat: newLat,
        lng: newLng,
        speed: telemetry.speedKmH,
        bearing: telemetry.bearingDeg,
        vehicle_tier: profile.vehicleTier,
        is_available: dutyState === "IDLE"
      })
    }).catch(() => {});
  };

  // Fetch real driver balance from Payment Service
  const fetchBalance = async () => {
    try {
      const res = await fetch(`${gatewayUrl}/api/payments/drivers/${profile.driverId}/balance`);
      if (res.ok) {
        const data = await res.json();
        setWalletBalance(data.balance || 0);
      }
    } catch {
      // Offline fallback
    }
  };

  // Check Gateway Health and fetch Ledger balance
  useEffect(() => {
    const checkGateway = async () => {
      try {
        const res = await fetch(`${gatewayUrl}/health`);
        const online = res.ok;
        setIsGatewayOnline(online);
        if (online) {
          fetchBalance();
        }
      } catch {
        setIsGatewayOnline(false);
      }
    };
    checkGateway();
    const interval = setInterval(checkGateway, 4000);
    return () => clearInterval(interval);
  }, [gatewayUrl, profile.driverId]);

  // GPS Telemetry heartbeat every 3 seconds when ONLINE
  useEffect(() => {
    if (!isOnline) return;

    const interval = setInterval(() => {
      setTelemetry(prev => {
        const deltaLat = (Math.random() - 0.5) * 0.0004;
        const deltaLng = (Math.random() - 0.5) * 0.0004;
        const newLat = Math.round((prev.lat + deltaLat) * 10000) / 10000;
        const newLng = Math.round((prev.lng + deltaLng) * 10000) / 10000;
        const newSpeed = Math.floor(20 + Math.random() * 15);

        fetch(`${gatewayUrl}/api/matching/drivers/location`, {
          method: "POST",
          headers: {
            "Content-Type": "application/json",
            "Authorization": `Bearer driver-${profile.driverId}`
          },
          body: JSON.stringify({
            driver_id: profile.driverId,
            driver_name: profile.driverName,
            license_plate: profile.licensePlate,
            lat: newLat,
            lng: newLng,
            speed: newSpeed,
            bearing: prev.bearingDeg,
            vehicle_tier: profile.vehicleTier,
            is_available: dutyState === "IDLE"
          })
        }).catch(() => {
          // Offline fallback
        });

        return {
          ...prev,
          lat: newLat,
          lng: newLng,
          speedKmH: newSpeed
        };
      });
    }, 3000);

    return () => clearInterval(interval);
  }, [isOnline, dutyState, gatewayUrl, profile]);

  // Set availability to false when driver tab/window closes
  useEffect(() => {
    const handleUnload = () => {
      if (isOnline) {
        navigator.sendBeacon(
          `${gatewayUrl}/api/matching/drivers/availability`,
          new Blob([JSON.stringify({ driver_id: profile.driverId, is_available: false })], { type: "application/json" })
        );
      }
    };
    window.addEventListener("beforeunload", handleUnload);
    return () => window.removeEventListener("beforeunload", handleUnload);
  }, [gatewayUrl, profile.driverId, isOnline]);

  // Poll for real incoming trip requests matching this driver's vehicle tier
  useEffect(() => {
    let pollTimer: any;
    if (isOnline && dutyState === "IDLE" && !offer && isGatewayOnline) {
      pollTimer = setInterval(async () => {
        try {
          const res = await fetch(`${gatewayUrl}/api/trips/active`);
          if (res.ok) {
            const trips = await res.json();
            const waitingTrip = trips.find((t: any) =>
              t.status === "SEARCHING" &&
              !t.driverId &&
              (!t.vehicleTier || t.vehicleTier.toUpperCase() === profile.vehicleTier.toUpperCase())
            );
            if (waitingTrip) {
              const gross = waitingTrip.estimatedFare || 25000;
              const net = Math.round(gross * 0.8);
              setOffer({
                tripId: waitingTrip.id,
                riderName: "Rider " + waitingTrip.riderId.slice(0, 8),
                pickupAddress: waitingTrip.pickupAddress,
                dropoffAddress: waitingTrip.dropoffAddress,
                distanceKm: waitingTrip.distanceKm,
                grossFare: gross,
                netEarnings: net,
                pickupLat: waitingTrip.pickupLat,
                pickupLng: waitingTrip.pickupLng,
                dropoffLat: waitingTrip.dropoffLat,
                dropoffLng: waitingTrip.dropoffLng
              });
              setCountdown(15);
              setDutyState("OFFER_RECEIVED");
            }
          }
        } catch {
          // Keep polling
        }
      }, 2000);
    }
    return () => clearInterval(pollTimer);
  }, [isOnline, dutyState, offer, gatewayUrl, profile.vehicleTier, isGatewayOnline]);

  // Offer countdown timer
  useEffect(() => {
    let interval: any;
    if (dutyState === "OFFER_RECEIVED") {
      interval = setInterval(() => {
        setCountdown(prev => {
          if (prev <= 1) {
            setDutyState("IDLE");
            setOffer(null);
            return 15;
          }
          return prev - 1;
        });
      }, 1000);
    }
    return () => clearInterval(interval);
  }, [dutyState]);

  const handleAcceptOffer = async () => {
    if (!offer) return;

    try {
      await fetch(`${gatewayUrl}/api/trips/${offer.tripId}/accept`, {
        method: "POST",
        headers: {
          "Content-Type": "application/json",
          "Authorization": `Bearer driver-${profile.driverId}`
        },
        body: JSON.stringify({ driverId: profile.driverId })
      });
    } catch {
      // Backend error fallback
    }

    setDutyState("TO_PICKUP");
  };

  const handleDeclineOffer = () => {
    setDutyState("IDLE");
    setOffer(null);
  };

  const handleConfirmPickup = async () => {
    if (offer) {
      try {
        await fetch(`${gatewayUrl}/api/trips/${offer.tripId}/status`, {
          method: "POST",
          headers: {
            "Content-Type": "application/json",
            "Authorization": `Bearer driver-${profile.driverId}`
          },
          body: JSON.stringify({
            targetStatus: "IN_TRANSIT",
            actorId: profile.driverId,
            reason: "Passenger picked up, navigating to dropoff"
          })
        });
      } catch {}
    }
    setDutyState("IN_TRANSIT");
  };

  const handleCompleteTrip = async () => {
    if (!offer) return;

    try {
      await fetch(`${gatewayUrl}/api/trips/${offer.tripId}/status`, {
        method: "POST",
        headers: {
          "Content-Type": "application/json",
          "Authorization": `Bearer driver-${profile.driverId}`
        },
        body: JSON.stringify({
          targetStatus: "COMPLETED",
          actorId: profile.driverId,
          reason: "Passenger arrived safely at destination"
        })
      });
    } catch {
      // Backend error fallback
    }

    setCompletedTripsToday(prev => prev + 1);
    setDutyState("COMPLETED");

    // Refresh balance from payment service after settlement
    setTimeout(fetchBalance, 1200);
  };

  const tierBadgeIcon = profile.vehicleTier === "STANDARD_BIKE" ? "🛵" : profile.vehicleTier === "COMFORT_CAR" ? "🚗" : "🚙";

  return (
    <div className="app-shell">
      {/* 1. LEFT SIDEBAR: Tactical Dispatch & Duty Manifest */}
      <aside className="sidebar">
        <header className="app-header">
          <div className="logo-tag">
            <span className="badge-platform">SWA DRIVER OS</span>
          </div>
          <div className="driver-statuses">
            <span
              className="badge-status"
              style={{ cursor: "pointer", backgroundColor: "var(--surface-recessed)", border: "1px solid var(--surface-divider)" }}
              onClick={() => { setProfileDraft(profile); setIsEditingProfile(!isEditingProfile); }}
              title="Click to configure Driver Profile"
            >
              👤 {profile.driverId}
            </span>
            <span
              className={`badge-status ${isGatewayOnline ? "badge-online" : "badge-offline"}`}
              style={{ cursor: "pointer" }}
              onClick={() => setIsEditingGateway(!isEditingGateway)}
              title="Click to configure Gateway IP"
            >
              {isGatewayOnline ? "● LIVE" : "○ OFFLINE"}
            </span>
            <span className={`badge-status ${isOnline ? "badge-online" : "badge-offline"}`}>
              {isOnline ? "ON DUTY" : "OFF DUTY"}
            </span>
          </div>
        </header>

        {/* Driver Profile Configuration Bar */}
        {isEditingProfile && (
          <div style={{ padding: "12px 16px", backgroundColor: "var(--surface-recessed)", borderBottom: "1px solid var(--surface-divider)", display: "flex", flexDirection: "column", gap: "8px" }}>
            <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center" }}>
              <span className="body-sm" style={{ fontWeight: 700 }}>Driver Identity & Vehicle</span>
              <span className="body-sm" style={{ cursor: "pointer", color: "var(--ink-muted)" }} onClick={() => setIsEditingProfile(false)}>✕</span>
            </div>

            <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: "8px" }}>
              <div>
                <label className="body-sm" style={{ fontSize: "11px", color: "var(--ink-muted)" }}>Driver ID</label>
                <input
                  style={{ width: "100%", height: "28px", padding: "0 6px", fontSize: "12px", border: "1px solid var(--surface-divider)", borderRadius: "4px" }}
                  value={profileDraft.driverId}
                  onChange={e => setProfileDraft({ ...profileDraft, driverId: e.target.value })}
                />
              </div>
              <div>
                <label className="body-sm" style={{ fontSize: "11px", color: "var(--ink-muted)" }}>License Plate</label>
                <input
                  style={{ width: "100%", height: "28px", padding: "0 6px", fontSize: "12px", border: "1px solid var(--surface-divider)", borderRadius: "4px" }}
                  value={profileDraft.licensePlate}
                  onChange={e => setProfileDraft({ ...profileDraft, licensePlate: e.target.value })}
                />
              </div>
            </div>

            <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: "8px" }}>
              <div>
                <label className="body-sm" style={{ fontSize: "11px", color: "var(--ink-muted)" }}>Driver Name</label>
                <input
                  style={{ width: "100%", height: "28px", padding: "0 6px", fontSize: "12px", border: "1px solid var(--surface-divider)", borderRadius: "4px" }}
                  value={profileDraft.driverName}
                  onChange={e => setProfileDraft({ ...profileDraft, driverName: e.target.value })}
                />
              </div>
              <div>
                <label className="body-sm" style={{ fontSize: "11px", color: "var(--ink-muted)" }}>Vehicle Tier</label>
                <select
                  style={{ width: "100%", height: "28px", padding: "0 4px", fontSize: "12px", border: "1px solid var(--surface-divider)", borderRadius: "4px", backgroundColor: "white" }}
                  value={profileDraft.vehicleTier}
                  onChange={e => setProfileDraft({ ...profileDraft, vehicleTier: e.target.value as any })}
                >
                  <option value="STANDARD_BIKE">🛵 SWA Moto (1 Rider)</option>
                  <option value="COMFORT_CAR">🚗 SWA Car 4-Seat</option>
                  <option value="PREMIUM_XL">🚙 SWA Premium 7-Seat</option>
                </select>
              </div>
            </div>

            <div>
              <label className="body-sm" style={{ fontSize: "11px", color: "var(--ink-muted)" }}>Initial Location Preset</label>
              <select
                style={{ width: "100%", height: "28px", padding: "0 4px", fontSize: "12px", border: "1px solid var(--surface-divider)", borderRadius: "4px", backgroundColor: "white" }}
                onChange={e => {
                  const preset = PRESET_SPAWNS.find(p => p.label === e.target.value);
                  if (preset) {
                    setProfileDraft({ ...profileDraft, lat: preset.lat, lng: preset.lng });
                  }
                }}
              >
                <option value="">Select location...</option>
                {PRESET_SPAWNS.map(p => (
                  <option key={p.label} value={p.label}>{p.label}</option>
                ))}
              </select>
            </div>

            <button
              className="btn-primary"
              style={{ height: "30px", fontSize: "12px", marginTop: "4px" }}
              onClick={handleSaveProfile}
            >
              Save Profile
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
          {/* OpenStreetMap address search */}
          <div className="location-card">
            <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center" }}>
              <span className="body-sm" style={{ fontWeight: 600, textTransform: "uppercase" }}>
                Vị trí & Tìm kiếm địa chỉ (OSM)
              </span>
              <span className="label-mono" style={{ fontSize: "11px", color: "var(--primary-emerald)" }}>
                Click map to relocate
              </span>
            </div>
            <AddressSearch
              placeholder="Nhập địa chỉ (e.g. Chợ Bến Thành, Landmark 81...)"
              onSelectLocation={(newLat, newLng, address) => handleRelocateLocation(newLat, newLng, address)}
            />
            <div style={{ display: "flex", flexWrap: "wrap", gap: "6px" }}>
              {PRESET_SPAWNS.map(preset => (
                <button
                  key={preset.label}
                  type="button"
                  style={{
                    fontSize: "11px",
                    padding: "3px 8px",
                    borderRadius: "4px",
                    border: "1px solid var(--surface-divider)",
                    backgroundColor: "var(--surface-recessed)",
                    cursor: "pointer"
                  }}
                  onClick={() => handleRelocateLocation(preset.lat, preset.lng, preset.label)}
                >
                  📍 {preset.label.split("(")[0].trim()}
                </button>
              ))}
            </div>
          </div>

          {/* Duty Mode Toggle */}
          <div className="duty-switch-row">
            <div>
              <h2 className="headline-lg" style={{ fontSize: "16px" }}>Shift Status</h2>
              <span className="body-sm">{isOnline ? "Broadcasting live GPS to Kafka stream" : "Driver offline"}</span>
            </div>
            <button
              className={isOnline ? "btn-secondary" : "btn-primary"}
              onClick={async () => {
                const nextOnline = !isOnline;
                setIsOnline(nextOnline);
                if (!nextOnline) {
                  setDutyState("IDLE");
                  setOffer(null);
                }
                try {
                  await fetch(`${gatewayUrl}/api/matching/drivers/availability`, {
                    method: "POST",
                    headers: { "Content-Type": "application/json" },
                    body: JSON.stringify({
                      driver_id: profile.driverId,
                      is_available: nextOnline
                    })
                  });
                } catch {}
              }}
            >
              {isOnline ? "Go Offline" : "Go Online"}
            </button>
          </div>

          {/* Telemetry Monitor (JetBrains Mono Numerical Dominance) */}
          <div style={{ display: "flex", flexDirection: "column", gap: "6px" }}>
            <span className="body-sm" style={{ fontWeight: 600, textTransform: "uppercase" }}>Live Telemetry Monitor</span>
            <div className="telemetry-grid">
              <div className="telemetry-card">
                <span className="body-sm">GPS SPEED</span>
                <span className="label-lg-mono" style={{ color: "var(--primary-emerald)" }}>{telemetry.speedKmH} km/h</span>
              </div>
              <div className="telemetry-card">
                <span className="body-sm">SPATIAL CELL</span>
                <span className="label-lg-mono">{telemetry.geohash}</span>
              </div>
              <div className="telemetry-card">
                <span className="body-sm">LATITUDE</span>
                <span className="label-mono">{telemetry.lat.toFixed(4)}</span>
              </div>
              <div className="telemetry-card">
                <span className="body-sm">LONGITUDE</span>
                <span className="label-mono">{telemetry.lng.toFixed(4)}</span>
              </div>
            </div>
          </div>

          {/* Offer Received / Incoming Dispatch Card */}
          {dutyState === "OFFER_RECEIVED" && offer && (
            <div className="dispatch-offer-card">
              <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center" }}>
                <span className="badge-status badge-dispatch">INCOMING DISPATCH OFFER</span>
                <span className="label-lg-mono" style={{ color: "var(--critical-red)" }}>{countdown}s</span>
              </div>

              <div className="countdown-bar">
                <div className="countdown-fill" style={{ width: `${(countdown / 15) * 100}%` }} />
              </div>

              <div style={{ display: "flex", justifyContent: "space-between", alignItems: "baseline" }}>
                <div>
                  <span className="body-sm">Net Driver Payout</span>
                  <div className="label-lg-mono" style={{ fontSize: "24px", color: "var(--primary-emerald)", marginTop: "2px" }}>
                    +{offer.netEarnings.toLocaleString("vi-VN")} ₫
                  </div>
                </div>
                <div style={{ textAlign: "right" }}>
                  <span className="body-sm">Gross Fare: {offer.grossFare.toLocaleString("vi-VN")} ₫</span>
                  <div className="label-mono" style={{ color: "var(--ink-muted)", fontSize: "11px" }}>Fee: 20% (Double-entry)</div>
                </div>
              </div>

              <div style={{ backgroundColor: "var(--surface-recessed)", padding: "10px", borderRadius: "var(--radius-default)", border: "1px solid var(--surface-divider)" }}>
                <div className="receipt-row">
                  <span className="body-sm">Pickup:</span>
                  <span className="body-sm" style={{ fontWeight: 600 }}>{offer.pickupAddress}</span>
                </div>
                <div className="receipt-row">
                  <span className="body-sm">Dropoff:</span>
                  <span className="body-sm" style={{ fontWeight: 600 }}>{offer.dropoffAddress}</span>
                </div>
                <div className="receipt-row">
                  <span className="body-sm">Trip Distance:</span>
                  <span className="label-mono">{offer.distanceKm} km</span>
                </div>
              </div>

              <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: "8px" }}>
                <button className="btn-primary" onClick={handleAcceptOffer}>
                  Accept ({countdown}s)
                </button>
                <button className="btn-destructive" onClick={handleDeclineOffer}>
                  Decline
                </button>
              </div>
            </div>
          )}

          {/* Navigating to Pickup */}
          {dutyState === "TO_PICKUP" && offer && (
            <div className="telemetry-card" style={{ gap: "12px", border: "1.5px solid var(--info-blue)" }}>
              <span className="badge-status badge-dispatch">STAGE 1: NAVIGATING TO PICKUP</span>
              <div>
                <h3 style={{ fontSize: "15px", fontWeight: 600 }}>Pickup Passenger: {offer.riderName}</h3>
                <p className="body-sm" style={{ marginTop: "4px" }}>{offer.pickupAddress}</p>
              </div>
              <button className="btn-primary" onClick={handleConfirmPickup}>
                Confirm Passenger Picked Up
              </button>
            </div>
          )}

          {/* In Transit */}
          {dutyState === "IN_TRANSIT" && offer && (
            <div className="telemetry-card" style={{ gap: "12px", border: "1.5px solid var(--primary-emerald)" }}>
              <span className="badge-status badge-online">STAGE 2: IN TRANSIT TO DESTINATION</span>
              <div>
                <h3 style={{ fontSize: "15px", fontWeight: 600 }}>Dropoff Target</h3>
                <p className="body-sm" style={{ marginTop: "4px" }}>{offer.dropoffAddress}</p>
                <div className="label-mono" style={{ marginTop: "6px", color: "var(--ink-muted)" }}>
                  Telemetry active • Live ETA: ~8 mins
                </div>
              </div>
              <button className="btn-primary" onClick={handleCompleteTrip}>
                Complete Dropoff & Settle
              </button>
            </div>
          )}

          {/* Completed State */}
          {dutyState === "COMPLETED" && offer && (
            <div className="telemetry-card" style={{ gap: "12px", backgroundColor: "var(--surface-tint-emerald)" }}>
              <span className="badge-status badge-online">TRIP COMPLETED & SETTLED</span>
              <p className="body-md">
                Trip {offer.tripId.slice(0, 8)} successfully posted to Double-Entry General Ledger!
              </p>
              <div className="label-lg-mono" style={{ color: "var(--primary-emerald)", fontSize: "20px" }}>
                +{offer.netEarnings.toLocaleString("vi-VN")} ₫
              </div>
              <button className="btn-secondary" onClick={() => { setDutyState("IDLE"); setOffer(null); }}>
                Return to Duty Radar
              </button>
            </div>
          )}

          {/* Driver Wallet & Balance Summary */}
          <div className="ledger-card" style={{ marginTop: "auto" }}>
            <span className="body-sm" style={{ fontWeight: 600, textTransform: "uppercase" }}>Driver Financial Ledger</span>
            <div className="receipt-row" style={{ marginTop: "6px" }}>
              <span className="body-sm">Payable Balance:</span>
              <span className="label-lg-mono" style={{ color: "var(--primary-emerald)" }}>{walletBalance.toLocaleString("vi-VN")} ₫</span>
            </div>
            <div className="receipt-row">
              <span className="body-sm">Completed Trips:</span>
              <span className="label-mono">{completedTripsToday} trips</span>
            </div>
            <div className="receipt-row">
              <span className="body-sm">Vehicle Tier:</span>
              <span className="label-mono">{tierBadgeIcon} {profile.vehicleTier}</span>
            </div>
            <div className="receipt-row">
              <span className="body-sm">License Plate:</span>
              <span className="label-mono" style={{ fontWeight: 700 }}>{profile.licensePlate}</span>
            </div>
          </div>
        </div>
      </aside>

      {/* 2. RIGHT VIEWPORT: Tactical Driver Navigation Radar */}
      <main className="map-viewport">
        <div className="map-canvas-container">
          <div className="map-overlay-panel">
            <span className="body-sm" style={{ fontWeight: 700, textTransform: "uppercase" }}>Driver Navigation Matrix</span>
            <div className="receipt-row">
              <span className="label-mono">Driver: {profile.driverName} ({profile.driverId})</span>
            </div>
            <div className="receipt-row">
              <span className="label-mono">Plate: {profile.licensePlate}</span>
            </div>
            <div className="receipt-row">
              <span className="label-mono">Vehicle: {tierBadgeIcon} {profile.vehicleTier}</span>
            </div>
            <div className="receipt-row">
              <span className="label-mono">Gateway: {gatewayUrl}</span>
            </div>
            <div className="receipt-row">
              <span className="label-mono">Kafka Channel: driver.telemetry.gps</span>
            </div>
            <div className="receipt-row">
              <span className="label-mono">Scylla Partition: {telemetry.geohash}</span>
            </div>
          </div>

          <DriverMap
            lat={profile.lat}
            lng={profile.lng}
            bearing={telemetry.bearingDeg}
            driverId={profile.driverId}
            driverName={profile.driverName}
            licensePlate={profile.licensePlate}
            vehicleTier={profile.vehicleTier}
            dutyState={dutyState}
            offer={offer}
            routePolyline={routePolyline}
            onRelocate={(clickLat, clickLng, address) => handleRelocateLocation(clickLat, clickLng, address)}
          />
        </div>
      </main>
    </div>
  );
}
