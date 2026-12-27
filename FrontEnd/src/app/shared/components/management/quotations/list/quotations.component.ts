import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import * as L from 'leaflet';
import Swal from 'sweetalert2';

import { QuotationService } from '../../../../services/management/management.service';
import { environment } from '../../../../../../environments/environment';
import { BuyersRequestsComponent } from '../BuyersRequests/buyers-requests.component';

@Component({
  selector: 'app-quotations',
  standalone: true,
  imports: [CommonModule, FormsModule, BuyersRequestsComponent],
  templateUrl: './quotations.component.html',
  styleUrls: ['./quotations.component.css']
})
export class QuotationsComponent implements OnInit {
  // --- INBOX / DASHBOARD STATE ---
  rawItems: any[] = [];
  groupedRequests: any[] = [];
  loading = true;
  sellerCompanyId = 2; // Hardcoded for test sessions

  // --- FILTERS STATE ---
  searchQuery: string = '';
  showFavoritesOnly: boolean = false;
  selectedLocation: string = 'All Locations';
  favoritesMap = new Set<string>();

  // --- PRICING EDITOR STATE ---
  selectedRequest: any = null;
  expandedOrderNumber: string | null = null;
  expandedSentQuoteId: number | null = null;

  toggleRequestExpand(req: any) {
    this.expandedOrderNumber = this.expandedOrderNumber === req.orderNumber ? null : req.orderNumber;
  }

  toggleSentQuoteExpand(q: any) {
    this.expandedSentQuoteId = this.expandedSentQuoteId === q.quoteId ? null : q.quoteId;
  }

  onQuoteQuantityChange(item: any, value: any, inputEl?: HTMLInputElement) {
    const maxQty = Number(item.requestedQuantity) || 0;
    let num = Number(value);
    if (isNaN(num) || num < 0) {
      num = 0;
    } else if (maxQty > 0 && num > maxQty) {
      num = maxQty;
    }
    item.quoteQuantity = num;
    if (inputEl && String(inputEl.value) !== String(num)) {
      inputEl.value = String(num);
    }
  }
  quoteExpiryDate: string = '';
  deliveryCharge: number = 0;
  notes: string = '';
  submitting = false;
  private map: L.Map | undefined;

  // --- TABS & HISTORY STATE ---
  activeTab: 'pending' | 'sent' | 'buyers-requests' = 'pending';
  viewMode: 'list' | 'grid' | 'table' = 'list';
  sentStatusFilter: 'all' | 'open' | 'approved' | 'rejected' | 'other_approved' = 'all';
  sentQuotations: any[] = [];
  groupedSentQuotations: any[] = [];

  constructor(private mgtService: QuotationService) { }

  ngOnInit() {
    this.loadRequests();
  }

  // ===================================
  // 1. TABS SYSTEM
  // ===================================
  switchTab(tab: 'pending' | 'sent' | 'buyers-requests') {
    this.activeTab = tab;
    this.selectedRequest = null;
    if (tab === 'pending') {
      this.loadRequests();
    } else if (tab === 'sent') {
      this.loadSentHistory();
    } else {
      this.loading = false;
    }
  }

  // ===================================
  // 2. INBOX LIST LOGIC
  // ===================================
  loadRequests() {
    const tokenString = localStorage.getItem('userClaims') || sessionStorage.getItem('userClaims');
    if (tokenString) {
      const token = JSON.parse(tokenString);
      this.sellerCompanyId = +token.company_id;
    }
    this.loading = true;
    this.mgtService.getSellerRequests(this.sellerCompanyId).subscribe({
      next: (res) => {
        this.rawItems = (res.data || res.result || res) as any[];

        // Group by orderNumber or fallback to REQ-orderId
        // Deduplicate raw rows first by orderItemId to guard against JOIN-inflated SP results
        const seenItemIds = new Set<any>();
        const dedupedItems = this.rawItems.filter((item: any) => {
          const key = item.orderItemId ?? `${item.orderId}_${item.productId}`;
          if (seenItemIds.has(key)) return false;
          seenItemIds.add(key);
          return true;
        });

        const groups = dedupedItems.reduce((acc: any, item: any) => {
          const num = item.orderNumber || 'REQ-' + item.orderId;
          if (!acc[num]) {
            acc[num] = {
              orderNumber: num,
              orderId: item.orderId,
              createdAt: item.createdAt,
              shippingAddress: item.shippingAddress || 'Store Pickup',
              googleMapLocation: item.googleMapLocation,
              status: item.status || 'PENDING',
              isNew: !item.quotedBy, // Mark as new if not quoted yet
              items: []
            };
          }
          acc[num].items.push(item);
          return acc;
        }, {});

        this.groupedRequests = Object.values(groups);
        this.loading = false;
      },
      error: (err) => {
        console.error('Error loading seller requests:', err);
        this.loading = false;
      }
    });
  }

