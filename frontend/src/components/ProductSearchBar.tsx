import { useCallback, useEffect, useRef, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import {
  Box,
  CircularProgress,
  ClickAwayListener,
  IconButton,
  InputAdornment,
  List,
  ListItemButton,
  ListItemAvatar,
  ListItemText,
  Paper,
  TextField,
  Typography,
} from '@mui/material';
import SearchIcon from '@mui/icons-material/Search';
import { useTranslation } from 'react-i18next';
import { productsApi, ProductDto } from '../services/api';
import { useLocalized } from '../hooks/useLocalized';
import { resolveImageSrc } from '../utils/imageUrl';

const SUGGEST_LIMIT = 5;
const DEBOUNCE_MS = 280;

type ProductSearchBarProps = {
  /** When true, Enter / search button navigates even with an empty query (results page). */
  allowEmptySubmit?: boolean;
  /** Prefill from URL on the results page. */
  initialQuery?: string;
};

export default function ProductSearchBar({
  allowEmptySubmit = false,
  initialQuery = '',
}: ProductSearchBarProps) {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const { getName } = useLocalized();
  const [query, setQuery] = useState(initialQuery);
  const [suggestions, setSuggestions] = useState<ProductDto[]>([]);
  const [loading, setLoading] = useState(false);
  const [open, setOpen] = useState(false);
  const debounceRef = useRef<ReturnType<typeof setTimeout> | null>(null);
  const requestIdRef = useRef(0);

  const goToResults = useCallback(
    (q: string) => {
      const trimmed = q.trim();
      if (!trimmed && !allowEmptySubmit) return;
      setOpen(false);
      navigate(trimmed ? `/search?q=${encodeURIComponent(trimmed)}` : '/search');
    },
    [allowEmptySubmit, navigate],
  );

  useEffect(() => {
    setQuery(initialQuery);
  }, [initialQuery]);

  useEffect(() => {
    if (debounceRef.current) clearTimeout(debounceRef.current);

    const trimmed = query.trim();
    if (trimmed.length < 1) {
      setSuggestions([]);
      setLoading(false);
      setOpen(false);
      return;
    }

    setLoading(true);
    setOpen(true);
    const reqId = ++requestIdRef.current;

    debounceRef.current = setTimeout(() => {
      productsApi
        .search(trimmed, SUGGEST_LIMIT)
        .then((items) => {
          if (reqId !== requestIdRef.current) return;
          setSuggestions(items);
          setOpen(true);
        })
        .catch(() => {
          if (reqId !== requestIdRef.current) return;
          setSuggestions([]);
        })
        .finally(() => {
          if (reqId === requestIdRef.current) setLoading(false);
        });
    }, DEBOUNCE_MS);

    return () => {
      if (debounceRef.current) clearTimeout(debounceRef.current);
    };
  }, [query]);

  const pickProduct = (id: number) => {
    setOpen(false);
    navigate(`/product/${id}`);
  };

  const showDropdown = open && query.trim().length > 0;

  return (
    <ClickAwayListener onClickAway={() => setOpen(false)}>
      <Box sx={{ position: 'relative', width: '100%', maxWidth: 560, mx: 'auto' }}>
        <TextField
          fullWidth
          value={query}
          onChange={(e) => setQuery(e.target.value)}
          onFocus={() => {
            if (query.trim()) setOpen(true);
          }}
          onKeyDown={(e) => {
            if (e.key === 'Enter') {
              e.preventDefault();
              goToResults(query);
            }
            if (e.key === 'Escape') setOpen(false);
          }}
          placeholder={t('search.placeholder')}
          sx={{
            '& .MuiOutlinedInput-root': {
              bgcolor: 'background.paper',
              borderRadius: 3,
            },
          }}
          slotProps={{
            htmlInput: {
              'aria-label': t('common.search'),
              autoComplete: 'off',
            },
            input: {
              endAdornment: (
                <InputAdornment position="end">
                  {loading ? (
                    <CircularProgress size={22} sx={{ mr: 0.5 }} />
                  ) : (
                    <IconButton
                      onClick={() => goToResults(query)}
                      edge="end"
                      aria-label={t('common.search')}
                      color="primary"
                    >
                      <SearchIcon />
                    </IconButton>
                  )}
                </InputAdornment>
              ),
            },
          }}
        />

        {showDropdown && (
          <Paper
            elevation={4}
            sx={{
              position: 'absolute',
              top: 'calc(100% + 4px)',
              left: 0,
              right: 0,
              zIndex: (theme) => theme.zIndex.modal,
              maxHeight: 320,
              overflow: 'auto',
              borderRadius: 2,
            }}
          >
            {suggestions.length === 0 && !loading ? (
              <Typography variant="body2" color="text.secondary" sx={{ p: 2 }}>
                {t('common.noResults')}
              </Typography>
            ) : (
              <List dense disablePadding>
                {suggestions.map((p) => (
                  <ListItemButton key={p.id} onClick={() => pickProduct(p.id)} alignItems="center">
                    <ListItemAvatar sx={{ minWidth: 48 }}>
                      <Box
                        component="img"
                        src={resolveImageSrc(p.imageUrl)}
                        alt=""
                        sx={{
                          width: 40,
                          height: 40,
                          objectFit: 'contain',
                          borderRadius: 1,
                          bgcolor: 'grey.100',
                        }}
                      />
                    </ListItemAvatar>
                    <ListItemText
                      primary={getName(p)}
                      secondary={`${t('common.currency')}${p.price.toFixed(2)}`}
                      slotProps={{ primary: { noWrap: true, sx: { fontWeight: 600 } } }}
                    />
                  </ListItemButton>
                ))}
              </List>
            )}
          </Paper>
        )}
      </Box>
    </ClickAwayListener>
  );
}