import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterModule } from '@angular/router';
import { OrderService, StaticValueService } from '../../../../services/management/management.service';

@Component({
  selector: 'app-track-order',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterModule],
  templateUrl: './track-order.component.html',
  styleUrl: './track-order.component.css'
})
export class TrackOrderComponent implements OnInit {
  orders: any[] = [];
  orderSearchTerm = '';
  selectedOrderId: number | null = null;
  orderDetails: any = null;
  loading = false;
  error: string | null = null;

  // Track steps status:
  steps: any[] = [];
  statusPrecedence: { [key: string]: number } = {};

  constructor(
    private route: ActivatedRoute,
    private router: Router,
    private orderService: OrderService,
    private staticValueService: StaticValueService
  ) {}

  ngOnInit() {
    this.loadStaticValues();
  }

  loadStaticValues() {
    this.staticValueService.getStaticValuesByKey('DeliveryStatus').subscribe({
      next: (res: any) => {
        let values = res.data || res.result || res || [];
        values.sort((a: any, b: any) => (a.displayOrder || 0) - (b.displayOrder || 0));
        
        this.steps = values.map((v: any) => ({
          label: v.staticValueKey,
          statusKey: (v.staticId || '').toString().trim(),
          description: v.staticData,
          rank: v.displayOrder
        }));

        this.steps.forEach(s => {
          this.statusPrecedence[s.statusKey] = s.rank;
        });

        this.loadConfirmedOrders();
      },
      error: () => {
        // Fallback
        this.steps = [
          { label: 'Order Confirmed', statusKey: 'inprogress', description: 'Your order has been approved by the seller.', rank: 1 },
          { label: 'Out for Delivery', statusKey: 'out for delivery', description: 'The order is on its way to your destination.', rank: 2 },
          { label: 'Delivered', statusKey: 'delivered (payment received)', description: 'The order has been successfully delivered.', rank: 3 }
        ];
        this.steps.forEach(s => this.statusPrecedence[s.statusKey] = s.rank);
        this.loadConfirmedOrders();
      }
    });
  }

  /**
   * Helper to normalize PascalCase keys to camelCase.
   * Handles nested objects and arrays.
   */
  private normalizeKeys(obj: any): any {
    if (Array.isArray(obj)) {
      return obj.map(item => this.normalizeKeys(item));
    } else if (obj !== null && typeof obj === 'object') {
      const result: any = {};
      for (const key of Object.keys(obj)) {
        const camel = key.charAt(0).toLowerCase() + key.slice(1);
        result[camel] = this.normalizeKeys(obj[key]);
      }
      return result;
    }
    return obj;
  }

  loadConfirmedOrders() {
    this.loading = true;
    this.error = null;

    // Get the logged in buyer company ID
    const tokenString = localStorage.getItem('userClaims') || sessionStorage.getItem('userClaims');
    let buyerCompanyId = 0;
    if (tokenString) {
      const token = JSON.parse(tokenString);
      buyerCompanyId = +token.company_id;
    }

    this.orderService.getBuyerConfirmedOrders(buyerCompanyId).subscribe({
      next: (data: any) => {
        // Extract array from the wrapper format
        let rawArr: any[] = [];
        if (data) {
          rawArr = data.data || data.result || (Array.isArray(data) ? data : []);
        }

        // Normalize casing to camelCase
        this.orders = this.normalizeKeys(rawArr);
        this.loading = false;

        // Resolve route parameters if navigating directly with an ID
        this.route.paramMap.subscribe(params => {
          const idStr = params.get('id');
          if (idStr) {
            this.selectedOrderId = Number(idStr);
            this.onOrderSelect();
          }
        });
      },
      error: (err) => {
        console.error('Failed to load confirmed orders', err);
        this.error = 'Could not load confirmed orders. Please try again.';
        this.loading = false;
      }
    });
  }

  onOrderSelect() {
    if (this.selectedOrderId) {
      // Navigate to route to preserve history / deep links
      this.router.navigate(['/management/orders/track', this.selectedOrderId]);

      const selected = this.orders.find(o => o.orderId === this.selectedOrderId);
      if (selected) {
        // Map the confirmed order payload to match the HTML structure
        this.orderDetails = {
          order: {
            id: selected.orderId,
            orderNumber: selected.poNumber,
            status: selected.status,
            grandTotal: selected.totalAmount,
            vatAmount: 0,
            shippingCharge: 0,
            shippingAddress: selected.shippingAddress,
            createdAt: selected.createdAt,
            remarks: '',
            sellerCompanyName: selected.sellerCompanyName,
            sellerContact: selected.sellerContact
          },
          items: (selected.items || []).map((i: any) => ({
            productName: i.productName,
            unitRate: i.unitRate,
            quantity: i.quantity,
            totalAmount: i.itemTotal
          }))
        };
      } else {
        this.orderDetails = null;
      }
    } else {
      this.router.navigate(['/management/orders/track']);
      this.orderDetails = null;
    }
  }

  isStepCompleted(stepKey: string): boolean {
    if (!this.orderDetails || !this.orderDetails.order) return false;
    const currentStatus = (this.orderDetails.order.status || '').toString().trim();
    
    if (currentStatus.toLowerCase() === 'cancelled') return false;

    const currentRank = this.statusPrecedence[currentStatus] || 0;
    const stepRank = this.statusPrecedence[stepKey] || 0;

    const maxRank = Math.max(...Object.values(this.statusPrecedence));

    // The final step is always just "completed" once reached.
    if (currentRank === maxRank && stepRank === maxRank) return true;

    return currentRank > stepRank;
  }

  isStepActive(stepKey: string): boolean {
    if (!this.orderDetails || !this.orderDetails.order) return false;
    const currentStatus = (this.orderDetails.order.status || '').toString().trim();
    
    const currentRank = this.statusPrecedence[currentStatus] || 0;
    const stepRank = this.statusPrecedence[stepKey] || 0;

    const maxRank = Math.max(...Object.values(this.statusPrecedence));

    // Final step doesn't pulse/show active, it just shows as completed.
    if (currentRank === maxRank && stepRank === maxRank) return false;

    return currentRank === stepRank;
  }

  get filteredOrders(): any[] {
    const q = this.orderSearchTerm.trim().toLowerCase();
    if (!q) return this.orders;
    return this.orders.filter(o =>
      (o.poNumber || '').toString().toLowerCase().includes(q) ||
      (o.orderId || '').toString().includes(q) ||
      (o.status || '').toString().toLowerCase().includes(q)
    );
  }

  selectOrderFromList(orderId: number) {
    this.selectedOrderId = orderId;
    this.onOrderSelect();
  }

  getConnectorWidth(): string {
    if (!this.orderDetails || !this.orderDetails.order || this.steps.length <= 1) return '0px';
    const currentStatus = (this.orderDetails.order.status || '').toString().trim();
    if (currentStatus.toLowerCase() === 'cancelled') return '0px';
    
    const currentRank = this.statusPrecedence[currentStatus] || 1;
    if (currentRank <= 1) return '0px';
    
    const maxRank = Math.max(...Object.values(this.statusPrecedence));
    if (currentRank >= maxRank) return 'calc(100% - 80px)';
    
    const ratio = (currentRank - 1) / (maxRank - 1);
    return `calc((100% - 80px) * ${ratio})`;
  }
}
