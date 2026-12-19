import { useTranslation } from 'react-i18next';

export function useLocalized() {
  const { i18n } = useTranslation();
  const isHebrew = i18n.language === 'he';

  const getName = (item: { nameHe: string; nameEn: string }) =>
    isHebrew ? (item.nameHe || item.nameEn) : (item.nameEn || item.nameHe);

  const getDescription = (item: { descriptionHe?: string; descriptionEn?: string }) => {
    const he = item.descriptionHe?.trim();
    const en = item.descriptionEn?.trim();
    if (isHebrew) return he || en || '';
    return en || he || '';
  };

  const getCategoryName = (item: { categoryNameHe: string; categoryNameEn: string }) =>
    isHebrew ? (item.categoryNameHe || item.categoryNameEn) : (item.categoryNameEn || item.categoryNameHe);

  const getProductName = (item: { productNameHe: string; productNameEn: string }) =>
    isHebrew ? item.productNameHe : item.productNameEn;

  return { isHebrew, getName, getDescription, getCategoryName, getProductName };
}
