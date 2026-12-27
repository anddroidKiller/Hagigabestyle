import { useEffect, useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  Alert, Box, Button, Chip, CircularProgress, Dialog, DialogActions, DialogContent, DialogTitle,
  Checkbox, FormControlLabel, IconButton, MenuItem, Paper, Snackbar, Switch, Table, TableBody,
  TableCell, TableContainer, TableHead, TableRow, TextField, Typography,
} from '@mui/material';
import AddIcon from '@mui/icons-material/Add';
import EditIcon from '@mui/icons-material/Edit';
import DeleteIcon from '@mui/icons-material/Delete';
import { isAxiosError } from 'axios';
import {
  adminApi, CategoryDto, ProductDto, PromotionDealDto, SavePromotionDealDto,
} from '../../services/api';
import AdminProductFiltersBar from '../../components/admin/AdminProductFiltersBar';
import {
  AdminProductFilterState,
  createDefaultAdminProductFilters,
  filterAndSortAdminProducts,
} from '../../utils/adminProductFilters';
import { promotionLabel } from '../../utils/promotionLabel';
import { useAuthStore } from '../../store/authStore';

type DealTypeChoice = 'OnePlusOne' | 'Bundle2' | 'Bundle3';

const emptyForm = {
  name: '',
  typeChoice: 'OnePlusOne' as DealTypeChoice,
  bundlePrice: '',
  matchMode: 'SameProduct' as 'SameProduct' | 'Mix',
  isActive: true,
};

