import { useState } from 'react';
import { Outlet, Link, useNavigate } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import {
  AppBar, Toolbar, Typography, Button, IconButton, Badge, Box,
  Drawer, List, ListItem, ListItemText, ListItemButton, Container, useMediaQuery, useTheme,
} from '@mui/material';
import MenuIcon from '@mui/icons-material/Menu';
import ShoppingCartIcon from '@mui/icons-material/ShoppingCart';
import TranslateIcon from '@mui/icons-material/Translate';
import CloseIcon from '@mui/icons-material/Close';
import BuildCircleIcon from '@mui/icons-material/BuildCircle';
import LocalShippingIcon from '@mui/icons-material/LocalShipping';
import { useCartStore } from '../store/cartStore';
import { useCartPricing } from '../hooks/useCartPricing';
import { useAuthStore } from '../store/authStore';
import { useSiteSettingsStore } from '../store/siteSettingsStore';
import ContactFabs from './ContactFabs';
import PromotionPopup from './PromotionPopup';
import ProductSearchBar from './ProductSearchBar';
import PhoneNumber from './PhoneNumber';

export default function Layout() {
  const { t, i18n } = useTranslation();
  const navigate = useNavigate();
  const theme = useTheme();
  const isMobile = useMediaQuery(theme.breakpoints.down('md'));
  const [drawerOpen, setDrawerOpen] = useState(false);
  const totalItems = useCartStore((s) => s.totalItems());
  const { payableTotal } = useCartPricing();
  const isAdmin = useAuthStore((s) => s.isAuthenticated);
  const isMaintenanceMode = useSiteSettingsStore((s) => s.isMaintenanceMode);
  const showAdminPreviewBanner = isAdmin && isMaintenanceMode;

  const toggleLanguage = () => {
    const newLang = i18n.language === 'he' ? 'en' : 'he';
    i18n.changeLanguage(newLang);
    document.documentElement.lang = newLang;
    document.documentElement.dir = newLang === 'he' ? 'rtl' : 'ltr';
  };

  const navItems = [
    { label: t('common.home'), path: '/' },
    { label: t('common.categories'), path: '/categories' },
    { label: t('common.packages'), path: '/packages' },
    { label: t('common.about'), path: '/about' },
  ];

  return (
    <Box sx={{ display: 'flex', flexDirection: 'column', minHeight: '100vh' }}>
      {showAdminPreviewBanner && (
        <Box
          sx={{
            position: 'sticky',
            top: 0,
            zIndex: (th) => th.zIndex.appBar + 1,
            bgcolor: 'warning.main',
            color: 'warning.contrastText',
            px: 2,
            py: 0.75,
            display: 'flex',
            alignItems: 'center',
            justifyContent: 'center',
            gap: 1.5,
            flexWrap: 'wrap',
            fontSize: 14,
            fontWeight: 600,
            boxShadow: 1,
          }}
        >
          <BuildCircleIcon fontSize="small" />
          <Typography variant="body2" sx={{ fontWeight: 700 }}>
            {t('common.adminPreviewBanner')}
          </Typography>
          <Button
            size="small"
            variant="contained"
            color="inherit"
            onClick={() => navigate('/admin/dashboard')}
            sx={{ color: 'warning.main', bgcolor: 'common.white', fontWeight: 700, py: 0.25 }}
          >
            {t('common.backToAdmin')}
          </Button>
        </Box>
      )}

      <Box
        sx={{
          bgcolor: '#f3ead8',
          color: '#2c2c2c',
          borderBottom: '1px solid #c59c5c',
          minHeight: 34,
          px: 1.5,
          py: 0.6,
          display: 'flex',
          alignItems: 'center',
          justifyContent: 'center',
          gap: 0.75,
        }}
      >
        <LocalShippingIcon sx={{ fontSize: 18, color: 'primary.main' }} />
        <Typography
          variant="body2"
          sx={{ fontWeight: 700, fontSize: { xs: 12.5, sm: 13.5 }, textAlign: 'center' }}
        >
          {t('common.freeShippingBanner')}
        </Typography>
      </Box>

      <AppBar position="sticky" elevation={0}>
        <Container maxWidth="lg">
          <Toolbar disableGutters sx={{ gap: 1 }}>
            {isMobile && (
              <IconButton onClick={() => setDrawerOpen(true)} edge="start">
                <MenuIcon />
              </IconButton>
            )}

            <Typography
              variant="h6"
              component={Link}
              to="/"
              sx={{
                textDecoration: 'none',
                color: 'primary.main',
                fontWeight: 700,
                flexGrow: isMobile ? 1 : 0,
                mr: isMobile ? 0 : 3,
              }}
            >
              {t('common.appName')}
            </Typography>

            {!isMobile && (
              <Box sx={{ display: 'flex', gap: 1, flexGrow: 1 }}>
                {navItems.map((item) => (
                  <Button
                    key={item.path}
                    component={Link}
                    to={item.path}
                    color="inherit"
                    sx={{ fontWeight: 500 }}
                  >
                    {item.label}
                  </Button>
                ))}
              </Box>
            )}

            <Box
              sx={{
                display: 'flex',
                alignItems: 'center',
                gap: { xs: 0.25, sm: 0.5 },
                direction: 'ltr',
              }}
            >
              <ProductSearchBar compact />
              <IconButton onClick={toggleLanguage} size="small" title={t('common.language')}>
                <TranslateIcon />
              </IconButton>
              <IconButton onClick={() => navigate('/cart')} color="inherit">
                <Badge badgeContent={totalItems} color="primary">
                  <ShoppingCartIcon />
                </Badge>
              </IconButton>
            </Box>
          </Toolbar>
        </Container>
      </AppBar>

      {/* Mobile Drawer */}
      <Drawer
        anchor={i18n.language === 'he' ? 'right' : 'left'}
        open={drawerOpen}
        onClose={() => setDrawerOpen(false)}
      >
        <Box sx={{ width: 280, pt: 1 }}>
          <Box sx={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', px: 2, py: 1 }}>
            <Typography variant="h6" color="primary" sx={{ fontWeight: 700 }}>
              {t('common.appName')}
            </Typography>
            <IconButton onClick={() => setDrawerOpen(false)}>
              <CloseIcon />
            </IconButton>
          </Box>
          <List>
            {navItems.map((item) => (
              <ListItem key={item.path} disablePadding>
                <ListItemButton
                  onClick={() => {
                    navigate(item.path);
                    setDrawerOpen(false);
                  }}
                >
                  <ListItemText primary={item.label} />
                </ListItemButton>
              </ListItem>
            ))}
          </List>
        </Box>
      </Drawer>

      {/* Main Content */}
      <Box component="main" sx={{ flexGrow: 1 }}>
        <Outlet />
      </Box>

      <ContactFabs />
      <PromotionPopup />

      {/* Mobile Sticky Cart Bar */}
      {isMobile && totalItems > 0 && (
        <Box
          sx={{
            position: 'fixed',
            bottom: 0,
            left: 0,
            right: 0,
            bgcolor: 'primary.main',
            color: 'white',
            p: 1.5,
            zIndex: 1200,
            cursor: 'pointer',
            display: 'flex',
            justifyContent: 'center',
            alignItems: 'center',
            gap: 1,
          }}
          onClick={() => navigate('/cart')}
        >
          <ShoppingCartIcon />
          <Typography sx={{ fontWeight: 600 }}>
            {t('common.cart')} ({totalItems}) - ₪{payableTotal.toFixed(2)}
          </Typography>
        </Box>
      )}

      {/* Footer */}
      <Box
        component="footer"
        sx={{
          bgcolor: 'secondary.main',
          color: 'white',
          py: 4,
          mt: 'auto',
          mb: isMobile && totalItems > 0 ? '56px' : 0,
        }}
      >
        <Container maxWidth="lg">
          <Box
            sx={{
              display: 'grid',
              gridTemplateColumns: { xs: '1fr', md: '1.4fr 1fr 1fr' },
              gap: 3,
              mb: 3,
            }}
          >
            <Box>
              <Typography variant="h6" sx={{ fontWeight: 700, mb: 1 }}>
                {t('common.appName')}
              </Typography>
              <Typography variant="body2" sx={{ opacity: 0.85, lineHeight: 1.7 }}>
                {t('home.footerBlurb')}
              </Typography>
              <Box sx={{ mt: 2 }}>
                <Typography variant="body2" sx={{ fontWeight: 700, mb: 0.75 }}>
                  {t('home.footerShippingTitle')}
                </Typography>
                <Typography variant="body2" sx={{ opacity: 0.85, lineHeight: 1.7 }}>
                  {t('home.footerShippingNationwide')}
                </Typography>
                <Typography variant="body2" sx={{ opacity: 0.85, lineHeight: 1.7 }}>
                  {t('home.footerShippingFree')}
                </Typography>
                <Typography variant="body2" sx={{ opacity: 0.85, lineHeight: 1.7 }}>
                  {t('home.footerShippingNahariya')}
                </Typography>
              </Box>
            </Box>
            <Box>
              <Typography sx={{ fontWeight: 700, mb: 1 }}>{t('about.detailsTitle')}</Typography>
              <Typography variant="body2" sx={{ opacity: 0.85 }}>{t('store.address')}</Typography>
              <Typography variant="body2" sx={{ opacity: 0.85 }}>{t('store.hours')}</Typography>
              <Typography variant="body2" sx={{ opacity: 0.85 }}>
                <PhoneNumber value={t('store.phone')} href={`tel:${t('store.phone')}`} />
              </Typography>
              <Typography variant="body2" sx={{ opacity: 0.85 }}>
                <Box component="a" href={`mailto:${t('store.email')}`} sx={{ color: 'inherit' }}>
                  {t('store.email')}
                </Box>
              </Typography>
            </Box>
            <Box sx={{ display: 'flex', flexDirection: 'column', gap: 0.75 }}>
              {navItems.map((item) => (
                <Typography
                  key={item.path}
                  component={Link}
                  to={item.path}
                  variant="body2"
                  sx={{ color: 'inherit', textDecoration: 'none', opacity: 0.9 }}
                >
                  {item.label}
                </Typography>
              ))}
              <Typography
                component={Link}
                to="/cancellation-policy"
                variant="body2"
                sx={{ color: 'inherit', textDecoration: 'none', opacity: 0.9 }}
              >
                {t('cancellation.footerLink')}
              </Typography>
            </Box>
          </Box>
          <Typography variant="body2" align="center" sx={{ opacity: 0.8, mb: 1 }}>
            {t('cancellation.legalStatement')}
          </Typography>
          <Typography variant="body2" align="center" sx={{ opacity: 0.8 }}>
            © {new Date().getFullYear()} {t('common.appName')}. All rights reserved.
          </Typography>
        </Container>
      </Box>
    </Box>
  );
}
