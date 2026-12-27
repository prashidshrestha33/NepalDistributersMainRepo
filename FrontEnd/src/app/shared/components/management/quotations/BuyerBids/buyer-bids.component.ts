import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import Swal from 'sweetalert2';
import { QuotationService, OrderService } from '../../../../services/management/management.service';

@Component({
  selector: 'app-buyer-bids',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './buyer-bids.component.html',
  styleUrls: ['./buyer-bids.component.css']
})
export class BuyerBidsComponent implements OnInit {
  activeTab: 'my-orders' | 'inbox' | 'seller-requests' | 'history' = 'my-orders';
  viewMode: 'list' | 'grid' | 'table' = 'list';

  // Company orders list
  myOrders: any[] = [];
  expandedMyOrderId: number | null = null;
  orderItemsMap = new Map<number, any[]>();
  loadingOrderItems = new Set<number>();

  // Flat rows from API, grouped into order cards
  inboxOrders: any[] = [];   // Array of { orderId, orderNumber, orderCreatedAt, quotes: [...] }
  historyOrders: any[] = [];
  sellerRequests: any[] = [];

  loading = false;
  error: string | null = null;
  successMessage: string | null = null;
  errorMessage: string | null = null;

  // Track which order card is expanded (by orderId)
  expandedOrderId: number | null = null;
  expandedSellerRequestId: number | null = null;

  buyerCompanyId = 0;

  constructor(
    private mgtService: QuotationService,
    private orderService: OrderService,
    private router: Router
  ) { }

  ngOnInit() {
    const tokenString = localStorage.getItem('userClaims') || sessionStorage.getItem('userClaims');
    if (tokenString) {
      const token = JSON.parse(tokenString);
      this.buyerCompanyId = +token.company_id;
    }
    this.loadDashboard();
  }

  loadDashboard() {
    this.loading = true;
    this.error = null;

    this.orderService.getOrders().subscribe({
      next: (orders: any) => {
        const list = Array.isArray(orders) ? orders : (orders?.result || orders?.data || []);
        this.myOrders = (list || []).map((o: any) => this.normalizeRow(o));
      },
      error: (err) => {
        console.error('Error loading company orders:', err);
      }
    });

    this.mgtService.getBuyerQuotations(this.buyerCompanyId).subscribe({
      next: (res: any) => {
        const data = res.data || res.result || res;

        // Handle both PascalCase (C# default) and camelCase serialization
        const inboxRows: any[] = data?.inbox || data?.Inbox || [];
        const historyRows: any[] = data?.history || data?.History || [];

        this.inboxOrders = this.groupRowsByOrder(inboxRows);
        this.historyOrders = this.groupRowsByOrder(historyRows);

        // Auto-expand first order
        if (this.inboxOrders.length > 0) {
          this.expandedOrderId = this.inboxOrders[0].orderId;
        }

        this.loading = false;
      },
      error: (err) => {
        console.error('Error loading buyer bids:', err);
        this.error = 'Failed to load quotations. Please try again.';
        this.loading = false;
      }
    });

    this.mgtService.getBuyerCustomRequestsForBuyer().subscribe({
      next: (res: any) => {
        const list = res?.data || res?.result || res || [];
        this.sellerRequests = Array.isArray(list) ? list : [];
      },
      error: (err) => {
        console.error('Error loading seller requests:', err);
      }
    });
  }

  get pendingSellerRequestsCount(): number {
    return this.sellerRequests.filter(r => r.status === 'pending_buyer_approval').length;
  }

  getSellerRequestTotal(req: any): number {
    const itemsSum = (req.items || []).reduce((sum: number, i: any) => sum + (Number(i.lineTotal) || 0), 0);
    return itemsSum + (Number(req.deliveryCharge) || 0);
  }

  async approveSellerRequest(req: any) {
    const confirmRes = await Swal.fire({
      title: 'Approve Updated Delivery?',
      text: `Confirm order with updated delivery charge Rs ${Number(req.deliveryCharge || 0).toFixed(2)}?`,
      icon: 'question',
      showCancelButton: true,
      confirmButtonColor: '#0d9488',
      cancelButtonColor: '#64748b',
      confirmButtonText: 'Yes, Approve'
    });
    if (!confirmRes.isConfirmed) return;

    this.mgtService.buyerApproveCustomRequest(req.requestId).subscribe({
      next: () => {
        Swal.fire({
          title: 'Confirmed!',
          text: 'Order confirmed! Redirecting to track order...',
          icon: 'success',
          timer: 1500,
          showConfirmButton: false
        }).then(() => {
          this.router.navigate(['/management/orders/track', req.orderId]);
        });
      },
      error: (err) => {
        console.error(err);
        Swal.fire('Error', err?.error?.message || 'Failed to approve request.', 'error');
      }
    });
  }

