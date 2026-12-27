import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import Swal from 'sweetalert2';
import { CompanyService } from '../../../../services/management/company.service';
import type { company, Category, ApproveCompanyRequest, StaticValue } from '../../../../services/management/company.service';
import { environment } from '../../../../../../environments/environment';
import { LightboxModule, Lightbox } from 'ngx-lightbox';
import { SafeHtmlPipe } from '../../../../pipe/safe-html.pipe';
import { NgSelectModule } from '@ng-select/ng-select';
import { UiService } from '../../../../../../app/ui.service';

import { ActivatedRoute, Router } from '@angular/router';
import { AuthService } from '../../../../services/auth.service';
import { UserFormComponent } from '../../users/form/user-form.component';
import { CatagoryDynamicComponent } from '../../../CustomComponents/CatagoryDynamic/catagory-dynamic.component';
import { CategoryDynamicMultiComponent } from '../../../CustomComponents/CatagoryDynamicMulti/catagory-dynamic-multi.component';
import { RegisterCompanyFormComponent } from '../../../auth/register-company-form/register-company-form.component';
import { SignupFormComponent } from '../../../auth/signup-form/signup-form.component';
import { FormDataService } from '../../../../services/form-data.service';
import { SignupFlowService } from '../../../../services/signup-flow.service';

@Component({
  selector: 'app-company',
  standalone: true,
  imports: [CommonModule, FormsModule, LightboxModule, SafeHtmlPipe, NgSelectModule, UserFormComponent, CatagoryDynamicComponent, CategoryDynamicMultiComponent, RegisterCompanyFormComponent, SignupFormComponent],
  templateUrl: './company.component.html',
  styleUrls: ['./company.component.css']
})
export class CompanyComponent implements OnInit {
  showAddCompanyModal = false;
  addCompanyStep: 1 | 2 = 1;
  viewMode: 'grid' | 'list' = 'grid';
  dynamicPickedCategoryId: number = 0;
  showAddUserModal = false;
  addUserCompanyId: number | null = null;
  // Order Access Config Modal
  showOrderAccessModal = false;
  orderAccessCompanyId: number | null = null;
  orderAccessCompanyName = '';
  orderAccessCompanyType = '';
  orderFlowMode: 'H' | 'C' = 'H';
  selectedOrderAccessTypes: string[] = [];
  availableOrderAccessTypes: string[] = [];
  savingOrderAccess = false;
  addUserCompanyName = '';
  showCategoryAssignModal = false;
  categoryAssignCompanyId: number | null = null;
  categoryAssignCompanyName = '';
  initialAssignedCategoryIds: number[] = [];
  savingCategories = false;
  showSuspendModal = false;
  suspendCompanyId: number | null = null;
  suspendCompanyName = '';
  suspendReason = '';
  suspendUntil = '';
  suspendingCompany = false;
  showKycModal = false;
  kycCompanyId: number | null = null;
  kycCompanyName = '';
  kycNote = '';
  savingKyc = false;
  company: company[] = [];
  StaticValue: StaticValue[] = [];
  selectedStaticValueId: string = '';
  filteredCompany: company[] = [];
  searchTerm: string = '';
  loading = false;
  error: string | null = null;
  errorModal2: string | null = null;
  categories: Category[] = [];
  nestedCategories: Category[] = []; // flattened for ng-select
  selectedCategoryIds: number[] = [];
  showApproveModal = false;
  isreject = true;
  rejectReason: string = '';
  RegisterEmailID: string = '';
  showApproveModal1 = false;
  showApproveModal2 = false;
  selectedCompanyId: number | null = null;
  successModal2: boolean = false;
  successMessage2: string = '';

  // ===================== PAGINATION =====================
  currentPage: number = 1;
  itemsPerPage: number = 10;
  totalPages: number = 1;

  companylst: company = {
    id: undefined,
    name: '',
    email: '',
    mobilePhone: '',
    contactPerson: '',
    landlinePhone: '',
    registrationDocument: '',
    companyType: '',
    status: '',
    userType: '',
    credits: 0,
    location: '',
    googleMapLocation: '',
    createdAt: undefined,
    approveFg: '',
    approveTs: ''
  };

  constructor(private ui: UiService, private CompanyService: CompanyService, private lightbox: Lightbox,
    private route: ActivatedRoute,
    private router: Router,
    private authService: AuthService,
    private formDataService: FormDataService,
    private signupFlow: SignupFlowService
  ) { }

