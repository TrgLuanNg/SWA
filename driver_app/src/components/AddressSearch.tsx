import React, { useState, useEffect, useRef } from "react";

interface NominatimResult {
  place_id: number;
  lat: string;
  lon: string;
  display_name: string;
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
  const [results, setResults] = useState<NominatimResult[]>([]);
  const [isLoading, setIsLoading] = useState(false);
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

  // Update input if initialValue changes externally
  useEffect(() => {
    if (initialValue) {
      setQuery(initialValue);
    }
  }, [initialValue]);

  // Debounced search via Nominatim OpenStreetMap API
  useEffect(() => {
    if (!query.trim() || query.length < 3) {
      setResults([]);
      setIsLoading(false);
      return;
    }

    const abortController = new AbortController();
    const timer = setTimeout(async () => {
      setIsLoading(true);
      try {
        const url = `https://nominatim.openstreetmap.org/search?format=json&q=${encodeURIComponent(
          query
        )}&countrycodes=vn&limit=5&addressdetails=1`;

        const res = await fetch(url, {
          signal: abortController.signal,
          headers: {
            "Accept-Language": "vi,en"
          }
        });

        if (res.ok) {
          const data: NominatimResult[] = await res.json();
          setResults(data);
          setIsOpen(data.length > 0);
        }
      } catch (err: any) {
        if (err.name !== "AbortError") {
          console.warn("Nominatim search error:", err);
        }
      } finally {
        setIsLoading(false);
      }
    }, 400);

    return () => {
      clearTimeout(timer);
      abortController.abort();
    };
  }, [query]);

  const handleSelect = (item: NominatimResult) => {
    const lat = parseFloat(item.lat);
    const lng = parseFloat(item.lon);
    setQuery(item.display_name);
    setIsOpen(false);
    onSelectLocation(lat, lng, item.display_name);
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
            setQuery(e.target.value);
            setIsOpen(true);
          }}
          onFocus={() => {
            if (results.length > 0) setIsOpen(true);
          }}
        />
        {isLoading && <span className="address-search-spinner">⏳</span>}
        {query && (
          <button
            type="button"
            className="address-search-clear"
            onClick={() => {
              setQuery("");
              setResults([]);
              setIsOpen(false);
            }}
          >
            ×
          </button>
        )}
      </div>

      {isOpen && results.length > 0 && (
        <ul className="address-search-dropdown">
          {results.map((item) => (
            <li
              key={item.place_id}
              className="address-search-item"
              onClick={() => handleSelect(item)}
            >
              <div className="address-item-icon">📍</div>
              <div className="address-item-text">
                <span className="address-item-title">{item.display_name.split(",")[0]}</span>
                <span className="address-item-sub">{item.display_name}</span>
              </div>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
};
