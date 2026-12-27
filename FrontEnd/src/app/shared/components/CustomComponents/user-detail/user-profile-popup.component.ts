import { Component, Input, Output, EventEmitter, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { UiService } from '../../../../ui.service';
import { User, UserService } from '../../../services/management/user.service';
import { AuthService } from '../../../services/auth.service';
import { StaticValueService } from '../../../services/management/management.service';

@Component({
  selector: 'app-user-profile-popup',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './user-profile-popup.component.html',
  styleUrls: ['./user-profile-popup.component.css']
})
export class UserProfilePopupComponent implements OnInit {

  @Input() userId!: number;
  @Output() close = new EventEmitter<void>();

  user?: User;
  editMode = false;
  loading = true;
  uploading = false;
  canEditRole = false;
  roleOptions: { key: string; label: string }[] = [
    { key: 'editor', label: 'Editor (Orders / Products)' },
    { key: 'admin', label: 'Company Admin (Manage Users too)' }
  ];

  constructor(
    private userService: UserService,
    private ui: UiService,
    private authService: AuthService,
    private staticValueService: StaticValueService
  ) { }

  ngOnInit(): void {
    const { role, companyType } = this.authService.getUserRoleAndCompanyType();
    const r = (role || '').toLowerCase();
    const ct = (companyType || '').toUpperCase();
    this.canEditRole = ct === 'ADMIN' || r === 'admin' || r === 'sadmin' || r === 'cadmin' || r.startsWith('admin_') || r.startsWith('cadmin_');

    this.staticValueService.getStaticValuesByKey('roles').subscribe({
      next: (vals: any[]) => {
        if (Array.isArray(vals) && vals.length > 0) {
          this.roleOptions = vals.map(v => {
            const key = (v.staticValueKey || '').toLowerCase();
            return {
              key,
              label: this.getRoleLabel(key, v.staticData || v.staticValueKey)
            };
          });
        }
      },
      error: () => { }
    });

    if (this.userId) {
      this.loaduser();
    }
  }

  getRoleLabel(role?: string, fallback?: string): string {
    const key = (role || '').toLowerCase();
    if (key === 'admin' || key === 'cadmin' || key === 'sadmin') {
      return 'Company Admin (Manage Users too)';
    }
    if (key === 'editor') {
      return 'Editor (Orders / Products)';
    }
    return fallback || role || '—';
  }

  // ✅ Load User
  loaduser(): void {
    this.loading = true;
    this.userService.getById(this.userId).subscribe({
      next: res => {
        this.user = { ...res };
        this.loading = false;
      },
      error: () => {
        this.loading = false;
        this.ui.showStatus('Failed to load user profile', 'error');
      }
    });
  }
  save() {
    if (!this.user) return;

    const payload: any = {
      Id: this.userId,
      FullName: this.user.fullName ?? '',
      Email: this.user.email ?? '',
      Phone: this.user.phone ?? '',
      Status: this.user.status ?? 'inactive'
    };
    if (this.canEditRole && this.user.role) {
      payload.Role = this.user.role;
    }

    this.uploading = true;

    this.userService.updateuser(payload).subscribe({
      next: () => {
        this.uploading = false;
        this.ui.showStatus('User updated successfully', 'success');
        this.editMode = false;
        this.loaduser();
      },
      error: (err) => {
        this.uploading = false;
        console.error(err);
        this.ui.showStatus('Update failed', 'error');
      }
    });
  }


  cancelEdit(): void {
    this.editMode = false;
    this.loaduser();
  }

  closePopup(): void {
    this.close.emit();
  }
}
