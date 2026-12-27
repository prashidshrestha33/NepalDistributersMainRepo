import { Component, EventEmitter, Input, OnInit, Output } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute } from '@angular/router';
import Swal from 'sweetalert2';
import * as QRCode from 'qrcode';
import { CompanyService } from '../../../services/management/company.service';
import { EncryptionService } from '../../../services/encryption.service';
import { AuthService } from '../../../services/auth.service';
import { environment } from '../../../../../environments/environment';

@Component({
  selector: 'app-credit-request',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './credit-request.component.html'
})
export class CreditRequestComponent implements OnInit {
  @Input() isModal = false;
  @Output() close = new EventEmitter<void>();
  @Output() openInMobile = new EventEmitter<void>();

  companyId = 0;
  userId: number | null = null;
  userName = '';
  userEmail = '';

  creditPrice = 500;
  qrImage = '';
  qrImageError = false;
  remarksText = 'Please mention your name, email, and amount of credit you want to buy in the receipt remarks';

  quantity = 1;
  remarks = '';
  selectedFile: File | null = null;
  previewUrl: string | null = null;
  submitting = false;
  submitted = false;
  loading = true;

  constructor(
    private route: ActivatedRoute,
    private companyService: CompanyService,
    private encryptionService: EncryptionService,
    private authService: AuthService
  ) {}

  ngOnInit(): void {
    this.route.queryParams.subscribe(params => {
      const encrypted = params['data'];
      if (encrypted) {
        const decoded = this.encryptionService.decrypt<any>(encrypted);
        if (decoded) {
          this.companyId = Number(decoded.companyId) || 0;
          this.userId = decoded.userId ? Number(decoded.userId) : null;
          this.userName = decoded.userName || '';
          this.userEmail = decoded.email || '';
        }
      }

      if (!this.companyId) {
        const claims = this.authService.getTokenClaims();
        if (claims) {
          this.companyId = Number(claims.company_id) || this.authService.getCompanyId() || 0;
          this.userId = claims.Userid ? Number(claims.Userid) : (claims.sub ? Number(claims.sub) : null);
          this.userName = claims.name || claims.fullName || '';
          this.userEmail = claims.email || '';
        }
      }
    });

    this.companyService.getCreditConfig().subscribe({
      next: (cfg: any) => {
        this.creditPrice = Number(cfg?.creditPrice) || 500;
        this.qrImage = cfg?.qrImage || '';
        if (cfg?.remarksText) this.remarksText = cfg.remarksText;
        this.loading = false;
      },
      error: () => {
        this.loading = false;
      }
    });
  }

  get calculatedAmount(): number {
    return (Number(this.quantity) || 0) * (Number(this.creditPrice) || 500);
  }

  getQrImageUrl(): string {
    if (!this.qrImage) return '';
    if (this.qrImage.startsWith('http://') || this.qrImage.startsWith('https://')) {
      return this.qrImage;
    }
    return `${environment.apiBaseUrl}/api/CompanyFile?fileName=${encodeURIComponent(this.qrImage)}`;
  }

  async downloadQrImage(): Promise<void> {
    const url = this.getQrImageUrl();
    if (!url || this.qrImageError) {
      Swal.fire({
        icon: 'warning',
        title: 'QR Image Unavailable',
        text: 'QR image could not be found on the server. Please ask Admin to re-upload the Fpay QR image.',
        confirmButtonColor: '#0d9488'
      });
      return;
    }
    try {
      const response = await fetch(url);
      if (!response.ok) throw new Error('Fetch failed');
      const blob = await response.blob();
      const blobUrl = window.URL.createObjectURL(blob);
      const a = document.createElement('a');
      a.href = blobUrl;
      a.download = this.qrImage && !this.qrImage.includes('/') ? this.qrImage : 'fpay-qr.png';
      document.body.appendChild(a);
      a.click();
      document.body.removeChild(a);
      window.URL.revokeObjectURL(blobUrl);
    } catch {
      Swal.fire({
        icon: 'error',
        title: 'Download Failed',
        text: 'Could not download the QR image because the file was not found on the server.',
        confirmButtonColor: '#0d9488'
      });
    }
  }

