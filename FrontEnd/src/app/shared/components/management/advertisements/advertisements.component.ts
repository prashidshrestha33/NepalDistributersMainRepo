import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { HttpClient } from '@angular/common/http';
import Swal from 'sweetalert2';
import { environment } from '../../../../../environments/environment';
import { CompanyService, company } from '../../../services/management/company.service';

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
  selectedFiles: File[] = [];
  submitting = false;

  companies: company[] = [];
  loadingAds = false;
  ads: any[] = [];

  companyTypes = ['ALL', 'Retailer', 'Wholesaler', 'Distributor', 'Dealer', 'Manufacturer'];

  constructor(
    private http: HttpClient,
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
    this.http.get<any>(`${environment.apiBaseUrl}/api/Advertisements/feed`).subscribe({
      next: (res) => {
        const notice = res?.noticeBoard || [];
        const dash = res?.dashboardAds || [];
        this.ads = [...notice, ...dash];
        this.loadingAds = false;
      },
      error: () => {
        this.loadingAds = false;
      }
    });
  }

  onFilesSelected(event: any): void {
    const files: FileList | null = event?.target?.files;
    if (!files) return;
    this.selectedFiles = Array.from(files);
  }

  publish(): void {
    if (!this.note.trim() && this.selectedFiles.length === 0) {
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
    for (const f of this.selectedFiles) {
      fd.append('files', f);
    }

    this.submitting = true;
    this.http.post<any>(`${environment.apiBaseUrl}/api/Advertisements`, fd).subscribe({
      next: () => {
        this.submitting = false;
        this.note = '';
        this.companyId = null;
        this.companyType = 'ALL';
        this.showInNoticeBoard = false;
        this.selectedFiles = [];
        Swal.fire('Published', 'Advertisement published successfully.', 'success');
        this.loadAds();
      },
      error: (err) => {
        this.submitting = false;
        Swal.fire('Error', err?.error?.message || 'Failed to publish advertisement.', 'error');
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
      this.http.delete(`${environment.apiBaseUrl}/api/Advertisements/${id}`).subscribe({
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
    return `${environment.apiBaseUrl}/UploadedImages/${fileName}`;
  }
}
