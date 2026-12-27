import {
  Component,
  Input,
  Output,
  EventEmitter,
  OnInit,
  OnDestroy,
  ViewChild,
  ElementRef,
  NgZone
} from '@angular/core';

import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { DomSanitizer, SafeResourceUrl } from '@angular/platform-browser';
import {
  NEPAL_DEFAULT_COORDS,
  reverseGeocodeNepal,
  searchNepalLocation
} from '../../../utils/nepal-location.util';

import { UiService } from '../../../../ui.service';
import { CompanyService, company, Category } from '../../../services/management/company.service';
import { SafeHtmlPipe } from '../../../../shared/pipe/safe-html.pipe';
import { environment } from '../../../../../environments/environment';
import { NgSelectModule } from '@ng-select/ng-select';
import { CategoryDynamicMultiComponent } from '../CatagoryDynamicMulti/catagory-dynamic-multi.component';

@Component({
  selector: 'app-company-profile-popup',
  standalone: true,
  imports: [CommonModule, FormsModule, SafeHtmlPipe, NgSelectModule, CategoryDynamicMultiComponent],
  templateUrl: './company-profile-popup.component.html',
  styleUrls: ['./company-profile-popup.component.css']
})
export class CompanyProfilePopupComponent implements OnInit, OnDestroy {

  /* ---------------------- INPUT / OUTPUT ---------------------- */

  @Input() companyId!: number;
  @Output() close = new EventEmitter<void>();

  /* ---------------------- DATA STATE ---------------------- */

  company?: company;

  loading = true;
  uploading = false;
  editMode = false;

  selectedFile?: File;
  filePreview?: string;

  companyTypes: any[] = [];
  selectedCompanyType: string | null = null;

  categories: Category[] = [];
  nestedCategories: Category[] = [];
  selectedCategoryIds: number[] = [];
  isAuthorizedToEditCategories = false;
  isAdminUser = false;
  canEditProfile = false;

  creditHistoryTop10: any[] = [];
  fullCreditHistory: any[] = [];
  showFullCreditHistoryModal = false;
  loadingFullCreditHistory = false;

  get canEditAllFields(): boolean {
    return this.isAdminUser || (this.company?.approveFg || '').toUpperCase() === 'K';
  }


  /* ---------------------- MAP ---------------------- */

  @ViewChild('companyMapDiv') mapContainer!: ElementRef<HTMLDivElement>;
  @ViewChild('expandedCompanyMapDiv') expandedMapContainer!: ElementRef<HTMLDivElement>;

  private map: any;
  private marker: any;
  private expandedMap: any;
  private expandedMarker: any;
  private leaflet: any;
  private mapInitialized = false;

  private newLatLng: { lat: number; lng: number } | null = null;
  mapSearchQuery = '';
  isSearchingMap = false;
  isMapExpanded = false;

  /* ---------------------- CONSTRUCTOR ---------------------- */

  constructor(
    private companyService: CompanyService,
    private ui: UiService,
    private sanitizer: DomSanitizer,
    private ngZone: NgZone
  ) { }

  /* ---------------------- LIFECYCLE ---------------------- */

  ngOnInit(): void {
    this.checkUserRole();
    this.loadCategories();
    if (this.companyId) {
      this.loadCompany();
      this.loadCompanyTypes();
    }
  }

  ngOnDestroy(): void {
    try {
      if (this.map) {
        this.map.off();
        this.map.remove();
      }
    } catch { }
  }

  /* ---------------------- API CALL ---------------------- */

  loadCompany(): void {
    this.loading = true;

    this.companyService.getById(this.companyId).subscribe({
      next: res => {
        this.company = { ...res };
        this.loading = false;
        this.syncSelectedCompanyType();
        this.selectedCategoryIds = this.company.assignedCategoryIds || [];
        this.updateDisabledCategories();
        if (
          this.company.registrationDocument &&
          this.isImage(this.company.registrationDocument)
        ) {
          this.filePreview = this.getImageUrl(
            this.company.registrationDocument
          );
        }
        this.loadCreditHistoryTop10();
      },
      error: () => {
        this.loading = false;
        this.ui.showStatus('Failed to load company profile', 'error');
      }
    });
  }

  /* ---------------------- EDIT MODE ---------------------- */

