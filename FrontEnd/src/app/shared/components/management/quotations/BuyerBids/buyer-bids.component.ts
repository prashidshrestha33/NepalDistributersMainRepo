import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { QuotationService } from '../../../../services/management/management.service';

@Component({
  selector: 'app-buyer-bids',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './buyer-bids.component.html',
  styleUrls: ['./buyer-bids.component.css']
})
export class BuyerBidsComponent implements OnInit {
  activeTab: 'inbox' | 'history' = 'inbox';

  // Flat rows from API, grouped into order cards
  inboxOrders: any[] = [];   // Array of { orderId, orderNumber, orderCreatedAt, quotes: [...] }
  historyOrders: any[] = [];

  loading = false;
  error: string | null = null;
  successMessage: string | null = null;
  errorMessage: string | null = null;

  // Track which order card is expanded (by orderId)
  expandedOrderId: number | null = null;

  buyerCompanyId = 0;

  constructor(
    private mgtService: QuotationService,
    private router: Router
  ) {}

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

    this.mgtService.getBuyerQuotations(this.buyerCompanyId).subscribe({
      next: (res: any) => {
        const data = res.data || res.result || res;

        // Handle both PascalCase (C# default) and camelCase serialization
        const inboxRows: any[]   = data?.inbox   || data?.Inbox   || [];
        const historyRows: any[] = data?.history  || data?.History || [];

        this.inboxOrders   = this.groupRowsByOrder(inboxRows);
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
    const orderMap = new Map<number, any>();

    for (const raw of rows) {
      const row = this.normalizeRow(raw); // normalize casing

      // --- Order level ---
      if (!orderMap.has(row.orderId)) {
        orderMap.set(row.orderId, {
          orderId: row.orderId,
          orderNumber: row.orderNumber,
          orderCreatedAt: row.orderCreatedAt,
          quotes: new Map<number, any>()
        });
      }
      const order = orderMap.get(row.orderId)!;

      // --- Quote level ---
      if (!order.quotes.has(row.quoteId)) {
        order.quotes.set(row.quoteId, {
          quoteId: row.quoteId,
          quoteNumber: row.quoteNumber,
          deliveryCharge: row.deliveryCharge,
          quoteStatus: row.quoteStatus,
          quoteCreatedAt: row.quoteCreatedAt,
          items: []
        });
      }
      const quote = order.quotes.get(row.quoteId)!;

      // --- Item level ---
      quote.items.push({
        quoteItemId: row.quoteItemId,
        productId: row.productId,
        productName: row.productName,
        quotedQuantity: row.quotedQuantity,
        unitRate: row.unitRate,
        totalAmount: row.totalAmount
      });
    }

    // Convert maps to arrays for template iteration
    return Array.from(orderMap.values()).map(o => ({
      ...o,
      quotes: Array.from(o.quotes.values())
    }));
  }

  toggleOrder(orderId: number) {
    this.expandedOrderId = this.expandedOrderId === orderId ? null : orderId;
  }

  switchTab(tab: 'inbox' | 'history') {
    this.activeTab = tab;
    this.expandedOrderId = null;
  }

  approveQuote(quoteId: number, orderId: number) {
    if (!confirm('Accept this quotation? This will create a purchase order.')) return;
    this.successMessage = null;
    this.errorMessage = null;
    
    this.mgtService.approveQuote(quoteId, this.buyerCompanyId).subscribe({
      next: () => {
        this.successMessage = 'Quotation accepted successfully! Redirecting to track order page...';
        this.loadDashboard();
        setTimeout(() => {
          this.successMessage = null;
          this.router.navigate(['/management/orders/track', orderId]);
        }, 1500);
      },
      error: (err) => {
        console.error(err);
        this.errorMessage = 'Failed to approve quote. Please try again.';
        setTimeout(() => this.errorMessage = null, 5000);
      }
    });
  }

  rejectQuote(quoteId: number) {
    if (!confirm('Reject this quotation?')) return;
    this.successMessage = null;
    this.errorMessage = null;

    this.mgtService.rejectQuote(quoteId).subscribe({
      next: () => {
        this.successMessage = 'Quotation rejected successfully.';
        this.loadDashboard();
        setTimeout(() => this.successMessage = null, 5000);
      },
      error: (err) => {
        console.error(err);
        this.errorMessage = 'Failed to reject quote. Please try again.';
        setTimeout(() => this.errorMessage = null, 5000);
      }
    });
  }

  getQuoteTotal(quote: any): number {
    return quote.items.reduce((sum: number, i: any) => sum + (i.totalAmount || 0), 0) + (quote.deliveryCharge || 0);
  }
}
