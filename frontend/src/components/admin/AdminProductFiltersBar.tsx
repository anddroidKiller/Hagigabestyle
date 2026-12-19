import { useMemo } from "react";
import { useTranslation } from "react-i18next";
import {
  Accordion,
  AccordionDetails,
  AccordionSummary,
  Box,
  Button,
  Chip,
  FormControl,
  InputLabel,
  MenuItem,
  Paper,
  Select,
  TextField,
  Typography,
  useMediaQuery,
  useTheme,
} from "@mui/material";
import ExpandMoreIcon from "@mui/icons-material/ExpandMore";
import FilterListIcon from "@mui/icons-material/FilterList";
import { CategoryDto } from "../../services/api";
import {
  AdminProductFilterState,
  ProductSortKey,
  countActiveAdminProductFilters,
  createDefaultAdminProductFilters,
} from "../../utils/adminProductFilters";

interface Props {
  filters: AdminProductFilterState;
  onChange: (next: AdminProductFilterState) => void;
  categories: CategoryDto[];
  shownCount: number;
  totalCount: number;
  defaultFilters?: AdminProductFilterState;
}

export default function AdminProductFiltersBar({
  filters,
  onChange,
  categories,
  shownCount,
  totalCount,
  defaultFilters: defaultFiltersProp,
}: Props) {
  const { t } = useTranslation();
  const theme = useTheme();
  const isMobile = useMediaQuery(theme.breakpoints.down("md"));
  const defaults = defaultFiltersProp ?? createDefaultAdminProductFilters();
  const activeCount = countActiveAdminProductFilters(filters, defaults);

  const set = (patch: Partial<AdminProductFilterState>) =>
    onChange({ ...filters, ...patch });

  const triOptions = useMemo(
    () => [
      { value: "all" as const, label: t("admin.filters.all") },
      { value: "yes" as const, label: t("admin.filters.yes") },
      { value: "no" as const, label: t("admin.filters.no") },
    ],
    [t],
  );

  const sortOptions: { value: ProductSortKey; label: string }[] = [
    { value: "nameHe", label: t("admin.filters.sortName") },
    { value: "id", label: t("admin.filters.sortId") },
    { value: "price", label: t("admin.filters.sortPrice") },
    { value: "profitMargin", label: t("admin.filters.sortMargin") },
    { value: "stockTotal", label: t("admin.filters.sortStock") },
    { value: "monthlySales", label: t("admin.filters.sortSales") },
    { value: "category", label: t("admin.filters.sortCategory") },
  ];

  const filterFields = (
    <Box
      sx={{
        display: "grid",
        gridTemplateColumns: {
          xs: "1fr",
          sm: "repeat(2, 1fr)",
          md: "repeat(3, 1fr)",
          lg: "repeat(4, 1fr)",
        },
        gap: 1.5,
        alignItems: "start",
      }}
    >
      <TextField
        size="small"
        label={t("admin.filters.searchLabel")}
        placeholder={t("search.placeholder")}
        value={filters.search}
        onChange={(e) => set({ search: e.target.value })}
        sx={{ gridColumn: { xs: "1", md: "1 / -1" } }}
      />

      <FormControl size="small">
        <InputLabel>{t("product.category")}</InputLabel>
        <Select
          label={t("product.category")}
          value={filters.categoryId}
          onChange={(e) => {
            const v = e.target.value;
            set({
              categoryId: v === "all" ? "all" : Number(v),
            });
          }}
        >
          <MenuItem value="all">{t("admin.filters.all")}</MenuItem>
          {categories.map((c) => (
            <MenuItem key={c.id} value={c.id}>
              {c.nameHe}
            </MenuItem>
          ))}
        </Select>
      </FormControl>

      <FormControl size="small">
        <InputLabel>{t("admin.filters.activeStatus")}</InputLabel>
        <Select
          label={t("admin.filters.activeStatus")}
          value={filters.active}
          onChange={(e) => set({ active: e.target.value as AdminProductFilterState["active"] })}
        >
          <MenuItem value="all">{t("admin.filters.all")}</MenuItem>
          <MenuItem value="active">{t("admin.active")}</MenuItem>
          <MenuItem value="inactive">{t("admin.inactive")}</MenuItem>
        </Select>
      </FormControl>

      <FormControl size="small">
        <InputLabel>{t("admin.filters.stockStatus")}</InputLabel>
        <Select
          label={t("admin.filters.stockStatus")}
          value={filters.stock}
          onChange={(e) => set({ stock: e.target.value as AdminProductFilterState["stock"] })}
        >
          <MenuItem value="all">{t("admin.filters.all")}</MenuItem>
          <MenuItem value="inStock">{t("product.inStock")}</MenuItem>
          <MenuItem value="low">{t("admin.filters.stockLow")}</MenuItem>
          <MenuItem value="out">{t("product.outOfStock")}</MenuItem>
          <MenuItem value="outStore">{t("admin.filters.stockOutStore")}</MenuItem>
          <MenuItem value="outWarehouse">{t("admin.filters.stockOutWarehouse")}</MenuItem>
        </Select>
      </FormControl>

      <FormControl size="small">
        <InputLabel>{t("admin.filters.margin")}</InputLabel>
        <Select
          label={t("admin.filters.margin")}
          value={filters.margin}
          onChange={(e) => set({ margin: e.target.value as AdminProductFilterState["margin"] })}
        >
          <MenuItem value="all">{t("admin.filters.all")}</MenuItem>
          <MenuItem value="good">{t("admin.filters.marginGood")}</MenuItem>
          <MenuItem value="low">{t("admin.filters.marginLow")}</MenuItem>
          <MenuItem value="negative">{t("admin.filters.marginNegative")}</MenuItem>
        </Select>
      </FormControl>

      <FormControl size="small">
        <InputLabel>{t("product.hot")}</InputLabel>
        <Select
          label={t("product.hot")}
          value={filters.hot}
          onChange={(e) => set({ hot: e.target.value as AdminProductFilterState["hot"] })}
        >
          {triOptions.map((o) => (
            <MenuItem key={o.value} value={o.value}>
              {o.value === "yes"
                ? t("admin.filters.hotOnly")
                : o.value === "no"
                  ? t("admin.filters.hotNot")
                  : o.label}
            </MenuItem>
          ))}
        </Select>
      </FormControl>

      <FormControl size="small">
        <InputLabel>{t("admin.mainImage")}</InputLabel>
        <Select
          label={t("admin.mainImage")}
          value={filters.hasImage}
          onChange={(e) => set({ hasImage: e.target.value as AdminProductFilterState["hasImage"] })}
        >
          {triOptions.map((o) => (
            <MenuItem key={o.value} value={o.value}>
              {o.label}
            </MenuItem>
          ))}
        </Select>
      </FormControl>

      <FormControl size="small">
        <InputLabel>{t("product.barcode")}</InputLabel>
        <Select
          label={t("product.barcode")}
          value={filters.hasBarcode}
          onChange={(e) =>
            set({ hasBarcode: e.target.value as AdminProductFilterState["hasBarcode"] })
          }
        >
          {triOptions.map((o) => (
            <MenuItem key={o.value} value={o.value}>
              {o.label}
            </MenuItem>
          ))}
        </Select>
      </FormControl>

      <TextField
        size="small"
        type="number"
        label={t("admin.filters.priceMin")}
        value={filters.priceMin}
        onChange={(e) => set({ priceMin: e.target.value })}
        slotProps={{ htmlInput: { min: 0, step: "0.01" } }}
      />
      <TextField
        size="small"
        type="number"
        label={t("admin.filters.priceMax")}
        value={filters.priceMax}
        onChange={(e) => set({ priceMax: e.target.value })}
        slotProps={{ htmlInput: { min: 0, step: "0.01" } }}
      />

      <FormControl size="small">
        <InputLabel>{t("admin.locationStore")}</InputLabel>
        <Select
          label={t("admin.locationStore")}
          value={filters.hasLocationStore}
          onChange={(e) =>
            set({
              hasLocationStore: e.target.value as AdminProductFilterState["hasLocationStore"],
            })
          }
        >
          {triOptions.map((o) => (
            <MenuItem key={o.value} value={o.value}>
              {o.label}
            </MenuItem>
          ))}
        </Select>
      </FormControl>

      <FormControl size="small">
        <InputLabel>{t("admin.locationWarehouse")}</InputLabel>
        <Select
          label={t("admin.locationWarehouse")}
          value={filters.hasLocationWarehouse}
          onChange={(e) =>
            set({
              hasLocationWarehouse:
                e.target.value as AdminProductFilterState["hasLocationWarehouse"],
            })
          }
        >
          {triOptions.map((o) => (
            <MenuItem key={o.value} value={o.value}>
              {o.label}
            </MenuItem>
          ))}
        </Select>
      </FormControl>

      <FormControl size="small">
        <InputLabel>{t("admin.filters.sortBy")}</InputLabel>
        <Select
          label={t("admin.filters.sortBy")}
          value={filters.sortBy}
          onChange={(e) => set({ sortBy: e.target.value as ProductSortKey })}
        >
          {sortOptions.map((o) => (
            <MenuItem key={o.value} value={o.value}>
              {o.label}
            </MenuItem>
          ))}
        </Select>
      </FormControl>

      <FormControl size="small">
        <InputLabel>{t("admin.filters.sortDir")}</InputLabel>
        <Select
          label={t("admin.filters.sortDir")}
          value={filters.sortDir}
          onChange={(e) => set({ sortDir: e.target.value as "asc" | "desc" })}
        >
          <MenuItem value="asc">{t("admin.filters.sortAsc")}</MenuItem>
          <MenuItem value="desc">{t("admin.filters.sortDesc")}</MenuItem>
        </Select>
      </FormControl>
    </Box>
  );

  return (
    <Paper variant="outlined" sx={{ mb: 2, borderRadius: 2, overflow: "hidden" }}>
      <Box
        sx={{
          px: 2,
          py: 1.25,
          display: "flex",
          flexWrap: "wrap",
          alignItems: "center",
          gap: 1,
          justifyContent: "space-between",
          borderBottom: isMobile ? undefined : (th) => `1px solid ${th.palette.divider}`,
        }}
      >
        <Box sx={{ display: "flex", alignItems: "center", gap: 1, flexWrap: "wrap" }}>
          <FilterListIcon color="action" fontSize="small" />
          <Typography variant="subtitle2" sx={{ fontWeight: 700 }}>
            {t("admin.filters.title")}
          </Typography>
          <Chip
            size="small"
            label={t("admin.filters.showing", { shown: shownCount, total: totalCount })}
            variant="outlined"
          />
          {activeCount > 0 && (
            <Chip size="small" color="primary" label={t("admin.filters.activeCount", { count: activeCount })} />
          )}
        </Box>
        {activeCount > 0 && (
          <Button size="small" onClick={() => onChange({ ...defaults })}>
            {t("admin.filters.clear")}
          </Button>
        )}
      </Box>

      {isMobile ? (
        <Accordion defaultExpanded={false} disableGutters elevation={0}>
          <AccordionSummary expandIcon={<ExpandMoreIcon />}>
            <Typography variant="body2" color="text.secondary">
              {t("admin.filters.expand")}
            </Typography>
          </AccordionSummary>
          <AccordionDetails sx={{ pt: 0 }}>{filterFields}</AccordionDetails>
        </Accordion>
      ) : (
        <Box sx={{ p: 2 }}>{filterFields}</Box>
      )}
    </Paper>
  );
}