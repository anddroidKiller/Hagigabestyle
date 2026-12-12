import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  Typography,
  Paper,
  Box,
  Switch,
  FormControlLabel,
  TextField,
  Button,
  Table,
  TableBody,
  TableCell,
  TableContainer,
  TableHead,
  TableRow,
  Alert,
  Snackbar,
  Stack,
} from '@mui/material';
import SaveIcon from '@mui/icons-material/Save';
import {
  adminApi,
  PromotionPopupDto,
  NewsletterSubscriberDto,
  PromotionCouponDto,
} from '../../services/api';
import AdminImageCaptureField from '../../components/admin/AdminImageCaptureField';

export default function AdminPromotionPopupPage() {
  const { t } = useTranslation();
  const [form, setForm] = useState<PromotionPopupDto | null>(null);
  const [subscribers, setSubscribers] = useState<NewsletterSubscriberDto[]>([]);
  const [coupons, setCoupons] = useState<PromotionCouponDto[]>([]);
  const [imageFieldActive, setImageFieldActive] = useState(false);
  const [saving, setSaving] = useState(false);
  const [snack, setSnack] = useState<{ open: boolean; msg: string; severity: 'success' | 'error' }>({
    open: false,
    msg: '',
    severity: 'success',
  });

  const load = () => {
    adminApi.getPromotionPopup().then(setForm);
    adminApi.getNewsletterSubscribers().then(setSubscribers);
    adminApi.getPromotionCoupons().then(setCoupons);
  };

  useEffect(() => {
    load();
    setImageFieldActive(true);
    return () => setImageFieldActive(false);
  }, []);

  const handleSave = async () => {
    if (!form) return;
    setSaving(true);
    try {
      const updated = await adminApi.updatePromotionPopup({
        isEnabled: form.isEnabled,
        titleHe: form.titleHe,
        titleEn: form.titleEn,
        bodyHe: form.bodyHe,
        bodyEn: form.bodyEn,
        imageUrl: form.imageUrl,
        whatsAppGroupUrl: form.whatsAppGroupUrl,
        showNewsletterSignup: form.showNewsletterSignup,
        couponDiscountPercent: form.couponDiscountPercent,
      });
      setForm(updated);
      setSnack({ open: true, msg: t('promo.adminSaved'), severity: 'success' });
    } catch {
      setSnack({ open: true, msg: t('common.error'), severity: 'error' });
    } finally {
      setSaving(false);
    }
  };

  if (!form) return null;

  return (
    <>
      <Typography variant="h4" sx={{ fontWeight: 700, mb: 3 }}>
        {t('promo.adminTitle')}
      </Typography>

      <Paper sx={{ p: 3, borderRadius: 3, mb: 3 }}>
        <FormControlLabel
          control={
            <Switch
              checked={form.isEnabled}
              onChange={(e) => setForm({ ...form, isEnabled: e.target.checked })}
            />
          }
          label={t('promo.adminEnabled')}
        />

        <Stack spacing={2} sx={{ mt: 2 }}>
          <TextField
            label={t('promo.titleHe')}
            fullWidth
            value={form.titleHe}
            onChange={(e) => setForm({ ...form, titleHe: e.target.value })}
          />
          <TextField
            label={t('promo.titleEn')}
            fullWidth
            value={form.titleEn}
            onChange={(e) => setForm({ ...form, titleEn: e.target.value })}
          />
          <TextField
            label={t('promo.bodyHe')}
            fullWidth
            multiline
            minRows={3}
            value={form.bodyHe}
            onChange={(e) => setForm({ ...form, bodyHe: e.target.value })}
          />
          <TextField
            label={t('promo.bodyEn')}
            fullWidth
            multiline
            minRows={3}
            value={form.bodyEn}
            onChange={(e) => setForm({ ...form, bodyEn: e.target.value })}
          />

          <AdminImageCaptureField
            imageUrl={form.imageUrl || ''}
            onImageUrlChange={(url) => setForm({ ...form, imageUrl: url })}
            active={imageFieldActive}
          />
          <TextField
            label={t('admin.imageUrl')}
            fullWidth
            value={form.imageUrl || ''}
            onChange={(e) => setForm({ ...form, imageUrl: e.target.value })}
            helperText={t('admin.imageUrlOptionalHint')}
          />

          <TextField
            label={t('promo.couponDiscountPercent')}
            fullWidth
            type="number"
            slotProps={{ htmlInput: { min: 0, max: 100 } }}
            value={form.couponDiscountPercent}
            onChange={(e) =>
              setForm({
                ...form,
                couponDiscountPercent: Math.min(100, Math.max(0, Number(e.target.value) || 0)),
              })
            }
            helperText={t('promo.couponDiscountHint')}
          />

          <TextField
            label={t('promo.whatsAppUrl')}
            fullWidth
            value={form.whatsAppGroupUrl || ''}
            onChange={(e) => setForm({ ...form, whatsAppGroupUrl: e.target.value })}
            placeholder="https://chat.whatsapp.com/..."
          />

          <FormControlLabel
            control={
              <Switch
                checked={form.showNewsletterSignup}
                onChange={(e) => setForm({ ...form, showNewsletterSignup: e.target.checked })}
              />
            }
            label={t('promo.showNewsletter')}
          />

          <Box>
            <Button variant="contained" startIcon={<SaveIcon />} onClick={handleSave} disabled={saving}>
              {t('common.save')}
            </Button>
          </Box>
          <Alert severity="info">{t('promo.adminDismissHint')}</Alert>
        </Stack>
      </Paper>

      <Typography variant="h6" sx={{ fontWeight: 700, mb: 2 }}>
        {t('promo.subscribersTitle')} ({subscribers.length})
      </Typography>
      <TableContainer component={Paper} sx={{ borderRadius: 3 }}>
        <Table size="small">
          <TableHead>
            <TableRow>
              <TableCell>#</TableCell>
              <TableCell>{t('promo.email')}</TableCell>
              <TableCell>{t('promo.name')}</TableCell>
              <TableCell>{t('checkout.customerPhone')}</TableCell>
              <TableCell>{t('promo.joinedAt')}</TableCell>
            </TableRow>
          </TableHead>
          <TableBody>
            {subscribers.map((s) => (
              <TableRow key={s.id}>
                <TableCell>{s.id}</TableCell>
                <TableCell>{s.email}</TableCell>
                <TableCell>{s.name || '—'}</TableCell>
                <TableCell>{s.phone || '—'}</TableCell>
                <TableCell>{new Date(s.createdAt).toLocaleString('he-IL')}</TableCell>
              </TableRow>
            ))}
            {subscribers.length === 0 && (
              <TableRow>
                <TableCell colSpan={5} align="center">
                  {t('common.noResults')}
                </TableCell>
              </TableRow>
            )}
          </TableBody>
        </Table>
      </TableContainer>

      <Typography variant="h6" sx={{ fontWeight: 700, mb: 2, mt: 4 }}>
        {t('promo.couponsTitle')} ({coupons.length})
      </Typography>
      <TableContainer component={Paper} sx={{ borderRadius: 3, mb: 3 }}>
        <Table size="small">
          <TableHead>
            <TableRow>
              <TableCell>{t('promo.couponCode')}</TableCell>
              <TableCell>{t('promo.email')}</TableCell>
              <TableCell>{t('promo.couponDiscountPercent')}</TableCell>
              <TableCell>{t('promo.couponCreated')}</TableCell>
              <TableCell>{t('promo.couponStatus')}</TableCell>
              <TableCell>{t('promo.couponOrder')}</TableCell>
            </TableRow>
          </TableHead>
          <TableBody>
            {coupons.map((c) => (
              <TableRow key={c.id}>
                <TableCell sx={{ fontFamily: 'monospace', fontWeight: 600 }}>{c.code}</TableCell>
                <TableCell>{c.email}</TableCell>
                <TableCell>{c.discountPercent}%</TableCell>
                <TableCell>{new Date(c.createdAt).toLocaleString('he-IL')}</TableCell>
                <TableCell>
                  {c.usedAt ? t('promo.couponUsed') : t('promo.couponActive')}
                </TableCell>
                <TableCell>{c.orderId ?? '—'}</TableCell>
              </TableRow>
            ))}
            {coupons.length === 0 && (
              <TableRow>
                <TableCell colSpan={6} align="center">
                  {t('common.noResults')}
                </TableCell>
              </TableRow>
            )}
          </TableBody>
        </Table>
      </TableContainer>

      <Snackbar
        open={snack.open}
        autoHideDuration={4000}
        onClose={() => setSnack((s) => ({ ...s, open: false }))}
      >
        <Alert severity={snack.severity} variant="filled">{snack.msg}</Alert>
      </Snackbar>
    </>
  );
}