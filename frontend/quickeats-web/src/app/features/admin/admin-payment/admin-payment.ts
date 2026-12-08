import { Component, signal, computed, OnInit, OnDestroy } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Subscription } from 'rxjs';
import { PaymentService, PaymentSummary } from '../../../core/services/payment.service';
import { Payment } from '../../../core/models/payment.model';
import { AdminNavComponent } from '../../../shared/admin-nav/admin-nav';
import { ToastrService } from 'ngx-toastr';

@Component({
  selector: 'app-admin-payment',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    AdminNavComponent
  ],
  templateUrl: './admin-payment.html',
  styleUrl: './admin-payment.scss'
})
export class AdminPayment implements OnInit, OnDestroy {
  payments = signal<Payment[]>([]);
  summary = signal<PaymentSummary>({
    totalCount: 0,
    totalAmount: 0,
    successfulCount: 0,
    pendingCount: 0,
    failedCount: 0
  });
  totalCount = signal(0);
  currentPage = signal(1);
  pageSize = signal(10);
  totalPages = computed(() => Math.max(1, Math.ceil(this.totalCount() / this.pageSize())));

  isLoading = signal(true);
  loadError = signal('');

  // Filter & Search state
  searchQuery = '';
  selectedStatus = 'All';
  selectedMethod = 'All';
  sortBy: 'newest' | 'oldest' | 'highest' | 'lowest' = 'newest';

  // Stats from server summary
  summaryTotalTransactions = computed(() => this.summary().totalCount);
  totalAmount = computed(() => this.summary().totalAmount);
  successfulCount = computed(() => this.summary().successfulCount);
  pendingCount = computed(() => this.summary().pendingCount);
  failedCount = computed(() => this.summary().failedCount);

  startRecord = computed(() => {
    if (this.totalCount() === 0) return 0;
    return (this.currentPage() - 1) * this.pageSize() + 1;
  });

  endRecord = computed(() => {
    return Math.min(this.currentPage() * this.pageSize(), this.totalCount());
  });

  private loadSub?: Subscription;
  private summarySub?: Subscription;
  private requestSeq = 0;

  constructor(
    private paymentService: PaymentService,
    private toastr: ToastrService
  ) {}

  ngOnInit(): void {
    this.loadSummary();
    this.loadPayments();
  }

  ngOnDestroy(): void {
    this.loadSub?.unsubscribe();
    this.summarySub?.unsubscribe();
  }

  loadSummary(): void {
    this.summarySub?.unsubscribe();
    this.summarySub = this.paymentService.getPaymentSummary().subscribe({
      next: (data) => {
        if (data) this.summary.set(data);
      },
      error: () => {}
    });
  }

  private getSortParams(): { sortBy: string; sortDesc: boolean } {
    switch (this.sortBy) {
      case 'oldest': return { sortBy: 'paidAt', sortDesc: false };
      case 'highest': return { sortBy: 'amount', sortDesc: true };
      case 'lowest': return { sortBy: 'amount', sortDesc: false };
      default: return { sortBy: 'paidAt', sortDesc: true };
    }
  }

  loadPayments(): void {
    this.loadSub?.unsubscribe();
    const seq = ++this.requestSeq;
    this.isLoading.set(true);
    this.loadError.set('');

    const { sortBy, sortDesc } = this.getSortParams();

    this.loadSub = this.paymentService.getPagedPayments(
      this.currentPage(),
      this.pageSize(),
      sortBy,
      sortDesc,
      this.searchQuery,
      this.selectedStatus,
      this.selectedMethod
    ).subscribe({
      next: (res) => {
        if (seq !== this.requestSeq) return;
        const items = Array.isArray(res?.items) ? res.items : [];
        const total = res?.totalCount ?? 0;
        const maxPage = Math.max(1, Math.ceil(total / this.pageSize()));

        if (total > 0 && this.currentPage() > maxPage) {
          this.currentPage.set(maxPage);
          this.loadPayments();
          return;
        }

        this.payments.set(items);
        this.totalCount.set(total);
        this.isLoading.set(false);
      },
      error: () => {
        if (seq !== this.requestSeq) return;
        this.isLoading.set(false);
        this.loadError.set('Could not load payments. Please try again.');
        this.toastr.error('Could not load payments. Please try again.');
      }
    });
  }

  onSearchChange(value: string): void {
    this.searchQuery = value;
    this.currentPage.set(1);
    this.loadPayments();
  }

  onStatusFilterChange(status: string): void {
    if (this.selectedStatus === status) return;
    this.selectedStatus = status;
    this.currentPage.set(1);
    this.loadPayments();
  }

  onMethodFilterChange(method: string): void {
    this.selectedMethod = method;
    this.currentPage.set(1);
    this.loadPayments();
  }

  onSortChange(sort: 'newest' | 'oldest' | 'highest' | 'lowest'): void {
    this.sortBy = sort;
    this.currentPage.set(1);
    this.loadPayments();
  }

  onPageSizeChange(size: number): void {
    const safeSize = Math.min(100, Math.max(1, Number(size) || 10));
    this.pageSize.set(safeSize);
    this.currentPage.set(1);
    this.loadPayments();
  }

  goToPage(page: number): void {
    const clamped = Math.min(this.totalPages(), Math.max(1, page));
    if (clamped === this.currentPage()) return;
    this.currentPage.set(clamped);
    this.loadPayments();
  }

  resetFilters(): void {
    this.searchQuery = '';
    this.selectedStatus = 'All';
    this.selectedMethod = 'All';
    this.currentPage.set(1);
    this.loadPayments();
  }

  onStatusChange(payment: Payment, newStatus: string): void {
    if (!newStatus || newStatus === payment.paymentStatus) {
      return;
    }

    const confirmed = confirm(
      `Manual Reconciliation: Change Payment #${payment.id} from "${payment.paymentStatus}" to "${newStatus}"?\n\nNote: This manually updates the ledger without automated payment gateway verification.`
    );

    if (!confirmed) {
      this.payments.update(list => list.map(p => ({ ...p })));
      return;
    }

    this.updatePaymentStatus(payment.id, newStatus);
  }

  updatePaymentStatus(paymentId: number, newStatus: string): void {
    this.paymentService.updatePaymentStatus(paymentId, newStatus).subscribe({
      next: () => {
        this.toastr.success(`Payment #${paymentId} manually updated to ${newStatus}`);
        this.loadSummary();
        this.loadPayments();
      },
      error: (err) => {
        const msg = err?.error?.message || 'Failed to update payment status';
        this.toastr.error(msg);
        this.loadPayments();
      }
    });
  }

  deletePayment(paymentId: number): void {
    if (!confirm(`Delete payment transaction #${paymentId}? This cannot be undone.`)) return;

    this.paymentService.deletePayment(paymentId).subscribe({
      next: () => {
        this.toastr.success('Payment deleted successfully');
        if (this.payments().length === 1 && this.currentPage() > 1) {
          this.currentPage.update(p => p - 1);
        }
        this.loadSummary();
        this.loadPayments();
      },
      error: () => this.toastr.error('Failed to delete payment')
    });
  }

  retry(): void {
    this.loadSummary();
    this.loadPayments();
  }
}
