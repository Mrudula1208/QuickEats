import { Component, OnInit, OnDestroy, signal, computed } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Subscription } from 'rxjs';
import { ReviewService, ReviewSummary } from '../../../core/services/review.service';
import { Review } from '../../../core/models/review.model';
import { AdminNavComponent } from '../../../shared/admin-nav/admin-nav';
import { ToastrService } from 'ngx-toastr';

@Component({
  selector: 'app-admin-reviews',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    AdminNavComponent
  ],
  templateUrl: './admin-reviews.html',
  styleUrl: './admin-reviews.scss'
})
export class AdminReviews implements OnInit, OnDestroy {
  reviews = signal<Review[]>([]);
  summary = signal<ReviewSummary>({
    totalReviews: 0,
    averageRating: 0,
    activeRestaurantsCount: 0,
    ratingCounts: { 5: 0, 4: 0, 3: 0, 2: 0, 1: 0 }
  });
  totalCount = signal(0);
  currentPage = signal(1);
  pageSize = signal(10);
  totalPages = computed(() => Math.max(1, Math.ceil(this.totalCount() / this.pageSize())));

  isLoading = signal(true);
  loadError = signal('');

  // Search & Filter state
  searchQuery = '';
  selectedRating: number | null = null;
  sortBy: 'newest' | 'oldest' | 'highest' | 'lowest' = 'newest';

  // Summary Stats
  totalReviews = computed(() => this.summary().totalReviews);
  averageRating = computed(() => this.summary().averageRating);
  activeRestaurantsCount = computed(() => this.summary().activeRestaurantsCount);
  ratingCounts = computed(() => this.summary().ratingCounts || { 5: 0, 4: 0, 3: 0, 2: 0, 1: 0 });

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
    private reviewService: ReviewService,
    private toastr: ToastrService
  ) {}

  ngOnInit(): void {
    this.loadSummary();
    this.loadReviews();
  }

  ngOnDestroy(): void {
    this.loadSub?.unsubscribe();
    this.summarySub?.unsubscribe();
  }

  loadSummary(): void {
    this.summarySub?.unsubscribe();
    this.summarySub = this.reviewService.getReviewSummary().subscribe({
      next: (data) => {
        if (data) this.summary.set(data);
      },
      error: () => {}
    });
  }

  private getSortParams(): { sortBy: string; sortDesc: boolean } {
    switch (this.sortBy) {
      case 'oldest': return { sortBy: 'createdAt', sortDesc: false };
      case 'highest': return { sortBy: 'rating', sortDesc: true };
      case 'lowest': return { sortBy: 'rating', sortDesc: false };
      default: return { sortBy: 'createdAt', sortDesc: true };
    }
  }

  loadReviews(): void {
    this.loadSub?.unsubscribe();
    const seq = ++this.requestSeq;
    this.isLoading.set(true);
    this.loadError.set('');

    const { sortBy, sortDesc } = this.getSortParams();

    this.loadSub = this.reviewService.getPagedReviews(
      this.currentPage(),
      this.pageSize(),
      sortBy,
      sortDesc,
      this.searchQuery,
      this.selectedRating
    ).subscribe({
      next: (res) => {
        if (seq !== this.requestSeq) return;
        const items = Array.isArray(res?.items) ? res.items : [];
        const total = res?.totalCount ?? 0;
        const maxPage = Math.max(1, Math.ceil(total / this.pageSize()));

        if (total > 0 && this.currentPage() > maxPage) {
          this.currentPage.set(maxPage);
          this.loadReviews();
          return;
        }

        this.reviews.set(items);
        this.totalCount.set(total);
        this.isLoading.set(false);
      },
      error: () => {
        if (seq !== this.requestSeq) return;
        this.isLoading.set(false);
        this.loadError.set('Could not load reviews. Please verify server connection.');
        this.toastr.error('Could not load reviews. Please try again.');
      }
    });
  }

  onSearchChange(value: string): void {
    this.searchQuery = value;
    this.currentPage.set(1);
    this.loadReviews();
  }

  setRatingFilter(star: number | null): void {
    if (this.selectedRating === star) return;
    this.selectedRating = star;
    this.currentPage.set(1);
    this.loadReviews();
  }

  onSortChange(sort: 'newest' | 'oldest' | 'highest' | 'lowest'): void {
    this.sortBy = sort;
    this.currentPage.set(1);
    this.loadReviews();
  }

  onPageSizeChange(size: number): void {
    const safeSize = Math.min(100, Math.max(1, Number(size) || 10));
    this.pageSize.set(safeSize);
    this.currentPage.set(1);
    this.loadReviews();
  }

  goToPage(page: number): void {
    const clamped = Math.min(this.totalPages(), Math.max(1, page));
    if (clamped === this.currentPage()) return;
    this.currentPage.set(clamped);
    this.loadReviews();
  }

  clearFilters(): void {
    this.searchQuery = '';
    this.selectedRating = null;
    this.currentPage.set(1);
    this.loadReviews();
  }

  getStarPercent(star: number): number {
    if (this.totalReviews() === 0) return 0;
    return Math.round(((this.ratingCounts()[star] || 0) / this.totalReviews()) * 100);
  }

  getStarsArray(rating: number): number[] {
    const fullStars = Math.floor(rating || 0);
    return Array.from({ length: 5 }, (_, i) => i < fullStars ? 1 : 0);
  }

  getInitials(name: string): string {
    if (!name) return 'U';
    return name.split(' ').map(p => p[0]).join('').toUpperCase().substring(0, 2);
  }

  deleteReview(reviewId: number): void {
    if (!confirm('Are you sure you want to delete this review? This action cannot be undone.')) return;

    this.reviewService.deleteReview(reviewId).subscribe({
      next: () => {
        this.toastr.success('Review deleted successfully.');
        if (this.reviews().length === 1 && this.currentPage() > 1) {
          this.currentPage.update(p => p - 1);
        }
        this.loadSummary();
        this.loadReviews();
      },
      error: () => this.toastr.error('Failed to delete review.')
    });
  }

  retry(): void {
    this.loadSummary();
    this.loadReviews();
  }
}
