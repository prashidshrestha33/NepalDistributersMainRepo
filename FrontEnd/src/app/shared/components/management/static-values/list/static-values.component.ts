import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterModule } from '@angular/router';
import { StaticValueService } from '../../../../services/management/management.service';
import type { StaticValue } from '../../../../services/management/management.service';
import { BreadcrumbService } from '../../../../services/breadcrumb.service';
import { AuthService } from '../../../../services/auth.service';
import { environment } from '../../../../../../environments/environment';

@Component({
  selector: 'app-static-values',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterModule],
  templateUrl: './static-values.component.html',
  styleUrl: './static-values.component.css'
})
export class StaticValuesComponent implements OnInit {
  items: StaticValue[] = [];
  filteredItems: StaticValue[] = [];
  searchTerm = '';
  approvalFilter: 'all' | 'approved' | 'pending' | 'rejected' = 'all';
  catalogId: number | null = null;
  loading = false;
  error: string | null = null;
  catalogTitle = 'Static Values';
  catalogName = '';
  keyTitle = 'Key';
  dataTitle = 'Value';
  isSuperAdmin = false;
  showSuccessModal = false;
  successMessage = '';

  constructor(
    private service: StaticValueService,
    private route: ActivatedRoute,
    private router: Router,
    private breadcrumbService: BreadcrumbService,
    private authService: AuthService
  ) {}

  ngOnInit(): void {
    this.isSuperAdmin = this.authService.isSuperAdmin();

    this.route.queryParams.subscribe(params => {
      const id = params['catalogId'];
      if (id) {
        this.catalogId = +id;
        this.load();
      } else {
        this.router.navigate(['/management/static-values-catalog']);
      }
    });
  }

  get isBrandCatalog(): boolean {
    const t = (this.catalogName || this.catalogTitle || '').toLowerCase();
    return t.includes('brand');
  }

  get isManufactureCatalog(): boolean {
    const t = (this.catalogName || this.catalogTitle || '').toLowerCase();
    return t.includes('manufactur');
  }

  get isUnitCatalog(): boolean {
    const t = (this.catalogName || this.catalogTitle || '').toLowerCase();
    return t.includes('unit');
  }

  get requiresApproval(): boolean {
    return this.isBrandCatalog || this.isManufactureCatalog || this.isUnitCatalog;
  }

  isApproved(item: StaticValue): boolean {
    const anyItem = item as any;
    const raw = (anyItem.approveFg ?? anyItem.ApproveFg ?? anyItem.status ?? anyItem.Status ?? '').toString().toUpperCase();
    if (raw === 'Y' || raw === 'APPROVED' || raw === 'ACTIVE') return true;
    if (raw === 'N' || raw === 'R' || raw === 'PENDING' || raw === 'REJECTED') return false;
    // Fallback for catalogs that don't require approval
    return !this.requiresApproval;
  }

  isRejected(item: StaticValue): boolean {
    const anyItem = item as any;
    const raw = (anyItem.approveFg ?? anyItem.ApproveFg ?? anyItem.status ?? anyItem.Status ?? '').toString().toUpperCase();
    return raw === 'R' || raw === 'REJECTED';
  }

  canDelete(item: StaticValue): boolean {
    if (this.isSuperAdmin) return true;
    // Retailers, Wholesalers & Manufacturers can ONLY delete a brand/manufacture if it is NOT approved yet
    if (this.requiresApproval) {
      return !this.isApproved(item);
    }
    return false;
  }

  load(): void {
    if (!this.catalogId) {
      this.error = 'Invalid catalog ID';
      return;
    }
    this.loading = true;
    this.error = null;
    this.service.getStaticValues(this.catalogId).subscribe({
      next: (data: StaticValue[]) => {
        this.items = (data || []).map(entry => ({
          ...entry,
          catalogId: (entry.catalogId && entry.catalogId > 0) ? entry.catalogId : (this.catalogId || undefined)
        }));
        this.filteredItems = [...this.items];
        this.loading = false;

        this.service.getStaticValuesCatagory().subscribe(catalogs => {
          const currentCatalog = catalogs.find(c => c.catalogId === this.catalogId);
          if (currentCatalog) {
            this.catalogName = currentCatalog.catalogName || '';
            this.catalogTitle = currentCatalog.catalogTitle || currentCatalog.catalogName || 'Static Values';
            this.keyTitle = currentCatalog.keyTitle || 'Key';
            this.dataTitle = currentCatalog.dataTitle || 'Value';
            this.breadcrumbService.updateLastBreadcrumbLabel(this.catalogTitle);
          }
        });
      },
      error: () => {
        this.loading = false;
        this.items = [];
        this.filteredItems = [];
      }
    });
  }

