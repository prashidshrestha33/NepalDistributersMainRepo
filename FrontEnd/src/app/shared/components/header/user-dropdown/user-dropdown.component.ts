import { Component, OnInit } from '@angular/core';
import { DropdownComponent } from '../../ui/dropdown/dropdown.component';
import { CommonModule } from '@angular/common';
import { RouterModule } from '@angular/router';
import { DropdownItemTwoComponent } from '../../ui/dropdown/dropdown-item/dropdown-item.component-two';
import { AuthService } from '../../../services/auth.service';
import { InactivityService } from '../../../services/inactivity.service';
import { UiService } from '../../../../../app/ui.service';
import { CompanyService } from '../../../services/management/company.service';
import { EncryptionService } from '../../../services/encryption.service';
import * as QRCode from 'qrcode';
import Swal from 'sweetalert2';
@Component({
  selector: 'app-user-dropdown',
  templateUrl: './user-dropdown.component.html',
  imports:[CommonModule,RouterModule,DropdownComponent,DropdownItemTwoComponent]
})
export class UserDropdownComponent implements OnInit {
  isOpen = false;
  userName: string = 'Guest';
  userEmail: string = 'guest@example.com';
  userInitials: string = 'G';
   catalogId: number | null = null;
     UserId: number | null = null;
  credits: number | null = null;
  companyType: string = '';
  role: string = '';
  showQrModal = false;
  qrCodeDataUrl: string = '';
  shareableCreditUrl: string = '';
  copiedLink = false;

  constructor(
    private authService: AuthService,
    private inactivityService: InactivityService,
    private ui: UiService,
    private companyService: CompanyService,
    private encryptionService: EncryptionService
  ) {
    this.loadUserData();
  }

  ngOnInit() {
      const tokenString  = localStorage.getItem('userClaims') || sessionStorage.getItem('userClaims');
  
       if(tokenString)
      {
             const token = JSON.parse(tokenString); 
             this.catalogId = +token.company_id;
             this.UserId=+token.Userid;
             
      }
    this.loadUserData();
    const { role, companyType } = this.authService.getUserRoleAndCompanyType();
    this.role = (role || '').toLowerCase();
    this.companyType = (companyType || '').toUpperCase();
    this.fetchLatestCredits();
  }

  loadUserData() {
    try {
      const claims = this.authService.getTokenClaims();
      if (claims) {
        // Extract user data from JWT claims
        // Adjust these fields based on what your backend returns in the JWT
        this.userName = claims.name || claims.fullName || claims.email?.split('@')[0] || 'User';
        this.userEmail = claims.email || 'No email';
        
        // Generate initials from name
        const names = this.userName.split(' ');
        this.userInitials = names.map(n => n[0]).join('').toUpperCase().slice(0, 2) || 'U';
      }
    } catch (error) {
      console.error('Error loading user data:', error);
    }
  }

  fetchLatestCredits() {
    if (this.catalogId) {
      this.companyService.getCompanyById(this.catalogId).subscribe({
        next: (comp: any) => {
          const c = comp?.result || comp?.data || comp;
          this.credits = c?.credits ?? c?.Credits ?? 0;
        },
        error: (err) => {
          console.error("Failed to fetch latest credits", err);
          if (this.credits === null) {
            this.credits = 0;
          }
        }
      });
    }
  }

  toggleDropdown() {
    this.isOpen = !this.isOpen;
    if (this.isOpen) {
      this.fetchLatestCredits();
    }
  }
  OnComopneyProfileClick() {
   this.ui.openCompanyProfile(this.catalogId||0);
  }
  OnNotificaitonSetting(){
    
   this.ui.openNotificationSettings(this.catalogId||0);
  }
  OnUserProfileClick() {
   this.ui.openUserProfile(this.UserId||0);
  }

  closeDropdown() {
    this.isOpen = false;
  }

  openRequestCreditModal() {
    this.closeDropdown();
    this.ui.openCreditRequest();
  }

  async openRequestCreditQr() {
    this.closeDropdown();
    const payload = {
      companyId: this.catalogId || 0,
      userId: this.UserId || 0,
      email: this.userEmail,
      userName: this.userName,
      ts: Date.now()
    };
    const encrypted = this.encryptionService.encrypt(payload);
    this.shareableCreditUrl = `${window.location.origin}/credit-request?data=${encodeURIComponent(encrypted)}`;
    this.copiedLink = false;
    try {
      this.qrCodeDataUrl = await QRCode.toDataURL(this.shareableCreditUrl, { width: 240, margin: 2 });
    } catch (err) {
      console.error('QR generation failed:', err);
      this.qrCodeDataUrl = '';
    }

    const result = await Swal.fire({
      title: 'Request Credits',
      html: `
        <p style="font-size:12px;color:#64748b;margin:0 0 14px;">
          Scan this QR code with your mobile phone to pay via Fpay and upload your receipt.
        </p>
        ${this.qrCodeDataUrl
          ? `<div style="display:inline-block;padding:12px;border-radius:16px;border:1px solid #e2e8f0;background:#fff;margin-bottom:8px;">
               <img src="${this.qrCodeDataUrl}" alt="Request Credit QR" style="width:210px;height:210px;display:block;margin:0 auto;" />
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
      window.open(this.shareableCreditUrl, '_blank');
    } else if (result.isDenied) {
      this.copyCreditLink();
      Swal.fire({
        icon: 'success',
        title: 'Link Copied',
        text: 'Credit request link copied to clipboard.',
        timer: 1600,
        showConfirmButton: false
      });
    }
  }

  closeQrModal() {
    this.showQrModal = false;
  }

  copyCreditLink() {
    if (!this.shareableCreditUrl) return;
    navigator.clipboard?.writeText(this.shareableCreditUrl);
    this.copiedLink = true;
    setTimeout(() => (this.copiedLink = false), 2500);
  }

  logout() {
    // Stop inactivity tracking before logout
    this.inactivityService.stopInactivityTimer();

    // Call logout from auth service which handles:
    // 1. Remove token from localStorage and sessionStorage
    // 2. Navigate to /signin with replaceUrl: true
    // 3. Prevent back button access
    this.authService.logout();
  }
}
