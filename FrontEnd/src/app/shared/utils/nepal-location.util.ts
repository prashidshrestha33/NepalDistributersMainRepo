import Swal from 'sweetalert2';

export const NEPAL_DEFAULT_COORDS = { lat: 27.7172, lng: 85.3240 };

export const NEPAL_BOUNDS = {
  minLat: 26.347,
  maxLat: 30.447,
  minLng: 80.058,
  maxLng: 88.201
};

export function isInsideNepalBounds(lat: number, lng: number): boolean {
  return (
    !isNaN(lat) &&
    !isNaN(lng) &&
    lat >= NEPAL_BOUNDS.minLat &&
    lat <= NEPAL_BOUNDS.maxLat &&
    lng >= NEPAL_BOUNDS.minLng &&
    lng <= NEPAL_BOUNDS.maxLng
  );
}

export function showOutsideNepalPopup(message = 'Please select a location inside Nepal only.'): void {
  Swal.fire({
    icon: 'warning',
    title: 'Location Outside Nepal',
    text: message,
    confirmButtonColor: '#059669'
  });
}

export interface NepalSearchResult {
  lat: number;
  lng: number;
  displayName: string;
  address?: any;
}

export async function searchNepalLocation(query: string): Promise<NepalSearchResult | null> {
  const url = `https://nominatim.openstreetmap.org/search?format=json&countrycodes=np&addressdetails=1&q=${encodeURIComponent(query)}`;
  const res = await fetch(url, { headers: { 'Accept-Language': 'en' } });
  const data = await res.json();

  if (Array.isArray(data) && data.length > 0) {
    const match = data.find((item: any) => {
      const lat = parseFloat(item.lat);
      const lng = parseFloat(item.lon);
      const cc = (item.address?.country_code || 'np').toLowerCase();
      return cc === 'np' && isInsideNepalBounds(lat, lng);
    });

    if (match) {
      return {
        lat: parseFloat(match.lat),
        lng: parseFloat(match.lon),
        displayName: match.display_name || '',
        address: match.address
      };
    }
  }

  showOutsideNepalPopup('No matching location found inside Nepal. Please search for a place inside Nepal.');
  return null;
}

export interface NepalReverseGeocodeResult {
  insideNepal: boolean;
  displayName?: string;
  address?: any;
}

export async function reverseGeocodeNepal(lat: number, lng: number): Promise<NepalReverseGeocodeResult> {
  if (!isInsideNepalBounds(lat, lng)) {
    showOutsideNepalPopup();
    return { insideNepal: false };
  }

  try {
    const url = `https://nominatim.openstreetmap.org/reverse?format=json&lat=${lat}&lon=${lng}&addressdetails=1`;
    const res = await fetch(url, { headers: { 'Accept-Language': 'en' } });
    const data = await res.json();
    const cc = (data?.address?.country_code || '').toLowerCase();
    if (cc && cc !== 'np') {
      showOutsideNepalPopup();
      return { insideNepal: false };
    }
    return {
      insideNepal: true,
      displayName: data?.display_name || '',
      address: data?.address
    };
  } catch {
    // Bounding box passed; allow if reverse geocode network call fails
    return { insideNepal: true };
  }
}
