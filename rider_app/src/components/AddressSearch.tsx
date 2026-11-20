import React, { useState, useEffect, useRef } from "react";

interface PhotonFeature {
  geometry: { coordinates: [number, number] };
  properties: {
    name?: string;
    street?: string;
    housenumber?: string;
    district?: string;
    city?: string;
    state?: string;
  };
}

interface AddressSearchProps {
  onSelectLocation: (lat: number, lng: number, displayName: string) => void;
  placeholder?: string;
  initialValue?: string;
}

export const AddressSearch: React.FC<AddressSearchProps> = ({
  onSelectLocation,
  placeholder = "Nhập địa chỉ (e.g. Chợ Bến Thành, Landmark 81...)",
  initialValue = ""
}) => {
  const [query, setQuery] = useState(initialValue);
  const [results, setResults] = useState<PhotonFeature[]>([]);
  const [status, setStatus] = useState<"idle" | "loading" | "ready" | "error">("idle");
  const [selectedAddress, setSelectedAddress] = useState(initialValue);
  const [retryCount, setRetryCount] = useState(0);
  const [isOpen, setIsOpen] = useState(false);
  const wrapperRef = useRef<HTMLDivElement>(null);

  // Close dropdown on outside click
  useEffect(() => {
    const handleClickOutside = (e: MouseEvent) => {
      if (wrapperRef.current && !wrapperRef.current.contains(e.target as Node)) {
        setIsOpen(false);
      }
    };
    document.addEventListener("mousedown", handleClickOutside);
    return () => document.removeEventListener("mousedown", handleClickOutside);
  }, []);

  useEffect(() => {
    setSelectedAddress(initialValue);
    setQuery(initialValue);
  }, [initialValue]);

  const searchTerm = query.trim();
  useEffect(() => {
    if (searchTerm.length < 3 || searchTerm === selectedAddress.trim()) {
      return;
    }

    const abortController = new AbortController();
    const timer = setTimeout(async () => {
      setStatus("loading");
      try {
        const params = new URLSearchParams({
          q: searchTerm, countrycode: "VN", limit: "5", lat: "10.7769", lon: "106.7009",
        });
        const response = await fetch(`https://photon.komoot.io/api/?${params}`, {
          signal: AbortSignal.any([abortController.signal, AbortSignal.timeout(8000)]),
        });
        if (!response.ok) throw new Error(`Address search returned HTTP ${response.status}`);
        const data: { features: PhotonFeature[] } = await response.json();
        if (!abortController.signal.aborted) {
          setResults(data.features);
          setStatus("ready");
        }
      } catch {
        if (!abortController.signal.aborted) {
          setStatus("error");
        }
      }
    }, 650);

    return () => {
      clearTimeout(timer);
      abortController.abort();
    };
  }, [searchTerm, selectedAddress, retryCount]);

  const handleSelect = (item: PhotonFeature, address: string) => {
    const [lng, lat] = item.geometry.coordinates;
    setSelectedAddress(address);
    setQuery(address);
    setStatus("idle");
    setIsOpen(false);
    onSelectLocation(lat, lng, address);
  };

  return (
    <div ref={wrapperRef} className="address-search-container">
      <div className="address-search-input-wrap">
        <span className="address-search-icon">🔍</span>
        <input
          type="text"
          className="input-field address-search-input"
          placeholder={placeholder}
          value={query}
          onChange={(e) => {
            if (e.target.value.trim() !== searchTerm) {
              setResults([]);
              setStatus("idle");
            }
            setQuery(e.target.value);
            setIsOpen(true);
          }}
          onFocus={() => setIsOpen(true)}
          onKeyDown={(e) => {
            if (e.key === "Escape") setIsOpen(false);
          }}
        />
        {status === "loading" && <span className="address-search-spinner" aria-label="Đang tìm địa chỉ">⏳</span>}
        {query && (
          <button
            type="button"
            className="address-search-clear"
            onClick={() => {
              setQuery("");
              setSelectedAddress("");
              setResults([]);
              setStatus("idle");
              setIsOpen(false);
            }}
          >
            ×
          </button>
        )}
      </div>

      {isOpen && searchTerm !== selectedAddress.trim() && status === "ready" && (
        <ul className="address-search-dropdown">
          {results.length === 0 && (
            <li className="address-search-message" role="status">Không tìm thấy địa chỉ. Thử thêm tên đường hoặc quận.</li>
          )}
          {results.map((item, index) => {
            const { name, housenumber, street, district, city, state } = item.properties;
            const streetAddress = [housenumber, street].filter(Boolean).join(" ");
            const address = [...new Set([name, streetAddress, district, city, state].filter(Boolean))].join(", ");
            return (
              <li key={index}>
                <button type="button" className="address-search-item" onClick={() => handleSelect(item, address)}>
                  <span className="address-item-icon" aria-hidden="true">📍</span>
                  <span className="address-item-text">
                    <span className="address-item-title">{name || streetAddress || address}</span>
                    <span className="address-item-sub">{address}</span>
                  </span>
                </button>
              </li>
            );
          })}
        </ul>
      )}
      {isOpen && searchTerm !== selectedAddress.trim() && status === "error" && (
        <div className="address-search-dropdown address-search-message">
          <span role="status">Tạm thời không tìm được địa chỉ.</span>
          <button type="button" onClick={() => { setStatus("loading"); setRetryCount((count) => count + 1); }}>
            Thử lại
          </button>
        </div>
      )}
    </div>
  );
};
