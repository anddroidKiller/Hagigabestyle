import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Container, Typography, Grid, CircularProgress, Box } from '@mui/material';
import { packagesApi, PackageDto } from '../services/api';
import PackageCard from '../components/PackageCard';
import Seo from '../components/Seo';
import { breadcrumbJsonLd } from '../utils/seo';

export default function PackagesPage() {
  const { t } = useTranslation();
  const [packages, setPackages] = useState<PackageDto[]>([]);
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    packagesApi.getAll().then(setPackages).finally(() => setLoading(false));
  }, []);

  if (loading) {
    return (
      <Box sx={{ display: 'flex', justifyContent: 'center', py: 10 }}>
        <CircularProgress />
      </Box>
    );
  }

  return (
    <Container maxWidth="lg" sx={{ py: 4 }}>
      <Seo
        title={t('seo.packagesTitle')}
        description={t('seo.packagesDescription')}
        path="/packages"
        jsonLd={breadcrumbJsonLd([
          { name: t('common.home'), path: '/' },
          { name: t('common.packages'), path: '/packages' },
        ])}
      />
      <Typography variant="h4" component="h1" sx={{ mb: 2, fontWeight: 700 }}>
        {t('common.packages')}
      </Typography>
      <Typography variant="body1" color="text.secondary" sx={{ mb: 4, maxWidth: 760, lineHeight: 1.7 }}>
        {t('seo.packagesDescription')}
      </Typography>

      {packages.length === 0 ? (
        <Typography color="text.secondary">{t('common.noResults')}</Typography>
      ) : (
        <Grid container spacing={3}>
          {packages.map((pkg) => (
            <Grid size={{ xs: 12, sm: 6, md: 4 }} key={pkg.id}>
              <PackageCard pkg={pkg} />
            </Grid>
          ))}
        </Grid>
      )}
    </Container>
  );
}
