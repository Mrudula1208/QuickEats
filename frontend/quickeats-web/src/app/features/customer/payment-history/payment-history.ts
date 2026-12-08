import { Component, signal } from '@angular/core';
import { CommonModule, DatePipe } from '@angular/common';
import { Router } from '@angular/router';
import { Payment } from '../../../core/models/payment.model';
import { PaymentService } from '../../../core/services/payment.service';
import { AuthService } from '../../../core/services/auth.service';
import { ToastrService } from 'ngx-toastr';

@Component({
  selector: 'app-payment-history',
  standalone: true,
  imports: [CommonModule, DatePipe],
  templateUrl: './payment-history.html',
  styleUrl: './payment-history.scss',
})
export class PaymentHistoryComponent {

  payments = signal<Payment[]>([]);
  isLoading = signal(true);
  loadError = signal('');

  constructor(
    private paymentService: PaymentService,
    private authService: AuthService,
    private router: Router,
    private toastr: ToastrService
  ) {
    this.loadPayments();
  }

  loadPayments(): void {
    this.isLoading.set(true);
    this.loadError.set('');

    if (!this.authService.isLoggedIn()) {
      this.handleInvalidSession();
      return;
    }

    const tokenUserId = this.authService.getUserId();
    const rawUserId = typeof localStorage !== 'undefined' ? localStorage.getItem('userId') : null;
    const storedUserId = rawUserId !== null && rawUserId.trim() !== '' ? Number(rawUserId) : NaN;

    if (
      tokenUserId === null ||
      !Number.isInteger(storedUserId) ||
      storedUserId <= 0 ||
      storedUserId !== tokenUserId
    ) {
      this.handleInvalidSession();
      return;
    }

    this.paymentService.getUserPayments(tokenUserId).subscribe({
      next: (data) => {
        this.payments.set(data);
        this.isLoading.set(false);
      },
      error: () => {
        this.isLoading.set(false);
        this.loadError.set('Could not load payment history. Please try again.');
        this.toastr.error('Failed to load payment history');
      }
    });
  }

  private handleInvalidSession(): void {
    this.isLoading.set(false);
    this.loadError.set('Unable to verify your user session. Please login again.');
    this.authService.logout();
    this.router.navigate(['/login']);
  }

  retry(): void {
    this.loadPayments();
  }
}