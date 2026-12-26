// signin-form.component.ts
import { CommonModule } from '@angular/common';
import { Component, OnInit } from '@angular/core';
import { LabelComponent } from '../../form/label/label.component';
import { RouterModule, Router, ActivatedRoute } from '@angular/router';
import { FormGroup, FormBuilder, Validators, ReactiveFormsModule } from '@angular/forms';
import { AuthService } from '../../../services/auth.service';
import { InactivityService } from '../../../services/inactivity.service';
import { SocialAuthSimpleService } from '../../../services/social-auth-simple.service';
import { SocialUser } from '../../../models/auth.models';  // Import SocialUser, not SocialLoginRequest
import { UiService } from '../../../../../app/ui.service';
import { NotificationService } from '../../../services/notification.service';
import { OtpPopupComponent } from '../../../components/CustomComponents/otp-popup/otp-popup.component';
import { StatusPopupComponent } from '../../../components/CustomComponents/status-popup/status-popup.component';
import { UserService } from '../../../services/management/user.service';

@Component({
  selector: 'app-signin-form',
  standalone: true,
  imports: [
    CommonModule,
    LabelComponent,
    RouterModule,
    ReactiveFormsModule,
    OtpPopupComponent,
    StatusPopupComponent
  ],
  templateUrl:  './signin-form.component.html',
  styles: ``
})
export class SigninFormComponent implements OnInit {
  showPassword = false;
  loginForm! : FormGroup;
  errorMessage = '';
  isLoading = false;
  isSocialLoading = false;
  returnUrl: string = '';
  showOtp = true;
  showSocialLinkPrompt = false;
  socialLinkEmail = '';
  socialLinkUserId: number | null = null;
  socialLinkMessage = '';
  socialLinkError = '';
  isLinkingSocial = false;
   

  constructor(
    private formBuilder: FormBuilder,
    private authService: AuthService,
    private socialAuthService: SocialAuthSimpleService,
    private inactivityService: InactivityService,
    private router: Router,
    private route:  ActivatedRoute, 
    public ui: UiService,
    private userService: UserService,
    private notificationService: NotificationService
  ) {
  }

  ngOnInit() {
    localStorage.removeItem('socialUser');
    this.returnUrl = this.route.snapshot.queryParams['returnUrl'] || '/';

    this.loginForm = this. formBuilder.group({
      email: ['', [
        Validators.required,  // Check if email is provided
        Validators.email,     // Angular built-in email validation
        Validators.pattern(/^[a-zA-Z0-9._%+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,}$/)  // Custom regex pattern for email validation
      ]],
      password: [''],
      oTP: [''],
      rememberMe: [false]
    });
  }

  togglePasswordVisibility() {
    this.showPassword = !this.showPassword;
  }
    SendOTP(){
       if (this.loginForm.invalid) {
      this.errorMessage = 'Email is Required';
      return;
    } 
    
this.isLoading=true;
    const { email} = this.loginForm. value;
     this.authService.SendOPT(email).subscribe({
      next: (response: any) => {
      
      this.ui.openOtp(); 
      
this.isLoading=false;
      },
      error: (error: any) => {
  if (error?.status === 0) {
    this.errorMessage = 'Unable to connect to server';
  } else if (error?.status === 400 || error?.status === 401) {
    this.errorMessage = error?.error?.result?.error || error?.error?.result?.message || error?.error?.error || 'Invalid email or OTP';
  } else if (error?.status === 403) {
    this.errorMessage = error?.error?.result?.error || error?.error?.result?.message || 'Your account is under review. Please contact administrator';
  } else if (error?.status === 409) {
    this.errorMessage = error?.error?.result?.error || error?.error?.error || 'Email not found or already in use';
  } else if (error?.error?.result?.message || error?.error?.result?.error || error?.error?.message) {
    this.errorMessage = error?.error?.result?.message || error?.error?.result?.error || error?.error?.message;
  } else {
    this.errorMessage = 'Something went wrong. Please try again';
  }
  this.isLoading = false;
  this.isSocialLoading = false;
  this.ui.showStatus(this.errorMessage, 'error');
  setTimeout(() => this.errorMessage = '', 5000);

  console.error('HTTP Error:', error);
}
    });
    } 

