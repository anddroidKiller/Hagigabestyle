import { ProductDto } from "../services/api";

export const ADMIN_LOW_STOCK_THRESHOLD = 10;

export type ActiveFilter = "all" | "active" | "inactive";
export type StockFilter =
  | "all"
  | "inStock"
  | "low"
  | "out"
  | "outStore"
  | "outWarehouse";
export type TriFilter = "all" | "yes" | "no";
export type MarginFilter = "all" | "negative" | "low" | "good";

export type ProductSortKey =
  | "nameHe"
  | "id"
  | "price"
  | "profitMargin"
  | "stockTotal"
  | "category"
  | "monthlySales";

export interface AdminProductFilterState {
  search: string;
  categoryId: number | "all";
  active: ActiveFilter;
  stock: StockFilter;
  hasImage: TriFilter;
  hasBarcode: TriFilter;
  hot: TriFilter;
  margin: MarginFilter;
  priceMin: string;
  priceMax: string;
  hasLocationStore: TriFilter;
  hasLocationWarehouse: TriFilter;
  sortBy: ProductSortKey;
  sortDir: "asc" | "desc";
}

export interface ProductStockView {
  store: number;
  warehouse: number;
}

export function createDefaultAdminProductFilters(
  overrides?: Partial<AdminProductFilterState>,
): AdminProductFilterState {
  return {
    search: "",
    categoryId: "all",
    active: "all",
    stock: "all",
    hasImage: "all",
    hasBarcode: "all",
    hot: "all",
    margin: "all",
    priceMin: "",
    priceMax: "",
    hasLocationStore: "all",
    hasLocationWarehouse: "all",
    sortBy: "nameHe",
    sortDir: "asc",
    ...overrides,
  };
}

export function getProductStockView(
  p: ProductDto,
  resolveStock?: (p: ProductDto) => ProductStockView,
): ProductStockView {
  if (resolveStock) return resolveStock(p);
  return {
    store: p.stockQuantityStore ?? 0,
    warehouse: p.stockQuantityWarehouse ?? 0,
  };
}

function matchesTri(value: boolean, filter: TriFilter): boolean {
  if (filter === "all") return true;
  return filter === "yes" ? value : !value;
}

function matchesSearch(p: ProductDto, term: string): boolean {
  if (!term) return true;
  const haystack = [
    p.nameHe,
    p.nameEn,
    p.barcode ?? "",
    p.categoryNameHe,
    p.categoryNameEn,
    p.descriptionHe ?? "",
    p.descriptionEn ?? "",
    p.locationStore ?? "",
    p.locationWarehouse ?? "",
    String(p.id),
  ]
    .join(" ")
    .toLowerCase();
  if (haystack.includes(term)) return true;
  if (/^\d+$/.test(term) && String(p.id).includes(term)) return true;
  return false;
}

function matchesStock(
  stock: ProductStockView,
  filter: StockFilter,
): boolean {
  const total = stock.store + stock.warehouse;
  switch (filter) {
    case "all":
      return true;
    case "inStock":
      return total > 0;
    case "low":
      return total > 0 && total <= ADMIN_LOW_STOCK_THRESHOLD;
    case "out":
      return total === 0;
    case "outStore":
      return stock.store === 0;
    case "outWarehouse":
      return stock.warehouse === 0;
    default:
      return true;
  }
}

function matchesMargin(p: ProductDto, filter: MarginFilter): boolean {
  const m = p.profitMargin ?? 0;
  switch (filter) {
    case "all":
      return true;
    case "negative":
      return m <= 0;
    case "low":
      return m > 0 && m < 20;
    case "good":
      return m >= 20;
    default:
      return true;
  }
}