export default function AdminPromotionDealsPage() {
  const { t, i18n } = useTranslation();
  const logout = useAuthStore((s) => s.logout);
  const [deals, setDeals] = useState<PromotionDealDto[]>([]);
  const [products, setProducts] = useState<ProductDto[]>([]);
  const [categories, setCategories] = useState<CategoryDto[]>([]);
  const [productsLoading, setProductsLoading] = useState(true);
  const [productsError, setProductsError] = useState('');
  const [dialogOpen, setDialogOpen] = useState(false);
  const [editing, setEditing] = useState<PromotionDealDto | null>(null);
  const [form, setForm] = useState(emptyForm);
  const defaultFilters = useMemo(() => createDefaultAdminProductFilters({ active: 'active' }), []);
  const [filters, setFilters] = useState<AdminProductFilterState>(defaultFilters);
  const [useFilteredList, setUseFilteredList] = useState(true);
  const [excludedIds, setExcludedIds] = useState<Set<number>>(new Set());
  const [selectedIds, setSelectedIds] = useState<Set<number>>(new Set());
  const [listEpoch, setListEpoch] = useState(0);
  const [saving, setSaving] = useState(false);
  const [snack, setSnack] = useState<{ open: boolean; severity: 'success' | 'error'; message: string }>({
    open: false, severity: 'success', message: '',
  });

  const handleAuthError = (error: unknown) => {
    if (isAxiosError(error) && error.response?.status === 401) {
      logout();
      return true;
    }
    return false;
  };

  const load = () => {
    adminApi.getPromotionDeals()
      .then(setDeals)
      .catch((error) => {
        if (!handleAuthError(error)) setDeals([]);
      });
  };

  const loadCatalog = () => {
    setProductsLoading(true);
    setProductsError('');
    Promise.all([adminApi.getProducts(), adminApi.getCategories()])
      .then(([nextProducts, nextCategories]) => {
        setProducts(nextProducts);
        setCategories(nextCategories);
      })
      .catch((error) => {
        setProducts([]);
        setCategories([]);
        if (!handleAuthError(error)) setProductsError(t('admin.deals.productsLoadError'));
      })
      .finally(() => setProductsLoading(false));
  };

  useEffect(() => {
    load();
    loadCatalog();
  }, []);

  const filteredProducts = useMemo(
    () => filterAndSortAdminProducts(products, filters),
    [products, filters],
  );

  const savedProducts = useMemo(() => {
    if (!editing) return [];
    const ids = new Set(editing.products.map((p) => p.productId));
    return products.filter((p) => ids.has(p.id));
  }, [editing, products]);

  const baseList = useFilteredList ? filteredProducts : savedProducts;
  const listProducts = baseList.filter((p) => !excludedIds.has(p.id));
  const selectedProducts = listProducts.filter((p) => selectedIds.has(p.id));
  const allVisibleSelected = listProducts.length > 0 && selectedProducts.length === listProducts.length;
  const someVisibleSelected = selectedProducts.length > 0 && !allVisibleSelected;

  useEffect(() => {
    if (!dialogOpen || productsLoading) return;
    const base = useFilteredList ? filteredProducts : savedProducts;
    setExcludedIds(new Set());
    setSelectedIds(new Set(base.map((p) => p.id)));
  }, [dialogOpen, productsLoading, listEpoch]);

  const openCreate = () => {
    setEditing(null);
    setForm(emptyForm);
    setFilters(defaultFilters);
    setUseFilteredList(true);
    setExcludedIds(new Set());
    setSelectedIds(new Set());
    setListEpoch((n) => n + 1);
    setDialogOpen(true);
    loadCatalog();
  };

  const openEdit = (deal: PromotionDealDto) => {
    setEditing(deal);
    setForm({
      name: deal.name,
      typeChoice: deal.type === 'OnePlusOne' ? 'OnePlusOne' : deal.bundleSize === 3 ? 'Bundle3' : 'Bundle2',
      bundlePrice: deal.bundlePrice != null ? String(deal.bundlePrice) : '',
      matchMode: deal.matchMode === 'Mix' ? 'Mix' : 'SameProduct',
      isActive: deal.isActive,
    });
    setFilters(defaultFilters);
    setUseFilteredList(false);
    setExcludedIds(new Set());
    setSelectedIds(new Set());
    setListEpoch((n) => n + 1);
    setDialogOpen(true);
    loadCatalog();
  };

  const toggleSelected = (id: number) => {
    setSelectedIds((prev) => {
      const next = new Set(prev);
      if (next.has(id)) next.delete(id);
      else next.add(id);
      return next;
    });
  };

  const selectAllVisible = () => {
    setSelectedIds(new Set(listProducts.map((p) => p.id)));
  };

  const clearVisibleSelection = () => {
    setSelectedIds((prev) => {
      const next = new Set(prev);
      listProducts.forEach((p) => next.delete(p.id));
      return next;
    });
  };

  const removeFromList = (id: number) => {
    setExcludedIds((prev) => new Set(prev).add(id));
    setSelectedIds((prev) => {
      const next = new Set(prev);
      next.delete(id);
      return next;
    });
  };

  const removeAllFromList = () => {
    setExcludedIds(new Set(baseList.map((p) => p.id)));
    setSelectedIds(new Set());
  };

  const buildDto = (): SavePromotionDealDto => ({
    name: form.name.trim(),
    type: form.typeChoice === 'OnePlusOne' ? 'OnePlusOne' : 'Bundle',
    bundleSize: form.typeChoice === 'Bundle3' ? 3 : 2,
    bundlePrice: form.typeChoice === 'OnePlusOne' ? null : Number(form.bundlePrice),
    matchMode: form.matchMode,
    isActive: form.isActive,
    productIds: selectedProducts.map((p) => p.id),
  });

  const handleSave = async () => {
    setSaving(true);
    try {
      const dto = buildDto();
      if (editing) await adminApi.updatePromotionDeal(editing.id, dto);
      else await adminApi.createPromotionDeal(dto);
      setDialogOpen(false);
      setSnack({ open: true, severity: 'success', message: t('admin.deals.saved') });
      load();
    } catch (e) {
      const apiError = isAxiosError(e) ? e.response?.data?.error : undefined;
      setSnack({
        open: true,
        severity: 'error',
        message: typeof apiError === 'string' ? apiError : t('common.error'),
      });
    } finally {
      setSaving(false);
    }
  };

  const handleDelete = async (deal: PromotionDealDto) => {
    if (!window.confirm(t('admin.deals.deleteConfirm', { name: deal.name }))) return;
    try {
      await adminApi.deletePromotionDeal(deal.id);
      setSnack({ open: true, severity: 'success', message: t('admin.deals.deleted') });
      load();
    } catch {
      setSnack({ open: true, severity: 'error', message: t('common.error') });
    }
  };

  return (
    <>
      <Box sx={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', mb: 3, gap: 2, flexWrap: 'wrap' }}>
        <Typography variant="h4" sx={{ fontWeight: 700 }}>{t('admin.deals.title')}</Typography>
        <Button variant="contained" startIcon={<AddIcon />} onClick={openCreate}>
          {t('admin.deals.create')}
        </Button>
      </Box>

      <TableContainer component={Paper} sx={{ borderRadius: 3 }}>
        <Table>
          <TableHead>
            <TableRow>
              <TableCell>{t('admin.deals.name')}</TableCell>
              <TableCell>{t('admin.deals.type')}</TableCell>
              <TableCell>{t('admin.deals.matchMode')}</TableCell>
              <TableCell>{t('admin.deals.productCount')}</TableCell>
              <TableCell>{t('admin.active')}</TableCell>
              <TableCell />
            </TableRow>
          </TableHead>
          <TableBody>
            {deals.map((deal) => (
              <TableRow key={deal.id} hover>
                <TableCell>{deal.name}</TableCell>
                <TableCell>{promotionLabel(deal, i18n.language)}</TableCell>
                <TableCell>
                  {deal.matchMode === 'Mix' ? t('admin.deals.mix') : t('admin.deals.sameProduct')}
                </TableCell>
                <TableCell>{deal.products.length}</TableCell>
                <TableCell>
                  <Chip
                    size="small"
                    color={deal.isActive ? 'success' : 'default'}
                    label={deal.isActive ? t('admin.active') : t('admin.inactive')}
                  />
                </TableCell>
                <TableCell>
                  <IconButton size="small" onClick={() => openEdit(deal)}><EditIcon /></IconButton>
                  <IconButton size="small" color="error" onClick={() => handleDelete(deal)}><DeleteIcon /></IconButton>
                </TableCell>
              </TableRow>
            ))}
            {deals.length === 0 && (
              <TableRow>
                <TableCell colSpan={6} align="center">{t('admin.deals.empty')}</TableCell>
              </TableRow>
            )}
          </TableBody>
        </Table>
      </TableContainer>

      <Dialog open={dialogOpen} onClose={() => setDialogOpen(false)} maxWidth="md" fullWidth>
        <DialogTitle>{editing ? t('admin.deals.edit') : t('admin.deals.create')}</DialogTitle>
        <DialogContent dividers>
          <Box sx={{ display: 'flex', flexDirection: 'column', gap: 2, mt: 1 }}>
            <TextField
              label={t('admin.deals.name')}
              value={form.name}
              onChange={(e) => setForm((f) => ({ ...f, name: e.target.value }))}
              fullWidth
            />
            <TextField
              select
              label={t('admin.deals.type')}
              value={form.typeChoice}
              onChange={(e) => setForm((f) => ({ ...f, typeChoice: e.target.value as DealTypeChoice }))}
            >
              <MenuItem value="OnePlusOne">1+1</MenuItem>
              <MenuItem value="Bundle2">{t('admin.deals.bundle2')}</MenuItem>
              <MenuItem value="Bundle3">{t('admin.deals.bundle3')}</MenuItem>
            </TextField>
            {form.typeChoice !== 'OnePlusOne' && (
              <TextField
                label={t('admin.deals.bundlePrice')}
                type="number"
                value={form.bundlePrice}
                onChange={(e) => setForm((f) => ({ ...f, bundlePrice: e.target.value }))}
              />
            )}
            <TextField
              select
              label={t('admin.deals.matchMode')}
              value={form.matchMode}
              onChange={(e) => setForm((f) => ({ ...f, matchMode: e.target.value as 'SameProduct' | 'Mix' }))}
            >
              <MenuItem value="SameProduct">{t('admin.deals.sameProduct')}</MenuItem>
              <MenuItem value="Mix">{t('admin.deals.mix')}</MenuItem>
            </TextField>
            <FormControlLabel
              control={
                <Switch
                  checked={form.isActive}
                  onChange={(e) => setForm((f) => ({ ...f, isActive: e.target.checked }))}
                />
              }
              label={t('admin.active')}
            />

            <Typography variant="subtitle1" sx={{ fontWeight: 700 }}>
              {t('admin.deals.filterHint')}
            </Typography>
            {editing && !useFilteredList && (
              <Alert severity="info">{t('admin.deals.savedListHint')}</Alert>
            )}
            <AdminProductFiltersBar
              filters={filters}
              onChange={(next) => {
                setFilters(next);
                setUseFilteredList(true);
                setListEpoch((n) => n + 1);
              }}
              categories={categories}
              shownCount={listProducts.length}
              totalCount={products.length}
              defaultFilters={defaultFilters}
            />
            {productsError && (
              <Alert
                severity="error"
                action={<Button color="inherit" size="small" onClick={loadCatalog}>{t('admin.deals.retry')}</Button>}
              >
                {productsError}
              </Alert>
            )}
            <Box sx={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 1, flexWrap: 'wrap' }}>
              <Typography variant="body2" color="text.secondary">
                {productsLoading
                  ? t('common.loading')
                  : t('admin.deals.listCount', { selected: selectedProducts.length, count: listProducts.length })}
              </Typography>
              <Box sx={{ display: 'flex', gap: 1, flexWrap: 'wrap' }}>
                <Button size="small" onClick={selectAllVisible} disabled={productsLoading || listProducts.length === 0 || allVisibleSelected}>
                  {t('admin.deals.selectAll')}
                </Button>
                <Button size="small" onClick={clearVisibleSelection} disabled={productsLoading || selectedProducts.length === 0}>
                  {t('admin.deals.clearSelection')}
                </Button>
                <Button size="small" color="error" onClick={removeAllFromList} disabled={productsLoading || listProducts.length === 0}>
                  {t('admin.deals.removeAll')}
                </Button>
              </Box>
            </Box>
            <TableContainer component={Paper} variant="outlined" sx={{ maxHeight: 320 }}>
              <Table size="small" stickyHeader>
                <TableHead>
                  <TableRow>
                    <TableCell padding="checkbox">
                      <Checkbox
                        size="small"
                        checked={allVisibleSelected}
                        indeterminate={someVisibleSelected}
                        disabled={productsLoading || listProducts.length === 0}
                        onChange={() => (allVisibleSelected ? clearVisibleSelection() : selectAllVisible())}
                        slotProps={{ input: { 'aria-label': t('admin.deals.selectAll') } }}
                      />
                    </TableCell>
                    <TableCell>{t('admin.nameHe')}</TableCell>
                    <TableCell>{t('product.barcode')}</TableCell>
                    <TableCell>{t('admin.sellPrice')}</TableCell>
                    <TableCell />
                  </TableRow>
                </TableHead>
                <TableBody>
                  {productsLoading && (
                    <TableRow>
                      <TableCell colSpan={5} align="center">
                        <CircularProgress size={24} />
                      </TableCell>
                    </TableRow>
                  )}
                  {!productsLoading && listProducts.map((p) => (
                    <TableRow key={p.id} hover selected={selectedIds.has(p.id)}>
                      <TableCell padding="checkbox">
                        <Checkbox
                          size="small"
                          checked={selectedIds.has(p.id)}
                          onChange={() => toggleSelected(p.id)}
                          slotProps={{ input: { 'aria-label': p.nameHe } }}
                        />
                      </TableCell>
                      <TableCell>{p.nameHe}</TableCell>
                      <TableCell>{p.barcode || '—'}</TableCell>
                      <TableCell>₪{p.price.toFixed(2)}</TableCell>
                      <TableCell align="right">
                        <IconButton
                          size="small"
                          color="error"
                          onClick={() => removeFromList(p.id)}
                          aria-label={t('admin.deals.removeOne')}
                        >
                          <DeleteIcon fontSize="small" />
                        </IconButton>
                      </TableCell>
                    </TableRow>
                  ))}
                  {!productsLoading && !productsError && listProducts.length === 0 && (
                    <TableRow>
                      <TableCell colSpan={5} align="center">{t('common.noResults')}</TableCell>
                    </TableRow>
                  )}
                </TableBody>
              </Table>
            </TableContainer>
          </Box>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setDialogOpen(false)}>{t('common.cancel')}</Button>
          <Button variant="contained" onClick={handleSave} disabled={saving || productsLoading || selectedProducts.length === 0}>
            {t('common.save')}
          </Button>
        </DialogActions>
      </Dialog>

      <Snackbar
        open={snack.open}
        autoHideDuration={3500}
        onClose={() => setSnack((s) => ({ ...s, open: false }))}
        anchorOrigin={{ vertical: 'bottom', horizontal: 'center' }}
      >
        <Alert severity={snack.severity} variant="filled" onClose={() => setSnack((s) => ({ ...s, open: false }))}>
          {snack.message}
        </Alert>
      </Snackbar>
    </>
  );
}
