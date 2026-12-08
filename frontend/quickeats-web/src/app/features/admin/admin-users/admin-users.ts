import { Component, signal, computed, OnInit, OnDestroy } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Subscription } from 'rxjs';
import { AdminNavComponent } from '../../../shared/admin-nav/admin-nav';
import { UserService, UserSummary } from '../../../core/services/user.service';
import { UserModel } from '../../../core/models/user.model';
import { ToastrService } from 'ngx-toastr';

@Component({
  selector: 'app-admin-users',
  standalone: true,
  imports: [CommonModule, FormsModule, AdminNavComponent],
  templateUrl: './admin-users.html',
  styleUrl: './admin-users.scss'
})
export class AdminUsers implements OnInit, OnDestroy {

  users = signal<UserModel[]>([]);
  summary = signal<UserSummary>({ total: 0, customers: 0, owners: 0, admins: 0 });
  totalCount = signal(0);
  currentPage = signal(1);
  pageSize = signal(10);
  totalPages = computed(() => Math.max(1, Math.ceil(this.totalCount() / this.pageSize())));

  isLoading = signal(true);
  loadError = signal('');
  searchText = signal('');
  selectedRole = signal('All');
  selectedStatus = signal<'all' | 'active' | 'inactive'>('all');
  sortBy = signal<'createdAt' | 'name' | 'email' | 'role'>('createdAt');
  sortDesc = signal(true);
  selectedUser = signal<UserModel | null>(null);

  roleTabs = ['All', 'Customer', 'Owner', 'Admin'];

  counts = computed(() => this.summary());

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
    private userService: UserService,
    private toastr: ToastrService
  ) {}

  ngOnInit(): void {
    this.loadSummary();
    this.loadUsers();
  }

  ngOnDestroy(): void {
    this.loadSub?.unsubscribe();
    this.summarySub?.unsubscribe();
  }

  loadSummary(): void {
    this.summarySub?.unsubscribe();
    this.summarySub = this.userService.getUserSummary().subscribe({
      next: (data) => this.summary.set(data),
      error: () => {}
    });
  }

  loadUsers(): void {
    this.loadSub?.unsubscribe();
    const seq = ++this.requestSeq;
    this.isLoading.set(true);
    this.loadError.set('');

    const statusParam =
      this.selectedStatus() === 'active'
        ? true
        : this.selectedStatus() === 'inactive'
          ? false
          : null;

    this.loadSub = this.userService.getPagedUsers(
      this.currentPage(),
      this.pageSize(),
      this.sortBy(),
      this.sortDesc(),
      this.searchText(),
      this.selectedRole(),
      statusParam
    ).subscribe({
      next: (res) => {
        if (seq !== this.requestSeq) return;
        const items = res?.items || [];
        const total = res?.totalCount ?? 0;
        const maxPage = Math.max(1, Math.ceil(total / this.pageSize()));

        if (total > 0 && this.currentPage() > maxPage) {
          this.currentPage.set(maxPage);
          this.loadUsers();
          return;
        }

        this.users.set(items);
        this.totalCount.set(total);
        this.isLoading.set(false);
      },
      error: () => {
        if (seq !== this.requestSeq) return;
        this.isLoading.set(false);
        this.loadError.set('Could not load users. Please try again.');
        this.toastr.error('Failed to load users');
      }
    });
  }

  onSearchChange(value: string): void {
    this.searchText.set(value);
    this.currentPage.set(1);
    this.loadUsers();
  }

  onRoleChange(role: string): void {
    if (this.selectedRole() === role) return;
    this.selectedRole.set(role);
    this.currentPage.set(1);
    this.loadUsers();
  }

  onStatusChange(status: 'all' | 'active' | 'inactive'): void {
    if (this.selectedStatus() === status) return;
    this.selectedStatus.set(status);
    this.currentPage.set(1);
    this.loadUsers();
  }

  onSortChange(value: 'createdAt' | 'name' | 'email' | 'role'): void {
    this.sortBy.set(value);
    this.sortDesc.set(value === 'createdAt');
    this.currentPage.set(1);
    this.loadUsers();
  }

  onPageSizeChange(size: number): void {
    const safeSize = Math.min(100, Math.max(1, Number(size) || 10));
    this.pageSize.set(safeSize);
    this.currentPage.set(1);
    this.loadUsers();
  }

  goToPage(page: number): void {
    const clamped = Math.min(this.totalPages(), Math.max(1, page));
    if (clamped === this.currentPage()) return;
    this.currentPage.set(clamped);
    this.loadUsers();
  }

  viewUser(user: UserModel): void {
    this.selectedUser.set(user);
  }

  closeDetail(): void {
    this.selectedUser.set(null);
  }

  deleteUser(user: UserModel): void {
    if (!confirm(`Delete user "${user.name}"? This cannot be undone.`)) return;
    this.userService.deleteUser(user.id).subscribe({
      next: () => {
        this.toastr.success(`${user.name} deleted`);
        if (this.selectedUser()?.id === user.id) this.selectedUser.set(null);
        if (this.users().length === 1 && this.currentPage() > 1) {
          this.currentPage.update(p => p - 1);
        }
        this.loadSummary();
        this.loadUsers();
      },
      error: () => this.toastr.error('Failed to delete user')
    });
  }

  getInitial(name: string): string {
    return name ? name.charAt(0).toUpperCase() : '?';
  }

  getRoleBadgeClass(role: string): string {
    const classes: Record<string, string> = {
      'Customer': 'role-customer',
      'Owner': 'role-owner',
      'Admin': 'role-admin'
    };
    return classes[role] || 'role-default';
  }
}
