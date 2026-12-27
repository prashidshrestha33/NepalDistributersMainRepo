import { Injectable } from '@angular/core';
import { CanActivate, ActivatedRouteSnapshot, RouterStateSnapshot, UrlTree, Router } from '@angular/router';
import { AuthService } from '../shared/services/auth.service';

@Injectable({
  providedIn: 'root'
})
export class AuthRoleGuard implements CanActivate {
  constructor(
    private authService: AuthService,
    private router: Router
  ) {}

  canActivate(
    route: ActivatedRouteSnapshot,
    state: RouterStateSnapshot
  ): boolean | UrlTree {
    if (!this.authService.isAuthenticated()) {
      return this.router.createUrlTree(['/signin'], {
        queryParams: { returnUrl: state.url }
      });
    }

    const { role, companyType } = this.authService.getUserRoleAndCompanyType();
    const claims = this.authService.getTokenClaims();
    const approveFg = (claims?.approve_fg || '').toLowerCase();
    const url = state.url.toLowerCase();
    const isRoute = (path: string) => url.includes(path.toLowerCase());

    // 1. Super Admin (ADMIN + admin) has full access to everything
    if (companyType === 'ADMIN' && role === 'admin') {
      return true;
    }

    // 1b. KYC Required (K) — only allow Dashboard ('/')
    if (approveFg === 'k') {
      const cleanPath = url.split('?')[0];
      if (cleanPath === '/' || cleanPath === '') {
        return true;
      }
      return this.router.createUrlTree(['/']);
    }

    // 2. Super Admin-only pages: Transactions, Homepage Settings, Company, Advertisements, Credit Requests Admin
    if (
      isRoute('/management/transactions') ||
      isRoute('/management/homepage-static-values-catalog') ||
      isRoute('/management/advertisements') ||
      isRoute('/management/company') ||
      isRoute('/management/credit-requests')
    ) {
      return this.router.createUrlTree(['/']);
    }

    // 3. Users & Credit Request — only R-Admin, W-Admin, D-Admin, M-Admin (plus Super Admin above)
    if (isRoute('/management/users') || isRoute('/management/credit-request')) {
      const allowedTypes = ['Manufacturer', 'Wholesaler', 'Distributor', 'Dealer', 'Retailer'];
      if (allowedTypes.includes(companyType) && role === 'admin') {
        return true;
      }
      return this.router.createUrlTree(['/']);
    }

    // 4. Categories — Wholesaler / Distributor / Manufacturer (and Super Admin)
    if (isRoute('/management/categories')) {
      if (['Manufacturer', 'Wholesaler', 'Distributor', 'Dealer'].includes(companyType)) {
        return true;
      }
      return this.router.createUrlTree(['/']);
    }

    // 5. Products — All non-admin company types (and Super Admin)
    if (isRoute('/management/products')) {
      if (['Manufacturer', 'Wholesaler', 'Distributor', 'Dealer', 'Retailer'].includes(companyType)) {
        return true;
      }
      return this.router.createUrlTree(['/']);
    }

    // 6. Buyer Order routes (Add Order, Track Order, My Orders) — All non-admin company types
    if (
      isRoute('/management/orders/add') ||
      isRoute('/management/orders/track') ||
      isRoute('/management/buyerbids')
    ) {
      if (['Retailer', 'Wholesaler', 'Distributor', 'Dealer', 'Manufacturer'].includes(companyType)) {
        return true;
      }
      return this.router.createUrlTree(['/']);
    }

    // 7. Seller routes (Sales Board, Quotations, Buyers Request) — Wholesaler / Distributor / Manufacturer (Retailer excluded)
    if (
      isRoute('/management/salesboard') ||
      isRoute('/management/quotations') ||
      isRoute('/management/buyers-requests')
    ) {
      if (['Manufacturer', 'Wholesaler', 'Distributor', 'Dealer'].includes(companyType)) {
        return true;
      }
      return this.router.createUrlTree(['/']);
    }

    // 8. Static values / Brand management (all authenticated roles can view/add Brand; backend enforces approval)
    if (isRoute('/management/static-values')) {
      return true;
    }

    // 9. Feedback — Wholesaler / Manufacturer / Super Admin
    if (isRoute('/management/feedback')) {
      if (['Manufacturer', 'Wholesaler'].includes(companyType)) {
        return true;
      }
      return this.router.createUrlTree(['/']);
    }

    return true;
  }
}
