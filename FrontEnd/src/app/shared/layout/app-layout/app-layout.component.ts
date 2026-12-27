import { Component, OnInit } from '@angular/core';
import { SidebarService } from '../../services/sidebar.service';
import { CommonModule } from '@angular/common';
import { Router, RouterModule } from '@angular/router';
import { Observable } from 'rxjs';
import Swal from 'sweetalert2';
import { AuthService } from '../../services/auth.service';
import { QuotationService } from '../../services/management/management.service';

// Layout components
import { AppSidebarComponent } from '../app-sidebar/app-sidebar.component';
import { BackdropComponent } from '../backdrop/backdrop.component';
import { AppHeaderComponent } from '../app-header/app-header.component';

// Custom popups
import { OtpPopupComponent } from '../../components/CustomComponents/otp-popup/otp-popup.component';
import { ImageViewerComponent } from '../../components/CustomComponents/image-viewer/image-viewer.component';
import { StatusPopupComponent } from '../../components/CustomComponents/status-popup/status-popup.component';
import { CompanyProfilePopupComponent } from '../../components/CustomComponents/company-detail/company-profile-popup.component';
import { UserProfilePopupComponent } from '../../components/CustomComponents/user-detail/user-profile-popup.component';
import { RegisterUserlinkPopupComponent } from '../../components/CustomComponents/RegisterUserlink/RegisterUserlink-popup.component';

import { BreadcrumbComponent } from '../../components/common/page-breadcrumb/breadcrumb.component';
// Services
import { UiService, StatusPopupState } from '../../../ui.service';
import { NotificationSettingsPopupComponent } from '../../components/CustomComponents/NotificationSettingsPopup/notification-settings-popup.component';
import { CreditRequestComponent } from '../../components/management/credit-requests/credit-request.component';

@Component({
  selector: 'app-layout',
  standalone: true,
  imports: [
    CommonModule,
    RouterModule,
    AppHeaderComponent,
    AppSidebarComponent,
    BackdropComponent,
    OtpPopupComponent,
    ImageViewerComponent,
    StatusPopupComponent,
    CompanyProfilePopupComponent,
    UserProfilePopupComponent,
    RegisterUserlinkPopupComponent,
    BreadcrumbComponent,
    NotificationSettingsPopupComponent,
    CreditRequestComponent
  ],
  templateUrl: './app-layout.component.html',
  styleUrls: ['./app-layout.component.css']
})
export class AppLayoutComponent implements OnInit {

  readonly isExpanded$: Observable<boolean>;
  readonly isHovered$: Observable<boolean>;
  readonly isMobileOpen$: Observable<boolean>;
  

  // ✅ Full page trail
  pageTrail: string = '';

  // Popups
  showOtp$: Observable<boolean>;
  showImage$: Observable<{ url: string } | null>;
  showStatus$: Observable<StatusPopupState | null>;
  showCompanyProfile$: Observable<number | null>;
  showUserProfile$: Observable<number | null>;
  showRegisterLink$: Observable<number | null>;
  showNotificationSettings$: Observable<number | null>; 
  constructor(
    public sidebarService: SidebarService,
    public ui: UiService,
    private authService: AuthService,
    private quotationService: QuotationService,
    private router: Router
  ) {
    // Sidebar state
    this.isExpanded$ = this.sidebarService.isExpanded$;
    this.isHovered$ = this.sidebarService.isHovered$;
    this.isMobileOpen$ = this.sidebarService.isMobileOpen$;

    // Popup state
    this.showOtp$ = this.ui.showOtp$;
    this.showImage$ = this.ui.showImage$;
    this.showStatus$ = this.ui.showStatus$;
    this.showCompanyProfile$ = this.ui.showCompanyProfile$;
    this.showUserProfile$ = this.ui.showUserProfile$;
    this.showRegisterLink$ = this.ui.showRegisterLink$;    
    this.showNotificationSettings$ = this.ui.showNotificationSettings$;
  }

  // ✅ Layout margin handler
  containerClasses(expanded: boolean, hovered: boolean, mobile: boolean): string[] {
    return [
      'flex-1',
      'transition-all',
      'duration-300',
      'ease-in-out',
      (expanded || hovered) ? 'xl:ml-[290px]' : 'xl:ml-[90px]',
      mobile ? 'ml-0' : ''
    ];
  }

  ngOnInit(): void {
    this.showKycRequiredPopupIfNeeded();
    this.showPostLoginPopupIfNeeded();
  }

  private showKycRequiredPopupIfNeeded(): void {
    const claims = this.authService.getTokenClaims();
    const approveFg = (claims?.approve_fg || '').toLowerCase();
    const companyType = (claims?.company_type || '').toUpperCase();
    if (approveFg !== 'k' || companyType === 'ADMIN') return;

    const kycNote = claims?.kyc_note || 'Please update your company KYC details and documents for verification.';
    const companyId = this.authService.getCompanyId();

    Swal.fire({
      title: 'Further KYC Required',
      html: `<p style="font-size:13px;color:#475569;margin-bottom:8px;">Your company requires further KYC verification before you can access all features.</p>
             <div style="background:#fffbeb;border:1px solid #fde68a;border-radius:10px;padding:10px 12px;text-align:left;font-size:12px;color:#92400e;">
               <strong>Admin Note:</strong> ${kycNote}
             </div>
             <p style="font-size:11px;color:#64748b;margin-top:8px;">You currently have access to Dashboard and Company Profile Edit (all fields except email).</p>`,
      icon: 'warning',
      showCancelButton: true,
      confirmButtonText: 'Edit Company Profile',
      cancelButtonText: 'Stay on Dashboard',
      confirmButtonColor: '#d97706'
    }).then((result) => {
      if (result.isConfirmed && companyId) {
        this.ui.openCompanyProfile(companyId);
      }
    });
  }