  isAdmin = false;
  statusFilter: string = 'all';
  typeFilter: string = '';

  ngOnInit() {
    this.checkPermissions();
    this.route.queryParams.subscribe(params => {
      this.statusFilter = (params['status'] || 'all').toLowerCase();
      this.typeFilter = (params['type'] || '').toLowerCase();
      if (this.company.length > 0) {
        this.onSearch();
      }
    });
    this.loadCompanys();
    this.loadCategories();
    this.getStaticValuesrole();
  }

  checkPermissions() {
    const authData = this.authService.getUserRoleAndCompanyType();
    this.isAdmin = authData.companyType.toUpperCase() === 'ADMIN';
  }

  // ===================== LOAD CATEGORIES =====================
  loadCategories() {
    this.loading = true;
    this.CompanyService.getCategories().subscribe({
      next: (res: any) => { // API wrapper
        this.categories = res || [];

        // Flatten for ng-select
        this.nestedCategories = this.flattenCategories(this.categories);
        this.updateDisabledCategories();
        console.log(this.nestedCategories);

        this.loading = false;
      },
      error: (err) => {
        console.error('Failed to load Companies:', err);
        this.error = 'Failed to load Companies. Please try again.';
        this.loading = false;
      }
    });
  }


  flattenCategories(categories: Category[], depth = 0): Category[] {
    const result: Category[] = [];

    for (const cat of categories) {
      result.push({ ...cat, depth });
      if (cat.children && cat.children.length > 0) {
        result.push(...this.flattenCategories(cat.children, depth + 1));
      }
    }

    return result;
  }

  // ===================== CATEGORY SELECTION =====================
  toggleSelection(categoryId: number) {
    const idx = this.selectedCategoryIds.indexOf(categoryId);
    if (idx > -1) this.selectedCategoryIds.splice(idx, 1);
    else this.selectedCategoryIds.push(categoryId);
  }

  isSelected(categoryId: number): boolean {
    return this.selectedCategoryIds.includes(categoryId);
  }

  onCategoryChange(): void {
    const newSelected = [...this.selectedCategoryIds];
    for (const id of this.selectedCategoryIds) {
      this.removeDescendants(id, newSelected);
    }
    this.selectedCategoryIds = newSelected;
    this.updateDisabledCategories();
  }

  removeDescendants(parentId: number, selectedList: number[]): void {
    const children = this.nestedCategories.filter(c => c.parentId === parentId);
    for (const child of children) {
      const idx = selectedList.indexOf(child.id);
      if (idx > -1) {
        selectedList.splice(idx, 1);
      }
      this.removeDescendants(child.id, selectedList);
    }
  }

  updateDisabledCategories(): void {
    this.nestedCategories = this.nestedCategories.map(cat => {
      let isDisabled = false;
      let parentId = cat.parentId;
      while (parentId) {
        if (this.selectedCategoryIds.includes(parentId)) {
          isDisabled = true;
          break;
        }
        const parent = this.nestedCategories.find(c => c.id === parentId);
        parentId = parent ? parent.parentId : null;
      }
      return { ...cat, disabled: isDisabled };
    });
  }

  // ===================== FILE HELPERS =====================
  isImage(fileUrl?: string): boolean {
    return !!fileUrl && /\.(jpeg|jpg|gif|png|bmp|webp)$/i.test(fileUrl);
  }

  isPDF(fileUrl?: string): boolean {
    return !!fileUrl && /\.pdf$/i.test(fileUrl);
  }
  getImageUrl(imageName?: string): string {
    return imageName
      ? `${environment.apiBaseUrl}/api/CompanyFile?fileName=${encodeURIComponent(imageName)}&path=ComponeyDetails`
      : 'assets/images/no-image.png';
  }

  openImage(fileName?: string): void {
    if (!fileName) return;
    const src = this.getImageUrl(fileName);
    this.ui.openImage(fileName);
  }

  // ===================== COMPANY MODAL =====================
  openApproveModal(id: number) {

    this.selectedCategoryIds = [];
    this.updateDisabledCategories();
    this.rejectReason = '';
    this.isreject = false;

    this.CompanyService.getCompanyById(id).subscribe({
      next: (data: company) => {
        this.companylst = data;
        this.selectedCompanyId = id;
        this.showApproveModal = true;
      },
      error: (err) => {
        console.error('Failed to load Company:', err);
        this.error = 'Failed to load Company. Please try again.';
      }
    });
  }
  openRegisterUser(id: number) {

    this.ui.openRegisterLink(id);
    //   this.showApproveModal2 = true;
    //  // this.openCompanyProfile(id);
    //   this.selectedCompanyId=id;
  }

