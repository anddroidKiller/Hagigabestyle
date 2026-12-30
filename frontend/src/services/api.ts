import axios from 'axios';

const API_BASE_URL = import.meta.env.VITE_API_URL || '';

const api = axios.create({
  baseURL: `${API_BASE_URL}/api`,
  headers: { 'Content-Type': 'application/json' },
});

export function isApiNotFound(error: unknown): boolean {
  return axios.isAxiosError(error) && error.response?.status === 404;
}

api.interceptors.request.use((config) => {
  const token = localStorage.getItem('adminToken');
  if (token) {
    config.headers.Authorization = `Bearer ${token}`;
  }
  return config;
});

export interface CategoryDto {
  id: number;
  nameHe: string;
  nameEn: string;
  imageUrl?: string;
  sortOrder: number;
  isActive: boolean;
  productCount: number;
}

export interface ProductDto {
  id: number;
  nameHe: string;
  nameEn: string;
  descriptionHe?: string;
  descriptionEn?: string;
  price: number;
  costPrice: number;
  barcode?: string;
  imageUrl?: string;
  /** Optional gallery of additional images shown on the product detail page */
  images?: string[];
  categoryId: number;
  categoryNameHe: string;
  categoryNameEn: string;
  stockQuantityStore: number;
  stockQuantityWarehouse: number;
  locationStore?: string;
  locationWarehouse?: string;
  /** Total stock across store + warehouse (computed on backend) */
  stockQuantity: number;
  /** Readonly profit margin percentage (computed on backend) */
  profitMargin: number;
  /** Units sold over the last 30 days (Paid/Shipped/Delivered orders only) */
  monthlySalesCount: number;
  /** True when more than 5 units were sold in the last 30 days */
  isHot: boolean;
  isActive: boolean;
  promotion?: ProductPromotionDto | null;
}

export interface ProductPromotionDto {
  id: number;
  name: string;
  type: 'OnePlusOne' | 'Bundle' | string;
  bundleSize: number;
  bundlePrice?: number | null;
  matchMode: 'SameProduct' | 'Mix' | string;
}

export interface UpdateInventoryDto {
  stockQuantityStore: number;
  stockQuantityWarehouse: number;
  locationStore?: string;
  locationWarehouse?: string;
}
export interface PackageDto {
  id: number;
  nameHe: string;
  nameEn: string;
  descriptionHe?: string;
  descriptionEn?: string;
  price: number;
  originalPrice: number;
  discount: number;
  imageUrl?: string;
  isActive: boolean;
  items: PackageItemDto[];
}

export interface PackageItemDto {
  productId: number;
  productNameHe: string;
  productNameEn: string;
  quantity: number;
}

export type ShippingMethod = 'Pickup' | 'Delivery';

export interface OrderDto {
  id: number;
  customerName: string;
  customerPhone: string;
  customerEmail?: string;
  shippingAddress?: string;
  city?: string;
  shippingMethod: ShippingMethod;
  subtotalAmount: number;
  promotionDiscountAmount: number;
  discountAmount: number;
  couponCode?: string;
  shippingFee: number;
  totalAmount: number;
  status: string;
  paymentReference?: string;
  notes?: string;
  createdAt: string;
  items: OrderItemDto[];
}

export interface OrderItemDto {
  productId?: number;
  packageId?: number;
  barcode?: string;
  nameHe: string;
  nameEn: string;
  quantity: number;
  unitPrice: number;
}

export interface PickListItemDto {
  productId: number;
  nameHe: string;
  nameEn: string;
  barcode?: string;
  imageUrl?: string;
  locationStore?: string;
  locationWarehouse?: string;
  quantity: number;
  pickedQuantity: number;
}

export interface CreateOrderDto {
  customerName: string;
  customerPhone: string;
  customerEmail?: string;
  shippingAddress?: string;
  city?: string;
  shippingMethod: ShippingMethod;
  notes?: string;
  couponCode?: string;
  acceptCancellationPolicy: boolean;
  items: { productId?: number; packageId?: number; quantity: number }[];
}

export interface UpdateOrderDto {
  shippingAddress?: string;
  city?: string;
  shippingMethod: ShippingMethod;
  notes?: string;
  items: { productId?: number; packageId?: number; quantity: number }[];
}

export interface CreateOrderResult {
  orderId: number;
  publicToken: string;
  totalAmount: number;
  paymentUrl?: string;
}

export interface DashboardDto {
  totalOrders: number;
  pendingOrders: number;
  totalRevenue: number;
  totalProducts: number;
  totalPackages: number;
  recentOrders: { id: number; customerName: string; totalAmount: number; status: string; createdAt: string }[];
}

export interface LoginResult {
  token: string;
  fullName: string;
  expiration: string;
}

export interface SiteSettingsDto {
  isMaintenanceMode: boolean;
  minDeliveryOrderAmount: number;
  deliveryFee: number;
  freeShippingMinAmount: number;
  minPickupOrderAmount: number;
  updatedAt: string;
}

