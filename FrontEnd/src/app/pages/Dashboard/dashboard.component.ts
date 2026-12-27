import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterModule } from '@angular/router';
import { BaseChartDirective } from 'ng2-charts';
import { Chart, registerables, ChartConfiguration, ChartOptions } from 'chart.js';
import Swal from 'sweetalert2';
import { ApiGatewayService } from '../../shared/services/api-gateway.service';
import { AuthService } from '../../shared/services/auth.service';
import { CompanyService } from '../../shared/services/management/company.service';
import { environment } from '../../../environments/environment';

Chart.register(...registerables);

interface DashboardOrder {
  id: number;
  orderNumber: string;
  customer: string;
  product: string;
  itemCount?: number;
  date: string | Date;
  amount: number;
  status: string;
}

interface CategoryRequestItem {
  orderId: number;
  orderNumber: string;
  buyerCompanyName: string;
  buyerType: string;
  status: string;
  createdAt: string | Date;
  productName: string;
  categoryName: string;
  quantity: number;
  unit: string;
}

@Component({
  selector: 'app-dashboard',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterModule, BaseChartDirective],
  templateUrl: './dashboard.component.html',
  styleUrls: ['./dashboard.component.css']
})
export class DashboardComponent implements OnInit {
  today = new Date();
  selectedPeriod: '6M' | '1Y' = '6M';
  loading = true;
  isSuperAdmin = false;
  companyType = '';

  stats = {
    totalOrders: 0,
    totalDeals: 0,
    totalProducts: 0,
    creditPoints: 0,
    totalTransactions: 0,
    pendingTransactions: 0,
    totalSiteVisits: 0,
    todaySiteVisits: 0,
    todaysPurchaseRequests: 0,
    newRequestsCount: 0,
    pendingCreditRequests: 0,
    totalCreditRequests: 0,
    totalCompanies: 0,
    totalSuspendedCompanies: 0,
    totalRetailers: 0,
    totalWholesalers: 0,
    totalManufacturers: 0,
    totalDealers: 0,
    totalSuccessfulTransactions: 0,
    quotesSent: 0,
    dealsClosed: 0
  };

  monthlySeries: { label: string; amount: number }[] = [];
  orders: DashboardOrder[] = [];
  latestCategoryRequests: CategoryRequestItem[] = [];

  // Advertisements & Notice Board
  noticeBoardAds: any[] = [];
  dashboardAds: any[] = [];
  shuffledDashboardAds: any[] = [];
  bannerAds: any[] = [];
  bannerSlides: Array<{ image: string; note?: string; advertisementId: number }> = [];
  bannerSlideIndex = 0;
  private bannerTimer: any = null;
  showNoticeBoardModal = false;
  showPushAdModal = false;
  adSlideIndex = new Map<number, number>();
  companiesList: any[] = [];
  adForm = {
    companyType: 'ALL',
    companyId: '',
    note: '',
    showInNoticeBoard: false,
    showInBanner: false
  };
  adFiles: File[] = [];
  adSubmitting = false;

  lineChartData: ChartConfiguration<'line'>['data'] = {
    labels: ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun'],
    datasets: [
      {
        label: 'Revenue (Rs.)',
        data: [0, 0, 0, 0, 0, 0],
        borderColor: '#0D9488',
        borderWidth: 2.5,
        backgroundColor: (context: any) => {
          const chart = context.chart;
          const { ctx, chartArea } = chart;
          if (!chartArea) return 'rgba(13, 148, 136, 0.14)';
          const gradient = ctx.createLinearGradient(0, chartArea.top, 0, chartArea.bottom);
          gradient.addColorStop(0, 'rgba(13, 148, 136, 0.28)');
          gradient.addColorStop(1, 'rgba(13, 148, 136, 0.01)');
          return gradient;
        },
        fill: true,
        tension: 0.42,
        pointBackgroundColor: '#FFFFFF',
        pointBorderColor: '#0D9488',
        pointBorderWidth: 2.5,
        pointRadius: 4,
        pointHoverRadius: 6,
      }
    ]
  };