  getStaticValuesrole() {
    this.CompanyService.getStaticValuesrole().subscribe({
      next: (res: any) => { // API wrapper
        this.StaticValue = res || [];
      },
      error: (err) => {
      }
    });
  }
  openApprovestep1Modal(fg: string) {
    if (fg === 'a') {
      this.isreject = false;
      this.confirmApprove();
      return;
    }
    this.isreject = true;
    this.showApproveModal = false;
    this.showApproveModal1 = true;
  }
  closeApproveModal() {
    this.showApproveModal = false;
    this.showApproveModal1 = false;
    this.selectedCompanyId = null;
  }
  closeApproveModal2() {
    this.showApproveModal2 = false;
    this.selectedCompanyId = null;
  }

  confirmApprove() {
    if (!this.selectedCompanyId) return;


    const approvedId = this.selectedCompanyId;
    const approvedName = this.companylst?.name || '';
    const wasApprove = !this.isreject;

    const approveCompanyRequest: ApproveCompanyRequest = {
      companyId: approvedId,
      assignCategory: this.isreject
        ? ''
        : this.selectedCategoryIds.join(','),
      rejectComment: this.isreject ? this.rejectReason : "",
      approveFg: this.isreject ? 'N' : 'Y'
    };
    this.CompanyService.ApproveCompany(approveCompanyRequest).subscribe({
      next: () => {
        this.closeApproveModal();
        this.loadCompanys();
        if (wasApprove) {
          this.openCategoryAssignModal(approvedId, approvedName);
        }
      },
      error: (err) => {
        console.error('Failed to approve Company:', err);
        this.error = 'Failed to approve Company. Please try again.';
        this.closeApproveModal();
      }
    });
  }

  // ===================== CATEGORY ASSIGN MODAL =====================
  openCategoryAssignModal(companyId: number, companyName: string): void {
    this.categoryAssignCompanyId = companyId;
    this.categoryAssignCompanyName = companyName;
    this.selectedCategoryIds = [];
    this.initialAssignedCategoryIds = [];
    this.dynamicPickedCategoryId = 0;
    this.updateDisabledCategories();
    this.showCategoryAssignModal = true;

    this.CompanyService.getAssignedCategories(companyId).subscribe({
      next: (ids: number[]) => {
        const parsed = (ids || []).map(Number);
        this.initialAssignedCategoryIds = parsed;
        this.selectedCategoryIds = [...parsed];
      },
      error: () => {
        this.initialAssignedCategoryIds = [];
        this.selectedCategoryIds = [];
      }
    });
  }

  onMultiCategoriesChanged(ids: number[]): void {
    this.selectedCategoryIds = (ids || []).map(Number);
  }

  onDynamicCategoryPicked(catId: number): void {
    this.dynamicPickedCategoryId = catId ? Number(catId) : 0;
  }

  addDynamicCategory(): void {
    if (!this.dynamicPickedCategoryId) return;
    if (!this.selectedCategoryIds.includes(this.dynamicPickedCategoryId)) {
      this.selectedCategoryIds = [...this.selectedCategoryIds, this.dynamicPickedCategoryId];
      this.onCategoryChange();
    }
  }

  removeAssignedCategory(catId: number): void {
    this.selectedCategoryIds = this.selectedCategoryIds.filter(id => id !== catId);
    this.onCategoryChange();
  }

  getCategoryPathLabel(catId: number): string {
    const findPath = (cats: Category[], trail: string[] = []): string[] | null => {
      for (const cat of cats) {
        const nextTrail = [...trail, cat.name];
        if (Number(cat.id) === Number(catId)) return nextTrail;
        if (cat.children && cat.children.length > 0) {
          const found = findPath(cat.children, nextTrail);
          if (found) return found;
        }
      }
      return null;
    };
    const path = findPath(this.categories);
    return path && path.length > 0 ? path.join(' > ') : `Category #${catId}`;
  }

  closeCategoryAssignModal(): void {
    this.showCategoryAssignModal = false;
    this.categoryAssignCompanyId = null;
    this.categoryAssignCompanyName = '';
  }

