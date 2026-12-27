import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import Swal from 'sweetalert2';
import { QuotationService } from '../../../../services/management/management.service';

@Component({
  selector: 'app-buyers-requests',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './buyers-requests.component.html'
})
export class BuyersRequestsComponent implements OnInit {
  requests: any[] = [];
  viewMode: 'list' | 'grid' | 'table' = 'list';
  expandedRequestId: number | null = null;
  loading = false;

  toggleExpand(req: any): void {
    this.expandedRequestId = this.expandedRequestId === req.requestId ? null : req.requestId;
  }
  processingId: number | null = null;
  successMessage: string | null = null;
  errorMessage: string | null = null;

  constructor(private quotationService: QuotationService) {}

  ngOnInit(): void {
    this.loadRequests();
  }

  loadRequests(): void {
    this.loading = true;
    this.errorMessage = null;
    this.quotationService.getSellerCustomRequests().subscribe({
      next: (res: any) => {
        const list = res?.data || res?.result || res || [];
        this.requests = Array.isArray(list) ? list : [];
        this.loading = false;
      },
      error: (err) => {
        console.error('Error loading buyer custom requests:', err);
        this.errorMessage = 'Failed to load buyer requests.';
        this.loading = false;
      }
    });
  }

  getTotal(req: any): number {
    const itemsSum = (req.items || []).reduce((sum: number, i: any) => sum + (Number(i.lineTotal) || 0), 0);
    return itemsSum + (Number(req.deliveryCharge) || 0);
  }

  async approve(req: any): Promise<void> {
    const confirmRes = await Swal.fire({
      title: 'Approve Custom Request?',
      text: 'Approve this custom buyer request and confirm the order?',
      icon: 'question',
      showCancelButton: true,
      confirmButtonColor: '#0d9488',
      cancelButtonColor: '#64748b',
      confirmButtonText: 'Yes, Approve & Confirm'
    });
    if (!confirmRes.isConfirmed) return;
    this.processingId = req.requestId;
    this.successMessage = null;
    this.errorMessage = null;

    const expectedItems = (req.items || []).map((i: any) => ({
      productId: i.productId,
      quantity: Number(i.requestedQuantity),
      unitRate: Number(i.unitRate)
    }));

    this.quotationService.approveSellerCustomRequest(req.requestId, Number(req.deliveryCharge) || 0, expectedItems).subscribe({
      next: (res: any) => {
        this.processingId = null;
        const isPendingBuyer = res?.status === 'pending_buyer_approval';
        Swal.fire({
          title: isPendingBuyer ? 'Sent to Buyer!' : 'Approved!',
          text: res?.message || (isPendingBuyer
            ? 'Delivery charge updated and sent to buyer for approval.'
            : 'Custom request approved and order confirmed.'),
          icon: 'success',
          confirmButtonColor: '#0d9488'
        });
        this.loadRequests();
      },
      error: (err) => {
        console.error(err);
        this.processingId = null;
        if (err?.status === 409) {
          Swal.fire({
            title: 'Request Updated by Buyer',
            text: err?.error?.message || 'The buyer has updated this request. Please refresh the page before taking any action.',
            icon: 'warning',
            confirmButtonText: 'Refresh Now',
            confirmButtonColor: '#0d9488'
          }).then((r) => { if (r.isConfirmed) this.loadRequests(); });
          return;
        }
        Swal.fire('Error', err?.error?.message || 'Failed to approve request.', 'error');
      }
    });
  }

  async reject(req: any): Promise<void> {
    const confirmRes = await Swal.fire({
      title: 'Reject Custom Request?',
      text: 'Are you sure you want to reject this custom buyer request?',
      icon: 'warning',
      showCancelButton: true,
      confirmButtonColor: '#e11d48',
      cancelButtonColor: '#64748b',
      confirmButtonText: 'Yes, Reject'
    });
    if (!confirmRes.isConfirmed) return;
    this.processingId = req.requestId;
    this.successMessage = null;
    this.errorMessage = null;

    const expectedItems = (req.items || []).map((i: any) => ({
      productId: i.productId,
      quantity: Number(i.requestedQuantity),
      unitRate: Number(i.unitRate)
    }));

    this.quotationService.rejectSellerCustomRequest(req.requestId, expectedItems).subscribe({
      next: () => {
        this.processingId = null;
        Swal.fire({
          title: 'Rejected',
          text: 'Custom request rejected.',
          icon: 'success',
          confirmButtonColor: '#0d9488'
        });
        this.loadRequests();
      },
      error: (err) => {
        console.error(err);
        this.processingId = null;
        if (err?.status === 409) {
          Swal.fire({
            title: 'Request Updated by Buyer',
            text: err?.error?.message || 'The buyer has updated this request. Please refresh the page before taking any action.',
            icon: 'warning',
            confirmButtonText: 'Refresh Now',
            confirmButtonColor: '#0d9488'
          }).then((r) => { if (r.isConfirmed) this.loadRequests(); });
          return;
        }
        Swal.fire('Error', err?.error?.message || 'Failed to reject request.', 'error');
      }
    });
  }
}
