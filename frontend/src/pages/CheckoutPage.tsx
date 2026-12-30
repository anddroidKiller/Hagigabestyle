import { useEffect, useRef, useState } from 'react';
import { useNavigate, Navigate, Link as RouterLink } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { useForm } from 'react-hook-form';
import {
  Container, Typography, Box, Button, TextField, Paper, Divider, Alert, Grid,
  ToggleButton, ToggleButtonGroup, Checkbox, FormControlLabel, FormHelperText, Link,
} from '@mui/material';
import LocalShippingIcon from '@mui/icons-material/LocalShipping';
import StorefrontIcon from '@mui/icons-material/Storefront';
import PhoneIcon from '@mui/icons-material/Phone';
import AccessTimeIcon from '@mui/icons-material/AccessTime';
import PlaceIcon from '@mui/icons-material/Place';
import { useCartStore } from '../store/cartStore';
import { useCartPricing } from '../hooks/useCartPricing';
import {
  ordersApi, couponsApi, siteSettingsApi, CreateOrderDto, ShippingMethod, ValidateCouponResult, SiteSettingsDto,
} from '../services/api';
import Seo from '../components/Seo';
import PhoneNumber from '../components/PhoneNumber';

interface FormData {
  customerName: string;
  customerPhone: string;
  customerEmail: string;
  shippingAddress: string;
  city: string;
  notes: string;
  acceptCancellationPolicy: boolean;
}