  saveAssignedCategories(): void {
    if (!this.categoryAssignCompanyId) return;
    this.savingCategories = true;
    this.CompanyService.saveAssignedCategories(this.categoryAssignCompanyId, this.selectedCategoryIds).subscribe({
      next: () => {
        this.savingCategories = false;
        this.closeCategoryAssignModal();
        this.successMessage2 = 'Assigned categories updated successfully.';
        this.successModal2 = true;
      },
      error: (err) => {
        this.savingCategories = false;
        console.error('Failed to save categories:', err);
        this.error = 'Failed to save assigned categories. Please try again.';
      }
    });
  }

  // ===================== SUSPEND MODAL =====================
  openSuspendModal(companyId: number, companyName: string): void {
    this.suspendCompanyId = companyId;
    this.suspendCompanyName = companyName;
    this.suspendReason = '';
    this.suspendUntil = '';
    this.showSuspendModal = true;
  }

  closeSuspendModal(): void {
    this.showSuspendModal = false;
    this.suspendCompanyId = null;
    this.suspendCompanyName = '';
  }

  confirmSuspend(): void {
    if (!this.suspendCompanyId) return;
    if (!this.suspendReason.trim()) {
      alert('Please enter a reason for suspension.');
      return;
    }

    this.suspendingCompany = true;
    const req: ApproveCompanyRequest = {
      companyId: this.suspendCompanyId,
      approveFg: 'S',
      rejectComment: this.suspendReason.trim(),
      suspendTs: this.suspendUntil ? new Date(this.suspendUntil).toISOString() : null,
      assignCategory: ''
    };

    this.CompanyService.ApproveCompany(req).subscribe({
      next: () => {
        this.suspendingCompany = false;
        this.closeSuspendModal();
        this.loadCompanys();
        this.successMessage2 = 'Company suspended successfully.';
        this.successModal2 = true;
      },
      error: (err) => {
        this.suspendingCompany = false;
        console.error('Failed to suspend Company:', err);
        this.error = 'Failed to suspend Company. Please try again.';
      }
    });
  }

  // ===================== KYC REQUIRED (K) MODAL =====================
  openKycModal(companyId: number, companyName: string): void {
    this.kycCompanyId = companyId;
    this.kycCompanyName = companyName;
    this.kycNote = '';
    this.showKycModal = true;
  }

  closeKycModal(): void {
    this.showKycModal = false;
    this.kycCompanyId = null;
    this.kycCompanyName = '';
  }

  confirmKycRequired(): void {
    if (!this.kycCompanyId) return;
    if (!this.kycNote.trim()) {
      alert('Please enter a KYC requirement note.');
      return;
    }

    this.savingKyc = true;
    const req: ApproveCompanyRequest = {
      companyId: this.kycCompanyId,
      approveFg: 'K',
      rejectComment: this.kycNote.trim(),
      suspendTs: null,
      assignCategory: ''
    };

    this.CompanyService.ApproveCompany(req).subscribe({
      next: () => {
        this.savingKyc = false;
        this.closeKycModal();
        this.loadCompanys();
        this.successMessage2 = `${this.kycCompanyName} has been marked as KYC Required.`;
        this.successModal2 = true;
      },
      error: (err) => {
        this.savingKyc = false;
        console.error('Failed to set KYC Required:', err);
        alert(err?.error?.message || 'Failed to update company KYC status.');
      }
    });
  }
  // ===================== LOAD & SEARCH =====================
  loadCompanys() {
    this.loading = true;
    this.error = null;
    this.CompanyService.getCompanys().subscribe({
      next: (data: company[]) => {
        this.company = data;
        this.onSearch();
        this.loading = false;
      },
      error: (err) => {
        console.error('Failed to load companies:', err);
        this.error = 'Failed to load companies. Please try again.';
        this.loading = false;
      }
    });
  }

  onSearch() {
    const term = this.searchTerm.toLowerCase();
    this.filteredCompany = this.company.filter(c => {
      const matchesTerm = !term ||
        (c.name?.toLowerCase().includes(term) ?? false) ||
        (c.email?.toLowerCase().includes(term) ?? false) ||
        (c.mobilePhone?.toLowerCase().includes(term) ?? false);
      const matchesStatus = this.statusFilter !== 'suspended'
        || (c.approveFg || '').toUpperCase() === 'S';
      const ct = (c.companyType || '').toLowerCase().trim();
      const matchesType = !this.typeFilter
        || (this.typeFilter === 'distributor'
          ? ['distributor', 'distributer'].includes(ct)
          : ct === this.typeFilter);
      return matchesTerm && matchesStatus && matchesType;
    });
    this.applySort();
    this.currentPage = 1;
    this.updatePagination();
  }

