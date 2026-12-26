import { Component, EventEmitter, Input, OnInit, Output } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ReactiveFormsModule, FormBuilder, FormGroup, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterModule } from '@angular/router';
import { UserService } from '../../../../services/management/user.service';
import type { User } from '../../../../services/management/user.service';
import { AuthService } from '../../../../services/auth.service';
import { CompanyService } from '../../../../services/management/company.service';

@Component({
  selector: 'app-user-form',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule, RouterModule],
  templateUrl: './user-form.component.html',
  styleUrl: './user-form.component.css'
})
export class UserFormComponent implements OnInit {
  @Input() isModal = false;
  @Input() presetCompanyId: number | null = null;
  @Input() presetCompanyName = '';
  @Output() close = new EventEmitter<void>();
  @Output() created = new EventEmitter<User>();

  form!: FormGroup;
  loading = false;
  error: string | null = null;
  successMessage: string | null = null;
  isSuperAdmin = false;
  companyId: number | null = null;
  selectedCompanyId: number | null = null;
  companyType = '';
  companies: any[] = [];
  loadingCompanies = false;

  constructor(
    private fb: FormBuilder,
    private userService: UserService,
    private authService: AuthService,
    private companyService: CompanyService,
    private route: ActivatedRoute,
    private router: Router
  ) {
    this.form = this.fb.group({
      fullName: ['', Validators.required],
      email: ['', [Validators.required, Validators.email]],
      phone: [''],
      role: ['editor', Validators.required],
      companyId: [null, Validators.required],
      status: ['active', Validators.required]
    });
  }

  ngOnInit() {
    this.isSuperAdmin = this.authService.isSuperAdmin();
    this.companyId = this.authService.getCompanyId();
    const authData = this.authService.getUserRoleAndCompanyType();
    this.companyType = authData.companyType || '';

    const qCompanyId = this.route.snapshot.queryParams['companyId'];
    const parsedQueryCompanyId = this.presetCompanyId !== null && this.presetCompanyId !== undefined
      ? Number(this.presetCompanyId)
      : (qCompanyId !== undefined && qCompanyId !== null && qCompanyId !== '' && !Number.isNaN(Number(qCompanyId))
        ? Number(qCompanyId)
        : null);
    this.selectedCompanyId = parsedQueryCompanyId;

    if (this.selectedCompanyId) {
      this.form.patchValue({ companyId: this.selectedCompanyId });
    } else if (!this.isSuperAdmin && this.companyId) {
      this.form.patchValue({ companyId: this.companyId });
    }

    if (this.isSuperAdmin) {
      this.loadingCompanies = true;
      this.companyService.getCompanys().subscribe({
        next: (list: any) => {
          const arr = Array.isArray(list) ? list : (list?.result || list?.data || []);
          this.companies = arr;
          this.loadingCompanies = false;
          if (this.selectedCompanyId) {
            this.form.patchValue({ companyId: this.selectedCompanyId });
          }
        },
        error: () => {
          this.companies = [];
          this.loadingCompanies = false;
        }
      });
    }
  }

  isFieldInvalid(fieldName: string): boolean {
    const field = this.form.get(fieldName);
    return !!(field && field.invalid && (field.dirty || field.touched));
  }

  private generateTempPassword(): string {
    return 'ND-' + Math.random().toString(36).slice(2, 10) + '!A1';
  }

  onSubmit() {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.loading = true;
    this.error = null;
    this.successMessage = null;

    const val = this.form.value;
    const targetCompanyId = this.selectedCompanyId
      ? this.selectedCompanyId
      : (this.isSuperAdmin ? Number(val.companyId) : (this.companyId || Number(val.companyId)));
    const user: User = {
      fullName: val.fullName.trim(),
      email: val.email.trim().toLowerCase(),
      phone: val.phone?.trim() || '',
      companyId: targetCompanyId,
      role: (val.role || 'editor').toLowerCase(),
      status: val.status || 'active',
      passwordHash: this.generateTempPassword()
    };

    this.userService.createUser(user).subscribe({
      next: () => {
        this.loading = false;
        this.successMessage = `User "${user.fullName}" (${user.email}) created successfully. Ask them to sign in using OTP — after their first OTP login they can link their Google or Facebook account with the same email.`;
        this.created.emit(user);
        this.form.reset({
          role: 'editor',
          status: 'active',
          companyId: this.isSuperAdmin ? (this.selectedCompanyId || targetCompanyId) : this.companyId
        });
      },
      error: (err) => {
        this.loading = false;
        this.error = err?.error?.error || err?.error?.message || 'Failed to create user. Please check if the email is already registered.';
      }
    });
  }

  goBack() {
    if (this.isModal) {
      this.close.emit();
      return;
    }
    const targetId = this.selectedCompanyId || this.form.get('companyId')?.value;
    if (this.isSuperAdmin && targetId) {
      this.router.navigate(['/management/users'], { queryParams: { companyId: targetId } });
    } else {
      this.router.navigate(['/management/users']);
    }
  }
}