export interface UpdateCheckoutSettingsDto {
  minDeliveryOrderAmount: number;
  deliveryFee: number;
  freeShippingMinAmount: number;
  minPickupOrderAmount: number;
}

export interface OrderStatusHistoryDto {
  id: number;
  orderId: number;
  oldStatus: string;
  newStatus: string;
  changedByUsername: string;
  changedByFullName: string;
  changedAt: string;
}

// Public API
export const categoriesApi = {
  getAll: () => api.get<CategoryDto[]>('/categories').then(r => r.data),
  getById: (id: number) => api.get<CategoryDto>(`/categories/${id}`).then(r => r.data),
};

export const productsApi = {
  getAll: (categoryId?: number) =>
    api.get<ProductDto[]>('/products', { params: categoryId ? { categoryId } : {} }).then(r => r.data),
  getById: (id: number) => api.get<ProductDto>(`/products/${id}`).then(r => r.data),
  getHot: (limit = 8) =>
    api.get<ProductDto[]>('/products/hot', { params: { limit } }).then(r => r.data),
  search: (q: string, limit = 20) =>
    api
      .get<ProductDto[]>('/products/search', { params: { q: q.trim(), limit } })
      .then((r) => r.data),
};

export const packagesApi = {
  getAll: () => api.get<PackageDto[]>('/packages').then(r => r.data),
  getById: (id: number) => api.get<PackageDto>(`/packages/${id}`).then(r => r.data),
};

export const ordersApi = {
  create: (dto: CreateOrderDto) => api.post<CreateOrderResult>('/orders', dto).then(r => r.data),
  getById: (id: number, token: string) =>
    api.get<OrderDto>(`/orders/${id}`, { params: { token } }).then(r => r.data),
};

export const siteSettingsApi = {
  getStatus: () => api.get<SiteSettingsDto>('/site-settings/status').then(r => r.data),
};

export interface PromotionPopupDto {
  isEnabled: boolean;
  titleHe: string;
  titleEn: string;
  bodyHe: string;
  bodyEn: string;
  imageUrl?: string;
  whatsAppGroupUrl?: string;
  showNewsletterSignup: boolean;
  couponDiscountPercent: number;
  updatedAt: string;
}

export interface UpdatePromotionPopupDto {
  isEnabled: boolean;
  titleHe: string;
  titleEn: string;
  bodyHe: string;
  bodyEn: string;
  imageUrl?: string;
  whatsAppGroupUrl?: string;
  showNewsletterSignup: boolean;
  couponDiscountPercent: number;
}

export interface NewsletterSubscribeDto {
  email: string;
  name: string;
  phone: string;
}

export interface PromotionCouponDto {
  id: number;
  code: string;
  email: string;
  discountPercent: number;
  createdAt: string;
  usedAt?: string;
  orderId?: number;
}

export interface ValidateCouponDto {
  code: string;
  subtotal: number;
  customerEmail?: string;
}

export interface ValidateCouponResult {
  valid: boolean;
  message?: string;
  discountPercent: number;
  discountAmount: number;
  totalAfterDiscount: number;
}

export interface NewsletterSubscriberDto {
  id: number;
  email: string;
  name?: string;
  phone?: string;
  createdAt: string;
}

export const promotionPopupApi = {
  get: () => api.get<PromotionPopupDto>('/promotion-popup').then((r) => r.data),
  subscribe: (dto: NewsletterSubscribeDto) =>
    api.post<NewsletterSubscriberDto>('/promotion-popup/subscribe', dto).then((r) => r.data),
};

export interface PromotionDealProductDto {
  productId: number;
  nameHe: string;
  nameEn: string;
  barcode?: string;
  price: number;
}

export interface PromotionDealDto {
  id: number;
  name: string;
  type: 'OnePlusOne' | 'Bundle' | string;
  bundleSize: number;
  bundlePrice?: number | null;
  matchMode: 'SameProduct' | 'Mix' | string;
  isActive: boolean;
  createdAt: string;
  products: PromotionDealProductDto[];
}

export interface SavePromotionDealDto {
  name: string;
  type: 'OnePlusOne' | 'Bundle';
  bundleSize: number;
  bundlePrice?: number | null;
  matchMode: 'SameProduct' | 'Mix';
  isActive: boolean;
  productIds: number[];
}

export interface PromotionQuoteDto {
  catalogSubtotal: number;
  promotionDiscount: number;
  payableSubtotal: number;
}

export const promotionsApi = {
  active: () => api.get<PromotionDealDto[]>('/promotions/active').then((r) => r.data),
  quote: (items: { productId: number; quantity: number }[]) =>
    api.post<PromotionQuoteDto>('/promotions/quote', { items }).then((r) => r.data),
};

export const couponsApi = {
  validate: (dto: ValidateCouponDto) =>
    api.post<ValidateCouponResult>('/coupons/validate', dto).then((r) => r.data),
};

