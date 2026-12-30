import { useEffect, useState } from 'react';
import { useParams, Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import {
  Container, Typography, Grid, CircularProgress, Box, Breadcrumbs,
} from '@mui/material';
import { categoriesApi, productsApi, CategoryDto, ProductDto, isApiNotFound } from '../services/api';
import { useLocalized } from '../hooks/useLocalized';
import ProductCard from '../components/ProductCard';
import Seo from '../components/Seo';
import { breadcrumbJsonLd } from '../utils/seo';

export default function CategoryPage() {
  const { id } = useParams<{ id: string }>();
  const { t } = useTranslation();
  const { getName } = useLocalized();
  const [category, setCategory] = useState<CategoryDto | null>(null);
  const [products, setProducts] = useState<ProductDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [notFound, setNotFound] = useState(false);

  useEffect(() => {
    if (!id) return;
    const catId = parseInt(id);
    setLoading(true);
    setNotFound(false);
    Promise.all([
      categoriesApi.getById(catId)
        .then((cat) => {
          setCategory(cat);
          setNotFound(false);
        })
        .catch((err) => {
          setCategory(null);
          setNotFound(isApiNotFound(err));
        }),
      productsApi.getAll(catId)
        .then(setProducts)
        .catch(() => setProducts([])),
    ]).finally(() => setLoading(false));
  }, [id]);

  if (loading) {
    return (
      <Box sx={{ display: 'flex', justifyContent: 'center', py: 10 }}>
        <CircularProgress />
      </Box>
    );
  }

  const categoryName = category ? getName(category) : '';

  return (
    <Container maxWidth="lg" sx={{ py: 4 }}>
      <Seo
        title={category ? t('seo.categoryTitle', { name: categoryName }) : t('seo.categoriesTitle')}
        description={category ? t('seo.categoryDescription', { name: categoryName }) : t('seo.categoriesDescription')}
        path={id ? `/category/${id}` : '/categories'}
        image={category?.imageUrl}
        noIndex={notFound}
        jsonLd={category ? breadcrumbJsonLd([
          { name: t('common.home'), path: '/' },
          { name: t('common.categories'), path: '/categories' },
          { name: categoryName, path: `/category/${category.id}` },
        ]) : null}
      />
      <Breadcrumbs sx={{ mb: 3 }}>
        <Typography component={Link} to="/" color="inherit" sx={{ textDecoration: 'none' }}>
          {t('common.home')}
        </Typography>
        <Typography component={Link} to="/categories" color="inherit" sx={{ textDecoration: 'none' }}>
          {t('common.categories')}
        </Typography>
        <Typography color="text.primary">{category && getName(category)}</Typography>
      </Breadcrumbs>

      <Typography variant="h4" component="h1" sx={{ mb: 2, fontWeight: 700 }}>
        {categoryName}
      </Typography>
      {category && (
        <Typography variant="body1" color="text.secondary" sx={{ mb: 4, maxWidth: 760, lineHeight: 1.7 }}>
          {t('seo.categoryDescription', { name: categoryName })}
        </Typography>
      )}

      {products.length === 0 ? (
        <Typography color="text.secondary">{t('common.noResults')}</Typography>
      ) : (
        <Grid container spacing={3}>
          {products.map((product) => (
            <Grid size={{ xs: 6, sm: 4, md: 3 }} key={product.id}>
              <ProductCard product={product} />
            </Grid>
          ))}
        </Grid>
      )}
    </Container>
  );
}
