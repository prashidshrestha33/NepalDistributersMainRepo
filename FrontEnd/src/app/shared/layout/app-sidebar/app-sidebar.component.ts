import { CommonModule } from '@angular/common';
import { Component, ElementRef, QueryList, ViewChildren, ChangeDetectorRef } from '@angular/core';
import { SidebarService } from '../../services/sidebar.service';
import { NavigationEnd, Router, RouterModule } from '@angular/router';
import { SafeHtmlPipe } from '../../pipe/safe-html.pipe';
import { combineLatest, Subscription, firstValueFrom } from 'rxjs';
import { StaticValueCatalog } from '../../services/management/management.service';
import { StaticValueService } from '../../services/management/management.service';
import { AuthService } from '../../services/auth.service';

interface NavItem {
  name: string;
  icon: string;
  path?: string;
  new?: boolean;
  subItems?: { name: string; path: string; pro?: boolean; new?: boolean }[];
  queryParams?: { [key: string]: any };
}

const ICONS = {
  dashboard: `<svg class="w-[18px] h-[18px]" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="1.8"><path stroke-linecap="round" stroke-linejoin="round" d="M3 12l2-2m0 0l7-7 7 7M5 10v10a1 1 0 001 1h3m10-11l2 2m-2-2v10a1 1 0 01-1 1h-3m-6 0a1 1 0 001-1v-4a1 1 0 011-1h2a1 1 0 011 1v4a1 1 0 001 1m-6 0h6"/></svg>`,
  users: `<svg class="w-[18px] h-[18px]" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="1.8"><path stroke-linecap="round" stroke-linejoin="round" d="M17 20h5v-2a3 3 0 00-5.356-1.857M17 20H7m10 0v-2c0-.656-.126-1.283-.356-1.857M7 20H2v-2a3 3 0 015.356-1.857M7 20v-2c0-.656.126-1.283.356-1.857m0 0a5.002 5.002 0 019.288 0M15 7a3 3 0 11-6 0 3 3 0 016 0zm6 3a2 2 0 11-4 0 2 2 0 014 0zM7 10a2 2 0 11-4 0 2 2 0 014 0z"/></svg>`,
  company: `<svg class="w-[18px] h-[18px]" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="1.8"><path stroke-linecap="round" stroke-linejoin="round" d="M19 21V5a2 2 0 00-2-2H7a2 2 0 00-2 2v16m14 0h2m-2 0h-5m-9 0H3m2 0h5M9 7h1m-1 4h1m4-4h1m-1 4h1m-5 10v-5a1 1 0 011-1h2a1 1 0 011 1v5m-4 0h4"/></svg>`,
  product: `<svg class="w-[18px] h-[18px]" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="1.8"><path stroke-linecap="round" stroke-linejoin="round" d="M20 7l-8-4-8 4m16 0l-8 4m8-4v10l-8 4m0-10L4 7m8 4v10M4 7v10l8 4"/></svg>`,
  category: `<svg class="w-[18px] h-[18px]" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="1.8"><path stroke-linecap="round" stroke-linejoin="round" d="M4 6a2 2 0 012-2h2a2 2 0 012 2v2a2 2 0 01-2 2H6a2 2 0 01-2-2V6zm10 0a2 2 0 012-2h2a2 2 0 012 2v2a2 2 0 01-2 2h-2a2 2 0 01-2-2V6zM4 16a2 2 0 012-2h2a2 2 0 012 2v2a2 2 0 01-2 2H6a2 2 0 01-2-2v-2zm10 0a2 2 0 012-2h2a2 2 0 012 2v2a2 2 0 01-2 2h-2a2 2 0 01-2-2v-2z"/></svg>`,
  addOrder: `<svg class="w-[18px] h-[18px]" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="1.8"><path stroke-linecap="round" stroke-linejoin="round" d="M9 13h6m-3-3v6m5 5H7a2 2 0 01-2-2V5a2 2 0 012-2h5.586a1 1 0 01.707.293l5.414 5.414a1 1 0 01.293.707V19a2 2 0 01-2 2z"/></svg>`,
  trackOrder: `<svg class="w-[18px] h-[18px]" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="1.8"><path stroke-linecap="round" stroke-linejoin="round" d="M17.657 16.657L13.414 20.9a1.998 1.998 0 01-2.827 0l-4.244-4.243a8 8 0 1111.314 0z"/><path stroke-linecap="round" stroke-linejoin="round" d="M15 11a3 3 0 11-6 0 3 3 0 016 0z"/></svg>`,
  buyerBids: `<svg class="w-[18px] h-[18px]" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="1.8"><path stroke-linecap="round" stroke-linejoin="round" d="M3 6l3 1m0 0l-3 9a5.002 5.002 0 006.001 0M6 7l3 9M6 7l6-2m6 2l3-1m-3 1l-3 9a5.002 5.002 0 006.001 0M18 7l3 9m-3-9l-6-2m0-2v2m0 16V5m0 16H9m3 0h3"/></svg>`,
  salesBoard: `<svg class="w-[18px] h-[18px]" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="1.8"><path stroke-linecap="round" stroke-linejoin="round" d="M9 17V7m0 10a2 2 0 01-2 2H5a2 2 0 01-2-2V7a2 2 0 012-2h2a2 2 0 012 2m0 10a2 2 0 002 2h2a2 2 0 002-2M9 7a2 2 0 012-2h2a2 2 0 012 2m0 10V7m0 10a2 2 0 002 2h2a2 2 0 002-2V7a2 2 0 00-2-2h-2a2 2 0 00-2 2"/></svg>`,
  quotations: `<svg class="w-[18px] h-[18px]" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="1.8"><path stroke-linecap="round" stroke-linejoin="round" d="M9 12h6m-6 4h6m2 5H7a2 2 0 01-2-2V5a2 2 0 012-2h5.586a1 1 0 01.707.293l5.414 5.414a1 1 0 01.293.707V19a2 2 0 01-2 2z"/></svg>`,
  settings: `<svg class="w-[18px] h-[18px]" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="1.8"><path stroke-linecap="round" stroke-linejoin="round" d="M10.325 4.317c.426-1.756 2.924-1.756 3.35 0a1.724 1.724 0 002.573 1.066c1.543-.94 3.31.826 2.37 2.37a1.724 1.724 0 001.065 2.572c1.756.426 1.756 2.924 0 3.35a1.724 1.724 0 00-1.066 2.573c.94 1.543-.826 3.31-2.37 2.37a1.724 1.724 0 00-2.572 1.065c-.426 1.756-2.924 1.756-3.35 0a1.724 1.724 0 00-2.573-1.066c-1.543.94-3.31-.826-2.37-2.37a1.724 1.724 0 00-1.065-2.572c-1.756-.426-1.756-2.924 0-3.35a1.724 1.724 0 001.066-2.573c-.94-1.543.826-3.31 2.37-2.37.996.608 2.296.07 2.572-1.065z"/><path stroke-linecap="round" stroke-linejoin="round" d="M15 12a3 3 0 11-6 0 3 3 0 016 0z"/></svg>`,
  homepage: `<svg class="w-[18px] h-[18px]" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="1.8"><path stroke-linecap="round" stroke-linejoin="round" d="M4 5a1 1 0 011-1h14a1 1 0 011 1v2a1 1 0 01-1 1H5a1 1 0 01-1-1V5zm0 8a1 1 0 011-1h6a1 1 0 011 1v6a1 1 0 01-1 1H5a1 1 0 01-1-1v-6zm12 0a1 1 0 011-1h2a1 1 0 011 1v6a1 1 0 01-1 1h-2a1 1 0 01-1-1v-6z"/></svg>`,
  brand: `<svg class="w-[18px] h-[18px]" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="1.8"><path stroke-linecap="round" stroke-linejoin="round" d="M7 7h.01M7 3h5c.512 0 1.024.195 1.414.586l7 7a2 2 0 010 2.828l-7 7a2 2 0 01-2.828 0l-7-7A1.994 1.994 0 013 12V7a4 4 0 014-4z"/></svg>`,
  manufacture: `<svg class="w-[18px] h-[18px]" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="1.8"><path stroke-linecap="round" stroke-linejoin="round" d="M19 21V9l-5 3V9l-5 3V5H5v16h14z"/></svg>`,
  premier: `<svg class="w-[18px] h-[18px]" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="1.8"><path stroke-linecap="round" stroke-linejoin="round" d="M11.049 2.927c.3-.921 1.603-.921 1.902 0l1.519 4.674a1 1 0 00.95.69h4.915c.969 0 1.371 1.24.588 1.81l-3.976 2.888a1 1 0 00-.363 1.118l1.518 4.674c.3.922-.755 1.688-1.538 1.118l-3.976-2.888a1 1 0 00-1.176 0l-3.976 2.888c-.783.57-1.838-.197-1.538-1.118l1.518-4.674a1 1 0 00-.363-1.118l-3.976-2.888c-.784-.57-.38-1.81.588-1.81h4.914a1 1 0 00.951-.69l1.519-4.674z"/></svg>`,
  auth: `<svg class="w-[18px] h-[18px]" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="1.8"><path stroke-linecap="round" stroke-linejoin="round" d="M12 15v2m-6 4h12a2 2 0 002-2v-6a2 2 0 00-2-2H6a2 2 0 00-2 2v6a2 2 0 002 2zm10-10V7a4 4 0 00-8 0v4h8z"/></svg>`,
  feedback: `<svg class="w-[18px] h-[18px]" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="1.8"><path stroke-linecap="round" stroke-linejoin="round" d="M7 8h10M7 12h4m1 8l-4-4H5a2 2 0 01-2-2V6a2 2 0 012-2h14a2 2 0 012 2v8a2 2 0 01-2 2h-3l-4 4z"/></svg>`,
};

