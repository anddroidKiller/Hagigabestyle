import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  Typography, Paper, Box, TextField, Button, Alert, Snackbar, Stack,
} from '@mui/material';
import SaveIcon from '@mui/icons-material/Save';
import LocalShippingIcon from '@mui/icons-material/LocalShipping';
import { adminApi, SiteSettingsDto } from '../../services/api';

const MIN_FREE_SHIPPING_AMOUNT = 99;

export default function AdminCheckoutSettingsPage() {
  const { t } = useTranslation();
  const [form, setForm] = useState<SiteSettingsDto | null>(null);
  const [saving, setSaving] = useState(false);
  const [snack, setSnack] = useState<{ open: boolean; msg: string; severity: 'success' | 'error' }>({
    open: false,
    msg: '',
    severity: 'success',
  });

  useEffect(() => {
    adminApi.getSiteSettings().then(setForm);
  }, []);

  const handleSave = async () => {
    if (!form) return;
    if (form.freeShippingMinAmount < MIN_FREE_SHIPPING_AMOUNT) {
      setSnack({ open: true, msg: t('admin.freeShippingMinAmountInvalid'), severity: 'error' });
      return;
    }
    setSaving(true);
    try {
      const updated = await adminApi.updateCheckoutSettings({
        minDeliveryOrderAmount: form.minDeliveryOrderAmount,
        deliveryFee: form.deliveryFee,
        freeShippingMinAmount: form.freeShippingMinAmount,
        minPickupOrderAmount: form.minPickupOrderAmount,
      });
      setForm(updated);
      setSnack({ open: true, msg: t('admin.checkoutSettingsSaved'), severity: 'success' });
    } catch {
      setSnack({ open: true, msg: t('common.error'), severity: 'error' });
    } finally {
      setSaving(false);
    }
  };

  const numField = (
    key: 'minDeliveryOrderAmount' | 'deliveryFee' | 'freeShippingMinAmount' | 'minPickupOrderAmount',
    label: string,
    helper?: string,
    min = 0,
  ) => (
    <TextField
      label={label}
      type="number"
      fullWidth
      slotProps={{ htmlInput: { min, step: 0.01 } }}
      helperText={helper}
      value={form![key]}
      onChange={(e) => {
        const v = parseFloat(e.target.value);
        setForm({ ...form!, [key]: Number.isFinite(v) ? v : min });
      }}
    />
  );

  if (!form) return null;

  return (
    <Box>
      <Typography variant="h5" sx={{ fontWeight: 700, mb: 1 }}>
        {t('admin.checkoutSettingsTitle')}
      </Typography>
      <Typography variant="body2" color="text.secondary" sx={{ mb: 3 }}>
        {t('admin.checkoutSettingsSubtitle')}
      </Typography>

      <Paper sx={{ p: 3, borderRadius: 3, maxWidth: 520 }}>
        <Stack spacing={2.5}>
          <Box sx={{ display: 'flex', alignItems: 'center', gap: 1, color: 'primary.main' }}>
            <LocalShippingIcon />
            <Typography variant="subtitle1" sx={{ fontWeight: 600 }}>
              {t('admin.checkoutSettingsDeliverySection')}
            </Typography>
          </Box>
          {numField(
            'minDeliveryOrderAmount',
            t('admin.minDeliveryOrderAmount'),
            t('admin.minDeliveryOrderAmountHelp'),
          )}
          {numField('deliveryFee', t('admin.deliveryFee'), t('admin.deliveryFeeHelp'))}
          {numField(
            'freeShippingMinAmount',
            t('admin.freeShippingMinAmount'),
            t('admin.freeShippingMinAmountHelp'),
            MIN_FREE_SHIPPING_AMOUNT,
          )}
          {numField(
            'minPickupOrderAmount',
            t('admin.minPickupOrderAmount'),
            t('admin.minPickupOrderAmountHelp'),
          )}
          <Button
            variant="contained"
            startIcon={<SaveIcon />}
            onClick={handleSave}
            disabled={saving}
            sx={{ alignSelf: 'flex-start', mt: 1 }}
          >
            {t('common.save')}
          </Button>
        </Stack>
      </Paper>

      <Snackbar
        open={snack.open}
        autoHideDuration={3500}
        onClose={() => setSnack((s) => ({ ...s, open: false }))}
      >
        <Alert severity={snack.severity}>{snack.msg}</Alert>
      </Snackbar>
    </Box>
  );
}