  // Get list of requests filtered by Search, Location, and Favorites
  get filteredRequests(): any[] {
    return this.groupedRequests.filter((req: any) => {
      // 1. Search Query matches ID or Location
      const query = this.searchQuery?.trim().toLowerCase();
      const matchesSearch = !query ||
        req.orderNumber?.toLowerCase().includes(query) ||
        req.shippingAddress?.toLowerCase().includes(query);

      // 2. Favorites check
      const matchesFavorites = !this.showFavoritesOnly || this.favoritesMap.has(req.orderNumber);

      // 3. Location dropdown filter
      const matchesLocation = this.selectedLocation === 'All Locations' ||
        req.shippingAddress?.toLowerCase().includes(this.selectedLocation.toLowerCase());

      return matchesSearch && matchesFavorites && matchesLocation;
    });
  }

  // Get locations list for filter dropdown dynamically extracted from orders shippingAddress
  get locations(): string[] {
    const list = new Set(['All Locations']);
    this.groupedRequests.forEach((req: any) => {
      if (req.shippingAddress) {
        if (req.shippingAddress.includes(',')) {
          const parts = req.shippingAddress.split(',');
          if (parts.length > 1) {
            let cityPart = parts[1].trim();
            if (cityPart.includes('(')) {
              cityPart = cityPart.split('(')[0].trim();
            }
            if (cityPart.includes('-')) {
              cityPart = cityPart.split('-')[0].trim();
            }
            if (cityPart) {
              list.add(cityPart);
            }
          }
        } else {
          list.add(req.shippingAddress);
        }
      }
    });
    return Array.from(list);
  }

  toggleFavorite(orderNumber: string, event: MouseEvent) {
    event.stopPropagation();
    if (this.favoritesMap.has(orderNumber)) {
      this.favoritesMap.delete(orderNumber);
    } else {
      this.favoritesMap.add(orderNumber);
    }
  }

  isFavorited(orderNumber: string): boolean {
    return this.favoritesMap.has(orderNumber);
  }

  getImageUrl(imageName: string): string {
    return imageName
      ? `${environment.apiBaseUrl}/api/CompanyFile?fileName=${encodeURIComponent(imageName)}`
      : 'assets/images/no-image.png';
  }

  // ===================================
  // 3. SENT HISTORY LOGIC
  // ===================================
  loadSentHistory() {
    const tokenString = localStorage.getItem('userClaims') || sessionStorage.getItem('userClaims');
    if (tokenString) {
      const token = JSON.parse(tokenString);
      this.sellerCompanyId = +token.company_id;
    }
    this.loading = true;
    this.mgtService.getSentQuotations(this.sellerCompanyId).subscribe({
      next: (res) => {
        this.sentQuotations = (res.data || res.result || res) as any[];
        const map = new Map<number, any>();
        for (const row of this.sentQuotations) {
          const qid = row.quoteId;
          if (!map.has(qid)) {
            map.set(qid, {
              quoteId: qid,
              quoteNumber: row.quoteNumber,
              orderId: row.orderId,
              orderNumber: row.orderNumber || (row.orderId ? `ORD-${row.orderId}` : `QT-${qid}`),
              shippingAddress: row.shippingAddress || 'Store Pickup',
              deliveryCharge: Number(row.deliveryCharge) || 0,
              status: (row.status || 'open').toLowerCase(),
              createdAt: row.createdAt,
              items: []
            });
          }
          map.get(qid).items.push({
            productName: row.productName,
            quotedQuantity: Number(row.quotedQuantity) || 0,
            unitRate: Number(row.unitRate) || 0,
            totalAmount: Number(row.totalAmount) || 0,
            itemNote: row.itemNote || ''
          });
        }
        this.groupedSentQuotations = Array.from(map.values());
        this.loading = false;
      },
      error: (err) => {
        console.error('Error loading seller requests:', err);
        this.loading = false;
      }
    });
  }

