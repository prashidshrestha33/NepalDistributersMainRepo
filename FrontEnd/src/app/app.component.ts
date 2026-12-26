import { Component, OnInit, OnDestroy } from '@angular/core';
import { RouterModule, Router, NavigationEnd, ActivatedRoute } from '@angular/router';
import { InactivityService } from './shared/services/inactivity.service';
import { AuthService } from './shared/services/auth.service';
import { NotificationService } from '../app/shared/services/notification.service';
import { ApiGatewayService } from './shared/services/api-gateway.service';
import { filter } from 'rxjs/operators';

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [RouterModule],
  templateUrl: './app.component.html',
  styleUrl: './app.component.css',
})
export class AppComponent implements OnInit, OnDestroy {

  title = 'Nepal Distributors';
  notificationsEnabled = false;


  constructor(
    private inactivityService: InactivityService,
    private authService: AuthService,
    private router: Router,
    private activatedRoute: ActivatedRoute,
    private notificationService: NotificationService,
    private apiGateway: ApiGatewayService,
  ) {}

  ngOnInit() {
    if (!sessionStorage.getItem('nd_visit_tracked')) {
      sessionStorage.setItem('nd_visit_tracked', '1');
      this.apiGateway.post('/api/Dashboard/track-visit', { pagePath: window.location.pathname || '/' }, { requiresAuth: false })
        .subscribe({ error: () => {} });
    }

    // 🔥 Firebase listener
    this.notificationService.listenForMessages();
    this.checkNotificationStatus();

    if (this.authService.isAuthenticated()) {
      this.requestNotificationPermission();
      this.inactivityService.initInactivityTimer();
    }

    // ✅ Listen for route change (breadcrumb + inactivity)
    this.router.events
      .pipe(filter(event => event instanceof NavigationEnd))
      .subscribe(() => {



        // 🔹 Inactivity handling
        if (this.authService.isAuthenticated()) {
          this.inactivityService.resetInactivityTimer();
        } else {
          this.inactivityService.stopInactivityTimer();
        }
      });
  }


  // ================= NOTIFICATION =================

  private shouldRegisterFcm(): boolean {
    try {
      const claims = this.authService.getTokenClaims();
      if (!claims) return false;
      if (typeof Notification !== 'undefined' && Notification.permission === 'granted') {
        return true;
      }
      const noFmcClaim = claims.no_fmc === 'y';
      const tokenSet = localStorage.getItem('fcmToken_set');
      const currentAuthToken = this.authService.getToken() || '';
      const tokenOwnerChanged = localStorage.getItem('fcmToken_token_owner') !== currentAuthToken.slice(-16);

      return noFmcClaim || !tokenSet || tokenOwnerChanged;
    } catch (e) {
      return true;
    }
  }

  private async checkNotificationStatus() {
    if (Notification.permission === 'granted') {
      this.notificationsEnabled = true;
      return;
    }
    if (Notification.permission === 'denied') {
      this.notificationsEnabled = false;
      return;
    }
  }

  private async requestNotificationPermission() {
    try {
      if (this.shouldRegisterFcm()) {
        await this.notificationService.requestPermission();
      }
    } catch (error) {}
  }

  async enableNotifications() {
    const token = await this.notificationService.requestPermission();
    if (token) {
      alert('Notifications enabled successfully!');
      return token;
    } else {
      return null;
    }
  }

  ngOnDestroy() {
    this.inactivityService.stopInactivityTimer();
  }
}
