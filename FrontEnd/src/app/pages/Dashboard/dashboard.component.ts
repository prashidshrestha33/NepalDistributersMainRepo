import { Component } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterModule } from '@angular/router';
import { BaseChartDirective } from 'ng2-charts';
import { Chart, registerables, ChartConfiguration, ChartOptions } from 'chart.js';

Chart.register(...registerables);

interface Order {
  id: number;
  customer: string;
  product: string;
  date: Date;
  amount: number;
  status: string;
}

@Component({
  selector: 'app-dashboard',
  standalone: true,
  imports: [CommonModule, RouterModule, BaseChartDirective],
  templateUrl: './dashboard.component.html',
  styleUrls: ['./dashboard.component.css']
})
export class DashboardComponent {
  today = new Date();
  selectedPeriod: '6M' | '1Y' = '6M';

  stats = {
    totalOrders: 120,
    totalDeals: 85,
    totalProducts: 300,
    creditPoints: 4500
  };

  // Line / Area chart
  lineChartData: ChartConfiguration<'line'>['data'] = {
    labels: ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun'],
    datasets: [
      {
        label: 'Revenue (Rs.)',
        data: [5000, 8000, 6200, 9400, 12100, 15400],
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

  // Doughnut chart
  pieChartData: ChartConfiguration<'doughnut'>['data'] = {
    labels: ['Quotation Sent', 'Deals Closed'],
    datasets: [
      {
        data: [80, 45],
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

  orders: Order[] = [
    { id: 1, customer: 'John Doe', product: 'Product A', date: new Date(), amount: 500, status: 'Pending' },
    { id: 2, customer: 'Jane Smith', product: 'Product B', date: new Date(), amount: 800, status: 'Completed' }
  ];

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
    if (period === '6M') {
      this.lineChartData = {
        ...this.lineChartData,
        labels: ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun'],
        datasets: [{ ...this.lineChartData.datasets[0], data: [5000, 8000, 6200, 9400, 12100, 15400] }]
      };
    } else {
      this.lineChartData = {
        ...this.lineChartData,
        labels: ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'],
        datasets: [{ ...this.lineChartData.datasets[0], data: [5000, 8000, 6200, 9400, 12100, 15400, 14200, 16800, 18900, 17500, 21200, 24600] }]
      };
    }
  }
}