  async rejectSellerRequest(req: any) {
    const confirmRes = await Swal.fire({
      title: 'Reject Seller Request?',
      text: 'Are you sure you want to reject this updated delivery charge?',
      icon: 'warning',
      showCancelButton: true,
      confirmButtonColor: '#e11d48',
      cancelButtonColor: '#64748b',
      confirmButtonText: 'Yes, Reject'
    });
    if (!confirmRes.isConfirmed) return;

    this.mgtService.buyerRejectCustomRequest(req.requestId).subscribe({
      next: () => {
        Swal.fire('Rejected', 'Seller request rejected.', 'success');
        this.loadDashboard();
      },
      error: (err) => {
        console.error(err);
        Swal.fire('Error', err?.error?.message || 'Failed to reject request.', 'error');
      }
    });
  }

  /**
   * Converts all top-level keys of a row object to camelCase.
   * Handles both PascalCase (C# default) and camelCase (configured) responses.
   */
  private normalizeRow(row: any): any {
    const result: any = {};
    for (const key of Object.keys(row)) {
      const camel = key.charAt(0).toLowerCase() + key.slice(1);
      result[camel] = row[key];
    }
    return result;
  }

  /**
   * Groups flat rows (one per quote_item) into:
   * [{ orderId, orderNumber, orderCreatedAt, quotes: [{ quoteId, quoteNumber, deliveryCharge, items: [...] }] }]
   */
  groupRowsByOrder(rows: any[]): any[] {
    const orderMap = new Map<any, any>();

    for (const raw of rows) {
      const row = this.normalizeRow(raw); // normalize casing
      const orderKey = row.orderId ?? row.quoteId;

      // --- Order level ---
      if (!orderMap.has(orderKey)) {
        const matchedOrder = this.myOrders.find(o => Number(o.id) === Number(row.orderId));
        orderMap.set(orderKey, {
          orderId: row.orderId ?? row.quoteId,
          orderNumber: row.orderNumber || matchedOrder?.orderNumber || (row.orderId ? `ORD-${row.orderId}` : `QT-${row.quoteId}`),
          orderCreatedAt: row.orderCreatedAt || matchedOrder?.createdAt || row.createdAt,
          quotes: new Map<number, any>()
        });
      }
      const order = orderMap.get(orderKey)!;

      // --- Quote level ---
      if (!order.quotes.has(row.quoteId)) {
        order.quotes.set(row.quoteId, {
          quoteId: row.quoteId,
          quoteNumber: row.quoteNumber,
          deliveryCharge: row.deliveryCharge,
          quoteStatus: row.quoteStatus || row.status,
          quoteCreatedAt: row.quoteCreatedAt || row.createdAt,
          items: []
        });
      }
      const quote = order.quotes.get(row.quoteId)!;

      // --- Item level ---
      const qty = Number(row.quotedQuantity) || 1;
      quote.items.push({
        quoteItemId: row.quoteItemId,
        productId: row.productId,
        productName: row.productName,
        quotedQuantity: qty,
        customQuantity: qty,
        selected: true,
        unitRate: row.unitRate,
        totalAmount: row.totalAmount,
        itemNote: row.itemNote || ''
      });
    }

    // Convert maps to arrays for template iteration, sorted by lowest total price first
    return Array.from(orderMap.values()).map(o => ({
      ...o,
      quotes: Array.from(o.quotes.values()).sort(
        (a: any, b: any) => this.getSelectedQuoteTotal(a) - this.getSelectedQuoteTotal(b)
      )
    }));
  }

  isBestPriceQuote(order: any, quote: any): boolean {
    const quotes = order?.quotes || [];
    if (quotes.length === 0) return false;
    const minTotal = Math.min(...quotes.map((q: any) => this.getSelectedQuoteTotal(q)));
    return this.getSelectedQuoteTotal(quote) === minTotal;
  }

  hasSelectedQuoteItems(quote: any): boolean {
    return (quote.items || []).some((i: any) => i.selected);
  }

  isCustomQuoteSelection(quote: any): boolean {
    const items = quote.items || [];
    const anyUnselected = items.some((i: any) => !i.selected);
    const anyQtyChanged = items.some((i: any) => i.selected && Number(i.customQuantity) !== Number(i.quotedQuantity));
    return anyUnselected || anyQtyChanged;
  }

