import { useEffect, useMemo } from 'react';
import { BrowserRouter, Routes, Route } from 'react-router-dom';
import { ThemeProvider } from '@mui/material/styles';
import { CssBaseline } from '@mui/material';
import { CacheProvider } from '@emotion/react';
import createCache from '@emotion/cache';
import rtlPlugin from 'stylis-plugin-rtl';
import { prefixer } from 'stylis';
import { useTranslation } from 'react-i18next';
import { getTheme } from './styles/theme';
import { useSiteSettingsStore } from './store/siteSettingsStore';
import { useAuthStore } from './store/authStore';

import Layout from './components/Layout';
import HomePage from './pages/HomePage';
import CategoriesPage from './pages/CategoriesPage';
import CategoryPage from './pages/CategoryPage';
import ProductPage from './pages/ProductPage';
import PackagesPage from './pages/PackagesPage';
import PackageDetailPage from './pages/PackageDetailPage';
import CartPage from './pages/CartPage';
import CheckoutPage from './pages/CheckoutPage';
import OrderConfirmationPage from './pages/OrderConfirmationPage';
import SearchResultsPage from './pages/SearchResultsPage';
import AboutPage from './pages/AboutPage';
import CancellationPolicyPage from './pages/CancellationPolicyPage';
import MaintenancePage from './pages/MaintenancePage';

import AdminLoginPage from './pages/admin/AdminLoginPage';
import AdminLayout from './pages/admin/AdminLayout';
import DashboardPage from './pages/admin/DashboardPage';
import AdminProductsPage from './pages/admin/AdminProductsPage';
import AdminCategoriesPage from './pages/admin/AdminCategoriesPage';
import AdminPackagesPage from './pages/admin/AdminPackagesPage';
import AdminOrdersPage from './pages/admin/AdminOrdersPage';
import AdminInventoryPage from './pages/admin/AdminInventoryPage';
import AdminPromotionPopupPage from './pages/admin/AdminPromotionPopupPage';
import AdminPromotionDealsPage from './pages/admin/AdminPromotionDealsPage';
import AdminCheckoutSettingsPage from './pages/admin/AdminCheckoutSettingsPage';

const rtlCache = createCache({
  key: 'muirtl',
  stylisPlugins: [prefixer, rtlPlugin],
});

const ltrCache = createCache({
  key: 'muiltr',
});

export default function App() {
  const { i18n } = useTranslation();
  const isRtl = i18n.language === 'he';
  const direction = isRtl ? 'rtl' : 'ltr';
  const theme = useMemo(() => getTheme(direction), [direction]);
  const cache = isRtl ? rtlCache : ltrCache;

  const isMaintenanceMode = useSiteSettingsStore((s) => s.isMaintenanceMode);
  const fetchStatus = useSiteSettingsStore((s) => s.fetchStatus);
  const isAdmin = useAuthStore((s) => s.isAuthenticated);

  useEffect(() => {
    fetchStatus();
    // Re-check every 60s so customers get out of maintenance without a manual refresh
    const id = window.setInterval(fetchStatus, 60_000);
    return () => window.clearInterval(id);
  }, [fetchStatus]);

  // Logged-in admins can keep browsing the customer site even during maintenance
  const maintenanceActive = isMaintenanceMode && !isAdmin;

  const customerRoutes = maintenanceActive ? (
    <Route path="*" element={<MaintenancePage />} />
  ) : (
    <Route element={<Layout />}>
      <Route path="/" element={<HomePage />} />
      <Route path="/search" element={<SearchResultsPage />} />
      <Route path="/categories" element={<CategoriesPage />} />
      <Route path="/category/:id" element={<CategoryPage />} />
      <Route path="/product/:id" element={<ProductPage />} />
      <Route path="/packages" element={<PackagesPage />} />
      <Route path="/package/:id" element={<PackageDetailPage />} />
      <Route path="/about" element={<AboutPage />} />
      <Route path="/cancellation-policy" element={<CancellationPolicyPage />} />
      <Route path="/cart" element={<CartPage />} />
      <Route path="/checkout" element={<CheckoutPage />} />
      <Route path="/order-confirmation/:id" element={<OrderConfirmationPage />} />
    </Route>
  );

  return (
    <CacheProvider value={cache}>
      <ThemeProvider theme={theme}>
        <CssBaseline />
        <BrowserRouter>
          <Routes>
            {/* Admin routes are always available so the admin can toggle maintenance */}
            <Route path="/admin/login" element={<AdminLoginPage />} />
            <Route path="/admin" element={<AdminLayout />}>
              <Route path="dashboard" element={<DashboardPage />} />
              <Route path="products" element={<AdminProductsPage />} />
              <Route path="inventory" element={<AdminInventoryPage />} />
              <Route path="categories" element={<AdminCategoriesPage />} />
              <Route path="packages" element={<AdminPackagesPage />} />
              <Route path="orders" element={<AdminOrdersPage />} />
              <Route path="promotion" element={<AdminPromotionPopupPage />} />
              <Route path="deals" element={<AdminPromotionDealsPage />} />
              <Route path="checkout-settings" element={<AdminCheckoutSettingsPage />} />
            </Route>

            {customerRoutes}
          </Routes>
        </BrowserRouter>
      </ThemeProvider>
    </CacheProvider>
  );
}
