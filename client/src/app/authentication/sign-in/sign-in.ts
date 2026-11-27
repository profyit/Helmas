import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { AuthService } from '@app/authentication/auth.service';
import { environment } from '@environments/environment';

@Component({
  selector: 'app-sign-in',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, MatButtonModule, MatFormFieldModule, MatInputModule],
  templateUrl: './sign-in.html',
  styleUrl: './sign-in.scss',
})
export class SignIn {
  private readonly auth = inject(AuthService);
  private readonly route = inject(ActivatedRoute);
  protected readonly busy = signal(false);
  protected readonly error = signal('');
  protected readonly form = new FormGroup({
    email: new FormControl('', { nonNullable: true, validators: [control => Validators.required(control), control => Validators.email(control)] }),
    password: new FormControl('', { nonNullable: true, validators: [control => Validators.required(control)] }),
  });

  protected submit(): void { void this.signIn(); }

  private async signIn(): Promise<void> {
    if (this.form.invalid || this.busy()) return;
    this.busy.set(true);
    this.error.set('');
    try {
      const returnUrl = this.route.snapshot.queryParamMap.get('returnUrl');
      if (!returnUrl) throw new Error('Missing authorization request.');
      const target = new URL(returnUrl, environment.oidcAuthority);
      if (target.origin !== new URL(environment.oidcAuthority).origin || target.pathname !== '/connect/authorize'
        || target.username || target.password || target.hash) throw new Error('Invalid authorization target.');
      const values = this.form.getRawValue();
      await this.auth.submitCredentials(values.email, values.password);
      location.assign(target.href);
    } catch {
      this.error.set('Sign-in failed. Check your credentials, restart sign-in or try again later.');
    } finally {
      this.form.controls.password.reset();
      this.busy.set(false);
    }
  }
}