// Admin API
export const adminApi = {
  login: (username: string, password: string) =>
    api.post<LoginResult>('/admin/login', { username, password }).then(r => r.data),
  getDashboard: () => api.get<DashboardDto>('/admin/dashboard').then(r => r.data),

  getCategories: () => api.get<CategoryDto[]>('/admin/categories').then(r => r.data),
  uploadImage: (file: File) => {
    const formData = new FormData();
    formData.append('file', file);
    return api
      .post<{ url: string }>('/admin/images', formData, {
        headers: { 'Content-Type': 'multipart/form-data' },
      })
      .then((r) => r.data.url);
  },
  createCategory: (data: Partial<CategoryDto>) => api.post<CategoryDto>('/admin/categories', data).then(r => r.data),
  updateCategory: (id: number, data: Partial<CategoryDto>) => api.put<CategoryDto>(`/admin/categories/${id}`, data).then(r => r.data),
  deleteCategory: (id: number) => api.delete(`/admin/categories/${id}`),

  getProducts: (categoryId?: number) =>
    api.get<ProductDto[]>('/admin/products', { params: categoryId ? { categoryId } : {} }).then(r => r.data),
  createProduct: (data: Partial<ProductDto>) => api.post<ProductDto>('/admin/products', data).then(r => r.data),
  updateProduct: (id: number, data: Partial<ProductDto>) => api.put<ProductDto>(`/admin/products/${id}`, data).then(r => r.data),
  updateInventory: (id: number, data: UpdateInventoryDto) =>
    api.patch<ProductDto>(`/admin/products/${id}/inventory`, data).then(r => r.data),
  deleteProduct: (id: number) => api.delete(`/admin/products/${id}`),

  getPackages: () => api.get<PackageDto[]>('/admin/packages').then(r => r.data),
  createPackage: (data: unknown) => api.post<PackageDto>('/admin/packages', data).then(r => r.data),
  updatePackage: (id: number, data: unknown) => api.put<PackageDto>(`/admin/packages/${id}`, data).then(r => r.data),
  deletePackage: (id: number) => api.delete(`/admin/packages/${id}`),

  getOrders: () => api.get<OrderDto[]>('/admin/orders').then(r => r.data),
  getOrder: (id: number) => api.get<OrderDto>(`/admin/orders/${id}`).then(r => r.data),
  updateOrderStatus: (id: number, status: string) => api.put(`/admin/orders/${id}/status`, { status }),
  getOrderPickList: (id: number) =>
    api.get<PickListItemDto[]>(`/admin/orders/${id}/pick-list`).then(r => r.data),
  saveOrderPickProgress: (id: number, productId: number, pickedQuantity: number) =>
    api.put(`/admin/orders/${id}/pick-progress`, { productId, pickedQuantity }),
  completeOrderPicking: (id: number) => api.post(`/admin/orders/${id}/complete-picking`),
  getOrderHistory: (id: number) =>
    api.get<OrderStatusHistoryDto[]>(`/admin/orders/${id}/history`).then(r => r.data),
  updateOrder: (id: number, dto: UpdateOrderDto) =>
    api.put<OrderDto>(`/admin/orders/${id}`, dto).then(r => r.data),
  getOrderReceipt: (id: number) => api.get(`/admin/orders/${id}/receipt`, { responseType: 'blob' }).then(r => r.data as Blob),
  getOrderInvoice: (id: number) => api.get(`/admin/orders/${id}/invoice`, { responseType: 'blob' }).then(r => r.data as Blob),

  getSiteSettings: () => api.get<SiteSettingsDto>('/admin/site-settings').then(r => r.data),
  setMaintenance: (isMaintenanceMode: boolean) =>
    api.put<SiteSettingsDto>('/admin/site-settings/maintenance', { isMaintenanceMode }).then(r => r.data),
  updateCheckoutSettings: (dto: UpdateCheckoutSettingsDto) =>
    api.put<SiteSettingsDto>('/admin/site-settings/checkout', dto).then(r => r.data),

  getPromotionPopup: () => api.get<PromotionPopupDto>('/admin/promotion-popup').then((r) => r.data),
  updatePromotionPopup: (dto: UpdatePromotionPopupDto) =>
    api.put<PromotionPopupDto>('/admin/promotion-popup', dto).then((r) => r.data),
  getNewsletterSubscribers: () =>
    api.get<NewsletterSubscriberDto[]>('/admin/newsletter-subscribers').then((r) => r.data),
  getPromotionCoupons: () =>
    api.get<PromotionCouponDto[]>('/admin/promotion-coupons').then((r) => r.data),
  getPromotionDeals: () =>
    api.get<PromotionDealDto[]>('/admin/promotion-deals').then((r) => r.data),
  createPromotionDeal: (dto: SavePromotionDealDto) =>
    api.post<PromotionDealDto>('/admin/promotion-deals', dto).then((r) => r.data),
  updatePromotionDeal: (id: number, dto: SavePromotionDealDto) =>
    api.put<PromotionDealDto>(`/admin/promotion-deals/${id}`, dto).then((r) => r.data),
  deletePromotionDeal: (id: number) => api.delete(`/admin/promotion-deals/${id}`),
};

export default api;
