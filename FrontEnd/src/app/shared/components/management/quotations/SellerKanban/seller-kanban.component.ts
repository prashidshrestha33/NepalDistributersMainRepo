import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import Swal from 'sweetalert2'; // 👈 Required for the dropdowns
import { DragDropModule, CdkDragDrop, moveItemInArray, transferArrayItem } from '@angular/cdk/drag-drop';
import { QuotationService, StaticValueService } from '../../../../services/management/management.service'; 
import { environment } from '../../../../../../environments/environment';

@Component({
  selector: 'app-seller-kanban',
  standalone: true,
  imports: [CommonModule, FormsModule, DragDropModule], 
  templateUrl: './seller-kanban.component.html',
  styleUrls: ['./seller-kanban.component.css']
})
export class SellerKanbanComponent implements OnInit {
  viewMode: 'board' | 'list' = 'board';
  loading = true;
  sellerCompanyId: number;

  columns: { title: string, statusKey: string, orders: any[] }[] = [];
  columnIds: string[] = [];
  allOrdersFlat: any[] = []; 

  expandedOrderId: number | null = null; // For the List View accordion

  constructor(
    private mgtService: QuotationService,
    private staticValueService: StaticValueService
  ) {
    const userStr = localStorage.getItem('currentUser');
    if (userStr) {
      try {
        const user = JSON.parse(userStr);
        this.sellerCompanyId = user.companyId || 2;
      } catch (e) {
        this.sellerCompanyId = 2;
      }
    } else {
      this.sellerCompanyId = 2;
    }
  }

  ngOnInit() { this.loadStaticValues(); }

  loadStaticValues() {
    this.staticValueService.getStaticValuesByKey('DeliveryStatus').subscribe({
      next: (res: any) => {
        let values = res.data || res.result || res || [];
        values.sort((a: any, b: any) => (a.displayOrder || 0) - (b.displayOrder || 0));
        
        this.columns = values.map((v: any) => ({
          title: v.staticValueKey,
          statusKey: (v.staticId || '').toString().trim(),
          orders: []
        }));
        this.columnIds = this.columns.map(c => c.statusKey);
        
        this.loadOrders();
      },
      error: () => {
        this.columns = [
          { title: 'Inprogress', statusKey: 'Inprogress', orders: [] },
          { title: 'Out for Delivery', statusKey: 'Out for Delivery', orders: [] },
          { title: 'Delivered (Payment Received)', statusKey: 'Delivered (Payment Received)', orders: [] },
          { title: 'Delivery Completed', statusKey: 'Delivery Completed', orders: [] }
        ];
        this.columnIds = this.columns.map(c => c.statusKey);
        this.loadOrders();
      }
    });
  }

  loadOrders() {
    this.loading = true;
    
    this.mgtService.getSellerConfirmedOrders().subscribe({
      next: (res) => {
        const data = (res.data || res.result || res) as any[];
        this.allOrdersFlat = data;
        
        this.columns.forEach(c => c.orders = []);

        data.forEach(order => {
           let col = this.columns.find(c => c.statusKey === (order.status || '').toString().trim());
           if (!col && this.columns.length > 0) col = this.columns[0];
           if (col) col.orders.push(order);
        });

        this.loading = false;
      },
      error: () => {
        this.loading = false;
        Swal.fire('Error', 'Failed to load orders.', 'error');
      }
    });
  }

  // ============================================
  // 🔥 THE DRAG AND DROP ENGINE 🔥
  // ============================================
  drop(event: CdkDragDrop<any[]>, targetStatus: string) {
    if (event.previousContainer === event.container) {
      moveItemInArray(event.container.data, event.previousIndex, event.currentIndex);
    } else {
      transferArrayItem(
        event.previousContainer.data,
        event.container.data,
        event.previousIndex,
        event.currentIndex,
      );
      
      const movedOrder = event.container.data[event.currentIndex];
      movedOrder.status = targetStatus;

      // 💡 FIXED: Safely using ManagementService to sync the drop to SQL
      this.mgtService.updateOrderStatus(movedOrder.orderId, targetStatus).subscribe({
         error: (err) => {
            Swal.fire('Error', 'Failed to sync card with server. Reverting board...', 'error');
            this.loadOrders(); 
         }
      });
    }
  }

  // Used strictly inside the "List View" layout
  updateStatusListMode(orderId: number, newStatus: string) {
    this.mgtService.updateOrderStatus(orderId, newStatus).subscribe({
       next: () => console.log('Status silently updated!'),
       error: () => { 
          Swal.fire('Error', 'Update failed! Reverting...', 'error'); 
          this.loadOrders(); 
       }
    });
  }

  onStatusChangeViaSelect(order: any, newStatus: string) {
    order.status = newStatus;
    this.updateStatusListMode(order.orderId, newStatus);
  }

  switchView(mode: 'board' | 'list') {
    this.viewMode = mode;
  }

  getBadgeClass(status: string): string {
    const index = this.columns.findIndex(c => c.statusKey === (status || '').toString().trim());
    if (index === 0) return 'bg-primary';
    if (index === 1) return 'bg-warning';
    if (index === 2) return 'bg-success';
    if (index >= 3) return 'bg-dark';
    return 'bg-secondary';
  }

  getStatusTitle(statusId: string): string {
    const col = this.columns.find(c => c.statusKey === (statusId || '').toString().trim());
    return col ? col.title : statusId;
  }

  getImageUrl(imageName: string): string {
    return imageName ? `${environment.apiBaseUrl}/api/CompanyFile?fileName=${encodeURIComponent(imageName)}` : 'assets/images/no-image.png';
  }

  toggleOrder(orderId: number) {
    if (this.expandedOrderId === orderId) {
      this.expandedOrderId = null;
    } else {
      this.expandedOrderId = orderId;
    }
  }
}