function compareProducts(
  a: ProductDto,
  b: ProductDto,
  sortBy: ProductSortKey,
  sortDir: "asc" | "desc",
  stockView: (p: ProductDto) => ProductStockView,
): number {
  const dir = sortDir === "asc" ? 1 : -1;
  let cmp = 0;
  switch (sortBy) {
    case "id":
      cmp = a.id - b.id;
      break;
    case "price":
      cmp = a.price - b.price;
      break;
    case "profitMargin":
      cmp = (a.profitMargin ?? 0) - (b.profitMargin ?? 0);
      break;
    case "monthlySales":
      cmp = (a.monthlySalesCount ?? 0) - (b.monthlySalesCount ?? 0);
      break;
    case "stockTotal": {
      const ta = stockView(a).store + stockView(a).warehouse;
      const tb = stockView(b).store + stockView(b).warehouse;
      cmp = ta - tb;
      break;
    }
    case "category":
      cmp = a.categoryNameHe.localeCompare(b.categoryNameHe, "he");
      break;
    case "nameHe":
    default:
      cmp = (a.nameHe || a.nameEn).localeCompare(b.nameHe || b.nameEn, "he");
      break;
  }
  if (cmp === 0) cmp = a.id - b.id;
  return cmp * dir;
}

export function filterAndSortAdminProducts(
  products: ProductDto[],
  filters: AdminProductFilterState,
  options?: { resolveStock?: (p: ProductDto) => ProductStockView },
): ProductDto[] {
  const term = filters.search.trim().toLowerCase();
  const priceMin = filters.priceMin.trim() ? Number(filters.priceMin) : null;
  const priceMax = filters.priceMax.trim() ? Number(filters.priceMax) : null;
  const stockView = (p: ProductDto) =>
    getProductStockView(p, options?.resolveStock);

  const filtered = products.filter((p) => {
    if (!matchesSearch(p, term)) return false;
    if (filters.categoryId !== "all" && p.categoryId !== filters.categoryId) {
      return false;
    }
    if (filters.active === "active" && !p.isActive) return false;
    if (filters.active === "inactive" && p.isActive) return false;

    const stock = stockView(p);
    if (!matchesStock(stock, filters.stock)) return false;

    if (!matchesTri(!!p.imageUrl?.trim(), filters.hasImage)) return false;
    if (!matchesTri(!!p.barcode?.trim(), filters.hasBarcode)) return false;
    if (!matchesTri(!!p.isHot, filters.hot)) return false;
    if (!matchesMargin(p, filters.margin)) return false;

    if (priceMin !== null && Number.isFinite(priceMin) && p.price < priceMin) {
      return false;
    }
    if (priceMax !== null && Number.isFinite(priceMax) && p.price > priceMax) {
      return false;
    }

    if (
      !matchesTri(!!p.locationStore?.trim(), filters.hasLocationStore)
    ) {
      return false;
    }
    if (
      !matchesTri(!!p.locationWarehouse?.trim(), filters.hasLocationWarehouse)
    ) {
      return false;
    }

    return true;
  });

  return filtered
    .slice()
    .sort((a, b) =>
      compareProducts(a, b, filters.sortBy, filters.sortDir, stockView),
    );
}

export function countActiveAdminProductFilters(
  filters: AdminProductFilterState,
  defaults: AdminProductFilterState,
): number {
  let n = 0;
  if (filters.search.trim()) n++;
  if (filters.categoryId !== defaults.categoryId) n++;
  if (filters.active !== defaults.active) n++;
  if (filters.stock !== defaults.stock) n++;
  if (filters.hasImage !== defaults.hasImage) n++;
  if (filters.hasBarcode !== defaults.hasBarcode) n++;
  if (filters.hot !== defaults.hot) n++;
  if (filters.margin !== defaults.margin) n++;
  if (filters.priceMin.trim()) n++;
  if (filters.priceMax.trim()) n++;
  if (filters.hasLocationStore !== defaults.hasLocationStore) n++;
  if (filters.hasLocationWarehouse !== defaults.hasLocationWarehouse) n++;
  if (
    filters.sortBy !== defaults.sortBy ||
    filters.sortDir !== defaults.sortDir
  ) {
    n++;
  }
  return n;
}