@Component({
  selector: 'app-sidebar',
  imports: [CommonModule, RouterModule, SafeHtmlPipe],
  templateUrl: './app-sidebar.component.html',
})
export class AppSidebarComponent {

  navItems: NavItem[] = [];

  othersItems: NavItem[] = [
    {
      name: "Authentication",
      subItems: [
        { name: "Sign In", path: "/signin", pro: false },
        { name: "Sign Up", path: "/register-company", pro: false },
      ],
      icon: ICONS.auth
    },
    {
      name: "Feedback",
      subItems: [
        { name: "Inbox", path: "/management/feedback/inbox", pro: false },
        { name: "Submit Feedback", path: "/management/feedback/submit", pro: false },
      ],
      icon: ICONS.feedback
    }
  ];

  openSubmenu: string | null = null;
  subMenuHeights: { [key: string]: number } = {};
  @ViewChildren('subMenu') subMenuRefs!: QueryList<ElementRef>;
  readonly isExpanded$;
  readonly isMobileOpen$;
  readonly isHovered$;
  private subscription: Subscription = new Subscription();

  constructor(
    public sidebarService: SidebarService,
    private router: Router,
    private cdr: ChangeDetectorRef,
    private staticValueService: StaticValueService,
    private authService: AuthService
  ) {
    this.isExpanded$ = this.sidebarService.isExpanded$;
    this.isMobileOpen$ = this.sidebarService.isMobileOpen$;
    this.isHovered$ = this.sidebarService.isHovered$;
  }