  getSelectedQuoteTotal(quote: any): number {
    const itemsSum = (quote.items || []).reduce((sum: number, i: any) => {
      if (!i.selected) return sum;
      return sum + ((Number(i.customQuantity) || 0) * (Number(i.unitRate) || 0));
    }, 0);
    return itemsSum + (Number(quote.deliveryCharge) || 0);
  }

  getPendingCustomRequest(quoteId: number): any | null {
    return this.sellerRequests.find(
      r => Number(r.quoteId) === Number(quoteId) && r.status === 'pending_seller_approval'
    ) || null;
  }

  hasUnchangedPendingRequest(quote: any): boolean {
    const pending = this.getPendingCustomRequest(quote.quoteId);
    if (!pending) return false;
    const selected = (quote.items || [])
      .filter((i: any) => i.selected)
      .map((i: any) => `${Number(i.productId)}:${Number(i.customQuantity)}`)
      .sort();
    const existing = (pending.items || [])
      .map((i: any) => `${Number(i.productId)}:${Number(i.requestedQuantity)}`)
      .sort();
    if (selected.length !== existing.length) return false;
    return selected.every((val: string, idx: number) => val === existing[idx]);
  }

  submittingRequestQuoteId: number | null = null;

  async acceptOrRequestQuote(quote: any, orderId: number) {
    if (this.submittingRequestQuoteId === quote.quoteId) return;

    const selectedItems = (quote.items || []).filter((i: any) => i.selected);
    if (selectedItems.length === 0) {
      this.errorMessage = 'Please select at least one product.';
      return;
    }

    if (!this.isCustomQuoteSelection(quote)) {
      this.approveQuote(quote.quoteId, orderId);
      return;
    }

    if (this.hasUnchangedPendingRequest(quote)) {
      Swal.fire({
        title: 'Already Sent',
        text: 'This exact request is already in Seller Requests awaiting seller action. Change quantity or items to update it.',
        icon: 'info',
        confirmButtonColor: '#0d9488'
      });
      return;
    }

    const invalidQty = selectedItems.some((i: any) => !i.customQuantity || Number(i.customQuantity) <= 0);
    if (invalidQty) {
      this.errorMessage = 'Please enter a valid quantity for all selected products.';
      return;
    }

    const confirmRes = await Swal.fire({
      title: 'Send Custom Request?',
      text: 'Send this custom/partial item selection to the seller for approval?',
      icon: 'question',
      showCancelButton: true,
      confirmButtonColor: '#0d9488',
      cancelButtonColor: '#64748b',
      confirmButtonText: 'Yes, Send Request'
    });
    if (!confirmRes.isConfirmed) return;

    this.successMessage = null;
    this.errorMessage = null;

    const payload = {
      quoteId: quote.quoteId,
      orderId: orderId || 0,
      buyerCompanyId: this.buyerCompanyId,
      notes: 'Custom item selection by buyer',
      items: selectedItems.map((i: any) => ({
        productId: i.productId || 0,
        productName: i.productName,
        quantity: Number(i.customQuantity),
        unitRate: Number(i.unitRate)
      }))
    };

    this.submittingRequestQuoteId = quote.quoteId;
    this.mgtService.submitBuyerCustomRequest(payload).subscribe({
      next: (res: any) => {
        this.submittingRequestQuoteId = null;
        this.loadDashboard();
        Swal.fire({
          title: res?.outcome === 'updated' ? 'Request Updated!' : 'Sent!',
          text: res?.message || 'Custom request sent to the seller for approval.',
          icon: 'success',
          confirmButtonColor: '#0d9488'
        }).then(() => {
          this.switchTab('seller-requests');
        });
      },
      error: (err) => {
        this.submittingRequestQuoteId = null;
        console.error(err);
        const msg = err?.error?.message || 'Failed to send custom request. Please try again.';
        Swal.fire({
          title: err?.status === 409 ? 'Already Sent' : 'Failed',
          text: msg,
          icon: err?.status === 409 ? 'info' : 'error',
          confirmButtonColor: '#0d9488'
        });
      }
    });
  }

  toggleOrder(orderId: number) {
    this.expandedOrderId = this.expandedOrderId === orderId ? null : orderId;
  }

  toggleSellerRequest(requestId: number) {
    this.expandedSellerRequestId = this.expandedSellerRequestId === requestId ? null : requestId;
  }