  enableEdit(): void {
    this.editMode = true;

    if (this.company?.googleMapLocation) {
      const match = this.company.googleMapLocation.match(
        /POINT\s*\(\s*([\d.-]+)\s+([\d.-]+)\s*\)/i
      );

      if (match) {
        const lng = parseFloat(match[1]);
        const lat = parseFloat(match[2]);

        this.newLatLng = { lat, lng };
      }
    }

    setTimeout(() => this.initLeaflet(), 0);
  }

  loadCompanyTypes() {
    this.companyService.getCompanyTypes().subscribe({
      next: (data) => {
        this.companyTypes = data || [];
        this.syncSelectedCompanyType();
      },
      error: (err) => {
        console.error('Error loading company types', err);
      }
    });
  }

  private syncSelectedCompanyType(): void {
    const raw = (this.company?.companyType || '').trim();
    if (!raw) {
      this.selectedCompanyType = null;
      return;
    }
    const matched = (this.companyTypes || []).find(
      t => (t.staticValueKey || '').trim().toLowerCase() === raw.toLowerCase()
    );
    this.selectedCompanyType = matched ? matched.staticValueKey : raw;
  }

  cancelEdit(): void {
    this.editMode = false;
    this.isMapExpanded = false;
    this.destroyMaps();
    this.loadCompany();
  }

  private destroyMaps(): void {
    try {
      if (this.expandedMap) {
        this.expandedMap.off();
        this.expandedMap.remove();
        this.expandedMap = null;
        this.expandedMarker = null;
      }
    } catch { }
    try {
      if (this.map) {
        this.map.off();
        this.map.remove();
        this.map = null;
        this.marker = null;
      }
    } catch { }
    this.mapInitialized = false;
  }

  /* ---------------------- SAVE COMPANY ---------------------- */

  save(): void {
    if (!this.company) return;

    const formData = new FormData();

    formData.append('Company.Name', this.company.name ?? '');
    formData.append('Company.companyId', this.companyId.toString());
    formData.append('Company.CompanyType', this.selectedCompanyType ?? '');
    formData.append('Company.CompamyPerson', this.company.contactPerson ?? '');
    formData.append('Company.MobilePhone', this.company.mobilePhone ?? '');
    formData.append('Company.LandLinePhone', this.company.landlinePhone ?? '');
    formData.append('Company.Address', this.company.location ?? '');

    formData.append(
      'Company.GoogleMapLocation',
      this.newLatLng
        ? `POINT(${this.newLatLng.lng} ${this.newLatLng.lat})`
        : ''
    );

    if (this.canEditAllFields && this.selectedFile) {
      formData.append(
        'Company.RegistrationDocument',
        this.company.registrationDocument ?? ''
      );
      formData.append('CompanyDocument', this.selectedFile);
    }

    if (this.isAuthorizedToEditCategories && this.canEditAllFields) {
      formData.append('Company.AssignCategory', this.selectedCategoryIds.join(','));
    }

    this.uploading = true;

    this.companyService.updateCompany(this.companyId, formData).subscribe({
      next: () => {
        this.uploading = false;
        this.ui.showStatus('Company updated successfully', 'success');

        this.editMode = false;
        this.selectedFile = undefined;

        this.loadCompany();
      },
      error: err => {
        this.uploading = false;
        console.error(err);
        const msg = err?.error?.details || err?.error?.message || err?.error?.error || err?.message || 'Update failed';
        this.ui.showStatus(msg, 'error');
      }
    });
  }

  /* ---------------------- FILE HANDLING ---------------------- */

  selectFile(event: any): void {
    if (event.target.files && event.target.files.length > 0) {
      this.selectedFile = event.target.files[0];

      if (this.selectedFile && this.isImage(this.selectedFile.name)) {
        const reader = new FileReader();

        reader.onload = (e: any) => {
          this.filePreview = e.target.result;
        };

        reader.readAsDataURL(this.selectedFile);
      } else {
        this.filePreview = undefined;
      }
    }
  }

  openDocument(doc?: string): void {
    if (!doc) return;

    const url = this.getImageUrl(doc);
    window.open(url, '_blank');
  }

  openImage(fileName?: string): void {
    if (!fileName) return;

    const src = this.getImageUrl(fileName);
    this.ui.openImage(src);
  }

  /* ---------------------- FILE HELPERS ---------------------- */

  isImage(file?: string): boolean {
    return !!file && /\.(jpg|jpeg|png|gif)$/i.test(file);
  }

  isPDF(file?: string): boolean {
    return !!file && /\.pdf$/i.test(file);
  }