  async ngOnInit() {
    this.subscription.add(
      this.router.events.subscribe(event => {
        if (event instanceof NavigationEnd) this.setActiveMenuFromRoute(this.router.url);
      })
    );

    this.setActiveMenuFromRoute(this.router.url);

    // Build role-based dynamic navigation
    this.buildNavigation();

    const claims = this.authService.getTokenClaims();
    const isKycOnly = (claims?.approve_fg || '').toLowerCase() === 'k' && (claims?.company_type || '').toUpperCase() !== 'ADMIN';
    if (isKycOnly) {
      return;
    }

    // Add Brand and Manufacture dynamically with crisp vector icons
    try {
      const catalogs: StaticValueCatalog[] = await firstValueFrom(this.staticValueService.getStaticValuesCatagory());
      catalogs.forEach(catalog => {
        if (catalog.catalogName === 'Brand') {
          this.navItems.push({
            name: catalog.catalogName,
            path: '/management/static-values',
            queryParams: { catalogId: catalog.catalogId },
            icon: ICONS.brand
          });
        } else if (catalog.catalogName === 'Manufacture') {
          this.navItems.push({
            name: catalog.catalogName,
            path: '/management/static-values',
            queryParams: { catalogId: catalog.catalogId },
            icon: ICONS.manufacture
          });
        } else if (catalog.catalogName === 'PremierBrands') {
          this.navItems.push({
            name: 'Premier Brands',
            path: '/management/static-values',
            queryParams: { catalogId: catalog.catalogId },
            icon: ICONS.premier
          });
        }
      });
    } catch (error) {
      console.error('Failed to fetch catalog items', error);
    }

    this.subscription.add(
      combineLatest([this.isExpanded$, this.isMobileOpen$, this.isHovered$]).subscribe(
        ([isExpanded, isMobileOpen, isHovered]) => {
          if (!isExpanded && !isMobileOpen && !isHovered) {
            this.cdr.detectChanges();
          }
        }
      )
    );
  }

