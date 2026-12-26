import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import Swal from 'sweetalert2';
import { CompanyService } from '../../../services/management/company.service';
import { environment } from '../../../../../environments/environment';

@Component({
  selector: 'app-credit-requests-admin',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './credit-requests-admin.component.html'
})
export class CreditRequestsAdminComponent implements OnInit {
  requests: any[] = [];
  loading = false;
  processingId: number | null = null;

  constructor(private companyService: CompanyService) {}

  ngOnInit(): void {
    this.loadRequests();
  }

  loadRequests(): void {
    this.loading = true;
    this.companyService.getCreditRequests().subscribe({
      next: (res: any) => {
        const list = res?.data || res?.result || res || [];
        this.requests = (Array.isArray(list) ? list : []).map((r: any) => ({
          requestId: Number(r.RequestId ?? r.requestId),
          companyId: Number(r.CompanyId ?? r.companyId),
          companyName: r.CompanyName ?? r.companyName ?? 'Company',
          companyType: r.CompanyType ?? r.companyType ?? '',
          userName: r.UserName ?? r.userName ?? '',
          userEmail: r.UserEmail ?? r.userEmail ?? '',
          quantity: Number(r.Quantity ?? r.quantity ?? 0),
          unitPrice: Number(r.UnitPrice ?? r.unitPrice ?? 500),
          price: Number(r.Price ?? r.price ?? 0),
          receiptImage: r.ReceiptImage ?? r.receiptImage ?? '',
          remarks: r.Remarks ?? r.remarks ?? '',
          status: (r.Status ?? r.status ?? 'pending').toLowerCase(),
          createdAt: r.CreatedAt ?? r.createdAt
        }));
        this.loading = false;
      },
      error: (err) => {
        console.error(err);
        this.loading = false;
        Swal.fire('Error', 'Failed to load credit requests.', 'error');
      }
    });
  }

  getReceiptUrl(fileName: string): string {
    if (!fileName) return '';
    return `${environment.apiBaseUrl}/api/CompanyFile?fileName=${encodeURIComponent(fileName)}`;
  }

  previewReceipt(fileName: string): void {
    if (!fileName) return;
    Swal.fire({
      imageUrl: this.getReceiptUrl(fileName),
      imageAlt: 'Payment Receipt',
      showCloseButton: true,
      showConfirmButton: false,
      width: 560
    });
  }

  async approve(req: any): Promise<void> {
    if (!req.quantity || req.quantity <= 0) {
      Swal.fire('Invalid Quantity', 'Please enter a valid credit quantity before approving.', 'warning');
      return;
    }

    const confirmRes = await Swal.fire({
      title: 'Approve Credit Request?',
      text: `Add ${req.quantity} credit(s) to ${req.companyName}?`,
      icon: 'question',
      showCancelButton: true,
      confirmButtonColor: '#0d9488',
      cancelButtonColor: '#64748b',
      confirmButtonText: 'Yes, Approve & Add Credits'
    });
    if (!confirmRes.isConfirmed) return;

    this.processingId = req.requestId;
    this.companyService.approveCreditRequest(req.requestId, Number(req.quantity)).subscribe({
      next: () => {
        this.processingId = null;
        Swal.fire('Approved!', `${req.quantity} credits added to ${req.companyName}.`, 'success');
        this.loadRequests();
      },
      error: (err) => {
        this.processingId = null;
        console.error(err);
        Swal.fire('Error', 'Failed to approve credit request.', 'error');
      }
    });
  }

  async sendIssueMail(req: any): Promise<void> {
    const { value: formValues } = await Swal.fire({
      title: `Send Mail — ${req.companyName}`,
      html:
        `<input id="swal-subject" class="swal2-input" placeholder="Subject" value="Issue with Credit Request #${req.requestId}">` +
        `<textarea id="swal-msg" class="swal2-textarea" placeholder="Describe the issue (e.g. unclear receipt, amount mismatch)..."></textarea>`,
      focusConfirm: false,
      showCancelButton: true,
      confirmButtonColor: '#0d9488',
      confirmButtonText: 'Send Email',
      preConfirm: () => {
        const subject = (document.getElementById('swal-subject') as HTMLInputElement)?.value?.trim();
        const message = (document.getElementById('swal-msg') as HTMLTextAreaElement)?.value?.trim();
        if (!message) {
          Swal.showValidationMessage('Please enter a message.');
          return null;
        }
        return { subject: subject || 'Credit Request Issue', message };
      }
    });

    if (!formValues) return;

    this.processingId = req.requestId;
    this.companyService.sendCreditIssueMail(req.requestId, formValues.subject, formValues.message, req.userEmail).subscribe({
      next: (res: any) => {
        this.processingId = null;
        Swal.fire('Email Sent', res?.message || 'Issue notification sent.', 'success');
      },
      error: (err) => {
        this.processingId = null;
        console.error(err);
        Swal.fire('Error', 'Failed to send email.', 'error');
      }
    });
  }
}