  lineChartOptions: ChartOptions<'line'> = {
    responsive: true,
    maintainAspectRatio: false,
    interaction: {
      mode: 'index',
      intersect: false,
    },
    plugins: {
      legend: { display: false },
      tooltip: {
        backgroundColor: '#0F172A',
        titleColor: '#F8FAFC',
        bodyColor: '#E2E8F0',
        padding: 12,
        cornerRadius: 10,
        displayColors: false,
        titleFont: { family: 'Plus Jakarta Sans', size: 12, weight: 'bold' },
        bodyFont: { family: 'Outfit', size: 13, weight: 600 },
      }
    },
    scales: {
      x: {
        grid: { display: false },
        border: { display: false },
        ticks: {
          color: '#64748B',
          font: { family: 'Plus Jakarta Sans', size: 12, weight: 500 }
        }
      },
      y: {
        beginAtZero: true,
        border: { display: false, dash: [4, 4] },
        grid: { color: '#EEF2F6' },
        ticks: {
          color: '#64748B',
          font: { family: 'Plus Jakarta Sans', size: 11, weight: 500 },
          callback: (value) => `Rs ${Number(value) >= 1000 ? (Number(value) / 1000) + 'k' : value}`
        }
      }
    }
  };

  pieChartData: ChartConfiguration<'doughnut'>['data'] = {
    labels: ['Quotation Sent', 'Deals Closed'],
    datasets: [
      {
        data: [0, 0],
        backgroundColor: ['#0F172A', '#14B8A6'],
        hoverBackgroundColor: ['#1E293B', '#0D9488'],
        borderWidth: 0,
        hoverOffset: 6,
      }
    ]
  };

  pieChartOptions: ChartOptions<'doughnut'> = {
    responsive: true,
    maintainAspectRatio: false,
    cutout: '72%',
    plugins: {
      legend: { display: false },
      tooltip: {
        backgroundColor: '#0F172A',
        titleColor: '#F8FAFC',
        bodyColor: '#E2E8F0',
        padding: 10,
        cornerRadius: 10,
      }
    }
  };

  constructor(
    private apiGateway: ApiGatewayService,
    private authService: AuthService,
    private companyService: CompanyService
  ) {}

  ngOnInit(): void {
    this.isSuperAdmin = this.authService.isSuperAdmin();
    this.companyType = this.authService.getUserRoleAndCompanyType().companyType || '';
    this.loadDashboard();
    this.loadAdvertisements();
    if (this.isSuperAdmin) {
      this.companyService.getCompanys().subscribe({
        next: (list: any[]) => { this.companiesList = list || []; },
        error: () => {}
      });
    }
  }

  loadAdvertisements(): void {
    this.apiGateway.get<any>('/api/Advertisements/feed', { requiresAuth: true }).subscribe({
      next: (res) => {
        this.noticeBoardAds = res?.noticeBoard || [];
        this.bannerAds = res?.bannerAds || [];
        this.dashboardAds = res?.dashboardAds || [];
        this.buildBannerSlides();
        this.buildShuffledDashboardAds();
      },
      error: () => {}
    });
  }

  buildBannerSlides(): void {
    if (this.bannerTimer) {
      clearInterval(this.bannerTimer);
      this.bannerTimer = null;
    }
    const slides: Array<{ image: string; note?: string; advertisementId: number }> = [];
    for (const ad of this.bannerAds || []) {
      const imgs: string[] = ad?.images || [];
      if (imgs.length > 0) {
        for (const img of imgs) {
          slides.push({ image: img, note: ad.note, advertisementId: ad.advertisementId });
        }
      } else if (ad?.note) {
        slides.push({ image: '', note: ad.note, advertisementId: ad.advertisementId });
      }
    }
    this.bannerSlides = slides;
    this.bannerSlideIndex = 0;
    if (slides.length > 1) {
      this.bannerTimer = setInterval(() => {
        this.bannerSlideIndex = (this.bannerSlideIndex + 1) % this.bannerSlides.length;
      }, 5000);
    }
  }

  prevBannerSlide(): void {
    if (this.bannerSlides.length <= 1) return;
    this.bannerSlideIndex = (this.bannerSlideIndex - 1 + this.bannerSlides.length) % this.bannerSlides.length;
  }