  buildNavigation() {
    const authData = this.authService.getUserRoleAndCompanyType();
    const role = (authData.role || '').toLowerCase();
    const companyType = (authData.companyType || '').toUpperCase();
    const claims = this.authService.getTokenClaims();
    const approveFg = (claims?.approve_fg || '').toLowerCase();

    const baseItems: NavItem[] = [
      { name: "Dashboard", path: "/", icon: ICONS.dashboard }
    ];

    if (approveFg === 'k' && companyType !== 'ADMIN') {
      this.navItems = baseItems;
      return;
    }

    if (companyType === 'ADMIN' && role === 'admin') {
      // Super Admin menu
      baseItems.push(
        { name: "Company", path: "/management/company", icon: ICONS.company },
        { name: "Transactions", path: "/management/transactions", new: true, icon: ICONS.salesBoard },
        { name: "Credit Requests", path: "/management/credit-requests", new: true, icon: ICONS.buyerBids },
        { name: "Products", path: "/management/products", icon: ICONS.product },
        { name: "Categories", path: "/management/categories", icon: ICONS.category },
        { name: "Settings", path: "/management/static-values-catalog", icon: ICONS.settings },
        { name: "Homepage Settings", path: "/management/homepage-static-values-catalog", icon: ICONS.homepage },
        { name: "Add Advertisement", path: "/management/advertisements", icon: ICONS.premier }
      );
    } else if (companyType === 'MANUFACTURER' || companyType === 'WHOLESALER' || companyType === 'DISTRIBUTOR' || companyType === 'DEALER') {
      // W-Admin / D-Admin / M-Admin sees Users (own company only) and Credit Request; Editors do not
      if (role === 'admin') {
        baseItems.push(
          { name: "Users", path: "/management/users", icon: ICONS.users },
          { name: "Credit Request", path: "/management/credit-request", icon: ICONS.buyerBids }
        );
      }
      baseItems.push(
        { name: "Products", path: "/management/products", icon: ICONS.product },
        {
          name: "Buyers",
          icon: ICONS.addOrder,
          subItems: [
            { name: "My Order", path: "/management/BuyerBids" },
            { name: "Add Order", path: "/management/orders/add" },
            { name: "Track Order", path: "/management/orders/track" }
          ]
        },
        {
          name: "Sellers",
          icon: ICONS.salesBoard,
          subItems: [
            { name: "Quotation", path: "/management/quotations" },
            { name: "Sales Board", path: "/management/SalesBoard" }
          ]
        }
      );
    } else if (companyType === 'RETAILER') {
      // R-Admin sees Users (own company only) and Credit Request; Editors do not
      if (role === 'admin') {
        baseItems.push(
          { name: "Users", path: "/management/users", icon: ICONS.users },
          { name: "Credit Request", path: "/management/credit-request", icon: ICONS.buyerBids }
        );
      }
      baseItems.push(
        { name: "Products", path: "/management/products", icon: ICONS.product },
        {
          name: "Buyers",
          icon: ICONS.addOrder,
          subItems: [
            { name: "My Order", path: "/management/BuyerBids" },
            { name: "Add Order", path: "/management/orders/add" },
            { name: "Track Order", path: "/management/orders/track" }
          ]
        }
      );
    }

    const showFeedback = companyType === 'ADMIN' || companyType === 'MANUFACTURER' || companyType === 'WHOLESALER' || companyType === 'DISTRIBUTOR' || companyType === 'DEALER';
    this.othersItems = [
      {
        name: "Authentication",
        subItems: [
          { name: "Sign In", path: "/signin", pro: false },
          { name: "Sign Up", path: "/register-company", pro: false },
        ],
        icon: ICONS.auth
      }
    ];

    if (showFeedback) {
      this.othersItems.push({
        name: "Feedback",
        subItems: [
          { name: "Inbox", path: "/management/feedback/inbox", pro: false },
          { name: "Submit Feedback", path: "/management/feedback/submit", pro: false },
        ],
        icon: ICONS.feedback
      });
    }

    this.navItems = baseItems;
  }

