import { Component, OnInit, OnDestroy, signal, computed } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Subscription } from 'rxjs';
import { DeliveryService, OrderDeliverySummary } from '../../../core/services/delivery.service';
import { OrderService } from '../../../core/services/order.service';
import { OrderDeliveryResponse, DeliveryPartnerSummary } from '../../../core/models/delivery.model';
import { OrderModel } from '../../../core/models/order.model';
import { AdminNavComponent } from '../../../shared/admin-nav/admin-nav';
import { ToastrService } from 'ngx-toastr';

@Component({
  selector: 'app-admin-delivery',
  standalone: true,
  imports: [CommonModule, FormsModule, AdminNavComponent],
  templateUrl: './admin-delivery.html',
  styleUrl: './admin-delivery.scss'
})
export class AdminDelivery implements OnInit, OnDestroy {
  deliveries = signal<OrderDeliveryResponse[]>([]);
  summary = signal<OrderDeliverySummary>({ total: 0, active: 0, completed: 0 });
  totalCount = signal(0);
  currentPage = signal(1);
  pageSize = signal(10);
  totalPages = computed(() => Math.max(1, Math.ceil(this.totalCount() / this.pageSize())));

  deliveryPartners = signal<DeliveryPartnerSummary[]>([]);
  readyOrders = signal<OrderModel[]>([]);
  
  isLoading = signal(true);
  loadError = signal('');
  searchText = signal('');
  selectedStatus = signal('all');
  sortBy = signal<'assignedAt' | 'status' | 'orderId'>('assignedAt');
  sortDesc = signal(true);

  // Modals state
  isAssignModalOpen = signal(false);
  isNewAssignModalOpen = signal(false);
  isDetailsModalOpen = signal(false);
  isSubmitting = signal(false);

  selectedDelivery = signal<OrderDeliveryResponse | null>(null);
  targetPartnerId = signal<number | null>(null);
  
  // New assignment form state
  newAssignmentOrderId = signal<number | null>(null);
  newAssignmentPartnerId = signal<number | null>(null);

  // Status list for filter
  statusList = [
    'Assigned',
    'Picked Up',
    'Out for Delivery',
    'Delivered'
  ];

  // KPI Statistics from server summary
  stats = computed(() => {
    const sum = this.summary();
    const activePartnersCount = this.deliveryPartners().filter(p => p.isActive).length;
    return {
      total: sum.total,
      active: sum.active,
      completed: sum.completed,
      activePartnersCount
    };
  });

  startRecord = computed(() => {
    if (this.totalCount() === 0) return 0;
    return (this.currentPage() - 1) * this.pageSize() + 1;
  });

  endRecord = computed(() => {
    return Math.min(this.currentPage() * this.pageSize(), this.totalCount());
  });

  // Active delivery partners only
  activePartners = computed(() => {
    return this.deliveryPartners().filter(p => p.isActive);
  });

  private deliveriesSub?: Subscription;
  private summarySub?: Subscription;
  private requestSeq = 0;

  constructor(
    private deliveryService: DeliveryService,
    private orderService: OrderService,
    private toastr: ToastrService
  ) {}

  ngOnInit(): void {
    this.loadAllData();
  }

  ngOnDestroy(): void {
    this.deliveriesSub?.unsubscribe();
    this.summarySub?.unsubscribe();
  }

  loadAllData(): void {
    this.loadDeliverySummary();
    this.loadDeliveries();
    this.loadDeliveryPartners();
    this.loadReadyOrders();
  }

  loadDeliverySummary(): void {
    this.summarySub?.unsubscribe();
    this.summarySub = this.deliveryService.getDeliverySummary().subscribe({
      next: (data) => {
        if (data) this.summary.set(data);
      },
      error: () => {}
    });
  }

  loadDeliveries(): void {
    this.deliveriesSub?.unsubscribe();
    const seq = ++this.requestSeq;
    this.isLoading.set(true);
    this.loadError.set('');

    this.deliveriesSub = this.deliveryService.getPagedDeliveries(
      this.currentPage(),
      this.pageSize(),
      this.sortBy(),
      this.sortDesc(),
      this.searchText(),
      this.selectedStatus()
    ).subscribe({
      next: (res) => {
        if (seq !== this.requestSeq) return;
        const items = res?.items || [];
        const total = res?.totalCount ?? 0;
        const maxPage = Math.max(1, Math.ceil(total / this.pageSize()));

        if (total > 0 && this.currentPage() > maxPage) {
          this.currentPage.set(maxPage);
          this.loadDeliveries();
          return;
        }

        this.deliveries.set(items);
        this.totalCount.set(total);
        this.isLoading.set(false);
      },
      error: () => {
        if (seq !== this.requestSeq) return;
        this.isLoading.set(false);
        this.loadError.set('Could not load deliveries. Please try again.');
        this.toastr.error('Failed to load deliveries');
      }
    });
  }

  onSearchChange(value: string): void {
    this.searchText.set(value);
    this.currentPage.set(1);
    this.loadDeliveries();
  }

  onStatusChange(status: string): void {
    if (this.selectedStatus() === status) return;
    this.selectedStatus.set(status);
    this.currentPage.set(1);
    this.loadDeliveries();
  }

  onSortChange(value: 'assignedAt' | 'status' | 'orderId'): void {
    this.sortBy.set(value);
    this.sortDesc.set(value === 'assignedAt' || value === 'orderId');
    this.currentPage.set(1);
    this.loadDeliveries();
  }

