import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';

import { HelpComponent } from './help';

describe('HelpComponent', () => {
  let component: HelpComponent;
  let fixture: ComponentFixture<HelpComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [HelpComponent],
      providers: [provideRouter([])]
    }).compileComponents();

    fixture = TestBed.createComponent(HelpComponent);
    component = fixture.componentInstance;
    await fixture.whenStable();
  });

  it('filters FAQs by category and search query', async () => {
    component.selectCategory('Payment & Refunds');
    await fixture.whenStable();

    expect(component.filteredFaqs().length).toBeGreaterThan(0);
    expect(component.filteredFaqs().every(f => f.category === 'Payment & Refunds')).toBe(true);

    component.searchQuery.set('coupon');
    await fixture.whenStable();
    expect(component.filteredFaqs().length).toBe(1);
    expect(component.filteredFaqs()[0].question).toContain('coupon');
  });

  it('renders honest support guidance without fake ticket submission or unverified emails', () => {
    const html = fixture.nativeElement as HTMLElement;
    expect(html.querySelector('form')).toBeNull();
    expect(html.textContent).toContain('Online support ticket submission is currently unavailable');
    expect(html.textContent).not.toContain('support@quickeats.com');
    expect(html.textContent).toContain('My Orders');
    expect(html.textContent).toContain('Payment History');
  });
});