  private isRetailerUser(): boolean {
    try {
      const claimsStr = localStorage.getItem('userClaims') || sessionStorage.getItem('userClaims');
      if (!claimsStr) return false;
      const claims = JSON.parse(claimsStr);
      const roleClaim = claims['role'] ||
                        claims['roles'] ||
                        claims['http://schemas.microsoft.com/ws/2008/06/identity/claims/role'];
      if (!roleClaim) return false;
      const rolesArray = Array.isArray(roleClaim) ? roleClaim : [roleClaim];
      return rolesArray.some((r: string) => r.toLowerCase() === 'retailer' || r.toLowerCase().startsWith('retailer_'));
    } catch (e) {
      console.error('Error checking retailer role:', e);
      return false;
    }
  }

  ngOnDestroy() {
    this.subscription.unsubscribe();
  }

  isActive(path?: string, queryParams?: { [key: string]: any }): boolean {
    if (!path) return false;
    const urlTree = this.router.parseUrl(this.router.url);
    const currentPath = '/' + (urlTree.root.children['primary']?.segments.map(s => s.path).join('/') || '');

    if (path === '/') {
      return currentPath === '/' || currentPath === '/dashboard';
    }

    const pathMatches = currentPath === path || currentPath.startsWith(path + '/');
    if (!pathMatches) return false;

    // If the nav item specifies queryParams (e.g. catalogId), require exact match
    if (queryParams && Object.keys(queryParams).length > 0) {
      return Object.keys(queryParams).every(
        key => String(urlTree.queryParams[key] ?? '') === String(queryParams[key] ?? '')
      );
    }

    // If the nav item has no queryParams, don't highlight it when another sibling with queryParams is active
    if (path === '/management/static-values' && urlTree.queryParams['catalogId']) {
      return false;
    }

    return true;
  }

  toggleSubmenu(name: string): void {
    this.openSubmenu = this.openSubmenu === name ? null : name;
  }

  private setActiveMenuFromRoute(currentUrl: string) {
    const menuGroups = [{ items: this.navItems, prefix: 'main' }, { items: this.othersItems, prefix: 'others' }];
    menuGroups.forEach(group => {
      group.items.forEach((nav) => {
        if (nav.subItems) {
          nav.subItems.forEach(subItem => {
            if (currentUrl === subItem.path) {
              this.openSubmenu = nav.name;
              this.cdr.detectChanges();
            }
          });
        }
      });
    });
  }

  onSubmenuClick() {
    this.isMobileOpen$.subscribe(isMobile => {
      if (isMobile) this.sidebarService.setMobileOpen(false);
    }).unsubscribe();
  }

  onSidebarMouseEnter() {
    this.isExpanded$.subscribe(expanded => {
      if (!expanded) this.sidebarService.setHovered(true);
    }).unsubscribe();
  }
}
