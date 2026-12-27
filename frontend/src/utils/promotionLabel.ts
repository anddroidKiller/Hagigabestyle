import { ProductPromotionDto } from '../services/api';

export function promotionLabel(
  promotion: Pick<ProductPromotionDto, 'type' | 'bundleSize' | 'bundlePrice'> | null | undefined,
  language: string,
): string | null {
  if (!promotion) return null;
  if (promotion.type === 'OnePlusOne') return '1+1';
  const size = promotion.bundleSize || 2;
  const price = promotion.bundlePrice ?? 0;
  const formatted = Number.isInteger(price) ? String(price) : price.toFixed(2);
  return language === 'he' ? `${size} ב־₪${formatted}` : `${size} for ₪${formatted}`;
}

export function promotionDetailLabel(
  promotion: Pick<ProductPromotionDto, 'type' | 'bundleSize' | 'bundlePrice'> | null | undefined,
  language: string,
): string | null {
  const label = promotionLabel(promotion, language);
  if (!label) return null;
  if (promotion?.type === 'OnePlusOne') {
    return language === 'he' ? `מבצע ${label}` : `${label} deal`;
  }
  return label;
}
