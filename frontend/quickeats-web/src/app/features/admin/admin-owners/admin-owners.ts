import { Component, signal, computed, OnInit, OnDestroy } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Subscription } from 'rxjs';
import { UserService } from '../../../core/services/user.service';
import { UserModel } from '../../../core/models/user.model';
import { AdminNavComponent } from '../../../shared/admin-nav/admin-nav';
import { ToastrService } from 'ngx-toastr';

@Component({
  selector: 'app-admin-owners',
  standalone: true,
  imports: [CommonModule, FormsModule, AdminNavComponent],
  templateUrl: './admin-owners.html',
  styleUrl: './admin-owners.scss'
})
export class AdminOwners implements OnInit, OnDestroy {
  owners = signal<UserModel[]>([]);
  totalOwnersCount = signal(0);
  totalCount = signal(0);
  currentPage = signal(1);
  pageSize = signal(10);
  totalPages = computed(() => Math.max(1, Math.ceil(this.totalCount() / this.pageSize())));

  isLoading = signal(true);
  loadError = signal('');
  searchQuery = signal<string>('');
  sortBy = signal<'createdAt' | 'name' | 'email'>('createdAt');
  sortDesc = signal(true);

  startRecord = computed(() => {
    if (this.totalCount() === 0) return 0;
    return (this.currentPage() - 1) * this.pageSize() + 1;
  });

  endRecord = computed(() => {
    return Math.min(this.currentPage() * this.pageSize(), this.totalCount());
  });

  private loadSub?: Subscription;
  private requestSeq = 0;

  constructor(
    private userService: UserService,
    private toastr: ToastrService
  ) {}

  ngOnInit(): void {
    this.loadOwners();
  }

  ngOnDestroy(): void {
    this.loadSub?.unsubscribe();
  }

  loadOwners(): void {
    this.loadSub?.unsubscribe();
    const seq = ++this.requestSeq;
    this.isLoading.set(true);
    this.loadError.set('');

    const search = this.searchQuery().trim();

    this.loadSub = this.userService.getPagedUsers(
      this.currentPage(),
      this.pageSize(),
      this.sortBy(),
      this.sortDesc(),
      search,
      'Owner'
    ).subscribe({
      next: (res) => {
        if (seq !== this.requestSeq) return;
        const items = res?.items || [];
        const total = res?.totalCount ?? 0;
        const maxPage = Math.max(1, Math.ceil(total / this.pageSize()));

        if (total > 0 && this.currentPage() > maxPage) {
          this.currentPage.set(maxPage);
          this.loadOwners();
          return;
        }

        this.owners.set(items);
        this.totalCount.set(total);
        if (!search) {
          this.totalOwnersCount.set(total);
        }
        this.isLoading.set(false);
      },
      error: () => {
        if (seq !== this.requestSeq) return;
        this.isLoading.set(false);
        this.loadError.set('Could not load restaurant owners. Please try again.');
        this.toastr.error('Failed to load owner data');
      }
    });
  }

  onSearchChange(value: string): void {
    this.searchQuery.set(value);
    this.currentPage.set(1);
    this.loadOwners();
  }

  onSortChange(value: 'createdAt' | 'name' | 'email'): void {
    this.sortBy.set(value);
    this.sortDesc.set(value === 'createdAt');
    this.currentPage.set(1);
    this.loadOwners();
  }

  onPageSizeChange(size: number): void {
    const safeSize = Math.min(100, Math.max(1, Number(size) || 10));
    this.pageSize.set(safeSize);
    this.currentPage.set(1);
    this.loadOwners();
  }

  goToPage(page: number): void {
    const clamped = Math.min(this.totalPages(), Math.max(1, page));
    if (clamped === this.currentPage()) return;
    this.currentPage.set(clamped);
    this.loadOwners();
  }
}
