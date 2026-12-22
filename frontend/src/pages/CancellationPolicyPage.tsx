import { useTranslation } from 'react-i18next';
import { Box, Container, Typography } from '@mui/material';
import Seo from '../components/Seo';
import PhoneNumber from '../components/PhoneNumber';

const SECTION_KEYS = ['right', 'how', 'refund', 'fee', 'exceptions'] as const;

export default function CancellationPolicyPage() {
  const { t } = useTranslation();

  return (
    <Container maxWidth="md" sx={{ py: 6 }}>
      <Seo
        title={t('seo.cancellationTitle')}
        description={t('seo.cancellationDescription')}
        path="/cancellation-policy"
      />

      <Typography variant="h3" component="h1" sx={{ fontWeight: 700, mb: 3 }}>
        {t('cancellation.title')}
      </Typography>

      <Box
        sx={{
          bgcolor: 'primary.light',
          borderRadius: 3,
          p: 3,
          mb: 4,
          borderInlineStart: (th) => `4px solid ${th.palette.primary.main}`,
        }}
      >
        <Typography variant="body1" sx={{ fontWeight: 700, lineHeight: 1.8 }}>
          {t('cancellation.legalStatement')}
        </Typography>
      </Box>

      {SECTION_KEYS.map((key) => (
        <Box key={key} sx={{ mb: 3 }}>
          <Typography variant="h6" component="h2" sx={{ fontWeight: 700, mb: 1 }}>
            {t(`cancellation.${key}Title`)}
          </Typography>
          <Typography variant="body1" sx={{ lineHeight: 1.8, whiteSpace: 'pre-line' }}>
            {t(`cancellation.${key}Body`)}
          </Typography>
        </Box>
      ))}

      <Box sx={{ bgcolor: 'background.paper', border: 1, borderColor: 'divider', borderRadius: 3, p: 3, mb: 3 }}>
        <Typography sx={{ fontWeight: 700, mb: 1 }}>{t('cancellation.contactTitle')}</Typography>
        <Typography>{t('common.appName')}</Typography>
        <Typography>{t('store.address')}</Typography>
        <Typography>
          <PhoneNumber value={t('store.phone')} href={`tel:${t('store.phone')}`} />
        </Typography>
        <Typography>
          <Box component="a" href={`mailto:${t('store.email')}`} sx={{ color: 'inherit' }}>
            {t('store.email')}
          </Box>
        </Typography>
      </Box>

      <Typography variant="body2" color="text.secondary">
        {t('cancellation.updated')}
      </Typography>
    </Container>
  );
}
