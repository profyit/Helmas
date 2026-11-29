import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { apply, email, form, FormField, FormRoot, required, schema } from '@angular/forms/signals';
import { ActivatedRoute } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { AuthService } from '@app/authentication/auth.service';
import { environment } from '@environments/environment';

// Each credential control owns its validation; the form applies both and coordinates submit.
const emailSchema = schema<string>((path) => {
  required(path, { message: 'Email is required.' });
  email(path, { message: 'Enter a valid email address.' });
});
const passwordSchema = schema<string>((path) => {
  required(path, { message: 'Password is required.' });
});

@Component({
  selector: 'app-sign-in',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormField, FormRoot, MatButtonModule, MatFormFieldModule, MatInputModule],
  templateUrl: './sign-in.html',
  styleUrl: './sign-in.scss',
})
export class SignIn {
  private readonly auth = inject(AuthService);
  private readonly route = inject(ActivatedRoute);
  protected readonly busy = signal(false);
  protected readonly error = signal('');
  private readonly model = signal({ email: '', password: '' });
  protected readonly signInForm = form(
    this.model,
    (root) => {
      apply(root.email, emailSchema);
      apply(root.password, passwordSchema);
    },
    {
      submission: {
        action: () => {
          void this.signIn();
          return Promise.resolve(undefined);
        },
      },
    },
  );

  private async signIn(): Promise<void> {
    if (this.busy()) return;
    this.busy.set(true);
    this.error.set('');
    try {
      const returnUrl = this.route.snapshot.queryParamMap.get('returnUrl');
      if (!returnUrl) throw new Error('Missing authorization request.');
      const target = new URL(returnUrl, environment.oidcAuthority);
      if (target.origin !== new URL(environment.oidcAuthority).origin || target.pathname !== '/connect/authorize'
        || target.username || target.password || target.hash) throw new Error('Invalid authorization target.');
      const values = this.model();
      await this.auth.submitCredentials(values.email, values.password);
      location.assign(target.href);
    } catch {
      this.error.set('Sign-in failed. Check your credentials, restart sign-in or try again later.');
    } finally {
      this.model.update((value) => ({ ...value, password: '' }));
      this.busy.set(false);
    }
  }
}