  private showPostLoginPopupIfNeeded(): void {
    if (sessionStorage.getItem('showPostLoginSummary') !== '1') return;
    sessionStorage.removeItem('showPostLoginSummary');

    const { companyType } = this.authService.getUserRoleAndCompanyType();
    const ct = (companyType || '').toUpperCase();
    if (!ct || ct === 'ADMIN') return;

    const since = localStorage.getItem('lastLogoutAt') || undefined;
    this.quotationService.getLoginSummary(since).subscribe({
      next: (res: any) => {
        const newRequests = Number(res?.newRequestsCount ?? 0);
        const newBids = Number(res?.newBidsCount ?? 0);
        const recentRequests: any[] = res?.recentRequests || [];
        const recentBids: any[] = res?.recentBids || [];

        const isRetailer = ct === 'RETAILER';
        if (!isRetailer && newRequests > 0) {
          const rowsHtml = recentRequests.map((r: any) => `
            <div style="display:flex;justify-content:space-between;align-items:center;padding:8px 10px;border:1px solid #e2e8f0;border-radius:10px;margin-bottom:6px;background:#f8fafc;text-align:left;">
              <div>
                <div style="font-weight:700;font-size:12px;color:#0f172a;">${r.orderNumber || ('ORD-' + r.orderId)}</div>
                <div style="font-size:11px;color:#64748b;">${r.productSummary || 'Quotation Items'}</div>
              </div>
              <span style="font-size:10px;font-weight:700;color:#0f766e;background:#ccfbf1;padding:2px 8px;border-radius:9999px;">${r.itemCount || 1} item(s)</span>
            </div>`).join('');

          Swal.fire({
            title: 'Quotation Requests Since Logout',
            html: `<p style="font-size:13px;color:#475569;margin-bottom:10px;">Since you logged out, there have been <strong>${newRequests}</strong> quotation request${newRequests === 1 ? '' : 's'}:</p>
                   <div style="max-height:200px;overflow-y:auto;">${rowsHtml}</div>`,
            icon: 'info',
            showCancelButton: true,
            confirmButtonText: 'Go to Quotation',
            cancelButtonText: 'Later',
            confirmButtonColor: '#0d9488'
          }).then((result) => {
            if (result.isConfirmed) {
              this.router.navigate(['/management/quotations']);
            }
          });
        } else if (newBids > 0) {
          const rowsHtml = recentBids.map((b: any) => `
            <div style="display:flex;justify-content:space-between;align-items:center;padding:8px 10px;border:1px solid #e2e8f0;border-radius:10px;margin-bottom:6px;background:#f8fafc;text-align:left;">
              <div>
                <div style="font-weight:700;font-size:12px;color:#0f172a;">${b.orderNumber || ('ORD-' + b.orderId)}</div>
                <div style="font-size:11px;color:#64748b;">${b.quoteNumber || 'New Bid'}</div>
              </div>
              <span style="font-size:10px;font-weight:700;color:#4338ca;background:#e0e7ff;padding:2px 8px;border-radius:9999px;">Open</span>
            </div>`).join('');

          Swal.fire({
            title: 'New Bids Since Logout',
            html: `<p style="font-size:13px;color:#475569;margin-bottom:10px;">Since you logged out, you have <strong>${newBids}</strong> new bid${newBids === 1 ? '' : 's'}:</p>
                   <div style="max-height:200px;overflow-y:auto;">${rowsHtml}</div>`,
            icon: 'info',
            showCancelButton: true,
            confirmButtonText: 'Go to Bids',
            cancelButtonText: 'Later',
            confirmButtonColor: '#0d9488'
          }).then((result) => {
            if (result.isConfirmed) {
              this.router.navigate(['/management/BuyerBids']);
            }
          });
        }
      },
      error: () => {}
    });
  }

  // 🔙 Back navigation


  // --------------------------
  // Popup helper methods
  // --------------------------

  openOtp(): void {
    this.ui.openOtp();
  }

  openImage(url: string): void {
    this.ui.openImage(url);
  }

  showStatus(message: string, type: 'success' | 'error'): void {
    this.ui.showStatus(message, type);
  }

  closeUserProfile(): void {
    this.ui.closeUserProfile();
  }

  closeCompanyProfile(): void {
    this.ui.closeCompanyProfile();
  }

  closeRegisterLink(): void {
    this.ui.closeRegisterLink();
  }
  closeNotificationSettings(): void {
    this.ui.closeNotificationSettings();
  }
}
