import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterModule } from '@angular/router';
import { OrderService, QuotationService } from '../../../services/management/management.service';

interface TransactionQuote {
  quoteId: number;
  quoteNumber: string;
  sellerName: string;
  status: string;
  totalAmount: number;
  deliveryCharge: number;
  createdAt?: string | Date;
  itemsCount: number;
}

interface TransactionOrder {
  orderId: number;
  orderNumber: string;
  buyerName: string;
  status: string;
  totalAmount: number;
  createdAt?: string | Date;
  shippingAddress?: string;
  quotes: TransactionQuote[];
  loadingQuotes?: boolean;
  expanded?: boolean;
}

@Component({
  selector: 'app-transactions',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterModule],
  templateUrl: './transactions.component.html'
})
export class TransactionsComponent implements OnInit {
  activeTab: 'orders' | 'quotations' | 'approved' = 'orders';
  groupBy: 'order' | 'seller' = 'order';
  expandedSellers = new Set<string>();
  searchTerm = '';
  loading = false;
  error: string | null = null;

  orders: TransactionOrder[] = [];
  allQuotations: (TransactionQuote & { orderNumber: string; orderId: number })[] = [];

  constructor(
    private orderService: OrderService,
    private quotationService: QuotationService
  ) {}

  ngOnInit(): void {
    this.loadTransactions();
  }

  private normalizeArray(res: any): any[] {
    if (!res) return [];
    if (Array.isArray(res)) return res;
    if (Array.isArray(res.result)) return res.result;
    if (Array.isArray(res.data)) return res.data;
    return [];
  }

  loadTransactions(): void {
    this.loading = true;
    this.error = null;
    this.orders = [];
    this.allQuotations = [];

    this.quotationService.getAdminTransactions().subscribe({
      next: (res: any) => {
        const rows = this.normalizeArray(res);
        const orderMap = new Map<number, TransactionOrder>();

        for (const r of rows) {
          const orderId = Number(r.OrderId ?? r.orderId ?? 0);
          if (!orderId) continue;

          if (!orderMap.has(orderId)) {
            orderMap.set(orderId, {
              orderId,
              orderNumber: r.OrderNumber ?? r.orderNumber ?? `ORD-${orderId}`,
              buyerName: r.BuyerCompanyName ?? r.buyerCompanyName ?? 'Retailer',
              status: (r.OrderStatus ?? r.orderStatus ?? 'pending').toString(),
              totalAmount: 0,
              createdAt: r.OrderCreatedAt ?? r.orderCreatedAt,
              shippingAddress: r.ShippingAddress ?? r.shippingAddress ?? '',
              quotes: [],
              expanded: false
            });
          }

          const quoteId = Number(r.QuoteId ?? r.quoteId ?? 0);
          if (quoteId > 0) {
            const ord = orderMap.get(orderId)!;
            const quote: TransactionQuote = {
              quoteId,
              quoteNumber: r.QuoteNumber ?? r.quoteNumber ?? `QT-${quoteId}`,
              sellerName: r.SellerCompanyName ?? r.sellerCompanyName ?? 'Wholesaler / Manufacturer',
              status: (r.QuoteStatus ?? r.quoteStatus ?? 'pending').toString().toLowerCase(),
              totalAmount: Number(r.QuoteTotalAmount ?? r.quoteTotalAmount ?? 0),
              deliveryCharge: Number(r.DeliveryCharge ?? r.deliveryCharge ?? 0),
              createdAt: r.QuoteCreatedAt ?? r.quoteCreatedAt,
              itemsCount: Number(r.ItemsCount ?? r.itemsCount ?? 0)
            };
            ord.quotes.push(quote);
            this.allQuotations.push({
              ...quote,
              orderId,
              orderNumber: ord.orderNumber
            });
          }
        }

        this.orders = Array.from(orderMap.values());
        if (this.orders.length > 0) {
          this.orders[0].expanded = true;
        }
        this.loading = false;
      },
      error: (err: any) => {
        console.error('Failed to load transactions:', err);
        this.error = 'Failed to load orders and quotations. Please verify the API is running.';
        this.loading = false;
      }
    });
  }

