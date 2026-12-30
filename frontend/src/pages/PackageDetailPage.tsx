import { useEffect, useState } from 'react';
import { useParams, Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import {
  Container, Typography, Grid, Box, Button, Breadcrumbs, Chip, CircularProgress,
  List, ListItem, ListItemText, Divider, IconButton,
} from '@mui/material';
import ShoppingCartIcon from '@mui/icons-material/ShoppingCart';
import LocalOfferIcon from '@mui/icons-material/LocalOffer';
import AddIcon from '@mui/icons-material/Add';
import RemoveIcon from '@mui/icons-material/Remove';
import { packagesApi, PackageDto, isApiNotFound } from '../services/api';
import { useLocalized } from '../hooks/useLocalized';
import { useCartStore } from '../store/cartStore';
import Seo from '../components/Seo';
import { SITE_URL, absoluteUrl, breadcrumbJsonLd, truncate } from '../utils/seo';

export default function PackageDetailPage() {
  const { id } = useParams<{ id: string }>();
  const { t } = useTranslation();
  const { getName, getDescription, getProductName } = useLocalized();
  const [pkg, setPkg] = useState<PackageDto | null>(null);
  const [loading, setLoading] = useState(true);
  const [notFound, setNotFound] = useState(false);
  const addItem = useCartStore((s) => s.addItem);
  const updateQuantity = useCartStore((s) => s.updateQuantity);
  const cartItem = useCartStore((s) =>
    pkg ? s.items.find((i) => i.packageId === pkg.id) : undefined,
  );
  const cartQty = cartItem?.quantity ?? 0;
  const cartLineId = cartItem?.id;

  useEffect(() => {
    if (!id) return;
    setLoading(true);
    setNotFound(false);
    packagesApi.getById(parseInt(id))
      .then(setPkg)
      .catch((err) => {
        setPkg(null);
        setNotFound(isApiNotFound(err));
      })
      .finally(() => setLoading(false));
  }, [id]);

  if (loading) {
    return (
      <Box sx={{ display: 'flex', justifyContent: 'center', py: 10 }}>
        <CircularProgress />
      </Box>
    );
  }

  if (!pkg) {
    return (
      <Container sx={{ py: 10, textAlign: 'center' }}>
        <Seo
          title={t('seo.packageTitle', { name: t('common.noResults') })}
          description={t('common.noResults')}
          path={id ? `/package/${id}` : '/packages'}
          noIndex={notFound}
        />
        <Typography>{t('common.noResults')}</Typography>
      </Container>
    );
  }

  const packageName = getName(pkg);
  const packageDescription = getDescription(pkg) || t('seo.packageFallbackDescription', {
    name: packageName,
    price: pkg.price.toFixed(2),
  });

  const handleAddToCart = () => {
    addItem({
      packageId: pkg.id,
      nameHe: pkg.nameHe,
      nameEn: pkg.nameEn,
      price: pkg.price,
      quantity: 1,
      imageUrl: pkg.imageUrl,
    });
  };

  const handleIncrease = () => {
    if (cartLineId) updateQuantity(cartLineId, cartQty + 1);
  };

  const handleDecrease = () => {
    if (cartLineId) updateQuantity(cartLineId, cartQty - 1);
  };

  return (
    <Container maxWidth="lg" sx={{ py: 4 }}>
      <Seo
        title={t('seo.packageTitle', { name: packageName })}
        description={truncate(packageDescription)}
        path={`/package/${pkg.id}`}
        image={pkg.imageUrl}
        type="product"
        noIndex={!pkg.isActive}
        jsonLd={[
          {
            '@context': 'https://schema.org',
            '@type': 'Product',
            name: packageName,
            description: packageDescription,
            image: absoluteUrl(pkg.imageUrl),
            sku: `package-${pkg.id}`,
            brand: { '@type': 'Brand', name: 'חגיגה בסטייל' },
            offers: {
              '@type': 'Offer',
              url: `${SITE_URL}/package/${pkg.id}`,
              priceCurrency: 'ILS',
              price: pkg.price.toFixed(2),
              availability: 'https://schema.org/InStock',
              itemCondition: 'https://schema.org/NewCondition',
            },
          },
          breadcrumbJsonLd([
            { name: t('common.home'), path: '/' },
            { name: t('common.packages'), path: '/packages' },
            { name: packageName, path: `/package/${pkg.id}` },
          ]),
        ]}
      />
      <Breadcrumbs sx={{ mb: 3 }}>
        <Typography component={Link} to="/" color="inherit" sx={{ textDecoration: 'none' }}>
          {t('common.home')}
        </Typography>
        <Typography component={Link} to="/packages" color="inherit" sx={{ textDecoration: 'none' }}>
          {t('common.packages')}
        </Typography>
        <Typography color="text.primary">{getName(pkg)}</Typography>
      </Breadcrumbs>

      <Grid container spacing={4}>
        <Grid size={{ xs: 12, md: 6 }}>
          <Box
            sx={{
              height: { xs: 300, md: 400 },
              bgcolor: 'primary.light',
              borderRadius: 4,
              display: 'flex',
              alignItems: 'center',
              justifyContent: 'center',
              overflow: 'hidden',
            }}
          >
            {pkg.imageUrl ? (
              <Box
                component="img"
                src={pkg.imageUrl}
                alt={packageName}
                sx={{ width: '100%', height: '100%', objectFit: 'cover', display: 'block' }}
              />
            ) : (
              <Typography variant="h1" sx={{ opacity: 0.15 }}>🎁</Typography>
            )}
          </Box>
        </Grid>

        <Grid size={{ xs: 12, md: 6 }}>
          <Typography variant="h4" component="h1" sx={{ fontWeight: 700 }}>
            {packageName}
          </Typography>

          {pkg.discount > 0 && (
            <Chip
              icon={<LocalOfferIcon />}
              label={`${pkg.discount}% ${t('package.discount')}`}
              color="error"
              sx={{ mt: 1 }}
            />
          )}

          <Box
            sx={{
              display: 'flex',
              alignItems: 'center',
              justifyContent: 'space-between',
              flexWrap: 'wrap',
              columnGap: 2,
              rowGap: 1.5,
              mt: 3,
            }}
          >
            <Box sx={{ display: 'flex', alignItems: 'baseline', gap: 2, minWidth: 0, flexWrap: 'wrap' }}>
              <Typography variant="h3" color="primary" sx={{ fontWeight: 700 }}>
                ₪{pkg.price.toFixed(2)}
              </Typography>
              {pkg.originalPrice > pkg.price && (
                <Typography variant="h5" sx={{ textDecoration: 'line-through', color: 'text.secondary' }}>
                  ₪{pkg.originalPrice.toFixed(2)}
                </Typography>
              )}
            </Box>

            {cartQty > 0 && (
              <Box
                sx={{
                  display: 'flex',
                  alignItems: 'center',
                  bgcolor: 'primary.main',
                  color: 'primary.contrastText',
                  borderRadius: 999,
                  px: 0.5,
                  py: 0.25,
                  boxShadow: '0 2px 6px rgba(0,0,0,0.12)',
                  flexShrink: 0,
                }}
              >
                <IconButton
                  onClick={handleDecrease}
                  sx={{
                    color: 'inherit',
                    '&:hover': { bgcolor: 'rgba(255,255,255,0.18)' },
                  }}
                  aria-label={t('common.removeFromCart')}
                >
                  <RemoveIcon />
                </IconButton>
                <Typography
                  sx={{ minWidth: 28, textAlign: 'center', fontWeight: 700, fontSize: '1.125rem' }}
                >
                  {cartQty}
                </Typography>
                <IconButton
                  onClick={handleIncrease}
                  sx={{
                    color: 'inherit',
                    '&:hover': { bgcolor: 'rgba(255,255,255,0.18)' },
                  }}
                  aria-label={t('common.addToCart')}
                >
                  <AddIcon />
                </IconButton>
              </Box>
            )}
          </Box>

          {getDescription(pkg) && (
            <Typography variant="body1" color="text.secondary" sx={{ mt: 2 }}>
              {getDescription(pkg)}
            </Typography>
          )}

          <Typography variant="h6" sx={{ mt: 4, mb: 1, fontWeight: 600 }}>
            {t('package.includes')}:
          </Typography>
          <List dense>
            {pkg.items.map((item, i) => (
              <Box key={i}>
                <ListItem>
                  <ListItemText
                    primary={`${getProductName(item)} x${item.quantity}`}
                  />
                </ListItem>
                {i < pkg.items.length - 1 && <Divider />}
              </Box>
            ))}
          </List>

          <Button
            variant={cartQty > 0 ? 'outlined' : 'contained'}
            size="large"
            fullWidth
            startIcon={<ShoppingCartIcon />}
            onClick={handleAddToCart}
            sx={{ mt: 3, minHeight: 52 }}
          >
            {cartQty > 0 ? t('product.addAnother') : t('common.addToCart')}
          </Button>
        </Grid>
      </Grid>
    </Container>
  );
}