  nextBannerSlide(): void {
    if (this.bannerSlides.length <= 1) return;
    this.bannerSlideIndex = (this.bannerSlideIndex + 1) % this.bannerSlides.length;
  }

  setBannerSlide(idx: number): void {
    this.bannerSlideIndex = idx;
  }

  buildShuffledDashboardAds(): void {
    // Top 5 in date order from API, placed in random order
    const topFiveAds = (this.dashboardAds || []).slice(0, 5);
    const shuffled = [...topFiveAds];
    for (let i = shuffled.length - 1; i > 0; i--) {
      const j = Math.floor(Math.random() * (i + 1));
      [shuffled[i], shuffled[j]] = [shuffled[j], shuffled[i]];
    }
    this.shuffledDashboardAds = shuffled;
  }

  getAdImageUrl(fileName: string): string {
    return `${environment.apiBaseUrl}/api/CompanyFile?fileName=${encodeURIComponent(fileName)}`;
  }

  getAdSlideIndex(adId: number): number {
    return this.adSlideIndex.get(adId) || 0;
  }

  prevAdSlide(ad: any, event?: MouseEvent): void {
    if (event) event.stopPropagation();
    const len = ad?.images?.length || 0;
    if (len <= 1) return;
    const cur = this.getAdSlideIndex(ad.advertisementId);
    this.adSlideIndex.set(ad.advertisementId, (cur - 1 + len) % len);
  }

  nextAdSlide(ad: any, event?: MouseEvent): void {
    if (event) event.stopPropagation();
    const len = ad?.images?.length || 0;
    if (len <= 1) return;
    const cur = this.getAdSlideIndex(ad.advertisementId);
    this.adSlideIndex.set(ad.advertisementId, (cur + 1) % len);
  }

  setAdSlide(adId: number, idx: number): void {
    this.adSlideIndex.set(adId, idx);
  }

  openPushAdModal(): void {
    this.adForm = { companyType: 'ALL', companyId: '', note: '', showInNoticeBoard: false, showInBanner: false };
    this.adFiles = [];
    this.showPushAdModal = true;
  }

  onAdFilesSelected(event: any): void {
    const files: FileList = event?.target?.files;
    if (!files) return;
    this.adFiles = Array.from(files);
  }

  submitAdvertisement(): void {
    if (!this.adForm.note.trim() && this.adFiles.length === 0) {
      Swal.fire('Required', 'Please enter a note or attach at least one image.', 'warning');
      return;
    }

    const fd = new FormData();
    fd.append('companyType', this.adForm.companyType || 'ALL');
    if (this.adForm.companyId) fd.append('companyId', String(this.adForm.companyId));
    fd.append('note', this.adForm.note.trim());
    fd.append('showInNoticeBoard', String(!!this.adForm.showInNoticeBoard));
    fd.append('showInBanner', String(!!this.adForm.showInBanner));
    for (const f of this.adFiles) {
      fd.append('files', f);
    }

    this.adSubmitting = true;
    this.apiGateway.post<any>('/api/Advertisements', fd, { requiresAuth: true }).subscribe({
      next: () => {
        this.adSubmitting = false;
        this.showPushAdModal = false;
        Swal.fire('Published!', 'Advertisement published successfully.', 'success');
        this.loadAdvertisements();
      },
      error: (err) => {
        this.adSubmitting = false;
        Swal.fire('Error', err?.error?.message || 'Failed to publish advertisement.', 'error');
      }
    });
  }