export default function CheckoutPage() {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const { items } = useCartStore();
  const { promotionDiscount, payableTotal } = useCartPricing();
  const [submitting, setSubmitting] = useState(false);
  const leavingPage = useRef(false);
  const [error, setError] = useState('');
  const [shippingMethod, setShippingMethod] = useState<ShippingMethod>('Delivery');
  const [couponInput, setCouponInput] = useState('');
  const [couponChecking, setCouponChecking] = useState(false);
  const [couponResult, setCouponResult] = useState<ValidateCouponResult | null>(null);
  const [couponMessage, setCouponMessage] = useState<{ text: string; severity: 'success' | 'error' } | null>(null);
  const [checkoutSettings, setCheckoutSettings] = useState<Pick<
    SiteSettingsDto,
    'minDeliveryOrderAmount' | 'deliveryFee' | 'freeShippingMinAmount' | 'minPickupOrderAmount'
  > | null>(null);

  const { register, handleSubmit, watch, formState: { errors } } = useForm<FormData>();
  const customerEmail = watch('customerEmail');
  const subtotal = payableTotal;

  useEffect(() => {
    siteSettingsApi.getStatus().then((s) => setCheckoutSettings({
      minDeliveryOrderAmount: s.minDeliveryOrderAmount,
      deliveryFee: s.deliveryFee,
      freeShippingMinAmount: s.freeShippingMinAmount,
      minPickupOrderAmount: s.minPickupOrderAmount,
    }));
  }, []);

  if (items.length === 0) {
    return <Navigate to="/cart" />;
  }

  const isPickup = shippingMethod === 'Pickup';
  const merchandiseTotal = couponResult?.valid ? couponResult.totalAfterDiscount : subtotal;
  const freeShippingMin = Math.max(checkoutSettings?.freeShippingMinAmount ?? 99, 99);
  const shippingFee = !isPickup && checkoutSettings
    ? (merchandiseTotal >= freeShippingMin ? 0 : checkoutSettings.deliveryFee)
    : 0;
  const showShippingLine = !isPickup && checkoutSettings != null;
  const displayTotal = merchandiseTotal + shippingFee;
  const minRequired = isPickup
    ? (checkoutSettings?.minPickupOrderAmount ?? 0)
    : (checkoutSettings?.minDeliveryOrderAmount ?? 0);
  const belowMinimum = minRequired > 0 && merchandiseTotal < minRequired;

  const handleCheckCoupon = async () => {
    const code = couponInput.trim();
    if (!code) {
      setCouponMessage({ text: t('checkout.couponRequired'), severity: 'error' });
      setCouponResult(null);
      return;
    }
    if (!customerEmail?.trim()) {
      setCouponMessage({ text: t('checkout.couponEmailFirst'), severity: 'error' });
      setCouponResult(null);
      return;
    }
    setCouponChecking(true);
    setCouponMessage(null);
    try {
      const res = await couponsApi.validate({
        code,
        subtotal,
        customerEmail: customerEmail.trim(),
      });
      if (res.valid) {
        setCouponResult(res);
        setCouponMessage({ text: res.message ?? t('checkout.couponApplied'), severity: 'success' });
      } else {
        setCouponResult(null);
        setCouponMessage({ text: res.message ?? t('checkout.couponInvalid'), severity: 'error' });
      }
    } catch {
      setCouponResult(null);
      setCouponMessage({ text: t('common.error'), severity: 'error' });
    } finally {
      setCouponChecking(false);
    }
  };

  const onSubmit = async (data: FormData) => {
    if (belowMinimum) {
      setError(
        isPickup
          ? t('checkout.belowMinPickup', { amount: minRequired.toFixed(2) })
          : t('checkout.belowMinDelivery', { amount: minRequired.toFixed(2) }),
      );
      return;
    }

    setSubmitting(true);
    setError('');

    try {
      const orderDto: CreateOrderDto = {
        customerName: data.customerName,
        customerPhone: data.customerPhone,
        customerEmail: data.customerEmail || undefined,
        shippingAddress: isPickup ? undefined : data.shippingAddress,
        city: isPickup ? undefined : data.city,
        shippingMethod,
        notes: data.notes || undefined,
        couponCode: couponResult?.valid ? couponInput.trim() : undefined,
        acceptCancellationPolicy: data.acceptCancellationPolicy,
        items: items.map((item) => ({
          productId: item.productId,
          packageId: item.packageId,
          quantity: item.quantity,
        })),
      };

      const result = await ordersApi.create(orderDto);
      sessionStorage.setItem(`order-token-${result.orderId}`, result.publicToken);

      if (result.paymentUrl) {
        leavingPage.current = true;
        window.location.href = result.paymentUrl;
        return;
      }

      navigate(`/order-confirmation/${result.orderId}?token=${encodeURIComponent(result.publicToken)}`);
    } catch (e: unknown) {
      const msg = (e as { response?: { data?: { message?: string } } })?.response?.data?.message;
      setError(msg ?? t('common.error'));
    } finally {
      if (!leavingPage.current) setSubmitting(false);
    }
  };

  return (
    <Container maxWidth="md" sx={{ py: 4 }}>
      <Seo title={t('seo.checkoutTitle')} description={t('checkout.title')} path="/checkout" noIndex />
      <Typography variant="h4" sx={{ mb: 4, fontWeight: 700 }}>
        {t('checkout.title')}
      </Typography>

      {error && <Alert severity="error" sx={{ mb: 3 }}>{error}</Alert>}

      <Grid container spacing={3}>
        <Grid size={{ xs: 12, md: 7 }}>
          <Paper sx={{ p: 3, borderRadius: 3 }}>
            <form onSubmit={handleSubmit(onSubmit)}>
              <Box sx={{ display: 'flex', flexDirection: 'column', gap: 2.5 }}>
                {/* Shipping method selector */}
                <Box>
                  <Typography variant="subtitle1" sx={{ fontWeight: 600, mb: 1.5 }}>
                    {t('checkout.shippingMethod')}
                  </Typography>
                  <ToggleButtonGroup
                    value={shippingMethod}
                    exclusive
                    onChange={(_, v) => v && setShippingMethod(v)}
                    fullWidth
                    color="primary"
                    sx={{
                      '& .MuiToggleButton-root': {
                        py: 1.5,
                        borderRadius: 2,
                        textTransform: 'none',
                        fontWeight: 600,
                        gap: 1,
                      },
                    }}
                  >
                    <ToggleButton value="Delivery">
                      <LocalShippingIcon />
                      {t('checkout.delivery')}
                    </ToggleButton>
                    <ToggleButton value="Pickup">
                      <StorefrontIcon />
                      {t('checkout.pickup')}
                    </ToggleButton>
                  </ToggleButtonGroup>
                </Box>

                <TextField
                  label={t('checkout.customerName')}
                  fullWidth
                  required
                  error={!!errors.customerName}
                  helperText={errors.customerName && t('checkout.required')}
                  {...register('customerName', { required: true })}
                />
                <TextField
                  label={t('checkout.customerPhone')}
                  fullWidth
                  required
                  error={!!errors.customerPhone}
                  helperText={errors.customerPhone && t('checkout.required')}
                  {...register('customerPhone', { required: true })}
                />
                <TextField
                  label={t('checkout.customerEmail')}
                  type="email"
                  fullWidth
                  required
                  error={!!errors.customerEmail}
                  helperText={errors.customerEmail && t('checkout.required')}
                  {...register('customerEmail', { required: true, pattern: /^[^\s@]+@[^\s@]+\.[^\s@]+$/ })}
                />

                {isPickup ? (
                  <Paper
                    elevation={0}
                    sx={{
                      p: 2.5,
                      borderRadius: 2,
                      border: '1px solid',
                      borderColor: 'primary.light',
                      backgroundColor: 'primary.light',
                      color: 'primary.contrastText',
                      display: 'flex',
                      flexDirection: 'column',
                      gap: 1.2,
                    }}
                  >
                    <Box sx={{ display: 'flex', alignItems: 'center', gap: 1 }}>
                      <StorefrontIcon />
                      <Typography variant="subtitle1" sx={{ fontWeight: 700 }}>
                        {t('checkout.pickupAtStore')}
                      </Typography>
                    </Box>
                    <Box sx={{ display: 'flex', alignItems: 'center', gap: 1, opacity: 0.95 }}>
                      <PlaceIcon fontSize="small" />
                      <Typography variant="body2">{t('store.address')}</Typography>
                    </Box>
                    <Box sx={{ display: 'flex', alignItems: 'center', gap: 1, opacity: 0.95 }}>
                      <AccessTimeIcon fontSize="small" />
                      <Typography variant="body2">{t('store.hours')}</Typography>
                    </Box>
                    <Box sx={{ display: 'flex', alignItems: 'center', gap: 1, opacity: 0.95 }}>
                      <PhoneIcon fontSize="small" />
                      <Typography variant="body2">
                        <PhoneNumber value={t('store.phone')} href={`tel:${t('store.phone')}`} />
                      </Typography>
                    </Box>
                  </Paper>
                ) : (
                  <>
                    <TextField
                      label={t('checkout.shippingAddress')}
                      fullWidth
                      required
                      error={!!errors.shippingAddress}
                      helperText={errors.shippingAddress && t('checkout.required')}
                      {...register('shippingAddress', { required: !isPickup })}
                    />
                    <TextField
                      label={t('checkout.city')}
                      fullWidth
                      required
                      error={!!errors.city}
                      helperText={errors.city && t('checkout.required')}
                      {...register('city', { required: !isPickup })}
                    />
                  </>
                )}

                <TextField
                  label={t('checkout.notes')}
                  fullWidth
                  multiline
                  rows={3}
                  {...register('notes')}
                />

                <Box>
                  <Typography variant="subtitle2" sx={{ fontWeight: 600, mb: 1 }}>
                    {t('checkout.coupon')}
                  </Typography>
                  <Box sx={{ display: 'flex', gap: 1, flexWrap: 'wrap' }}>
                    <TextField
                      label={t('checkout.couponCode')}
                      value={couponInput}
                      onChange={(e) => {
                        setCouponInput(e.target.value.toUpperCase());
                        setCouponResult(null);
                        setCouponMessage(null);
                      }}
                      sx={{ flex: 1, minWidth: 160 }}
                    />
                    <Button
                      variant="outlined"
                      onClick={handleCheckCoupon}
                      disabled={couponChecking}
                      sx={{ minHeight: 56, whiteSpace: 'nowrap' }}
                    >
                      {couponChecking ? t('checkout.couponChecking') : t('checkout.couponCheck')}
                    </Button>
                  </Box>
                  {couponMessage && (
                    <Alert severity={couponMessage.severity} sx={{ mt: 1 }}>
                      {couponMessage.text}
                    </Alert>
                  )}
                </Box>

                {belowMinimum && (
                  <Alert severity="warning">
                    {isPickup
                      ? t('checkout.belowMinPickup', { amount: minRequired.toFixed(2) })
                      : t('checkout.belowMinDelivery', { amount: minRequired.toFixed(2) })}
                  </Alert>
                )}

                <Box>
                  <FormControlLabel
                    control={
                      <Checkbox
                        {...register('acceptCancellationPolicy', {
                          validate: (v) => v || t('checkout.agreeCancellationRequired'),
                        })}
                      />
                    }
                    label={
                      <Typography variant="body2">
                        {t('checkout.agreeCancellationPrefix')}
                        <Link component={RouterLink} to="/cancellation-policy" target="_blank" rel="noopener">
                          {t('checkout.agreeCancellationLink')}
                        </Link>
                      </Typography>
                    }
                  />
                  {errors.acceptCancellationPolicy && (
                    <FormHelperText error>{errors.acceptCancellationPolicy.message}</FormHelperText>
                  )}
                  <Typography variant="caption" color="text.secondary" sx={{ display: 'block', mt: 0.5 }}>
                    {t('cancellation.legalStatement')}
                  </Typography>
                </Box>

                <Button
                  type="submit"
                  variant="contained"
                  size="large"
                  fullWidth
                  disabled={submitting || belowMinimum}
                  sx={{ mt: 1, minHeight: 52 }}
                >
                  {submitting ? t('checkout.processing') : t('checkout.placeOrder')}
                </Button>
              </Box>
            </form>
          </Paper>
        </Grid>

        <Grid size={{ xs: 12, md: 5 }}>
          <Paper sx={{ p: 3, borderRadius: 3 }}>
            <Typography variant="h6" sx={{ mb: 2, fontWeight: 600 }}>
              {t('cart.subtotal')}
            </Typography>
            {items.map((item) => (
              <Box key={item.id} sx={{ display: 'flex', justifyContent: 'space-between', mb: 1 }}>
                <Typography variant="body2">
                  {item.nameHe} x{item.quantity}
                </Typography>
                <Typography variant="body2" sx={{ fontWeight: 600 }}>
                  ₪{(item.price * item.quantity).toFixed(2)}
                </Typography>
              </Box>
            ))}
            <Divider sx={{ my: 2 }} />
            {promotionDiscount > 0 && (
              <Box sx={{ display: 'flex', justifyContent: 'space-between', mb: 0.5 }}>
                <Typography variant="body2" color="success.main">
                  {t('cart.promotionDiscount')}
                </Typography>
                <Typography variant="body2" color="success.main">
                  -₪{promotionDiscount.toFixed(2)}
                </Typography>
              </Box>
            )}
            {(couponResult?.valid || showShippingLine || promotionDiscount > 0) && (
              <>
                <Box sx={{ display: 'flex', justifyContent: 'space-between', mb: 0.5 }}>
                  <Typography variant="body2" color="text.secondary">
                    {t('checkout.subtotal')}
                  </Typography>
                  <Typography variant="body2">₪{subtotal.toFixed(2)}</Typography>
                </Box>
                {couponResult?.valid && (
                  <Box sx={{ display: 'flex', justifyContent: 'space-between', mb: 0.5 }}>
                    <Typography variant="body2" color="success.main">
                      {t('checkout.discount')} ({couponResult.discountPercent}%)
                    </Typography>
                    <Typography variant="body2" color="success.main">
                      -₪{couponResult.discountAmount.toFixed(2)}
                    </Typography>
                  </Box>
                )}
                {showShippingLine && (
                  <Box sx={{ display: 'flex', justifyContent: 'space-between', mb: 1 }}>
                    <Typography variant="body2" color="text.secondary">
                      {t('checkout.shippingFee')}
                    </Typography>
                    <Typography variant="body2">
                      {shippingFee > 0 ? `₪${shippingFee.toFixed(2)}` : t('checkout.freeShipping')}
                    </Typography>
                  </Box>
                )}
              </>
            )}
            {minRequired > 0 && (
              <Typography variant="caption" color="text.secondary" sx={{ display: 'block', mb: 1 }}>
                {isPickup
                  ? t('checkout.minPickupHint', { amount: minRequired.toFixed(2) })
                  : t('checkout.minDeliveryHint', { amount: minRequired.toFixed(2) })}
              </Typography>
            )}
            <Box sx={{ display: 'flex', justifyContent: 'space-between' }}>
              <Typography variant="h6" sx={{ fontWeight: 700 }}>
                {t('common.total')}:
              </Typography>
              <Typography variant="h6" color="primary" sx={{ fontWeight: 700 }}>
                ₪{displayTotal.toFixed(2)}
              </Typography>
            </Box>
          </Paper>
        </Grid>
      </Grid>
    </Container>
  );
}
