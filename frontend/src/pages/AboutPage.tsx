import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { Box, Button, Container, Typography } from '@mui/material';
import Seo from '../components/Seo';
import { localBusinessJsonLd } from '../utils/seo';
import PhoneNumber from '../components/PhoneNumber';

export default function AboutPage() {
  const { t } = useTranslation();

  return (
    <Container maxWidth="md" sx={{ py: 6 }}>
      <Seo
        title={t('seo.aboutTitle')}
        description={t('seo.aboutDescription')}
        path="/about"
        jsonLd={localBusinessJsonLd()}
      />

      <Typography variant="h3" component="h1" sx={{ fontWeight: 700, mb: 2 }}>
        {t('about.title')}
      </Typography>
      <Typography variant="body1" sx={{ mb: 2, lineHeight: 1.8 }}>
        {t('about.intro')}
      </Typography>
      <Typography variant="body1" sx={{ mb: 2, lineHeight: 1.8 }}>
        {t('about.offer')}
      </Typography>
      <Typography variant="body1" sx={{ mb: 3, lineHeight: 1.8 }}>
        {t('about.visit')}
      </Typography>

      <Box sx={{ bgcolor: 'primary.light', borderRadius: 3, p: 3, mb: 4 }}>
        <Typography sx={{ fontWeight: 700, mb: 1 }}>{t('about.detailsTitle')}</Typography>
        <Typography>{t('store.address')}</Typography>
        <Typography>{t('store.hours')}</Typography>
        <Typography>
          <PhoneNumber value={t('store.phone')} href={`tel:${t('store.phone')}`} />
        </Typography>
        <Typography>{t('store.email')}</Typography>
      </Box>

      <Button component={Link} to="/categories" variant="contained" size="large">
        {t('about.shopCta')}
      </Button>
    </Container>
  );
}
