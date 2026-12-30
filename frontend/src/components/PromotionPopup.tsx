import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  Dialog,
  DialogTitle,
  DialogContent,
  DialogActions,
  Button,
  Typography,
  TextField,
  Box,
  IconButton,
  Stack,
  Alert,
} from '@mui/material';
import CloseIcon from '@mui/icons-material/Close';
import WhatsAppIcon from '@mui/icons-material/WhatsApp';
import EmailIcon from '@mui/icons-material/Email';
import { promotionPopupApi, PromotionPopupDto } from '../services/api';
import { resolveImageSrc } from '../utils/imageUrl';

const DISMISS_KEY = 'promo_popup_dismissed_at';
const SHOW_DELAY_MS = 30_000;

function getLocalized(popup: PromotionPopupDto, isHebrew: boolean) {
  const title = isHebrew ? popup.titleHe || popup.titleEn : popup.titleEn || popup.titleHe;
  const body = isHebrew ? popup.bodyHe || popup.bodyEn : popup.bodyEn || popup.bodyHe;
  return { title, body };
}

export default function PromotionPopup() {
  const { t, i18n } = useTranslation();
  const isHebrew = i18n.language === 'he';
  const [popup, setPopup] = useState<PromotionPopupDto | null>(null);
  const [open, setOpen] = useState(false);
  const [email, setEmail] = useState('');
  const [name, setName] = useState('');
  const [phone, setPhone] = useState('');
  const [submitting, setSubmitting] = useState(false);
  const [submitted, setSubmitted] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    let cancelled = false;
    let timer: number | undefined;
    const loadedAt = Date.now();

    promotionPopupApi.get().then((data) => {
      if (cancelled || !data.isEnabled) return;
      const dismissedAt = localStorage.getItem(DISMISS_KEY);
      if (dismissedAt === data.updatedAt) return;
      setPopup(data);
      const remaining = Math.max(0, SHOW_DELAY_MS - (Date.now() - loadedAt));
      timer = window.setTimeout(() => {
        if (!cancelled) setOpen(true);
      }, remaining);
    }).catch(() => {});

    return () => {
      cancelled = true;
      if (timer) window.clearTimeout(timer);
    };
  }, []);

  const handleClose = () => {
    if (popup) localStorage.setItem(DISMISS_KEY, popup.updatedAt);
    setOpen(false);
  };

  const handleSubscribe = async () => {
    if (!email.trim()) {
      setError(t('promo.emailRequired'));
      return;
    }
    if (!name.trim()) {
      setError(t('promo.nameRequired'));
      return;
    }
    if (!phone.trim()) {
      setError(t('promo.phoneRequired'));
      return;
    }
    setError(null);
    setSubmitting(true);
    try {
      await promotionPopupApi.subscribe({
        email: email.trim(),
        name: name.trim(),
        phone: phone.trim(),
      });
      setSubmitted(true);
    } catch (e: unknown) {
      const msg =
        (e as { response?: { data?: { message?: string } } })?.response?.data?.message
        ?? t('promo.subscribeFailed');
      setError(msg);
    } finally {
      setSubmitting(false);
    }
  };

  if (!popup) return null;

  const { title, body } = getLocalized(popup, isHebrew);
  const imageSrc = resolveImageSrc(popup.imageUrl);
  const whatsAppUrl = popup.whatsAppGroupUrl?.trim();

  return (
    <Dialog
      open={open}
      onClose={handleClose}
      maxWidth="md"
      fullWidth
      scroll="paper"
      slotProps={{
        paper: {
          sx: {
            maxWidth: { xs: 'calc(100% - 20px)', sm: 700 },
            width: '100%',
          },
        },
      }}
    >
      <DialogTitle sx={{ pr: 6, fontWeight: 700, fontSize: { xs: '1.25rem', sm: '1.45rem' } }}>
        {title}
        <IconButton
          onClick={handleClose}
          aria-label={t('common.close')}
          sx={{ position: 'absolute', top: 8, insetInlineEnd: 8 }}
        >
          <CloseIcon />
        </IconButton>
      </DialogTitle>
      <DialogContent dividers>
        {imageSrc && (
          <Box
            component="img"
            src={imageSrc}
            alt=""
            sx={{
              width: '100%',
              maxHeight: 340,
              objectFit: 'cover',
              borderRadius: 2,
              mb: 2,
              display: 'block',
            }}
          />
        )}
        {body && (
          <Typography variant="body1" color="text.secondary" sx={{ mb: 2, whiteSpace: 'pre-wrap', fontSize: '1.08rem' }}>
            {body}
          </Typography>
        )}

        {popup.showNewsletterSignup && (
          <Stack spacing={1.5} sx={{ mt: 1 }}>
            <Typography variant="subtitle2">{t('promo.newsletterTitle')}</Typography>
            {submitted ? (
              <Alert severity="success">{t('promo.subscribeSuccess')}</Alert>
            ) : (
              <>
                <TextField
                  label={t('promo.email')}
                  type="email"
                  fullWidth
                  value={email}
                  onChange={(e) => setEmail(e.target.value)}
                  autoComplete="email"
                />
                <TextField
                  label={t('promo.name')}
                  fullWidth
                  required
                  value={name}
                  onChange={(e) => setName(e.target.value)}
                />
                <TextField
                  label={t('promo.phone')}
                  fullWidth
                  required
                  value={phone}
                  onChange={(e) => setPhone(e.target.value)}
                  autoComplete="tel"
                />
                {error && <Alert severity="error">{error}</Alert>}
                <Button
                  variant="contained"
                  startIcon={<EmailIcon />}
                  onClick={handleSubscribe}
                  disabled={submitting}
                >
                  {submitting ? t('common.loading') : t('promo.joinNewsletter')}
                </Button>
              </>
            )}
          </Stack>
        )}

        {whatsAppUrl && (
          <Button
            variant="outlined"
            color="success"
            fullWidth
            sx={{ mt: 2 }}
            startIcon={<WhatsAppIcon />}
            href={whatsAppUrl}
            target="_blank"
            rel="noopener noreferrer"
            component="a"
          >
            {t('promo.joinWhatsApp')}
          </Button>
        )}
      </DialogContent>
      <DialogActions>
        <Button onClick={handleClose}>{t('promo.closeAndContinue')}</Button>
      </DialogActions>
    </Dialog>
  );
}