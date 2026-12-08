export interface CouponModel {
    couponId: number;
    couponCode: string;
    description: string;
    minimumOrderAmount: number;
    discountAmount: number;
    expiryDate: Date;
    isActive: boolean;
}

export interface CouponDto {
    couponCode: string;
    description: string;
    minimumOrderAmount: number;
    discountAmount: number;
    expiryDate: string | Date;
    isActive: boolean;
}