  toggleOrder(order: TransactionOrder): void {
    order.expanded = !order.expanded;
    if (order.expanded && order.quotes.length === 0 && order.orderId) {
      order.loadingQuotes = true;
      this.orderService.getOrderById(order.orderId).subscribe({
        next: (res: any) => {
          const payload = res?.result ?? res?.data ?? res ?? {};
          const rawQuotes = payload.quotations ?? payload.Quotations ?? payload.quotes ?? payload.Quotes ?? [];
          order.quotes = (Array.isArray(rawQuotes) ? rawQuotes : []).map((q: any, idx: number) => ({
            quoteId: Number(q.quoteId ?? q.QuoteId ?? q.id ?? idx + 1),
            quoteNumber: q.quoteNumber ?? q.QuoteNumber ?? `QT-${q.quoteId ?? q.id ?? idx + 1}`,
            sellerName: q.sellerCompanyName ?? q.SellerCompanyName ?? q.sellerName ?? `Seller #${idx + 1}`,
            status: (q.status ?? q.Status ?? 'pending').toString().toLowerCase(),
            totalAmount: Number(q.totalAmount ?? q.TotalAmount ?? q.grandTotal ?? 0),
            deliveryCharge: Number(q.deliveryCharge ?? q.DeliveryCharge ?? 0),
            createdAt: q.createdAt ?? q.CreatedAt,
            itemsCount: Array.isArray(q.items ?? q.Items) ? (q.items ?? q.Items).length : 0
          }));

          // Merge into flat list for All Quotations & Approved tabs
          order.quotes.forEach(q => {
            if (!this.allQuotations.some(x => x.quoteId === q.quoteId && x.orderId === order.orderId)) {
              this.allQuotations.push({ ...q, orderId: order.orderId, orderNumber: order.orderNumber });
            }
          });
          order.loadingQuotes = false;
        },
        error: () => {
          order.loadingQuotes = false;
        }
      });
    }
  }

  get filteredOrders(): TransactionOrder[] {
    const q = this.searchTerm.trim().toLowerCase();
    if (!q) return this.orders;
    return this.orders.filter(o =>
      o.orderNumber.toLowerCase().includes(q) ||
      o.buyerName.toLowerCase().includes(q) ||
      o.status.toLowerCase().includes(q)
    );
  }

  get filteredQuotations() {
    const q = this.searchTerm.trim().toLowerCase();
    if (!q) return this.allQuotations;
    return this.allQuotations.filter(item =>
      item.orderNumber.toLowerCase().includes(q) ||
      item.quoteNumber.toLowerCase().includes(q) ||
      item.sellerName.toLowerCase().includes(q) ||
      item.status.toLowerCase().includes(q)
    );
  }

  get approvedQuotations() {
    return this.filteredQuotations.filter(q =>
      ['approved', 'confirmed', 'delivered', 'inprogress', 'completed'].includes(q.status.toLowerCase())
    );
  }

  get newOrdersCount(): number {
    return this.orders.filter(o => ['pending', 'processing', 'draft', 'new'].includes(o.status.toLowerCase())).length;
  }

  get approvedCount(): number {
    return this.allQuotations.filter(q =>
      ['approved', 'confirmed', 'delivered', 'inprogress', 'completed'].includes(q.status.toLowerCase())
    ).length;
  }

  setTab(tab: 'orders' | 'quotations' | 'approved'): void {
    this.activeTab = tab;
  }

  toggleSellerGroup(sellerName: string): void {
    if (this.expandedSellers.has(sellerName)) {
      this.expandedSellers.delete(sellerName);
    } else {
      this.expandedSellers.add(sellerName);
    }
  }

  get groupedBySeller(): { sellerName: string; totalAmount: number; quotes: (TransactionQuote & { orderNumber: string; orderId: number })[] }[] {
    const map = new Map<string, { sellerName: string; totalAmount: number; quotes: (TransactionQuote & { orderNumber: string; orderId: number })[] }>();
    for (const q of this.filteredQuotations) {
      const key = q.sellerName || 'Wholesaler / Manufacturer';
      if (!map.has(key)) {
        map.set(key, { sellerName: key, totalAmount: 0, quotes: [] });
      }
      const group = map.get(key)!;
      group.quotes.push(q);
      group.totalAmount += Number(q.totalAmount) || 0;
    }
    return Array.from(map.values());
  }
}