  getImageUrl(imageName?: string): string {

    if (!imageName) {
      return 'assets/images/no-image.png';
    }

    return `${environment.apiBaseUrl}/api/CompanyFile?fileName=${encodeURIComponent(
      imageName
    )}&path=ComponeyDetails`;
  }

  /* ---------------------- GOOGLE MAP ---------------------- */

  getGoogleMapUrl(point?: string): SafeResourceUrl | null {
    if (!point) return null;

    const match = point.match(
      /POINT\s*\(\s*([\d.-]+)\s+([\d.-]+)\s*\)/i
    );

    if (!match) return null;

    const lng = match[1];
    const lat = match[2];

    return this.sanitizer.bypassSecurityTrustResourceUrl(
      `https://www.google.com/maps?q=${lat},${lng}&output=embed`
    );
  }

  /* ---------------------- LEAFLET MAP ---------------------- */

  private async initLeaflet(): Promise<void> {
    if (this.mapInitialized) return;

    try {
      const Lmod = await import('leaflet');
      this.leaflet = Lmod.default || Lmod;
    } catch {
      await this.loadLeafletFromCDN();
      this.leaflet = (window as any).L;
    }

    const L = this.leaflet;
    const container = this.mapContainer?.nativeElement;

    if (!container) return;

    delete (L.Icon.Default.prototype as any)._getIconUrl;

    L.Icon.Default.mergeOptions({
      iconRetinaUrl:
        'https://unpkg.com/leaflet@1.9.4/dist/images/marker-icon-2x.png',
      iconUrl:
        'https://unpkg.com/leaflet@1.9.4/dist/images/marker-icon.png',
      shadowUrl:
        'https://unpkg.com/leaflet@1.9.4/dist/images/marker-shadow.png'
    });

    const DEFAULT = { lat: 27.7172, lng: 85.324, zoom: 15 };

    const coords = this.newLatLng || {
      lat: DEFAULT.lat,
      lng: DEFAULT.lng
    };

    this.map = L.map(container, {
      center: [coords.lat, coords.lng],
      zoom: DEFAULT.zoom
    });

    L.tileLayer(
      'https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png',
      {
        attribution: '&copy; OpenStreetMap contributors'
      }
    ).addTo(this.map);

    this.marker = L.marker([coords.lat, coords.lng], {
      draggable: true
    }).addTo(this.map);

    this.newLatLng = coords;

    this.marker.on('dragend', () => {
      const p = this.marker.getLatLng();

      this.ngZone.run(() => {
        this.moveMarker(p.lat, p.lng, true);
      });
    });

    this.map.on('click', (e: any) => {
      this.ngZone.run(() => {
        this.moveMarker(e.latlng.lat, e.latlng.lng, true);
      });
    });

    setTimeout(() => {
      try {
        this.map.invalidateSize();
      } catch { }
    }, 100);

    this.mapInitialized = true;
  }

  private moveMarker(lat: number, lng: number, reverseGeocode = false): void {
    const prev = this.newLatLng;
    this.newLatLng = { lat, lng };
    if (this.marker) {
      this.marker.setLatLng([lat, lng]);
    }
    if (this.expandedMarker) {
      this.expandedMarker.setLatLng([lat, lng]);
    }
    if (reverseGeocode) {
      this.reverseGeocodeLocation(lat, lng, prev);
    }
  }

  private async reverseGeocodeLocation(lat: number, lng: number, prev?: { lat: number; lng: number } | null): Promise<void> {
    const result = await reverseGeocodeNepal(lat, lng);
    if (!result.insideNepal) {
      const fallback = prev || NEPAL_DEFAULT_COORDS;
      this.ngZone.run(() => {
        this.newLatLng = { ...fallback };
        if (this.marker) this.marker.setLatLng([fallback.lat, fallback.lng]);
        if (this.expandedMarker) this.expandedMarker.setLatLng([fallback.lat, fallback.lng]);
        if (this.map) this.map.setView([fallback.lat, fallback.lng], 15);
        if (this.expandedMap) this.expandedMap.setView([fallback.lat, fallback.lng], 15);
      });
      return;
    }
    if (result.displayName && this.company) {
      this.ngZone.run(() => {
        if (this.company) {
          this.company.location = result.displayName!;
        }
      });
    }
  }

