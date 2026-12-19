import { useEffect, useState } from 'react';
import { useSearchParams, Link as RouterLink } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { Box, Container, Typography, Grid, CircularProgress, Breadcrumbs, Link } from '@mui/material';
import { productsApi, ProductDto } from '../services/api';
import ProductCard from '../components/ProductCard';
import ProductSearchBar from '../components/ProductSearchBar';
import Seo from '../components/Seo';

const RESULT_LIMIT = 60;

export default function SearchResultsPage() {
  const { t } = useTranslation();
  const [searchParams] = useSearchParams();
  const q = searchParams.get('q')?.trim() ?? '';
  const [products, setProducts] = useState<ProductDto[]>([]);
  const [loading, setLoading] = useState(false);

  useEffect(() => {
    if (!q) {
      setProducts([]);
      return;
    }
    setLoading(true);
    productsApi
      .search(q, RESULT_LIMIT)
      .then(setProducts)
      .catch(() => setProducts([]))
      .finally(() => setLoading(false));
  }, [q]);

  return (
    <Container maxWidth="lg" sx={{ py: 4 }}>
      <Seo
        title={t('seo.searchTitle')}
        description={t('seo.searchDescription')}
        path="/search"
        noIndex
      />
      <Breadcrumbs sx={{ mb: 2 }}>
        <Link component={RouterLink} to="/" color="inherit" underline="hover">
          {t('common.home')}
        </Link>
        <Typography color="text.primary">{t('common.search')}</Typography>
      </Breadcrumbs>

      <Box sx={{ mb: 4 }}>
        <ProductSearchBar allowEmptySubmit initialQuery={q} />
      </Box>

      {q ? (
        <Typography variant="h5" component="h1" sx={{ fontWeight: 700, mb: 3 }}>
          {t('search.resultsFor', { query: q })}
        </Typography>
      ) : (
        <Typography variant="body1" color="text.secondary" sx={{ mb: 3 }}>
          {t('search.typeToSearch')}
        </Typography>
      )}

      {loading ? (
        <Box sx={{ display: 'flex', justifyContent: 'center', py: 8 }}>
          <CircularProgress />
        </Box>
      ) : q && products.length === 0 ? (
        <Typography color="text.secondary">{t('common.noResults')}</Typography>
      ) : (
        <Grid container spacing={3}>
          {products.map((p) => (
            <Grid size={{ xs: 12, sm: 6, md: 4, lg: 3 }} key={p.id}>
              <ProductCard product={p} />
            </Grid>
          ))}
        </Grid>
      )}
    </Container>
  );
}