  get filteredSentQuotations(): any[] {
    const query = this.searchQuery?.trim().toLowerCase();
    return this.groupedSentQuotations.filter(q => {
      const matchesStatus = this.sentStatusFilter === 'all' || q.status === this.sentStatusFilter;
      const matchesSearch = !query ||
        q.orderNumber?.toLowerCase().includes(query) ||
        q.quoteNumber?.toLowerCase().includes(query) ||
        q.shippingAddress?.toLowerCase().includes(query);
      return matchesStatus && matchesSearch;
    });
  }

  getSentQuoteTotal(q: any): number {
    const itemsSum = (q.items || []).reduce((s: number, i: any) => s + (Number(i.totalAmount) || 0), 0);
    return itemsSum + (Number(q.deliveryCharge) || 0);
  }

  draftSavedMessage: string | null = null;

  // ===================================
  // 4. PRICING EDITOR LOGIC
  // ===================================
  openPricingEditor(request: any) {
    this.selectedRequest = request;
    this.draftSavedMessage = null;

    // Set default expiry date (today + 7 days)
    const expiry = new Date();
    expiry.setDate(expiry.getDate() + 7);
    this.quoteExpiryDate = expiry.toISOString().split('T')[0];

    // Initialize editable pricing fields
    this.selectedRequest.items.forEach((item: any) => {
      item.unitRate = item.unitRate || null;
      item.hasVat = item.hasVat || false;
      item.quoteQuantity = item.requestedQuantity;
      item.note = item.note || '';
      item.selected = true;
    });

    this.deliveryCharge = request.deliveryCharge || 0;
    this.notes = request.notes || '';

    // Check if draft exists in local storage
    const draftKey = 'draft_quote_' + request.orderNumber;
    const savedDraftStr = localStorage.getItem(draftKey);
    if (savedDraftStr) {
      try {
        const savedDraft = JSON.parse(savedDraftStr);
        this.deliveryCharge = savedDraft.deliveryCharge ?? 0;
        this.notes = savedDraft.notes ?? '';
        if (savedDraft.quoteExpiryDate) this.quoteExpiryDate = savedDraft.quoteExpiryDate;
        if (savedDraft.items && Array.isArray(savedDraft.items)) {
          this.selectedRequest.items.forEach((item: any) => {
            const savedItem = savedDraft.items.find((si: any) => si.orderItemId === item.orderItemId || si.productId === item.productId);
            if (savedItem) {
              item.unitRate = savedItem.unitRate;
              item.hasVat = savedItem.hasVat;
              if (savedItem.quoteQuantity) item.quoteQuantity = savedItem.quoteQuantity;
              if (savedItem.note !== undefined) item.note = savedItem.note;
              if (savedItem.selected !== undefined) item.selected = savedItem.selected;
            }
          });
        }
        this.draftSavedMessage = 'Draft restored from previous save';
        setTimeout(() => this.draftSavedMessage = null, 4000);
      } catch (e) {
        console.error('Error restoring draft:', e);
      }
    }

    setTimeout(() => { this.initMap(); }, 150);
  }

  saveDraft() {
    if (!this.selectedRequest) return;
    const draftKey = 'draft_quote_' + this.selectedRequest.orderNumber;
    const draftData = {
      orderNumber: this.selectedRequest.orderNumber,
      deliveryCharge: this.deliveryCharge,
      notes: this.notes,
      quoteExpiryDate: this.quoteExpiryDate,
      items: this.selectedRequest.items.map((i: any) => ({
        orderItemId: i.orderItemId,
        productId: i.productId,
        unitRate: i.unitRate,
        hasVat: i.hasVat,
        quoteQuantity: i.quoteQuantity,
        note: i.note || '',
        selected: i.selected
      }))
    };
    localStorage.setItem(draftKey, JSON.stringify(draftData));
    this.draftSavedMessage = 'Quotation draft saved successfully!';
    setTimeout(() => this.draftSavedMessage = null, 4000);
  }

