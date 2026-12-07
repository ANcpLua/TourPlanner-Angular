import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  effect,
  inject,
  input,
  signal,
  viewChild,
} from '@angular/core';
import type * as Leaflet from 'leaflet';
import { LEAFLET } from './leaflet.token';

interface MapView {
  readonly map: Leaflet.Map;
  readonly routeLayer: Leaflet.LayerGroup;
}

@Component({
  selector: 'app-tour-map',
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './tour-map.component.html',
  styleUrl: './tour-map.component.css',
})
export class TourMapComponent {
  private readonly destroyRef = inject(DestroyRef);
  private readonly leaflet = inject(LEAFLET);

  readonly fromLat = input<number | null>(null);
  readonly fromLng = input<number | null>(null);
  readonly toLat = input<number | null>(null);
  readonly toLng = input<number | null>(null);
  readonly routeGeometry = input<readonly (readonly [number, number])[] | null>(null);

  protected readonly mapContainer = viewChild<ElementRef>('mapEl');

  private mapView: MapView | null = null;

  private readonly startIcon = this.leaflet.divIcon({
    html: '<div style="background:#16a34a;width:14px;height:14px;border-radius:50%;border:2px solid #fff;box-shadow:0 2px 4px rgba(0,0,0,.3)"></div>',
    iconSize: [14, 14],
    className: '',
  });

  private readonly endIcon = this.leaflet.divIcon({
    html: '<div style="background:#dc2626;width:14px;height:14px;border-radius:50%;border:2px solid #fff;box-shadow:0 2px 4px rgba(0,0,0,.3)"></div>',
    iconSize: [14, 14],
    className: '',
  });

  protected readonly isVisible = signal(false);

  private readonly syncMapEffect = effect(() => {
    const container = this.mapContainer()?.nativeElement;
    const isVisible = this.isVisible();
    const from = { lat: this.fromLat(), lng: this.fromLng() };
    const to = { lat: this.toLat(), lng: this.toLng() };
    const geometry = this.routeGeometry();

    if (!isVisible || !container) {
      this.disposeMap();
      return;
    }

    if (!this.mapView) {
      this.mapView = this.createMap(container);
      setTimeout(() => this.mapView?.map.invalidateSize(), 0);
    }

    this.drawRoute(this.mapView, from, to, geometry);
  });

  private readonly disposeOnDestroy = this.destroyRef.onDestroy(() => this.disposeMap());

  protected toggle(): void {
    this.isVisible.update((v) => !v);
  }

  private createMap(container: HTMLDivElement): MapView {
    const map = this.leaflet.map(container, {
      center: [48.2082, 16.3738],
      zoom: 5,
    });

    this.leaflet.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', {
      attribution: '&copy; OpenStreetMap contributors',
    }).addTo(map);

    return { map, routeLayer: this.leaflet.layerGroup().addTo(map) };
  }

  private disposeMap(): void {
    this.mapView?.map.remove();
    this.mapView = null;
  }

  private drawRoute(
    { map, routeLayer }: MapView,
    from: { lat: number | null; lng: number | null },
    to: { lat: number | null; lng: number | null },
    geometry: readonly (readonly [number, number])[] | null,
  ): void {
    routeLayer.clearLayers();

    if (from.lat == null || from.lng == null || to.lat == null || to.lng == null) {
      return;
    }

    const fromLatLng = this.leaflet.latLng(from.lat, from.lng);
    const toLatLng = this.leaflet.latLng(to.lat, to.lng);

    this.leaflet.marker(fromLatLng, { icon: this.startIcon }).addTo(routeLayer);
    this.leaflet.marker(toLatLng, { icon: this.endIcon }).addTo(routeLayer);

    const hasRealGeometry = geometry !== null && geometry.length >= 2;
    const pathLatLngs = hasRealGeometry
      ? geometry.map(([lng, lat]) => this.leaflet.latLng(lat, lng))
      : [fromLatLng, toLatLng];

    this.leaflet.polyline(pathLatLngs, {
      color: '#8d5a21',
      weight: 3,
      dashArray: hasRealGeometry ? undefined : '8 4',
    }).addTo(routeLayer);

    map.fitBounds(this.leaflet.latLngBounds(pathLatLngs), { padding: [40, 40] });
  }
}
