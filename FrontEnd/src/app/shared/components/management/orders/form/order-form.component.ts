import { Component, OnInit, AfterViewInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ReactiveFormsModule, FormsModule, FormBuilder, FormGroup, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import * as L from 'leaflet'; // 👈 FREE LEAFLET IMPORT
import Swal from 'sweetalert2';

import { OrderService } from '../../../../services/management/management.service';
import { CompanyService } from '../../../../services/management/company.service';
import { ProductListPopupComponent } from '../../../CustomComponents/ProductList/product-list-popup.component';
import {
  NEPAL_DEFAULT_COORDS,
  reverseGeocodeNepal,
  searchNepalLocation
} from '../../../../utils/nepal-location.util';

@Component({
  selector: 'app-order-form',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule, FormsModule, ProductListPopupComponent], 
  templateUrl: './order-form.component.html',
  styleUrls: ['./order-form.component.css']
})
export class OrderFormComponent implements OnInit, AfterViewInit {
  form!: FormGroup;
  loading = false;
  error: string | null = null;
  orderSuccessMessage: string | null = null;
  
  // Toggle for Default location vs elsewhere
  deliveryType: 'default' | 'elsewhere' = 'default';
  
  // Array storing items pulled from popup popup
  tempOrderItems: any[] = [];
  showProductPopup = false; 

  // Free Map Variables
  private map: L.Map | undefined;
  private marker: L.Marker | undefined;
  mapSearchQuery: string = '';
  isSearchingMap: boolean = false;
  defaultLocation: string = '';
  defaultCoords: string = '';
  isMapExpanded = false;
  private fullscreenMap: L.Map | undefined;
  private fullscreenMarker: L.Marker | undefined;

  constructor(
    private fb: FormBuilder,
    private orderService: OrderService,
    private companyService: CompanyService,
    private router: Router
  ) {
    this.form = this.fb.group({
      orderNumber: [{ value: '', disabled: true }, Validators.required],
      remarks: [''],
      google_map_location: ['', Validators.required], // Stores Lat/Lng coords
      shippingAddress: ['', Validators.required]
    });
  }

  toggleMapExpand() {
    this.isMapExpanded = !this.isMapExpanded;
    if (this.isMapExpanded) {
      setTimeout(() => this.initFullscreenMap(), 100);
    } else {
      this.destroyFullscreenMap();
    }
  }