  onSearch(): void {
    const search = this.searchTerm.toLowerCase().trim();
    this.filteredItems = this.items.filter(item => {
      const matchesSearch =
        !search ||
        item.staticData?.toLowerCase().includes(search) ||
        item.staticValueKey?.toLowerCase().includes(search);

      if (!matchesSearch) return false;
      if (!this.requiresApproval || this.approvalFilter === 'all') return true;
      if (this.approvalFilter === 'approved') return this.isApproved(item);
      if (this.approvalFilter === 'rejected') return this.isRejected(item);
      if (this.approvalFilter === 'pending') return !this.isApproved(item) && !this.isRejected(item);
      return true;
    });
  }

  setApprovalFilter(filter: 'all' | 'approved' | 'pending' | 'rejected'): void {
    this.approvalFilter = filter;
    this.onSearch();
  }

  approveEntry(item: StaticValue): void {
    if (!this.isSuperAdmin) return;
    const payload: any = {
      ...item,
      catalogId: (item.catalogId && item.catalogId > 0) ? item.catalogId : (this.catalogId || 0),
      approveFg: 'Y',
      status: 'Approved'
    };
    this.service.updateStaticValue(payload).subscribe({
      next: () => {
        this.successMessage = `"${item.staticData || item.staticValueKey || 'Entry'}" approved successfully.`;
        this.showSuccessModal = true;
      },
      error: (err) => {
        alert('Failed to approve entry: ' + (err.message || 'Unknown error'));
      }
    });
  }

  rejectEntry(item: StaticValue): void {
    if (!this.isSuperAdmin) return;
    const payload: any = {
      ...item,
      catalogId: (item.catalogId && item.catalogId > 0) ? item.catalogId : (this.catalogId || 0),
      approveFg: 'R',
      status: 'Rejected'
    };
    this.service.updateStaticValue(payload).subscribe({
      next: () => {
        this.successMessage = `"${item.staticData || item.staticValueKey || 'Entry'}" rejected.`;
        this.showSuccessModal = true;
      },
      error: (err) => {
        alert('Failed to reject entry: ' + (err.message || 'Unknown error'));
      }
    });
  }

  confirmSuccessRefresh(): void {
    this.showSuccessModal = false;
    this.load();
  }

  delete(item: StaticValue): void {
    if (!item?.staticId) return;
    if (!this.canDelete(item)) {
      alert('Approved brands cannot be deleted. Contact Super Admin.');
      return;
    }
    if (confirm('Are you sure you want to delete this entry?')) {
      this.service.deleteStaticValue(item.staticId).subscribe({
        next: () => this.load(),
        error: (err) => {
          alert('Failed to delete entry: ' + (err.message || 'Unknown error'));
        }
      });
    }
  }

  goBack(): void {
    this.router.navigate(['/management/static-values-catalog']);
  }

  clearSearch(): void {
    this.searchTerm = '';
    this.filteredItems = [...this.items];
  }

  isImageKey(key?: string | null): boolean {
    if (!key) return false;
    const lower = key.toLowerCase();
    return lower.endsWith('.jpg') || lower.endsWith('.jpeg') ||
           lower.endsWith('.png') || lower.endsWith('.gif') ||
           lower.endsWith('.webp') || lower.endsWith('.svg');
  }

  getImageUrl(fileName: string): string {
    if (!fileName) return '';
    if (fileName.startsWith('http')) return fileName;
    return `${environment.apiBaseUrl}/api/CompanyFile?fileName=${encodeURIComponent(fileName)}`;
  }
}
