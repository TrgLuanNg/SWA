import React, { useEffect, useRef } from "react";
import L from "leaflet";
import "leaflet/dist/leaflet.css";

interface RideOffer {
  tripId: string;
  riderName: string;
  pickupAddress: string;
  dropoffAddress: string;
  pickupLat: number;
  pickupLng: number;
  dropoffLat: number;
  dropoffLng: number;
}

interface DriverMapProps {
  lat: number;
  lng: number;
  bearing: number;
  driverId: string;
  driverName: string;
  licensePlate: string;
  vehicleTier: string;
  dutyState: string;
  offer: RideOffer | null;
  routePolyline?: [number, number][];
  onRelocate: (lat: number, lng: number, address?: string) => void;
}

export const DriverMap: React.FC<DriverMapProps> = ({
  lat,
  lng,
  bearing,
  driverId,
  driverName,
  licensePlate,
  vehicleTier,
  dutyState,
  offer,
  routePolyline,
  onRelocate,
}) => {
  const mapContainerRef = useRef<HTMLDivElement>(null);
  const mapInstanceRef = useRef<L.Map | null>(null);
  const driverMarkerRef = useRef<L.Marker | null>(null);
  const pickupMarkerRef = useRef<L.Marker | null>(null);
  const dropoffMarkerRef = useRef<L.Marker | null>(null);
  const routePolylineRef = useRef<L.Polyline | null>(null);

  // Initialize Leaflet Map
  useEffect(() => {
    if (!mapContainerRef.current) return;

    const map = L.map(mapContainerRef.current, {
      center: [lat, lng],
      zoom: 15,
      zoomControl: true,
    });

    L.tileLayer("https://server.arcgisonline.com/ArcGIS/rest/services/World_Street_Map/MapServer/tile/{z}/{y}/{x}", {
      attribution:
        'Tiles &copy; Esri &mdash; Source: Esri, DeLorme, NAVTEQ',
      maxZoom: 20,
    }).addTo(map);

    // Click handler to manually relocate driver pin
    map.on("click", async (e: L.LeafletMouseEvent) => {
      const clickLat = Math.round(e.latlng.lat * 100000) / 100000;
      const clickLng = Math.round(e.latlng.lng * 100000) / 100000;

      // Reverse geocode via Nominatim
      let reverseAddress = "";
      try {
        const res = await fetch(
          `https://nominatim.openstreetmap.org/reverse?format=json&lat=${clickLat}&lon=${clickLng}&addressdetails=1`,
          { headers: { "Accept-Language": "vi,en" } }
        );
        if (res.ok) {
          const data = await res.json();
          reverseAddress = data.display_name || "";
        }
      } catch (err) {
        console.warn("Reverse geocode failed:", err);
      }

      onRelocate(clickLat, clickLng, reverseAddress);
    });

    mapInstanceRef.current = map;

    return () => {
      map.remove();
      mapInstanceRef.current = null;
    };
  }, []);

  // Update Driver Marker & Pan/Fly
  useEffect(() => {
    const map = mapInstanceRef.current;
    if (!map) return;

    const tierIcon = vehicleTier === "STANDARD_BIKE" ? "🛵" : "🚗";
    const driverHtml = `
      <div class="leaflet-driver-marker" style="transform: rotate(${bearing}deg)">
        <div class="marker-pulse"></div>
        <div class="marker-body">
          <span class="marker-tier">${tierIcon}</span>
        </div>
        <div class="marker-arrow">▲</div>
      </div>
    `;

    const customIcon = L.divIcon({
      html: driverHtml,
      className: "custom-div-icon",
      iconSize: [40, 40],
      iconAnchor: [20, 20],
    });

    if (!driverMarkerRef.current) {
      driverMarkerRef.current = L.marker([lat, lng], { icon: customIcon })
        .addTo(map)
        .bindTooltip(
          `<strong>${driverName} (${driverId})</strong><br/><span style="color:#10b981">${licensePlate}</span>`,
          { permanent: false, direction: "top", offset: [0, -18] }
        );
    } else {
      driverMarkerRef.current.setLatLng([lat, lng]);
      driverMarkerRef.current.setIcon(customIcon);
      driverMarkerRef.current.setTooltipContent(
        `<strong>${driverName} (${driverId})</strong><br/><span style="color:#10b981">${licensePlate}</span>`
      );
    }

    // Smoothly pan map to new driver location if not in dragging
    map.panTo([lat, lng], { animate: true });
  }, [lat, lng, bearing, driverId, driverName, licensePlate, vehicleTier]);

  // Handle Ride Offer / Active Trip waypoints & polyline
  useEffect(() => {
    const map = mapInstanceRef.current;
    if (!map) return;

    // Clean up previous markers & route
    if (pickupMarkerRef.current) {
      map.removeLayer(pickupMarkerRef.current);
      pickupMarkerRef.current = null;
    }
    if (dropoffMarkerRef.current) {
      map.removeLayer(dropoffMarkerRef.current);
      dropoffMarkerRef.current = null;
    }
    if (routePolylineRef.current) {
      map.removeLayer(routePolylineRef.current);
      routePolylineRef.current = null;
    }

    if (offer) {
      // Pickup Pin
      const pickupIcon = L.divIcon({
        html: `<div class="leaflet-waypoint-marker pickup"><span class="waypoint-badge">PICKUP</span></div>`,
        className: "custom-waypoint-icon",
        iconSize: [30, 30],
        iconAnchor: [15, 30],
      });
      pickupMarkerRef.current = L.marker([offer.pickupLat, offer.pickupLng], {
        icon: pickupIcon,
      })
        .addTo(map)
        .bindPopup(`<b>Điểm đón:</b> ${offer.pickupAddress}`);

      // Dropoff Pin
      const dropoffIcon = L.divIcon({
        html: `<div class="leaflet-waypoint-marker dropoff"><span class="waypoint-badge">DROPOFF</span></div>`,
        className: "custom-waypoint-icon",
        iconSize: [30, 30],
        iconAnchor: [15, 30],
      });
      dropoffMarkerRef.current = L.marker([offer.dropoffLat, offer.dropoffLng], {
        icon: dropoffIcon,
      })
        .addTo(map)
        .bindPopup(`<b>Điểm trả:</b> ${offer.dropoffAddress}`);

      // Route Polyline connecting Driver -> Pickup -> Dropoff
      const routePoints: [number, number][] =
        routePolyline && routePolyline.length > 0
          ? routePolyline
          : [
              [lat, lng],
              [offer.pickupLat, offer.pickupLng],
              [offer.dropoffLat, offer.dropoffLng],
            ];

      routePolylineRef.current = L.polyline(routePoints, {
        color: dutyState === "TO_PICKUP" ? "#2563eb" : "#10b981",
        weight: 5,
        opacity: 0.85,
        dashArray: dutyState === "TO_PICKUP" ? "4, 6" : undefined,
      }).addTo(map);

      // Fit map to show full route
      const bounds = L.latLngBounds(routePoints);
      map.fitBounds(bounds, { padding: [50, 50] });
    }
  }, [offer, dutyState, routePolyline, lat, lng]);

  return <div ref={mapContainerRef} className="leaflet-map-canvas" />;
};