  initFullscreenMap() {
    const coords = this.form.getRawValue().google_map_location;
    let lat = 27.7172;
    let lng = 85.3240;
    if (coords && coords.includes(',')) {
      const parts = coords.split(',');
      lat = parseFloat(parts[0].trim());
      lng = parseFloat(parts[1].trim());
    }

    if (this.fullscreenMap) {
      this.fullscreenMap.remove();
      this.fullscreenMap = undefined;
    }

    this.fullscreenMap = L.map('map-fullscreen').setView([lat, lng], 14);
    L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', {
      attribution: '© OpenStreetMap contributors'
    }).addTo(this.fullscreenMap);

    const icon = L.icon({
      iconUrl: 'https://unpkg.com/leaflet@1.9.4/dist/images/marker-icon.png',
      shadowUrl: 'https://unpkg.com/leaflet@1.9.4/dist/images/marker-shadow.png',
      iconSize: [25, 41], iconAnchor: [12, 41]
    });

    this.fullscreenMarker = L.marker([lat, lng], { draggable: true, icon }).addTo(this.fullscreenMap);

    this.fullscreenMarker.on('dragend', (event) => {
      const pos = event.target.getLatLng();
      this.applyFullscreenCoords(pos.lat, pos.lng);
    });

    this.fullscreenMap.on('click', (event: L.LeafletMouseEvent) => {
      if (this.fullscreenMarker) {
        this.fullscreenMarker.setLatLng(event.latlng);
        this.applyFullscreenCoords(event.latlng.lat, event.latlng.lng);
      }
    });

    this.fullscreenMap.invalidateSize();
  }

  applyFullscreenCoords(lat: number, lng: number) {
    this.form.patchValue({
      google_map_location: `${lat.toFixed(5)}, ${lng.toFixed(5)}`
    });
    // Sync main map too
    if (this.map && this.marker) {
      this.map.setView([lat, lng], 14);
      this.marker.setLatLng([lat, lng]);
    }
    this.reverseGeocode(lat, lng);
  }

  destroyFullscreenMap() {
    if (this.fullscreenMap) {
      this.fullscreenMap.remove();
      this.fullscreenMap = undefined;
      this.fullscreenMarker = undefined;
    }
  }

  companyId: number = 2;

  setDeliveryType(type: 'default' | 'elsewhere') {
    this.deliveryType = type;
    if (type === 'default') {
      this.form.get('shippingAddress')?.setValue(this.defaultLocation);
      this.form.get('google_map_location')?.setValue(this.defaultCoords);
      this.form.get('shippingAddress')?.disable();
      this.form.get('google_map_location')?.disable();
      if (this.marker) {
        this.marker.dragging?.disable();
      }
      this.locateOnMap(this.defaultCoords);
    } else {
      this.form.get('shippingAddress')?.enable();
      this.form.get('google_map_location')?.enable();
      if (this.marker) {
        this.marker.dragging?.enable();
      }
    }
  }

  ngOnInit() {
    const claimsStr = localStorage.getItem('userClaims') || sessionStorage.getItem('userClaims');
    if (claimsStr) {
      try {
        const claims = JSON.parse(claimsStr);
        if (claims.company_id) {
          this.companyId = +claims.company_id;
        }
      } catch (e) {}
    }
    // Generate secure random Quotation Number
    const randomNum = Math.floor(100000 + Math.random() * 900000);
    this.form.patchValue({ orderNumber: 'ORD-' + randomNum });
    this.loadCompanyDefaultLocation();
  }

  loadCompanyDefaultLocation() {
    try {
      const claimsStr = localStorage.getItem('userClaims') || sessionStorage.getItem('userClaims');
      if (claimsStr) {
        const claims = JSON.parse(claimsStr);
        const companyId = +claims.company_id;
        if (companyId) {
          this.companyService.getCompanyById(companyId).subscribe({
            next: (comp) => {
              if (comp) {
                this.defaultLocation = comp.location || '';
                this.defaultCoords = comp.googleMapLocation || '27.7172, 85.3240';
                
                if (this.deliveryType === 'default') {
                  this.form.patchValue({
                    shippingAddress: this.defaultLocation,
                    google_map_location: this.defaultCoords
                  });
                  this.form.get('shippingAddress')?.disable();
                  this.form.get('google_map_location')?.disable();
                  if (this.marker) {
                    this.marker.dragging?.disable();
                  }
                  this.locateOnMap(this.defaultCoords);
                }
              }
            },
            error: (err) => {
              console.error('Error loading default company location:', err);
            }
          });
        }
      }
    } catch (e) {
      console.error('Error parsing claims:', e);
    }
  }

  // ==========================================
  // FREE MAP INIT & SEARCH LOGIC
  // ==========================================
  ngAfterViewInit() {
    this.initMap();
  }

  private initMap(): void {
    const defaultLat = 27.7172; // Kathmandu default
    const defaultLng = 85.3240;

    // Attach to HTML <div id="map">
    this.map = L.map('map').setView([defaultLat, defaultLng], 14);

    // Load OpenStreetMap tiles
    L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', {
      maxZoom: 19,
      attribution: '© OpenStreetMap'
    }).addTo(this.map);

    const icon = L.icon({
      iconUrl: 'https://unpkg.com/leaflet@1.9.4/dist/images/marker-icon.png',
      shadowUrl: 'https://unpkg.com/leaflet@1.9.4/dist/images/marker-shadow.png',
      iconSize: [25, 41],
      iconAnchor: [12, 41]
    });

    this.marker = L.marker([defaultLat, defaultLng], { icon, draggable: this.deliveryType !== 'default' }).addTo(this.map);

    // Update location when dragged
    this.marker.on('dragend', (event) => {
      if (this.deliveryType === 'default') return;
      const position = event.target.getLatLng();
      this.updateLocationForm(position.lat, position.lng);
      this.reverseGeocode(position.lat, position.lng);
    });

    // Update location when clicked
    this.map.on('click', (event: L.LeafletMouseEvent) => {
      if (this.deliveryType === 'default') return;
      if (this.marker) {
        this.marker.setLatLng(event.latlng);
        this.updateLocationForm(event.latlng.lat, event.latlng.lng);
        this.reverseGeocode(event.latlng.lat, event.latlng.lng);
      }
    });

    if (this.defaultCoords) {
      this.locateOnMap(this.defaultCoords);
    }
  }

  locateOnMap(coords: string) {
    if (coords && coords.includes(',')) {
      const parts = coords.split(',');
      const lat = parseFloat(parts[0].trim());
      const lng = parseFloat(parts[1].trim());
      if (this.map && this.marker) {
        this.map.setView([lat, lng], 14);
        this.marker.setLatLng([lat, lng]);
      }
    }
  }

  // Uses Nominatim free geocoding
  async searchLocation() {
    if (this.deliveryType === 'default') return;
    const query = this.mapSearchQuery;
    if (!query || query.trim() === '') return;

    this.isSearchingMap = true;

    try {
      const result = await searchNepalLocation(query.trim());
      if (result) {
        const lat = result.lat;
        const lon = result.lng;

        // Sync main inline map
        if (this.map && this.marker) {
          this.map.setView([lat, lon], 14);
          this.marker.setLatLng([lat, lon]);
        }
        // Sync fullscreen map if open
        if (this.fullscreenMap && this.fullscreenMarker) {
          this.fullscreenMap.setView([lat, lon], 14);
          this.fullscreenMarker.setLatLng([lat, lon]);
        }
        this.form.patchValue({
          google_map_location: `${lat.toFixed(5)}, ${lon.toFixed(5)}`
        });
        this.reverseGeocode(lat, lon);
      }
    } catch (error) {
      console.error('Error searching location:', error);
    } finally {
      this.isSearchingMap = false;
    }
  }

  private lastValidCoords: { lat: number; lng: number } = { ...NEPAL_DEFAULT_COORDS };

  async reverseGeocode(lat: number, lng: number) {
    try {
      const result = await reverseGeocodeNepal(lat, lng);
      if (!result.insideNepal) {
        const fallback = this.lastValidCoords || NEPAL_DEFAULT_COORDS;
        this.form.patchValue({
          google_map_location: `${fallback.lat.toFixed(5)}, ${fallback.lng.toFixed(5)}`
        });
        if (this.map && this.marker) {
          this.map.setView([fallback.lat, fallback.lng], 14);
          this.marker.setLatLng([fallback.lat, fallback.lng]);
        }
        if (this.fullscreenMap && this.fullscreenMarker) {
          this.fullscreenMap.setView([fallback.lat, fallback.lng], 14);
          this.fullscreenMarker.setLatLng([fallback.lat, fallback.lng]);
        }
        return;
      }

      this.lastValidCoords = { lat, lng };
      if (result.address) {
        const addr = result.address;
        const place = addr.suburb || addr.neighbourhood || addr.road || addr.amenity || addr.village || addr.hamlet || '';
        const city = addr.city || addr.town || addr.municipality || addr.county || '';
        const country = addr.country || '';

        const shortAddress = [place, city, country]
          .map(str => str.trim())
          .filter(str => str.length > 0)
          .join(', ');

        this.form.patchValue({
          shippingAddress: shortAddress || result.displayName
        });
      }
    } catch (error) {
      console.error('Error reverse geocoding:', error);
    }
  }

  private updateLocationForm(lat: number, lng: number) {
     this.form.patchValue({
          google_map_location: `${lat.toFixed(5)}, ${lng.toFixed(5)}`
     });
  }

  // ==========================================
  // DIRECT POPUP HANDLERS
  // ==========================================
  openProductSelection() {
    this.showProductPopup = true;
  }

  closePopup() {
    this.showProductPopup = false;
  }

  onProductsConfirmed(returnedItemsArray: any[]) {
    // Array comes back heavily mapped securely from popup map architecture!
    this.tempOrderItems = [...returnedItemsArray]; 
    this.showProductPopup = false;
  }

  removeOrderItem(index: number) {
    this.tempOrderItems.splice(index, 1);
  }

  // ==========================================
  // SUBMIT ORDER (No Price Included!)
  // ==========================================
  async onSubmit() {
    const rawValue = this.form.getRawValue();
    
    if (!rawValue.shippingAddress || !rawValue.shippingAddress.trim()) {
      Swal.fire('Missing Address', 'Shipping address is required.', 'warning');
      return;
    }
    if (!rawValue.google_map_location || !rawValue.google_map_location.trim()) {
      Swal.fire('Missing Location', 'Location coordinates are required.', 'warning');
      return;
    }
    if (this.tempOrderItems.length === 0) {
      Swal.fire('No Products', 'Please add at least one product.', 'warning');
      return;
    }

    const confirmRes = await Swal.fire({
      title: 'Place Order?',
      text: `Submit order ${rawValue.orderNumber} with ${this.tempOrderItems.length} item(s)?`,
      icon: 'question',
      showCancelButton: true,
      confirmButtonColor: '#0d9488',
      cancelButtonColor: '#64748b',
      confirmButtonText: 'Yes, Place Order'
    });
    if (!confirmRes.isConfirmed) return;

    this.loading = true;
    this.error = null;

    // If ANY item is a custom request → status = 'pending' (awaits seller pricing)
    // Otherwise → status = 'processing' (triggers FCM notifications to sellers immediately)
    const hasCustomItem = this.tempOrderItems.some((i: any) => i.isCustom === true);
    const orderStatus = hasCustomItem ? 'pending' : 'processing';

    const orderPayload: any = {
      orderNumber: rawValue.orderNumber,
      remarks: rawValue.remarks,
      status: orderStatus,
      preventNotification: hasCustomItem,
      totalAmount: 0,
      googleMapLocation: rawValue.google_map_location,  // camelCase → maps to GoogleMapLocation in C#
      shippingAddress: rawValue.shippingAddress,
      items: this.tempOrderItems
    };
    
    this.orderService.createOrder(orderPayload).subscribe({
      next: () => {
        this.loading = false;
        this.error = null;
        this.tempOrderItems = [];
        this.form.patchValue({
          orderNumber: 'ORD-' + Math.floor(100000 + Math.random() * 900000),
          remarks: ''
        });
        Swal.fire({
          title: 'Order Placed!',
          text: 'Your order has been placed.',
          icon: 'success',
          confirmButtonColor: '#0d9488'
        });
      },
      error: (err) => {
        console.error('Error creating order:', err);
        this.loading = false;
        Swal.fire('Error', err?.error?.message || 'Failed to place order. Please try again.', 'error');
      }
    });
  }

  goBack() {
    this.router.navigate(['/management/BuyerBids']);
  }
}
