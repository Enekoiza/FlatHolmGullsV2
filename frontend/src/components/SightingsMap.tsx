import { useEffect } from 'react';
import { MapContainer, TileLayer, useMap } from 'react-leaflet';
import L from 'leaflet';
import 'leaflet.markercluster';
import 'leaflet.markercluster/dist/MarkerCluster.css';
import 'leaflet.markercluster/dist/MarkerCluster.Default.css';
import { sightings2025 } from '../data/sightings2025';

const dotIcon = L.divIcon({
  className: '',
  iconSize: [14, 14],
  iconAnchor: [7, 7],
  html: '<div style="width:14px;height:14px;border-radius:50%;background:#d8452a;border:2px solid #f6f0e4;box-shadow:0 1px 4px rgba(0,0,0,.4)"></div>',
});

function ClusterLayer() {
  const map = useMap();

  useEffect(() => {
    const group = L.markerClusterGroup({
      showCoverageOnHover: false,
      maxClusterRadius: 45,
    });

    for (const [lat, lon, ring] of sightings2025) {
      L.marker([lat, lon], { icon: dotIcon })
        .bindTooltip(ring, { direction: 'top' })
        .bindPopup(`<b>Colour ring:</b> ${ring}<br>${lat.toFixed(5)}, ${lon.toFixed(5)}`)
        .addTo(group);
    }

    map.addLayer(group);

    const bounds = group.getBounds();
    if (bounds.isValid()) {
      map.fitBounds(bounds, { padding: [24, 24] });
    }

    const t = setTimeout(() => map.invalidateSize(), 0);

    return () => {
      clearTimeout(t);
      map.removeLayer(group);
    };
  }, [map]);

  return null;
}

export function SightingsMap() {
  return (
    <MapContainer center={[46, -6]} zoom={4} scrollWheelZoom={false} className="h-full w-full">
      <TileLayer
        url="https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png"
        attribution="© OpenStreetMap"
        maxZoom={18}
      />
      <ClusterLayer />
    </MapContainer>
  );
}
