import { useEffect, useMemo, useState } from 'react';
import { promotionsApi } from '../services/api';
import { useCartStore } from '../store/cartStore';

export function useCartPricing() {
  const items = useCartStore((s) => s.items);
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