  closePricingEditor() {
    this.selectedRequest = null;
    this.draftSavedMessage = null;
    if (this.map) {
      this.map.remove();
      this.map = undefined;
    }
  }

  initMap() {
    if (this.selectedRequest && this.selectedRequest.googleMapLocation && document.getElementById('quoteMap')) {
      const parts = this.selectedRequest.googleMapLocation.split(',');
      const lat = parseFloat(parts[0]);
      const lng = parseFloat(parts[1]);

      this.map = L.map('quoteMap').setView([lat, lng], 14);
      L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png').addTo(this.map);

      const icon = L.icon({
        iconUrl: 'https://unpkg.com/leaflet@1.9.4/dist/images/marker-icon.png',
        shadowUrl: 'https://unpkg.com/leaflet@1.9.4/dist/images/marker-shadow.png',
        iconSize: [25, 41], iconAnchor: [12, 41]
      });

      L.marker([lat, lng], { icon, draggable: false }).addTo(this.map);
    }
  }

  get allQuoteItemsSelected(): boolean {
    return !!this.selectedRequest?.items?.length && this.selectedRequest.items.every((i: any) => i.selected);
  }

  get selectedQuoteItemsCount(): number {
    return (this.selectedRequest?.items || []).filter((i: any) => i.selected).length;
  }

  toggleAllQuoteItems(checked: boolean) {
    if (!this.selectedRequest?.items) return;
    this.selectedRequest.items.forEach((i: any) => (i.selected = checked));
  }

  // Calculation properties
  getItemSubtotal(item: any): number {
    if (!item.selected) return 0;
    return (item.quoteQuantity || 0) * (item.unitRate || 0);
  }

  get baseValue(): number {
    if (!this.selectedRequest) return 0;
    return this.selectedRequest.items.reduce((sum: number, item: any) => {
      return sum + this.getItemSubtotal(item);
    }, 0);
  }

  get totalVat(): number {
    if (!this.selectedRequest) return 0;
    return this.selectedRequest.items.reduce((sum: number, item: any) => {
      if (item.selected && item.hasVat) {
        return sum + (this.getItemSubtotal(item) * 0.13);
      }
      return sum;
    }, 0);
  }

  get grandTotal(): number {
    return this.baseValue + this.totalVat + (this.deliveryCharge || 0);
  }

  submitFinalQuote() {
    const selectedItems = (this.selectedRequest?.items || []).filter((i: any) => i.selected);
    if (selectedItems.length === 0) {
      Swal.fire('Select Product', 'Please select at least one product to quote.', 'warning');
      return;
    }

    const missingRates = selectedItems.some((i: any) => !i.unitRate || i.unitRate <= 0);
    if (missingRates) {
      Swal.fire('Invalid Rate', 'Please enter a valid Unit Rate for all selected products before submitting.', 'warning');
      return;
    }

    const invalidQuantities = selectedItems.some((i: any) => !i.quoteQuantity || i.quoteQuantity <= 0 || i.quoteQuantity > i.requestedQuantity);
    if (invalidQuantities) {
      Swal.fire('Invalid Quantity', 'Please enter a valid Quantity (between 1 and the maximum requested amount) for all selected products.', 'warning');
      return;
    }

    this.submitting = true;

    const itemsArr = selectedItems.map((i: any) => ({
      orderId: i.orderId,
      orderItemId: i.orderItemId,
      productId: i.productId,
      quantity: i.quoteQuantity,
      unitRate: i.unitRate,
      note: i.note || ''
    }));

    const payload = {
      quotedBy: this.sellerCompanyId,
      deliveryCharge: this.deliveryCharge || 0,
      notes: this.notes,
      items: itemsArr
    };

    this.mgtService.submitBulkQuote(payload).subscribe({
      next: () => {
        if (this.selectedRequest?.orderNumber) {
          localStorage.removeItem('draft_quote_' + this.selectedRequest.orderNumber);
        }
        this.submitting = false;
        this.closePricingEditor();
        this.loadRequests(); // Refresh inbox list
      },
      error: (err) => {
        this.submitting = false;
        const msg = err?.error?.message || err?.message || 'Error submitting quotation. Please try again.';
        Swal.fire('Cannot Submit Quotation', msg, 'warning');
      }
    });
  }
}
