import { useEffect, useState } from 'react';
import { useParams, useLocation, Link, useSearchParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import {
  Container, Typography, Box, Button, Paper, CircularProgress, Divider, Chip,
} from '@mui/material';
import CheckCircleIcon from '@mui/icons-material/CheckCircle';
import LocalShippingIcon from '@mui/icons-material/LocalShipping';
import StorefrontIcon from '@mui/icons-material/Storefront';
import DownloadIcon from '@mui/icons-material/Download';
import { ordersApi, OrderDto } from '../services/api';
import { useCartStore } from '../store/cartStore';
import { useLocalized } from '../hooks/useLocalized';
import Seo from '../components/Seo';
import PhoneNumber from '../components/PhoneNumber';

export default function OrderConfirmationPage() {
  const { id } = useParams<{ id: string }>();
  const { t } = useTranslation();
  const { getName } = useLocalized();
  const location = useLocation();
  const [searchParams] = useSearchParams();
  const [order, setOrder] = useState<OrderDto | null>(null);
  const [loading, setLoading] = useState(true);

  const state = location.state as { paymentUrl?: string; totalAmount?: number } | null;
  const paymentResult = searchParams.get('payment');
  const token = searchParams.get('token') || (id ? sessionStorage.getItem(`order-token-${id}`) : null);
  const showPaymentRedirect = state?.paymentUrl && paymentResult !== 'success' && paymentResult !== 'failed';

  const clearCart = useCartStore((s) => s.clearCart);

  useEffect(() => {
    if (!id || !token) {
      setLoading(false);
      return;
    }
    sessionStorage.setItem(`order-token-${id}`, token);
    ordersApi.getById(parseInt(id), token)
      .then(setOrder)
      .catch(() => setOrder(null))
      .finally(() => setLoading(false));
  }, [id, token]);

  useEffect(() => {
    if (paymentResult === 'success' || paymentResult === 'failed') {
      clearCart();
    }
  }, [paymentResult, clearCart]);

  useEffect(() => {
    if (showPaymentRedirect && state?.paymentUrl) {
      const timer = setTimeout(() => {
        window.location.href = state.paymentUrl!;
      }, 3000);
      return () => clearTimeout(timer);
    }
  }, [showPaymentRedirect, state?.paymentUrl]);

  const orderId = id ? parseInt(id, 10) : 0;
  const showPaidDetails = paymentResult === 'success' && order;

  if (loading) {
    return (
      <Box sx={{ display: 'flex', justifyContent: 'center', py: 10 }}>
        <CircularProgress />
      </Box>
    );
  }

  return (
    <Container maxWidth="sm" sx={{ py: 8, textAlign: 'center' }}>
      <Seo
        title={t('seo.orderTitle')}
        description={t('orderConfirmation.thankYou')}
        path={id ? `/order-confirmation/${id}` : '/order-confirmation'}
        noIndex
      />
      <CheckCircleIcon sx={{ fontSize: 80, color: 'success.main' }} />

      <Typography variant="h4" sx={{ mt: 2, fontWeight: 700 }}>
        {paymentResult === 'success'
          ? t('orderConfirmation.paymentSuccessTitle')
          : paymentResult === 'failed'
            ? t('orderConfirmation.paymentFailedTitle')
            : t('orderConfirmation.title')}
      </Typography>

      <Typography variant="body1" color="text.secondary" sx={{ mt: 1 }}>
        {paymentResult === 'success'
          ? t('orderConfirmation.paymentSuccessMessage')
          : paymentResult === 'failed'
            ? t('orderConfirmation.paymentFailedMessage')
            : t('orderConfirmation.thankYou')}
      </Typography>

      <Paper sx={{ p: 3, mt: 4, borderRadius: 3 }}>
        <Typography variant="h6">
          {t('orderConfirmation.orderNumber')}: <strong>#{id}</strong>
        </Typography>
        {order && (
          <Typography variant="h5" color="primary" sx={{ mt: 1, fontWeight: 700 }}>
            ₪{order.totalAmount.toFixed(2)}
          </Typography>
        )}
      </Paper>

      {showPaidDetails && (
        <Paper sx={{ p: 3, mt: 3, borderRadius: 3, textAlign: 'start' }}>
          <Typography variant="h6" sx={{ fontWeight: 700, mb: 2 }}>
            {t('orderConfirmation.orderDetails')}
          </Typography>

          <Typography variant="body2">
            <strong>{t('checkout.customerName')}:</strong> {order.customerName}
          </Typography>
          <Typography variant="body2" sx={{ mt: 0.5 }}>
            <strong>{t('checkout.customerPhone')}:</strong> <PhoneNumber value={order.customerPhone} />
          </Typography>
          {order.customerEmail && (
            <Typography variant="body2" sx={{ mt: 0.5 }}>
              <strong>{t('checkout.customerEmail')}:</strong> {order.customerEmail}
            </Typography>
          )}

          <Box sx={{ display: 'flex', alignItems: 'center', gap: 1, mt: 1.5, flexWrap: 'wrap' }}>
            <Typography variant="body2" component="span">
              <strong>{t('checkout.shippingMethod')}:</strong>
            </Typography>
            <Chip
              size="small"
              icon={order.shippingMethod === 'Pickup' ? <StorefrontIcon /> : <LocalShippingIcon />}
              label={order.shippingMethod === 'Pickup' ? t('checkout.pickup') : t('checkout.delivery')}
              color={order.shippingMethod === 'Pickup' ? 'secondary' : 'primary'}
              variant="outlined"
            />
          </Box>

          {order.shippingMethod === 'Pickup' ? (
            <Typography variant="body2" color="text.secondary" sx={{ mt: 1 }}>
              {t('checkout.pickupAtStore')} — {t('store.address')}
            </Typography>
          ) : (
            order.shippingAddress && (
              <Typography variant="body2" sx={{ mt: 1 }}>
                <strong>{t('checkout.shippingAddress')}:</strong>{' '}
                {order.shippingAddress}{order.city ? `, ${order.city}` : ''}
              </Typography>
            )
          )}

          {order.notes && (
            <Typography variant="body2" sx={{ mt: 1 }}>
              <strong>{t('checkout.notes')}:</strong> {order.notes}
            </Typography>
          )}

          <Divider sx={{ my: 2 }} />

          {order.items.map((item, index) => (
            <Box
              key={`${item.productId ?? item.packageId}-${index}`}
              sx={{ display: 'flex', justifyContent: 'space-between', mb: 0.75, gap: 2 }}
            >
              <Typography variant="body2">
                {item.barcode && (
                  <Typography component="span" variant="body2" sx={{ color: 'text.secondary', fontFamily: 'monospace', mr: 0.75 }}>
                    {item.barcode}
                  </Typography>
                )}
                {getName(item)} × {item.quantity}
              </Typography>
              <Typography variant="body2" sx={{ fontWeight: 600, flexShrink: 0 }}>
                ₪{(item.unitPrice * item.quantity).toFixed(2)}
              </Typography>
            </Box>
          ))}

          {(order.promotionDiscountAmount > 0 || order.discountAmount > 0 || order.shippingMethod === 'Delivery') && (
            <>
              <Box sx={{ display: 'flex', justifyContent: 'space-between', mt: 1 }}>
                <Typography variant="body2" color="text.secondary">
                  {t('checkout.subtotal')}
                </Typography>
                <Typography variant="body2">₪{order.subtotalAmount.toFixed(2)}</Typography>
              </Box>
              {order.promotionDiscountAmount > 0 && (
                <Box sx={{ display: 'flex', justifyContent: 'space-between', mt: 0.5 }}>
                  <Typography variant="body2" color="success.main">
                    {t('cart.promotionDiscount')}
                  </Typography>
                  <Typography variant="body2" color="success.main">
                    -₪{order.promotionDiscountAmount.toFixed(2)}
                  </Typography>
                </Box>
              )}
              {order.discountAmount > 0 && (
                <Box sx={{ display: 'flex', justifyContent: 'space-between', mt: 0.5 }}>
                  <Typography variant="body2" color="success.main">
                    {t('checkout.discount')}
                    {order.couponCode ? ` (${order.couponCode})` : ''}
                  </Typography>
                  <Typography variant="body2" color="success.main">
                    -₪{order.discountAmount.toFixed(2)}
                  </Typography>
                </Box>
              )}
              {order.shippingMethod === 'Delivery' && (
                <Box sx={{ display: 'flex', justifyContent: 'space-between', mt: 0.5 }}>
                  <Typography variant="body2" color="text.secondary">
                    {t('checkout.shippingFee')}
                  </Typography>
                  <Typography variant="body2">
                    {order.shippingFee > 0 ? `₪${order.shippingFee.toFixed(2)}` : t('checkout.freeShipping')}
                  </Typography>
                </Box>
              )}
            </>
          )}

          <Box sx={{ display: 'flex', justifyContent: 'space-between', mt: 1.5 }}>
            <Typography variant="subtitle1" sx={{ fontWeight: 700 }}>
              {t('common.total')}
            </Typography>
            <Typography variant="subtitle1" color="primary" sx={{ fontWeight: 700 }}>
              ₪{order.totalAmount.toFixed(2)}
            </Typography>
          </Box>

          <Divider sx={{ my: 2 }} />

          <Typography variant="body2">
            <strong>{t('orderConfirmation.paidWith')}:</strong> {t('orderConfirmation.paidWithHyp')}
          </Typography>
          {order.paymentReference && (
            <Typography variant="body2" sx={{ mt: 0.5 }}>
              <strong>{t('orderConfirmation.paymentReference')}:</strong> {order.paymentReference}
            </Typography>
          )}

          <Button
            component="a"
            href={`/api/orders/${orderId}/receipt?token=${encodeURIComponent(token ?? '')}`}
            download
            variant="outlined"
            startIcon={<DownloadIcon />}
            fullWidth
            sx={{ mt: 3 }}
          >
            {t('orderConfirmation.downloadPdf')}
          </Button>
        </Paper>
      )}

      {showPaymentRedirect && (
        <Box sx={{ mt: 3 }}>
          <CircularProgress size={24} sx={{ mr: 1 }} />
          <Typography variant="body1" color="text.secondary">
            {t('orderConfirmation.redirectingToPayment')}
          </Typography>
          <Button
            href={state.paymentUrl}
            variant="contained"
            size="large"
            sx={{ mt: 2 }}
          >
            {t('checkout.placeOrder')}
          </Button>
        </Box>
      )}

      <Button
        component={Link}
        to="/"
        variant="outlined"
        size="large"
        sx={{ mt: 4 }}
      >
        {t('orderConfirmation.backToHome')}
      </Button>
    </Container>
  );
}