  async triggerOpenInMobile(): Promise<void> {
    if (this.isModal && this.openInMobile.observers.length > 0) {
      this.openInMobile.emit();
    }

    const payload = {
      companyId: this.companyId || 0,
      userId: this.userId || 0,
      email: this.userEmail,
      userName: this.userName,
      ts: Date.now()
    };
    const encrypted = this.encryptionService.encrypt(payload);
    const shareUrl = `${window.location.origin}/credit-request?data=${encodeURIComponent(encrypted)}`;
    let qrDataUrl = '';
    try {
      qrDataUrl = await QRCode.toDataURL(shareUrl, { width: 240, margin: 2 });
    } catch {}

    const result = await Swal.fire({
      title: 'Open in Mobile',
      html: `
        <p style="font-size:12px;color:#64748b;margin:0 0 14px;">
          Scan this QR code with your mobile phone to pay via Fpay and upload your receipt.
        </p>
        ${qrDataUrl
          ? `<div style="display:inline-block;padding:12px;border-radius:16px;border:1px solid #e2e8f0;background:#fff;margin-bottom:8px;">
               <img src="${qrDataUrl}" alt="Request Credit QR" style="width:210px;height:210px;display:block;margin:0 auto;" />
             </div>`
          : ''}
      `,
      showCancelButton: true,
      showDenyButton: true,
      confirmButtonText: 'Open Page',
      denyButtonText: 'Copy Link',
      cancelButtonText: 'Close',
      confirmButtonColor: '#0d9488',
      denyButtonColor: '#334155',
      width: 400
    });

    if (result.isConfirmed) {
      window.open(shareUrl, '_blank');
    } else if (result.isDenied) {
      navigator.clipboard?.writeText(shareUrl);
      Swal.fire({
        icon: 'success',
        title: 'Link Copied',
        text: 'Credit request link copied to clipboard.',
        timer: 1600,
        showConfirmButton: false
      });
    }
  }

  onFileSelected(event: any): void {
    const file = event.target.files?.[0];
    if (!file) return;
    this.selectedFile = file;
    if (file.type.startsWith('image/')) {
      const reader = new FileReader();
      reader.onload = () => (this.previewUrl = reader.result as string);
      reader.readAsDataURL(file);
    } else {
      this.previewUrl = null;
    }
  }

  submit(): void {
    if (!this.companyId) {
      Swal.fire('Invalid Link', 'Company session details were not found in this QR link.', 'error');
      return;
    }
    if (!this.quantity || this.quantity <= 0) {
      Swal.fire('Invalid Quantity', 'Please enter a valid credit quantity.', 'warning');
      return;
    }
    if (!this.selectedFile) {
      Swal.fire('Receipt Required', 'Please upload your payment receipt image.', 'warning');
      return;
    }

    const fd = new FormData();
    fd.append('companyId', String(this.companyId));
    if (this.userId) fd.append('userId', String(this.userId));
    fd.append('quantity', String(this.quantity));
    fd.append('remarks', this.remarks || `${this.userName} (${this.userEmail})`);
    fd.append('file', this.selectedFile);

    this.submitting = true;
    this.companyService.submitCreditRequest(fd).subscribe({
      next: () => {
        this.submitting = false;
        this.submitted = true;
        Swal.fire({
          title: 'Request Submitted!',
          text: 'Your credit request and payment receipt have been sent to Admin for approval.',
          icon: 'success',
          confirmButtonColor: '#0d9488'
        });
      },
      error: (err) => {
        this.submitting = false;
        console.error(err);
        Swal.fire('Error', 'Failed to submit credit request. Please try again.', 'error');
      }
    });
  }
}
