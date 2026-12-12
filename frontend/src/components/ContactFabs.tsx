import { useState } from 'react';
import {
  Fab,
  ListItemIcon,
  ListItemText,
  Menu,
  MenuItem,
  Stack,
  Tooltip,
} from '@mui/material';
import WhatsAppIcon from '@mui/icons-material/WhatsApp';
import PhoneIcon from '@mui/icons-material/Phone';
import EmailIcon from '@mui/icons-material/Email';
import ChatIcon from '@mui/icons-material/Chat';
import GroupsIcon from '@mui/icons-material/Groups';
import { useTranslation } from 'react-i18next';
import { useCartStore } from '../store/cartStore';

const PHONE_DISPLAY = '+972-050-3208666';
const PHONE_INTL = '972503208666';
const EMAIL = 'service@hagigabestyle.co.il';
const WHATSAPP_GROUP_URL =
  'https://chat.whatsapp.com/HSjexaeKkfsGuNsYnHtnYf?s=sh&p=i&iam=2';

export default function ContactFabs() {
  const { t } = useTranslation();
  const totalItems = useCartStore((s) => s.totalItems());
  const [whatsappAnchor, setWhatsappAnchor] = useState<null | HTMLElement>(null);

  const mobileBottom = totalItems > 0 ? 80 : 24;
  const whatsappMenuOpen = Boolean(whatsappAnchor);

  const closeWhatsappMenu = () => setWhatsappAnchor(null);

  return (
    <Stack
      spacing={1.5}
      sx={{
        position: 'fixed',
        bottom: { xs: mobileBottom, md: 24 },
        insetInlineEnd: { xs: 16, md: 24 },
        zIndex: (theme) => theme.zIndex.speedDial,
      }}
    >
      <Tooltip title={t('contact.whatsapp')} placement="left">
        <Fab
          aria-label={t('contact.whatsapp')}
          aria-controls={whatsappMenuOpen ? 'whatsapp-contact-menu' : undefined}
          aria-haspopup="true"
          aria-expanded={whatsappMenuOpen ? 'true' : undefined}
          onClick={(e) => setWhatsappAnchor(e.currentTarget)}
          sx={{
            bgcolor: '#25D366',
            color: '#fff',
            '&:hover': { bgcolor: '#1ebe57' },
          }}
        >
          <WhatsAppIcon />
        </Fab>
      </Tooltip>
      <Menu
        id="whatsapp-contact-menu"
        anchorEl={whatsappAnchor}
        open={whatsappMenuOpen}
        onClose={closeWhatsappMenu}
        anchorOrigin={{ vertical: 'center', horizontal: 'left' }}
        transformOrigin={{ vertical: 'center', horizontal: 'right' }}
        slotProps={{ paper: { sx: { minWidth: 220 } } }}
      >
        <MenuItem
          component="a"
          href={`https://wa.me/${PHONE_INTL}`}
          target="_blank"
          rel="noopener noreferrer"
          onClick={closeWhatsappMenu}
        >
          <ListItemIcon>
            <ChatIcon fontSize="small" sx={{ color: '#25D366' }} />
          </ListItemIcon>
          <ListItemText>{t('contact.whatsappChat')}</ListItemText>
        </MenuItem>
        <MenuItem
          component="a"
          href={WHATSAPP_GROUP_URL}
          target="_blank"
          rel="noopener noreferrer"
          onClick={closeWhatsappMenu}
        >
          <ListItemIcon>
            <GroupsIcon fontSize="small" sx={{ color: '#25D366' }} />
          </ListItemIcon>
          <ListItemText>{t('contact.whatsappGroup')}</ListItemText>
        </MenuItem>
      </Menu>

      <Tooltip title={t('contact.call')} placement="left">
        <Fab
          color="primary"
          component="a"
          href={`tel:${PHONE_DISPLAY}`}
          aria-label={t('contact.call')}
        >
          <PhoneIcon />
        </Fab>
      </Tooltip>

      <Tooltip title={t('contact.email')} placement="left">
        <Fab
          component="a"
          href={`mailto:${EMAIL}`}
          aria-label={t('contact.email')}
          sx={{
            bgcolor: '#2c2c2c',
            color: '#fff',
            '&:hover': { bgcolor: '#1a1a1a' },
          }}
        >
          <EmailIcon />
        </Fab>
      </Tooltip>
    </Stack>
  );
}