  // ===================== SORTING =====================
  sortColumn: string = '';
  sortDirection: 'asc' | 'desc' = 'asc';

  onSort(column: string) {
    if (this.sortColumn === column) {
      this.sortDirection = this.sortDirection === 'asc' ? 'desc' : 'asc';
    } else {
      this.sortColumn = column;
      this.sortDirection = 'asc';
    }
    this.applySort();
  }

  applySort() {
    if (!this.sortColumn) return;

    this.filteredCompany.sort((a, b) => {
      let valA: any = '';
      let valB: any = '';

      switch (this.sortColumn) {
        case 'name':
          valA = (a.name || '').toLowerCase();
          valB = (b.name || '').toLowerCase();
          break;
        case 'companyType':
          valA = (a.companyType || '').toLowerCase();
          valB = (b.companyType || '').toLowerCase();
          break;
        case 'status':
          valA = (a.status || 'Pending').toLowerCase();
          valB = (b.status || 'Pending').toLowerCase();
          break;
      }

      if (valA < valB) return this.sortDirection === 'asc' ? -1 : 1;
      if (valA > valB) return this.sortDirection === 'asc' ? 1 : -1;
      return 0;
    });
  }

  // ===================== PAGINATION =====================
  updatePagination() {
    this.totalPages = Math.ceil(this.filteredCompany.length / this.itemsPerPage);
    if (this.totalPages === 0) this.totalPages = 1;
  }

  onPageChange(page: number) {
    if (page < 1 || page > this.totalPages) return;
    this.currentPage = page;
    window.scrollTo({ top: 0, behavior: 'smooth' });
  }

  // ===================== GOOGLE MAP =====================
  getGoogleMapUrl(point?: string): string | null {
    if (!point) return null;
    const match = point.match(/POINT\s*\(\s*([\d.-]+)\s+([\d.-]+)\s*\)/i);
    if (!match) return null;
    const lng = match[1];
    const lat = match[2];
    return `https://www.google.com/maps?q=${lat},${lng}&output=embed`;
  }

  // ===================== DELETE =====================
  deleteCompany(id: number) {
    if (!confirm('Are you sure you want to delete this Company?')) return;
    this.CompanyService.deleteCompany(id).subscribe({
      next: () => this.loadCompanys(),
      error: (err) => {
        console.error('Failed to delete Company:', err);
        this.error = 'Failed to delete Company. Please try again.';
      }
    });
  }
  openCompanyProfile(companyId: number): void {
    this.ui.openCompanyProfile(companyId);
  }
  openUsersList(companyId: number): void {
    // Navigate to the user list page for the given company
    this.router.navigate(['/users'], { queryParams: { companyId } });
  }
  openAddUserModal(companyId: number, companyName: string): void {
    this.addUserCompanyId = companyId;
    this.addUserCompanyName = companyName;
    this.showAddUserModal = true;
  }

  openAddCompanyModal(): void {
    this.formDataService.clearAll();
    this.signupFlow.clear();
    localStorage.removeItem('socialUser');
    this.addCompanyStep = 1;
    this.showAddCompanyModal = true;
  }

  closeAddCompanyModal(): void {
    this.showAddCompanyModal = false;
    this.addCompanyStep = 1;
  }

  onAddCompanyComplete(): void {
    this.closeAddCompanyModal();
    this.loadCompanys();
  }

