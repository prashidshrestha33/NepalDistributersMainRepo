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

    // 1. ADMIN + admin has full access to everything
    if (companyType === 'ADMIN' && role === 'admin') {
      return true;
    }

    // Determine the route path or route prefix
    const url = state.url;

    // Helper: matches route segments
    const isRoute = (path: string) => url.includes(path);

    // 2. /management/company
    if (isRoute('/management/company')) {
      const allowedTypes = ['Manufacturer', 'Wholesaler'];
      if (allowedTypes.includes(companyType) && role === 'admin') {
        return true;
      }
      return this.router.createUrlTree(['/']);
    }

    // 3. /management/users
    if (isRoute('/management/users')) {
      const allowedTypes = ['Manufacturer', 'Wholesaler', 'Retailer'];
      if (allowedTypes.includes(companyType) && role === 'admin') {
        return true;
      }
      return this.router.createUrlTree(['/']);
    }

    // 4. /management/categories
    if (isRoute('/management/categories')) {
      const allowedTypes = ['Manufacturer', 'Wholesaler'];
      if (allowedTypes.includes(companyType)) {
        return true;
      }
      return this.router.createUrlTree(['/']);
    }

    // 5. /management/products
    if (isRoute('/management/products')) {
      const allowedTypes = ['Manufacturer', 'Wholesaler', 'Retailer'];
      if (allowedTypes.includes(companyType)) {
        return true;
      }
      return this.router.createUrlTree(['/']);
    }

    // 6. /management/orders/add (AddOrder)
    if (isRoute('/management/orders/add')) {
      if (companyType === 'Retailer') {
        return true;
      }
      return this.router.createUrlTree(['/']);
    }

    // 7. /management/orders/track
    if (isRoute('/management/orders/track')) {
      if (companyType === 'Retailer') {
        return true;
      }
      return this.router.createUrlTree(['/']);
    }

    // 8. /management/SalesBoard
    if (isRoute('/management/SalesBoard')) {
      const allowedTypes = ['Manufacturer', 'Wholesaler'];
      if (allowedTypes.includes(companyType)) {
        return true;
      }
      return this.router.createUrlTree(['/']);
    }

    // 9. /management/quotations
    if (isRoute('/management/quotations')) {
      const allowedTypes = ['Manufacturer', 'Wholesaler'];
      if (allowedTypes.includes(companyType)) {
        return true;
      }
      return this.router.createUrlTree(['/']);
    }

    // 10. /management/BuyerBids
    if (isRoute('/management/BuyerBids') || isRoute('/management/buyerbids')) {
      if (companyType === 'Retailer') {
        return true;
      }
      return this.router.createUrlTree(['/']);
    }

    // 11. /management/feedback
    if (isRoute('/management/feedback')) {
      const allowedTypes = ['Manufacturer', 'Wholesaler'];
      if (allowedTypes.includes(companyType)) {
        return true;
      }
      return this.router.createUrlTree(['/']);
    }

    return true;
  }
}
