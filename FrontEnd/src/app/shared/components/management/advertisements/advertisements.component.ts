import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import Swal from 'sweetalert2';
import { environment } from '../../../../../environments/environment';
import { CompanyService, company } from '../../../services/management/company.service';
import { ApiGatewayService } from '../../../services/api-gateway.service';

@Component({
  selector: 'app-advertisements',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './advertisements.component.html'
})
export class AdvertisementsComponent implements OnInit {
  companyType = 'ALL';
  companyId: number | null = null;
  note = '';
  showInNoticeBoard = false;
  showInBanner = false;
  selectedFiles: File[] = [];
  submitting = false;

  editingAdId: number | null = null;
  existingImages: string[] = [];
  removedImages: string[] = [];

  companies: company[] = [];
  loadingAds = false;
  ads: any[] = [];

  companyTypes = ['ALL', 'Retailer', 'Wholesaler', 'Distributor', 'Dealer', 'Manufacturer'];

  constructor(
    private apiGateway: ApiGatewayService,
    private companyService: CompanyService
  ) {}

  ngOnInit(): void {
    this.loadCompanies();
    this.loadAds();
  }

  loadCompanies(): void {
    this.companyService.getCompanys().subscribe({
      next: (res) => {
        this.companies = (res || []).filter(c => (c.companyType || '').toUpperCase() !== 'ADMIN');
      },
      error: () => {}
    });
  }

  loadAds(): void {
    this.loadingAds = true;
    this.apiGateway.get<any>('/api/Advertisements', { requiresAuth: true }).subscribe({
      next: (res) => {
        this.ads = res?.data || res?.result || [];
        this.loadingAds = false;
      },
      error: () => {
        this.apiGateway.get<any>('/api/Advertisements/feed', { requiresAuth: true }).subscribe({
          next: (res) => {
            const notice = res?.noticeBoard || [];
            const banner = res?.bannerAds || [];
            const dash = res?.dashboardAds || [];
            this.ads = [...banner, ...notice, ...dash];
            this.loadingAds = false;
          },
          error: () => {
            this.loadingAds = false;
          }
        });
      }
    });
  }

  editAd(ad: any): void {
    this.editingAdId = ad.advertisementId;
    this.companyType = ad.companyType || 'ALL';
    this.companyId = ad.companyId ?? null;
    this.note = ad.note || '';
    this.showInNoticeBoard = !!ad.showInNoticeBoard;
    this.showInBanner = !!ad.showInBanner;
    this.existingImages = [...(ad.images || [])];
    this.removedImages = [];
    this.selectedFiles = [];
    window.scrollTo({ top: 0, behavior: 'smooth' });
  }

  removeExistingImage(img: string): void {
    this.existingImages = this.existingImages.filter(i => i !== img);
    if (!this.removedImages.includes(img)) {
      this.removedImages.push(img);
    }
  }

  cancelEdit(): void {
    this.editingAdId = null;
    this.companyType = 'ALL';
    this.companyId = null;
    this.note = '';
    this.showInNoticeBoard = false;
    this.showInBanner = false;
    this.existingImages = [];
    this.removedImages = [];
    this.selectedFiles = [];
  }

  onFilesSelected(event: any): void {
    const files: FileList | null = event?.target?.files;
    if (!files) return;
    this.selectedFiles = Array.from(files);
  }

  publish(): void {
    const hasExistingImages = this.editingAdId ? this.existingImages.length > 0 : false;
    if (!this.note.trim() && this.selectedFiles.length === 0 && !hasExistingImages) {
      Swal.fire('Required', 'Please enter an advertisement note or select at least one image.', 'warning');
      return;
    }

    const fd = new FormData();
    fd.append('companyType', this.companyType || 'ALL');
    if (this.companyId) {
      fd.append('companyId', this.companyId.toString());
    }
    fd.append('note', this.note.trim());
    fd.append('showInNoticeBoard', String(this.showInNoticeBoard));
    fd.append('showInBanner', String(this.showInBanner));
    for (const img of this.removedImages) {
      fd.append('removeImages', img);
    }
    for (const f of this.selectedFiles) {
      fd.append('files', f);
    }

    this.submitting = true;
    const req$ = this.editingAdId
      ? this.apiGateway.put<any>(`/api/Advertisements/${this.editingAdId}`, fd, { requiresAuth: true })
      : this.apiGateway.post<any>('/api/Advertisements', fd, { requiresAuth: true });

    req$.subscribe({
      next: () => {
        const wasEditing = !!this.editingAdId;
        this.submitting = false;
        this.cancelEdit();
        Swal.fire(
          wasEditing ? 'Updated' : 'Published',
          wasEditing ? 'Advertisement updated successfully.' : 'Advertisement published successfully.',
          'success'
        );
        this.loadAds();
      },
      error: (err) => {
        this.submitting = false;
        Swal.fire('Error', err?.error?.message || 'Failed to save advertisement.', 'error');
      }
    });
  }

  deleteAd(id: number): void {
    Swal.fire({
      title: 'Remove Advertisement?',
      icon: 'warning',
      showCancelButton: true,
      confirmButtonText: 'Remove',
      confirmButtonColor: '#e11d48'
    }).then(res => {
      if (!res.isConfirmed) return;
      this.apiGateway.delete<any>(`/api/Advertisements/${id}`, { requiresAuth: true }).subscribe({
        next: () => {
          this.loadAds();
        },
        error: () => {
          Swal.fire('Error', 'Failed to remove advertisement.', 'error');
        }
      });
    });
  }

  getImageUrl(fileName: string): string {
    return `${environment.apiBaseUrl}/api/CompanyFile?fileName=${encodeURIComponent(fileName)}`;
  }
}