  onSignIn() {
    if (this.loginForm.invalid) {
      this.errorMessage = 'Please fill in all required fields correctly';
      return;
    }
    const { email, password,oTP, rememberMe } = this.loginForm. value;
    this.isLoading = true;
    this. errorMessage = '';
this.isLoading=true;
    this. authService.login(email, password,oTP, rememberMe).subscribe({
      next: (response:  any) => {
        this.isLoading = false;
        this.ui.setOtpVerifying(false);
        const token = response?.result?.token || response?.token;
        
        if (token) {
          this.inactivityService.initInactivityTimer();
          this.ui.closeOtp();
          const emailLower = (email || '').trim().toLowerCase();
          const linkedKey = `socialLinkDone_${emailLower}`;
          const alreadyHandled = localStorage.getItem(linkedKey) === 'true';

          // First-time OTP login: prompt to link Google/Facebook using the same registered email
          if (!alreadyHandled && oTP) {
            const claims = this.authService.getTokenClaims();
            const uid = Number(claims?.Userid ?? claims?.userId ?? claims?.sub ?? 0);
            this.socialLinkEmail = emailLower;
            this.socialLinkUserId = uid || null;
            this.socialLinkError = '';
            this.socialLinkMessage = '';
            this.showSocialLinkPrompt = true;
            return;
          }

          this.navigateAfterLogin();
        } else {
          this.errorMessage = 'No token received from server. ';
          if (oTP) {
            this.ui.setOtpError('No token received from server.');
          }
        }
      },
      error: (error: any) => {
        this.isLoading = false;
        this.ui.setOtpVerifying(false);
        let msg = 'Invalid credentials. Please check your OTP and try again.';
        if (error?.status === 0) {
          msg = 'Unable to connect to server.';
        } else {
          msg =
            error?.error?.result?.message ||
            error?.error?.result?.error ||
            error?.error?.message ||
            error?.error?.error ||
            error?.message ||
            msg;
        }
        this.errorMessage = msg;
        if (oTP) {
          this.ui.setOtpError(msg);
        } else {
          this.ui.closeOtp();
          this.ui.showStatus(msg, 'error');
        }
      }
    });
  }

  signInWithGoogle() {
    if (this.isSocialLoading) {
      console.warn('⚠️ Social login already in progress');
      return;
    }

    this.isSocialLoading = true;
    this.errorMessage = '';
    console.log('🔵 Initiating Google sign-in...');

    const resetTimer = setTimeout(() => {
      if (this.isSocialLoading) {
        this.isSocialLoading = false;
      }
    }, 30000);

    this.socialAuthService.signInWithGoogle()
      .then(user => {
        clearTimeout(resetTimer);
        console.log('Google sign-in successful:', user);
        this.handleSocialLogin(user);
      })
      .catch(error => {
        clearTimeout(resetTimer);
        this.isSocialLoading = false;
        console.error('Google sign-in failed:', error);
        this.errorMessage = error?.message || 'Google sign-in failed. Please try again.';
      });
  }

  signInWithFacebook() {
    // Prevent double-click
    if (this. isSocialLoading) {
      console.warn('⚠️ Social login already in progress');
      return;
    }

    this.isSocialLoading = true;
    this.errorMessage = '';

    this.socialAuthService.signInWithFacebook()
      .then(user => {
        this.handleSocialLogin(user);  // Pass entire user object
      })
      .catch(error => {
        this.isSocialLoading = false;
        console. error(' Facebook sign-in failed:', error);
        this.errorMessage = error?.message || 'Facebook sign-in failed.  Please try again.';
      });
  }