  toggleMyOrder(orderId: number) {
    if (this.expandedMyOrderId === orderId) {
      this.expandedMyOrderId = null;
      return;
    }
    this.expandedMyOrderId = orderId;
    if (!this.orderItemsMap.has(orderId) && !this.loadingOrderItems.has(orderId)) {
      this.loadingOrderItems.add(orderId);
      this.orderService.getOrderById(orderId).subscribe({
        next: (res: any) => {
          const data = res?.result || res?.data || res;
          const items = data?.items || data?.Items || [];
          this.orderItemsMap.set(orderId, items.map((i: any) => this.normalizeRow(i)));
          this.loadingOrderItems.delete(orderId);
        },
        error: () => {
          this.loadingOrderItems.delete(orderId);
        }
      });
    }
  }

  getOrderBidCount(orderId: number): number {
    const inboxMatch = this.inboxOrders.find(o => Number(o.orderId) === Number(orderId));
    const historyMatch = this.historyOrders.find(o => Number(o.orderId) === Number(orderId));
    return (inboxMatch?.quotes?.length || 0) + (historyMatch?.quotes?.length || 0);
  }

  getOrderDisplayStatus(status: string): string {
    const s = (status || '').toLowerCase();
    if (s === 'delivered' || s === 'completed') return 'Completed';
    if (s === 'confirmed' || s === 'processing' || s === 'ordered' || s === 'approved') return 'Ordered';
    if (s === 'cancelled' || s === 'rejected') return 'Cancelled';
    return status ? status.charAt(0).toUpperCase() + status.slice(1) : 'Ordered';
  }

  openOrderBids(orderId: number, event: MouseEvent) {
    event.stopPropagation();
    const hasInbox = this.inboxOrders.some(o => Number(o.orderId) === Number(orderId));
    const hasHistory = this.historyOrders.some(o => Number(o.orderId) === Number(orderId));
    this.activeTab = hasInbox || !hasHistory ? 'inbox' : 'history';
    this.expandedOrderId = Number(orderId);
  }

  switchTab(tab: 'my-orders' | 'inbox' | 'seller-requests' | 'history') {
    this.activeTab = tab;
    this.expandedOrderId = null;
  }

  async approveQuote(quoteId: number, orderId: number) {
    const confirmRes = await Swal.fire({
      title: 'Accept Quotation?',
      text: 'This will create a confirmed purchase order.',
      icon: 'question',
      showCancelButton: true,
      confirmButtonColor: '#0d9488',
      cancelButtonColor: '#64748b',
      confirmButtonText: 'Yes, Accept'
    });
    if (!confirmRes.isConfirmed) return;
    this.successMessage = null;
    this.errorMessage = null;

    this.mgtService.approveQuote(quoteId, this.buyerCompanyId).subscribe({
      next: () => {
        this.loadDashboard();
        Swal.fire({
          title: 'Accepted!',
          text: 'Quotation accepted successfully! Redirecting to track order...',
          icon: 'success',
          timer: 1500,
          showConfirmButton: false
        }).then(() => {
          this.router.navigate(['/management/orders/track', orderId]);
        });
      },
      error: (err) => {
        console.error(err);
        const msg = err?.error?.message || err?.message || 'Failed to approve quote. Please try again.';
        Swal.fire('Cannot Accept', msg, 'warning');
      }
    });
  }

  async rejectQuote(quoteId: number) {
    const confirmRes = await Swal.fire({
      title: 'Reject Quotation?',
      text: 'Are you sure you want to reject this quotation?',
      icon: 'warning',
      showCancelButton: true,
      confirmButtonColor: '#e11d48',
      cancelButtonColor: '#64748b',
      confirmButtonText: 'Yes, Reject'
    });
    if (!confirmRes.isConfirmed) return;
    this.successMessage = null;
    this.errorMessage = null;

    this.mgtService.rejectQuote(quoteId).subscribe({
      next: () => {
        Swal.fire({
          title: 'Rejected',
          text: 'Quotation rejected successfully.',
          icon: 'success',
          confirmButtonColor: '#0d9488'
        });
        this.loadDashboard();
      },
      error: (err) => {
        console.error(err);
        Swal.fire('Error', 'Failed to reject quote. Please try again.', 'error');
      }
    });
  }

  getQuoteTotal(quote: any): number {
    return quote.items.reduce((sum: number, i: any) => sum + (i.totalAmount || 0), 0) + (quote.deliveryCharge || 0);
  }
}