  loadDashboard(): void {
    this.loading = true;
    this.apiGateway.get<any>('/api/Dashboard/summary', { requiresAuth: true }).subscribe({
      next: (res) => {
        const data = res?.result || res?.data || res;
        if (!data) {
          this.loading = false;
          return;
        }
        this.isSuperAdmin = !!data.isSuperAdmin;
        const s = data.stats || {};
        this.stats = {
          totalOrders: Number(s.totalOrders ?? 0),
          totalDeals: Number(s.totalDeals ?? 0),
          totalProducts: Number(s.totalProducts ?? 0),
          creditPoints: Number(s.creditPoints ?? 0),
          totalTransactions: Number(s.totalTransactions ?? 0),
          pendingTransactions: Number(s.pendingTransactions ?? 0),
          totalSiteVisits: Number(s.totalSiteVisits ?? 0),
          todaySiteVisits: Number(s.todaySiteVisits ?? 0),
          todaysPurchaseRequests: Number(s.todaysPurchaseRequests ?? 0),
          newRequestsCount: Number(s.newRequestsCount ?? 0),
          pendingCreditRequests: Number(s.pendingCreditRequests ?? 0),
          totalCreditRequests: Number(s.totalCreditRequests ?? 0),
          totalCompanies: Number(s.totalCompanies ?? 0),
          totalSuspendedCompanies: Number(s.totalSuspendedCompanies ?? 0),
          totalRetailers: Number(s.totalRetailers ?? 0),
          totalWholesalers: Number(s.totalWholesalers ?? 0),
          totalManufacturers: Number(s.totalManufacturers ?? 0),
          totalDealers: Number(s.totalDealers ?? 0),
          totalSuccessfulTransactions: Number(s.totalSuccessfulTransactions ?? s.dealsClosed ?? 0),
          quotesSent: Number(s.quotesSent ?? 0),
          dealsClosed: Number(s.dealsClosed ?? 0)
        };

        this.monthlySeries = Array.isArray(data.monthlySeries) ? data.monthlySeries : [];
        this.applyLineChartPeriod();

        this.pieChartData = {
          ...this.pieChartData,
          datasets: [{
            ...this.pieChartData.datasets[0],
            data: [this.stats.quotesSent, this.stats.dealsClosed]
          }]
        };

        this.orders = (data.recentOrders || []).map((o: any) => ({
          id: o.id,
          orderNumber: o.orderNumber || `ORD-${o.id}`,
          customer: o.customer || 'Company',
          product: o.itemCount && o.itemCount > 1 ? `${o.product} (+${o.itemCount - 1} more)` : (o.product || 'Order Items'),
          itemCount: o.itemCount,
          date: o.date,
          amount: Number(o.amount ?? 0),
          status: o.status || 'Pending'
        }));

        this.latestCategoryRequests = (data.latestCategoryRequests || []).map((r: any) => ({
          orderId: r.orderId,
          orderNumber: r.orderNumber || `ORD-${r.orderId}`,
          buyerCompanyName: r.buyerCompanyName || 'Buyer',
          buyerType: r.buyerType || '',
          status: r.status || 'pending',
          createdAt: r.createdAt,
          productName: r.productName || 'Product',
          categoryName: r.categoryName || 'Category',
          quantity: Number(r.quantity ?? 1),
          unit: r.unit || 'pcs'
        }));

        this.loading = false;
      },
      error: (err) => {
        console.error('Failed to load dashboard summary', err);
        this.loading = false;
      }
    });
  }

  get totalQuotesAndDeals(): number {
    const data = this.pieChartData.datasets[0].data as number[];
    return data.reduce((sum, n) => sum + n, 0);
  }

  get dealConversionRate(): number {
    const data = this.pieChartData.datasets[0].data as number[];
    const total = this.totalQuotesAndDeals;
    return total ? Math.round((data[1] / total) * 100) : 0;
  }

  get totalSalesVolume(): number {
    const data = this.lineChartData.datasets[0].data as number[];
    return data.reduce((sum, n) => sum + n, 0);
  }

  getInitials(name: string): string {
    return (name || 'U')
      .split(' ')
      .map(p => p[0])
      .slice(0, 2)
      .join('')
      .toUpperCase();
  }

  setPeriod(period: '6M' | '1Y') {
    this.selectedPeriod = period;
    this.applyLineChartPeriod();
  }

  private applyLineChartPeriod(): void {
    const slice = this.selectedPeriod === '6M'
      ? this.monthlySeries.slice(-6)
      : this.monthlySeries;

    this.lineChartData = {
      ...this.lineChartData,
      labels: slice.map(m => m.label),
      datasets: [{
        ...this.lineChartData.datasets[0],
        data: slice.map(m => Number(m.amount ?? 0))
      }]
    };
  }
}
