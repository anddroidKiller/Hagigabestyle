import { Chip } from '@mui/material';
import LocalOfferIcon from '@mui/icons-material/LocalOffer';
import { useTranslation } from 'react-i18next';
import { ProductPromotionDto } from '../services/api';
import { promotionLabel } from '../utils/promotionLabel';

type Props = {
  promotion?: ProductPromotionDto | null;
  overlay?: boolean;
};

export default function PromotionBadge({ promotion, overlay = false }: Props) {
  const { i18n } = useTranslation();
  const label = promotionLabel(promotion, i18n.language);
  if (!label) return null;

  return (
    <Chip
      icon={<LocalOfferIcon sx={{ color: '#fff !important' }} />}
      label={label}
      sx={{
        ...(overlay && {
          position: 'absolute',
          top: 10,
          insetInlineEnd: 10,
        }),
        height: 48,
        fontSize: '1.625rem',
        background: 'linear-gradient(135deg, #c9a54e 0%, #a67c2d 100%)',
        color: '#fff',
        fontWeight: 800,
        boxShadow: '0 2px 8px rgba(166,124,45,0.4)',
        '& .MuiChip-label': { px: 1.5 },
        '& .MuiChip-icon': { fontSize: 32, ml: 1, mr: -0.25 },
      }}
    />
  );
}