  async searchLocation(): Promise<void> {
    const q = (this.mapSearchQuery || '').trim();
    if (!q) return;
    this.isSearchingMap = true;
    try {
      const result = await searchNepalLocation(q);
      if (result) {
        this.moveMarker(result.lat, result.lng, false);
        if (this.company && result.displayName) {
          this.company.location = result.displayName;
        }
        if (this.map) this.map.setView([result.lat, result.lng], 15);
        if (this.expandedMap) this.expandedMap.setView([result.lat, result.lng], 15);
      }
    } catch (err) {
      console.error('Location search failed', err);
    } finally {
      this.isSearchingMap = false;
    }
  }

  toggleMapExpand(): void {
    this.isMapExpanded = !this.isMapExpanded;
    if (this.isMapExpanded) {
      setTimeout(() => this.initExpandedLeaflet(), 50);
    } else {
      try {
        if (this.expandedMap) {
          this.expandedMap.off();
          this.expandedMap.remove();
          this.expandedMap = null;
          this.expandedMarker = null;
        }
      } catch { }
      if (this.map && this.newLatLng) {
        this.map.setView([this.newLatLng.lat, this.newLatLng.lng], this.map.getZoom() || 15);
        if (this.marker) this.marker.setLatLng([this.newLatLng.lat, this.newLatLng.lng]);
        setTimeout(() => { try { this.map.invalidateSize(); } catch { } }, 50);
      }
    }
  }

