import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute } from '@angular/router';
import Swal from 'sweetalert2';
import { CompanyService } from '../../../services/management/company.service';
import { EncryptionService } from '../../../services/encryption.service';
import { environment } from '../../../../../environments/environment';

@Component({
  selector: 'app-credit-request',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './credit-request.component.html'
})
export class CreditRequestComponent implements OnInit {
  companyId = 0;
  userId: number | null = null;
  userName = '';
  userEmail = '';

  creditPrice = 500;
  qrImage = '';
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
    private encryptionService: EncryptionService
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
        const tokenStr = localStorage.getItem('userClaims') || sessionStorage.getItem('userClaims');
        if (tokenStr) {
          try {
            const claims = JSON.parse(tokenStr);
            this.companyId = Number(claims.company_id) || 0;
            this.userId = claims.Userid ? Number(claims.Userid) : null;
            this.userName = claims.name || claims.fullName || '';
            this.userEmail = claims.email || '';
          } catch {}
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
