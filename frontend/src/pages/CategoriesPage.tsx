import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import {
  Container, Typography, Grid, Card, CardMedia, CardContent, CircularProgress, Box,
} from '@mui/material';
import { categoriesApi, CategoryDto } from '../services/api';
import { useLocalized } from '../hooks/useLocalized';
import Seo from '../components/Seo';
import { breadcrumbJsonLd } from '../utils/seo';

export default function CategoriesPage() {
  const { t } = useTranslation();
  const { getName } = useLocalized();
  const [categories, setCategories] = useState<CategoryDto[]>([]);
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    categoriesApi.getAll().then(setCategories).finally(() => setLoading(false));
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
        title={t('seo.categoriesTitle')}
        description={t('seo.categoriesDescription')}
        path="/categories"
        jsonLd={breadcrumbJsonLd([
          { name: t('common.home'), path: '/' },
          { name: t('common.categories'), path: '/categories' },
        ])}
      />
      <Typography variant="h4" component="h1" sx={{ mb: 4, fontWeight: 700 }}>
        {t('common.categories')}
      </Typography>

      <Grid container spacing={3}>
        {categories.map((cat) => (
          <Grid size={{ xs: 6, sm: 4, md: 3 }} key={cat.id}>
            <Card
              component={Link}
              to={`/category/${cat.id}`}
              sx={{ textDecoration: 'none', textAlign: 'center', height: '100%' }}
            >
              <CardMedia
                component="div"
                sx={{
                  height: 160,
                  bgcolor: 'primary.light',
                  display: 'flex',
                  alignItems: 'center',
                  justifyContent: 'center',
                  overflow: 'hidden',
                }}
              >
                {cat.imageUrl ? (
                  <Box
                    component="img"
                    src={cat.imageUrl}
                    alt={getName(cat)}
                    sx={{ width: '100%', height: '100%', objectFit: 'cover', display: 'block' }}
                  />
                ) : (
                  <Typography variant="h2" sx={{ opacity: 0.3 }}>🎊</Typography>
                )}
              </CardMedia>
              <CardContent>
                <Typography variant="h6" sx={{ fontWeight: 600 }}>
                  {getName(cat)}
                </Typography>
                <Typography variant="body2" color="text.secondary">
                  {cat.productCount} {t('common.products')}
                </Typography>
              </CardContent>
            </Card>
          </Grid>
        ))}
      </Grid>
    </Container>
  );
}
