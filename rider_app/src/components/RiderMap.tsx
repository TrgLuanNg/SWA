import React, { useEffect, useRef } from "react";
import L from "leaflet";
import "leaflet/dist/leaflet.css";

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

interface RiderMapProps {
  pickupCoord: { lat: number; lng: number };
  dropoffCoord: { lat: number; lng: number };
  pickupAddress: string;
  dropoffAddress: string;
  nearbyDrivers: DriverCandidate[];
  activeDriver: DriverCandidate | null;
  rideState: "IDLE" | "SEARCHING" | "ACCEPTED" | "IN_TRANSIT" | "COMPLETED";
  routePolyline?: [number, number][];
}

export const RiderMap: React.FC<RiderMapProps> = ({
  pickupCoord,
  dropoffCoord,
  pickupAddress,
  dropoffAddress,
  nearbyDrivers,
  activeDriver,
  rideState,
  routePolyline,
}) => {
  const mapContainerRef = useRef<HTMLDivElement>(null);
  const mapInstanceRef = useRef<L.Map | null>(null);
  const pickupMarkerRef = useRef<L.Marker | null>(null);
  const dropoffMarkerRef = useRef<L.Marker | null>(null);
  const driverMarkersRef = useRef<Map<string, L.Marker>>(new Map());
  const routePolylineRef = useRef<L.Polyline | null>(null);

  // Initialize Map
  useEffect(() => {
    if (!mapContainerRef.current) return;

    const map = L.map(mapContainerRef.current, {
      center: [pickupCoord.lat, pickupCoord.lng],
      zoom: 14,
      zoomControl: true,
    });

    L.tileLayer("https://server.arcgisonline.com/ArcGIS/rest/services/World_Street_Map/MapServer/tile/{z}/{y}/{x}", {
      attribution:
        'Tiles &copy; Esri &mdash; Source: Esri, DeLorme, NAVTEQ',
      maxZoom: 20,
    }).addTo(map);

    mapInstanceRef.current = map;

    return () => {
      map.remove();
      mapInstanceRef.current = null;
    };
  }, []);

  // Update Pickup and Dropoff Markers & Polyline
  useEffect(() => {
    const map = mapInstanceRef.current;
    if (!map) return;

    // Pickup Marker
    const pickupIcon = L.divIcon({
      html: `
        <div class="leaflet-rider-waypoint pickup">
          <div class="waypoint-pin">📍</div>
          <span class="waypoint-label">ĐIỂM ĐÓN</span>
        </div>
      `,
      className: "custom-rider-pin",
      iconSize: [60, 40],
      iconAnchor: [30, 36],
    });

    if (!pickupMarkerRef.current) {
      pickupMarkerRef.current = L.marker([pickupCoord.lat, pickupCoord.lng], {
        icon: pickupIcon,
      })
        .addTo(map)
        .bindPopup(`<b>Điểm đón:</b> ${pickupAddress}`);
    } else {
      pickupMarkerRef.current.setLatLng([pickupCoord.lat, pickupCoord.lng]);
      pickupMarkerRef.current.setPopupContent(`<b>Điểm đón:</b> ${pickupAddress}`);
    }

    // Dropoff Marker
    const dropoffIcon = L.divIcon({
      html: `
        <div class="leaflet-rider-waypoint dropoff">
          <div class="waypoint-pin">🏁</div>
          <span class="waypoint-label">ĐIỂM TRẢ</span>
        </div>
      `,
      className: "custom-rider-pin",
      iconSize: [60, 40],
      iconAnchor: [30, 36],
    });

    if (!dropoffMarkerRef.current) {
      dropoffMarkerRef.current = L.marker([dropoffCoord.lat, dropoffCoord.lng], {
        icon: dropoffIcon,
      })
        .addTo(map)
        .bindPopup(`<b>Điểm trả:</b> ${dropoffAddress}`);
    } else {
      dropoffMarkerRef.current.setLatLng([dropoffCoord.lat, dropoffCoord.lng]);
      dropoffMarkerRef.current.setPopupContent(`<b>Điểm trả:</b> ${dropoffAddress}`);
    }

    // Polyline connecting Pickup -> Dropoff (or Driver -> Pickup -> Dropoff)
    if (routePolylineRef.current) {
      map.removeLayer(routePolylineRef.current);
      routePolylineRef.current = null;
    }

    const routeCoords: [number, number][] =
      routePolyline && routePolyline.length > 0
        ? (activeDriver
            ? [[activeDriver.lat, activeDriver.lng], ...routePolyline]
            : routePolyline)
        : (activeDriver
            ? [
                [activeDriver.lat, activeDriver.lng],
                [pickupCoord.lat, pickupCoord.lng],
                [dropoffCoord.lat, dropoffCoord.lng],
              ]
            : [
                [pickupCoord.lat, pickupCoord.lng],
                [dropoffCoord.lat, dropoffCoord.lng],
              ]);

    routePolylineRef.current = L.polyline(routeCoords, {
      color: rideState === "IDLE" ? "#0284c7" : "#10b981",
      weight: 5,
      opacity: 0.85,
      dashArray: rideState === "SEARCHING" ? "6, 8" : undefined,
    }).addTo(map);

    // Fit bounds to show route
    const allPoints = routeCoords;
    if (allPoints.length > 0) {
      const bounds = L.latLngBounds(allPoints);
      map.fitBounds(bounds, { padding: [50, 50], maxZoom: 16 });
    }
  }, [pickupCoord, dropoffCoord, pickupAddress, dropoffAddress, activeDriver, rideState, routePolyline]);

  // Update Dynamic Nearby Drivers Markers
  useEffect(() => {
    const map = mapInstanceRef.current;
    if (!map) return;

    const currentMarkers = driverMarkersRef.current;
    const activeDriverIds = new Set(nearbyDrivers.map((d) => d.id));

    // Remove markers that are no longer active
    currentMarkers.forEach((marker, id) => {
      if (!activeDriverIds.has(id)) {
        map.removeLayer(marker);
        currentMarkers.delete(id);
      }
    });

    // Add or update markers
    nearbyDrivers.forEach((driver) => {
      const isAssigned = activeDriver?.id === driver.id;
      const tierIcon = driver.vehicleTier === "STANDARD_BIKE" ? "🛵" : "🚗";

      const driverHtml = `
        <div class="leaflet-nearby-driver ${isAssigned ? "assigned" : ""}">
          <div class="driver-pin-body">
            <span class="driver-icon">${tierIcon}</span>
          </div>
          <span class="driver-plate-tag">${driver.plate}</span>
        </div>
      `;

      const customIcon = L.divIcon({
        html: driverHtml,
        className: "custom-nearby-driver-icon",
        iconSize: [50, 36],
        iconAnchor: [25, 18],
      });

      if (currentMarkers.has(driver.id)) {
        const marker = currentMarkers.get(driver.id)!;
        marker.setLatLng([driver.lat, driver.lng]);
        marker.setIcon(customIcon);
        marker.setTooltipContent(
          `<strong>${driver.name}</strong><br/>${driver.plate} • ⭐ ${driver.rating}`
        );
      } else {
        const marker = L.marker([driver.lat, driver.lng], { icon: customIcon })
          .addTo(map)
          .bindTooltip(
            `<strong>${driver.name}</strong><br/>${driver.plate} • ⭐ ${driver.rating}`,
            { direction: "top", offset: [0, -14] }
          );
        currentMarkers.set(driver.id, marker);
      }
    });
  }, [nearbyDrivers, activeDriver]);

  return <div ref={mapContainerRef} className="leaflet-map-canvas" />;
};