  // ===================== ADD CREDIT =====================
  async openAddCreditModal(comp: company): Promise<void> {
    if (!comp.id) return;
    const { value: amountStr } = await Swal.fire({
      title: `Add Credit — ${comp.name}`,
      text: `Current Credits: ${comp.credits ?? 0}. Enter credits to add:`,
      input: 'number',
      inputAttributes: { min: '1', step: '1' },
      inputPlaceholder: 'e.g. 10',
      showCancelButton: true,
      confirmButtonColor: '#0d9488',
      cancelButtonColor: '#64748b',
      confirmButtonText: 'Continue',
      inputValidator: (value) => {
        if (!value || Number(value) <= 0 || !Number.isInteger(Number(value))) {
          return 'Please enter a valid positive whole number.';
        }
        return null;
      }
    });

    if (!amountStr) return;
    const amount = Number(amountStr);

    const confirmRes = await Swal.fire({
      title: 'Are you sure?',
      text: `Add ${amount} credit(s) to ${comp.name}? New balance will be ${(comp.credits ?? 0) + amount}.`,
      icon: 'question',
      showCancelButton: true,
      confirmButtonColor: '#0d9488',
      cancelButtonColor: '#64748b',
      confirmButtonText: 'Yes, Add Credit'
    });

    if (!confirmRes.isConfirmed) return;

    this.CompanyService.addCompanyCredits(comp.id, amount).subscribe({
      next: (res: any) => {
        comp.credits = res?.credits ?? ((comp.credits ?? 0) + amount);
        Swal.fire({
          title: 'Credits Added!',
          text: `${comp.name} now has ${comp.credits} credits.`,
          icon: 'success',
          confirmButtonColor: '#0d9488'
        });
      },
      error: (err) => {
        console.error(err);
        Swal.fire('Error', 'Failed to add credits.', 'error');
      }
    });
  }

  // ===================== ORDER ACCESS CONFIG =====================
  getLowerHierarchyTypes(companyType?: string): string[] {
    const t = (companyType || '').toLowerCase().trim();
    if (t === 'wholesaler') return ['Retailer'];
    if (t === 'distributor' || t === 'distributer') return ['Retailer', 'Wholesaler'];
    if (t === 'manufacturer') return ['Retailer', 'Wholesaler', 'Distributor'];
    return [];
  }

  openOrderAccessModal(comp: company): void {
    if (!comp.id) return;
    this.orderAccessCompanyId = comp.id;
    this.orderAccessCompanyName = comp.name || '';
    this.orderAccessCompanyType = comp.companyType || '';
    this.availableOrderAccessTypes = this.getLowerHierarchyTypes(comp.companyType);
    this.orderFlowMode = 'H';
    this.selectedOrderAccessTypes = [];
    this.showOrderAccessModal = true;

    this.CompanyService.getOrderAccess(comp.id).subscribe({
      next: (res: any) => {
        this.orderFlowMode = (res?.orderFlowMode || 'H').toUpperCase() === 'C' ? 'C' : 'H';
        this.selectedOrderAccessTypes = Array.isArray(res?.accessTypes) ? res.accessTypes : [];
      },
      error: (err) => console.error('Failed to load order access config:', err)
    });
  }

  isHierarchyTierActive(tier: 'manufacturer' | 'distributor' | 'wholesaler' | 'retailer'): boolean {
    const t = (this.orderAccessCompanyType || '').trim().toLowerCase();
    if (tier === 'distributor') {
      return t === 'distributor' || t === 'distributer';
    }
    return t === tier;
  }

  toggleOrderAccessType(type: string, checked: boolean): void {
    if (checked) {
      if (!this.selectedOrderAccessTypes.includes(type)) {
        this.selectedOrderAccessTypes = [...this.selectedOrderAccessTypes, type];
      }
    } else {
      this.selectedOrderAccessTypes = this.selectedOrderAccessTypes.filter(x => x !== type);
    }
  }

  closeOrderAccessModal(): void {
    this.showOrderAccessModal = false;
    this.orderAccessCompanyId = null;
  }

  saveOrderAccess(): void {
    if (!this.orderAccessCompanyId) return;
    if (this.orderFlowMode === 'C' && this.selectedOrderAccessTypes.length === 0) {
      Swal.fire('Select Access', 'Please select at least one lower-hierarchy company type for Custom mode.', 'warning');
      return;
    }

    this.savingOrderAccess = true;
    this.CompanyService.saveOrderAccess(
      this.orderAccessCompanyId,
      this.orderFlowMode,
      this.orderFlowMode === 'C' ? this.selectedOrderAccessTypes : []
    ).subscribe({
      next: () => {
        this.savingOrderAccess = false;
        this.closeOrderAccessModal();
        this.loadCompanys();
        Swal.fire({
          title: 'Saved!',
          text: 'Order hierarchy / access configuration updated.',
          icon: 'success',
          confirmButtonColor: '#0d9488'
        });
      },
      error: (err) => {
        this.savingOrderAccess = false;
        console.error(err);
        Swal.fire('Error', 'Failed to save order access configuration.', 'error');
      }
    });
  }
}