  private handleSocialLogin(socialUser: SocialUser) {
    const rememberMe = this.loginForm.get('rememberMe')?.value || false;


    this.authService.socialLogin(socialUser,rememberMe).subscribe({
      next: (response: any) => {
        this.isSocialLoading = false;
    
         const token = response?.result?.token || response?.token;
        if (token) {
          this.inactivityService.initInactivityTimer();
          this.navigateAfterLogin();
        } else {
          this.errorMessage = 'No token received from server. ';
        }
      },
      error: (error: any) => {
        this.isSocialLoading = false;
        if (error?.status == 401) {
          localStorage.setItem('socialUser', JSON.stringify(socialUser));
          localStorage.setItem('Messagelg', error?.error?.result?.message || 'Company not registered. Please complete signup.');
          this.router.navigate(['/register-company'], {
            queryParamsHandling: 'preserve'
          });
          return;
        }
        const errorMsg = error?.error?.result?.message ||
                         error?.error?.message ||
                         error?.error?.title ||
                         error?.message ||
                         'Social login failed. Please try regular login.';
        this.errorMessage = errorMsg;
        this.ui.showStatus(errorMsg, 'error');
      }
    });
  }

  private navigateAfterLogin() {
    this.notificationService.requestPermission();
    const navigationPath = this.returnUrl.startsWith('/') 
      ? this.returnUrl 
      : '/' + this.returnUrl;
    this.router.navigate([navigationPath], { replaceUrl: true });
  }

  // Form control getters
  get email() {
    return this.loginForm.get('email');
  }

  get password() {
    return this.loginForm.get('password');
  }

  get rememberMeControl() {
    return this.loginForm.get('rememberMe');
  }
  verifyOtp(otp: string) {
      this.loginForm.patchValue({
    oTP: otp
  });
  this.onSignIn();
}

  sendOtpAgain() {
    this.ui.closeOtp();
    this.SendOTP();
  }

  linkAccountWithGoogle() {
    this.linkSocialProvider('google');
  }

  linkAccountWithFacebook() {
    this.linkSocialProvider('facebook');
  }

  private linkSocialProvider(provider: 'google' | 'facebook') {
    if (this.isLinkingSocial) return;
    this.isLinkingSocial = true;
    this.socialLinkError = '';
    this.socialLinkMessage = '';

    const promise = provider === 'google'
      ? this.socialAuthService.signInWithGoogle()
      : this.socialAuthService.signInWithFacebook();

    promise.then((socialUser: SocialUser) => {
      const socialEmail = (socialUser.email || '').trim().toLowerCase();
      if (!socialEmail || socialEmail !== this.socialLinkEmail) {
        this.isLinkingSocial = false;
        this.socialLinkError = `Email mismatch! Please pick the ${provider === 'google' ? 'Google' : 'Facebook'} account registered as ${this.socialLinkEmail}.`;
        return;
      }

      if (!this.socialLinkUserId) {
        this.isLinkingSocial = false;
        localStorage.setItem(`socialLinkDone_${this.socialLinkEmail}`, 'true');
        this.showSocialLinkPrompt = false;
        this.navigateAfterLogin();
        return;
      }

      const payload: any = {
        id: this.socialLinkUserId,
        email: this.socialLinkEmail
      };
      if (provider === 'google') payload.googleId = socialUser.id || socialUser.token || 'linked';
      else payload.facebookId = socialUser.id || socialUser.token || 'linked';

      this.userService.linkSocialAccount(this.socialLinkUserId, payload).subscribe({
        next: () => {
          this.isLinkingSocial = false;
          localStorage.setItem(`socialLinkDone_${this.socialLinkEmail}`, 'true');
          this.socialLinkMessage = `${provider === 'google' ? 'Google' : 'Facebook'} account linked successfully!`;
          setTimeout(() => {
            this.showSocialLinkPrompt = false;
            this.navigateAfterLogin();
          }, 900);
        },
        error: () => {
          this.isLinkingSocial = false;
          this.socialLinkError = 'Could not save the social link right now. You can try again or skip.';
        }
      });
    }).catch((err: any) => {
      this.isLinkingSocial = false;
      this.socialLinkError = err?.message || `Failed to connect ${provider}. Please try again.`;
    });
  }

  skipSocialLink() {
    if (this.socialLinkEmail) {
      localStorage.setItem(`socialLinkDone_${this.socialLinkEmail}`, 'true');
    }
    this.showSocialLinkPrompt = false;
    this.navigateAfterLogin();
  }

}