  onPageSizeChange(size: number): void {
    const safeSize = Math.min(100, Math.max(1, Number(size) || 10));
    this.pageSize.set(safeSize);
    this.currentPage.set(1);
    this.loadDeliveries();
  }

  goToPage(page: number): void {
    const clamped = Math.min(this.totalPages(), Math.max(1, page));
    if (clamped === this.currentPage()) return;
    this.currentPage.set(clamped);
    this.loadDeliveries();
  }

  clearFilters(): void {
    this.searchText.set('');
    this.selectedStatus.set('all');
    this.currentPage.set(1);
    this.loadDeliveries();
  }

  loadDeliveryPartners(): void {
    this.deliveryService.getDeliveryPartners().subscribe({
      next: (partners) => {
        this.deliveryPartners.set(partners || []);
      },
      error: (err: any) => console.error('Failed to load delivery partners', err)
    });
  }

  loadReadyOrders(): void {
    this.orderService.getPagedOrdersApi(1, 100, 'createdAt', true, undefined, 'Ready for Pickup').subscribe({
      next: (res) => {
        // Assignment is only allowed after the kitchen marks the order Ready for Pickup.
        const ready = (res?.items || []).filter(o =>
          ['ready for pickup', 'ready'].includes(o.status.toLowerCase())
        );
        this.readyOrders.set(ready);
      },
      error: (err: any) => console.error('Failed to load ready orders', err)
    });
  }

  retry(): void {
    this.loadAllData();
  }

  // Open modal to reassign partner for an existing delivery
  openReassignModal(delivery: OrderDeliveryResponse): void {
    this.selectedDelivery.set(delivery);
    this.targetPartnerId.set(delivery.deliveryPartnerId);
    this.isAssignModalOpen.set(true);
  }

  closeAssignModal(): void {
    this.isAssignModalOpen.set(false);
    this.selectedDelivery.set(null);
    this.targetPartnerId.set(null);
  }

  // Submit Reassignment
  submitReassignment(): void {
    const delivery = this.selectedDelivery();
    const partnerId = this.targetPartnerId();

    if (!delivery || !partnerId) {
      this.toastr.warning('Please select a delivery partner');
      return;
    }

    this.isSubmitting.set(true);
    this.deliveryService.assignDeliveryPartner(delivery.orderId, partnerId).subscribe({
      next: () => {
        this.toastr.success(`Delivery Partner reassigned for Order #${delivery.orderId}`);
        this.isSubmitting.set(false);
        this.closeAssignModal();
        this.loadAllData();
      },
      error: (err: any) => {
        this.isSubmitting.set(false);
        const msg = err.error?.message || 'Failed to reassign delivery partner';
        this.toastr.error(msg);
      }
    });
  }

  // Open New Assignment Modal
  openNewAssignModal(): void {
    this.newAssignmentOrderId.set(null);
    this.newAssignmentPartnerId.set(null);
    this.loadReadyOrders();
    this.isNewAssignModalOpen.set(true);
  }

  closeNewAssignModal(): void {
    this.isNewAssignModalOpen.set(false);
    this.newAssignmentOrderId.set(null);
    this.newAssignmentPartnerId.set(null);
  }

  // Submit New Assignment
  submitNewAssignment(): void {
    const orderId = this.newAssignmentOrderId();
    const partnerId = this.newAssignmentPartnerId();

    if (!orderId) {
      this.toastr.warning('Please select an order to assign');
      return;
    }
    if (!partnerId) {
      this.toastr.warning('Please select a delivery partner');
      return;
    }

    this.isSubmitting.set(true);
    this.deliveryService.createDelivery({
      orderId: Number(orderId),
      deliveryPartnerId: Number(partnerId)
    }).subscribe({
      next: () => {
        this.toastr.success(`Order #${orderId} assigned to delivery partner successfully`);
        this.isSubmitting.set(false);
        this.closeNewAssignModal();
        this.loadAllData();
      },
      error: (err: any) => {
        this.isSubmitting.set(false);
        const msg = err.error?.message || 'Failed to assign order';
        this.toastr.error(msg);
      }
    });
  }

  // View Details Modal
  viewDetails(delivery: OrderDeliveryResponse): void {
    this.selectedDelivery.set(delivery);
    this.isDetailsModalOpen.set(true);
  }

  closeDetailsModal(): void {
    this.isDetailsModalOpen.set(false);
    this.selectedDelivery.set(null);
  }

  // Delivery status is controlled by the Delivery Partner via their own portal.
  // Admin only assigns/reassigns partners - they never advance the delivery status.

  // Delete Delivery
  deleteDelivery(deliveryId: number): void {
    if (!confirm('Are you sure you want to delete this delivery record? This cannot be undone.')) return;

    this.deliveryService.deleteDelivery(deliveryId).subscribe({
      next: () => {
        this.toastr.success('Delivery record deleted');
        if (this.deliveries().length === 1 && this.currentPage() > 1) {
          this.currentPage.update(p => p - 1);
        }
        this.loadDeliverySummary();
        this.loadDeliveries();
      },
      error: () => this.toastr.error('Failed to delete delivery')
    });
  }

  getStatusClass(status: string): string {
    const s = (status || '').toLowerCase().replace(/\s+/g, '');
    switch (s) {
      case 'delivered': return 'status-delivered';
      case 'outfordelivery': return 'status-out';
      case 'pickedup': return 'status-picked';
      case 'assigned': return 'status-assigned';
      default: return 'status-pending';
    }
  }
}
