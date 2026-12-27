import { useEffect, useMemo, useState } from 'react';
import { packagesApi, productsApi, promotionsApi } from '../services/api';
import { useCartStore } from '../store/cartStore';

export function useCartPricing() {
  const items = useCartStore((s) => s.items);
  const refreshPrices = useCartStore((s) => s.refreshPrices);
  const itemIds = items.map((item) => item.id).join('|');

  useEffect(() => {
    let cancelled = false;
    const current = useCartStore.getState().items;
    const productIds = [...new Set(current.map((item) => item.productId).filter((id): id is number => !!id))];
    const packageIds = [...new Set(current.map((item) => item.packageId).filter((id): id is number => !!id))];
    if (productIds.length === 0 && packageIds.length === 0) return;

    Promise.all([
      Promise.all(productIds.map((id) => productsApi.getById(id).catch(() => null))),
      Promise.all(packageIds.map((id) => packagesApi.getById(id).catch(() => null))),
    ]).then(([products, packages]) => {
      if (cancelled) return;
      const prices: Record<string, number> = {};
      products.forEach((product) => {
        if (product) prices[`product-${product.id}`] = product.price;
      });
      packages.forEach((pkg) => {
        if (pkg) prices[`package-${pkg.id}`] = pkg.price;
      });
      refreshPrices(prices);
    });

    return () => { cancelled = true; };
  }, [itemIds, refreshPrices]);
  const catalogTotal = useMemo(
    () => items.reduce((sum, item) => sum + item.price * item.quantity, 0),
    [items],
  );
  const packageTotal = useMemo(
    () => items.filter((item) => item.packageId).reduce((sum, item) => sum + item.price * item.quantity, 0),
    [items],
  );
  const productItems = useMemo(
    () => items
      .filter((item) => item.productId)
      .map((item) => ({ productId: item.productId!, quantity: item.quantity })),
    [items],
  );

  const [promotionDiscount, setPromotionDiscount] = useState(0);
  const [productPayable, setProductPayable] = useState<number | null>(null);

  useEffect(() => {
    let cancelled = false;
    if (productItems.length === 0) {
      setPromotionDiscount(0);
      setProductPayable(0);
      return;
    }
    promotionsApi.quote(productItems)
      .then((quote) => {
        if (cancelled) return;
        setPromotionDiscount(quote.promotionDiscount);
        setProductPayable(quote.payableSubtotal);
      })
      .catch(() => {
        if (cancelled) return;
        setPromotionDiscount(0);
        setProductPayable(null);
      });
    return () => { cancelled = true; };
  }, [productItems]);

  const payableTotal = productPayable == null
    ? catalogTotal
    : productPayable + packageTotal;

  return { catalogTotal, promotionDiscount, payableTotal };
}