  private async initExpandedLeaflet(): Promise<void> {
    const container = this.expandedMapContainer?.nativeElement;
    if (!container) return;
    if (!this.leaflet) {
      try {
        const Lmod = await import('leaflet');
        this.leaflet = Lmod.default || Lmod;
      } catch {
        await this.loadLeafletFromCDN();
        this.leaflet = (window as any).L;
      }
    }
    const L = this.leaflet;
    const coords = this.newLatLng || { lat: 27.7172, lng: 85.324 };

    this.expandedMap = L.map(container, { center: [coords.lat, coords.lng], zoom: 15 });
    L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', {
      attribution: '&copy; OpenStreetMap contributors'
    }).addTo(this.expandedMap);

    this.expandedMarker = L.marker([coords.lat, coords.lng], { draggable: true }).addTo(this.expandedMap);
    this.expandedMarker.on('dragend', () => {
      const p = this.expandedMarker.getLatLng();
      this.ngZone.run(() => this.moveMarker(p.lat, p.lng, true));
    });
    this.expandedMap.on('click', (e: any) => {
      this.ngZone.run(() => this.moveMarker(e.latlng.lat, e.latlng.lng, true));
    });
    setTimeout(() => { try { this.expandedMap.invalidateSize(); } catch { } }, 100);
  }

  private loadLeafletFromCDN(): Promise<void> {
    return new Promise((resolve, reject) => {

      if (!document.querySelector('link[data-leaflet-cdn]')) {
        const link = document.createElement('link');
        link.rel = 'stylesheet';
        link.href = 'https://unpkg.com/leaflet@1.9.4/dist/leaflet.css';
        link.setAttribute('data-leaflet-cdn', '1');

        document.head.appendChild(link);
      }

      if ((window as any).L) {
        resolve();
        return;
      }

      const script = document.createElement('script');

      script.src = 'https://unpkg.com/leaflet@1.9.4/dist/leaflet.js';
      script.async = true;
      script.setAttribute('data-leaflet-cdn', '1');

      script.onload = () => resolve();
      script.onerror = () => reject(new Error('Failed to load Leaflet'));

      document.body.appendChild(script);
    });
  }
  downloadDocument(fileName?: string): void {
    if (!fileName) return;

    const url = this.getImageUrl(fileName);

    const link = document.createElement('a');
    link.href = url;
    link.download = fileName;
    link.target = '_blank';

    document.body.appendChild(link);
    link.click();
    document.body.removeChild(link);
  }

  /* ---------------------- ROLE CHECK & CATEGORIES ---------------------- */

  checkUserRole(): void {
    const claimsStr = localStorage.getItem('userClaims') || sessionStorage.getItem('userClaims');
    if (claimsStr) {
      try {
        const claims = JSON.parse(claimsStr);
        const roleKey = 'http://schemas.microsoft.com/ws/2008/06/identity/claims/role';
        const roleVal = claims[roleKey] || claims['role'];
        let roles: string[] = [];
        if (Array.isArray(roleVal)) {
          roles = roleVal;
        } else if (typeof roleVal === 'string') {
          roles = [roleVal];
        }

        const cType = (claims['company_type'] || claims['companyType'] || '').toString().toUpperCase();
        this.isAdminUser = cType === 'ADMIN' || roles.some(r => r.toLowerCase() === 'sadmin');
        this.canEditProfile = this.isAdminUser || roles.some(r => {
          const rLower = r.toLowerCase();
          return rLower === 'admin' || rLower === 'cadmin' || rLower.startsWith('admin_') || rLower.startsWith('cadmin_');
        });
        
        this.isAuthorizedToEditCategories = roles.some(r => {
          const rLower = r.toLowerCase();
          return rLower === 'sadmin' || rLower === 'cadmin' || rLower.startsWith('cadmin_');
        });
      } catch (e) {
        console.error('Error parsing user claims', e);
      }
    }
  }

  loadCategories(): void {
    this.companyService.getCategories().subscribe({
      next: (res: any) => {
        this.categories = res || [];
        this.nestedCategories = this.flattenCategories(this.categories);
        this.updateDisabledCategories();
      },
      error: (err) => {
        console.error('Failed to load categories:', err);
      }
    });
  }

  flattenCategories(categories: Category[], depth = 0): Category[] {
    const result: Category[] = [];
    for (const cat of categories) {
      result.push({ ...cat, depth });
      if (cat.children && cat.children.length > 0) {
        result.push(...this.flattenCategories(cat.children, depth + 1));
      }
    }
    return result;
  }

  onCategoryChange(): void {
    const newSelected = [...this.selectedCategoryIds];
    for (const id of this.selectedCategoryIds) {
      this.removeDescendants(id, newSelected);
    }
    this.selectedCategoryIds = newSelected;
    this.updateDisabledCategories();
  }

  removeDescendants(parentId: number, selectedList: number[]): void {
    const children = this.nestedCategories.filter(c => c.parentId === parentId);
    for (const child of children) {
      const idx = selectedList.indexOf(child.id);
      if (idx > -1) {
        selectedList.splice(idx, 1);
      }
      this.removeDescendants(child.id, selectedList);
    }
  }

  updateDisabledCategories(): void {
    this.nestedCategories = this.nestedCategories.map(cat => {
      let isDisabled = false;
      let parentId = cat.parentId;
      while (parentId) {
        if (this.selectedCategoryIds.includes(parentId)) {
          isDisabled = true;
          break;
        }
        const parent = this.nestedCategories.find(c => c.id === parentId);
        parentId = parent ? parent.parentId : null;
      }
      return { ...cat, disabled: isDisabled };
    });
  }

  onMultiCategoriesChanged(ids: number[]): void {
    this.selectedCategoryIds = (ids || []).map(Number);
  }

  getCategoryName(id: number): string {
    const findPath = (cats: Category[], trail: string[] = []): string[] | null => {
      for (const cat of cats) {
        const nextTrail = [...trail, cat.name];
        if (Number(cat.id) === Number(id)) return nextTrail;
        if (cat.children && cat.children.length > 0) {
          const found = findPath(cat.children, nextTrail);
          if (found) return found;
        }
      }
      return null;
    };
    const path = findPath(this.categories);
    if (path && path.length > 0) {
      return path.join(':');
    }
    const cat = this.nestedCategories.find(c => Number(c.id) === Number(id));
    return cat ? cat.name : `Category ${id}`;
  }

  /* ---------------------- CREDIT HISTORY ---------------------- */

  loadCreditHistoryTop10(): void {
    if (!this.companyId) return;
    this.companyService.getCreditHistory(this.companyId, 10).subscribe({
      next: (res: any) => {
        const list = res?.result?.data ?? res?.data ?? res?.result ?? res;
        this.creditHistoryTop10 = Array.isArray(list) ? list : [];
      },
      error: () => {
        this.creditHistoryTop10 = [];
      }
    });
  }

  openFullCreditHistory(): void {
    if (!this.companyId) return;
    this.showFullCreditHistoryModal = true;
    this.loadingFullCreditHistory = true;
    this.companyService.getCreditHistory(this.companyId).subscribe({
      next: (res: any) => {
        const list = res?.result?.data ?? res?.data ?? res?.result ?? res;
        this.fullCreditHistory = Array.isArray(list) ? list : [];
        this.loadingFullCreditHistory = false;
      },
      error: () => {
        this.fullCreditHistory = [];
        this.loadingFullCreditHistory = false;
      }
    });
  }

  closeFullCreditHistory(): void {
    this.showFullCreditHistoryModal = false;
  }

  /* ---------------------- CLOSE POPUP ---------------------- */

  closePopup(): void {
    this.close.emit();
  }
}