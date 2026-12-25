import { useCallback, useEffect, useMemo, useState } from "react";
import {
  Dialog,
  DialogTitle,
  DialogContent,
  DialogActions,
  Button,
  Box,
  Paper,
  Typography,
  Stack,
  Alert,
  AlertColor,
  Chip,
  IconButton,
  Tooltip,
  LinearProgress,
  CircularProgress,
  useMediaQuery,
  useTheme,
  alpha,
} from "@mui/material";
import QrCodeScannerIcon from "@mui/icons-material/QrCodeScanner";
import CheckCircleIcon from "@mui/icons-material/CheckCircle";
import TouchAppIcon from "@mui/icons-material/TouchApp";
import UndoIcon from "@mui/icons-material/Undo";
import ImageNotSupportedIcon from "@mui/icons-material/ImageNotSupported";
import { useTranslation } from "react-i18next";
import { isAxiosError } from "axios";
import { adminApi, PickListItemDto } from "../../services/api";
import ProductBarcodeCaptureDialog from "./ProductBarcodeCaptureDialog";
import BarcodeImage from "./BarcodeImage";

type Props = {
  open: boolean;
  orderId: number | null;
  onClose: () => void;
  onCompleted: () => void;
};

type PickedCounts = Record<number, number>;
type Feedback = { severity: AlertColor; message: string };

const storageKey = (orderId: number) => `order-picking-${orderId}`;

// UPC-A and EAN-13 encode the same product with a different number of leading zeros.
const normalizeBarcode = (code: string) => code.replace(/\D/g, "").replace(/^0+/, "");

function loadPicked(orderId: number): PickedCounts {
  try {
    return JSON.parse(localStorage.getItem(storageKey(orderId)) ?? "{}") as PickedCounts;
  } catch {
    return {};
  }
}

function playTone(ok: boolean) {
  try {
    const ctx = new AudioContext();
    const osc = ctx.createOscillator();
    osc.frequency.value = ok ? 880 : 220;
    osc.connect(ctx.destination);
    osc.start();
    osc.stop(ctx.currentTime + (ok ? 0.12 : 0.35));
    osc.onended = () => ctx.close();
  } catch {
    // audio is best-effort
  }
  navigator.vibrate?.(ok ? 80 : [120, 60, 120]);
}

export default function OrderPickingDialog({ open, orderId, onClose, onCompleted }: Props) {
  const { t } = useTranslation();
  const theme = useTheme();
  const isMobile = useMediaQuery(theme.breakpoints.down("sm"));
  const [items, setItems] = useState<PickListItemDto[]>([]);
  const [picked, setPicked] = useState<PickedCounts>({});
  const [loading, setLoading] = useState(false);
  const [loadError, setLoadError] = useState(false);
  const [scannerOpen, setScannerOpen] = useState(false);
  const [feedback, setFeedback] = useState<Feedback | null>(null);
  const [completing, setCompleting] = useState(false);
  const [completeError, setCompleteError] = useState<string | null>(null);

  useEffect(() => {
    if (!open || orderId == null) return;
    setItems([]);
    setPicked(loadPicked(orderId));
    setFeedback(null);
    setCompleteError(null);
    setLoadError(false);
    setLoading(true);
    adminApi
      .getOrderPickList(orderId)
      .then(setItems)
      .catch(() => setLoadError(true))
      .finally(() => setLoading(false));
  }, [open, orderId]);

  const updatePicked = useCallback(
    (productId: number, delta: number) => {
      if (orderId == null) return;
      setPicked((prev) => {
        const next = { ...prev, [productId]: Math.max(0, (prev[productId] ?? 0) + delta) };
        localStorage.setItem(storageKey(orderId), JSON.stringify(next));
        return next;
      });
    },
    [orderId]
  );

  const pickedOf = (item: PickListItemDto) => Math.min(picked[item.productId] ?? 0, item.quantity);

  const totalUnits = items.reduce((sum, it) => sum + it.quantity, 0);
  const pickedUnits = items.reduce((sum, it) => sum + pickedOf(it), 0);
  const allPicked = items.length > 0 && pickedUnits === totalUnits;

  useEffect(() => {
    if (!allPicked || !scannerOpen) return;
    const timer = window.setTimeout(() => setScannerOpen(false), 1200);
    return () => window.clearTimeout(timer);
  }, [allPicked, scannerOpen]);

  const itemsByBarcode = useMemo(() => {
    const map = new Map<string, PickListItemDto>();
    items.forEach((it) => {
      if (it.barcode) map.set(normalizeBarcode(it.barcode), it);
    });
    return map;
  }, [items]);

  const handleScan = (code: string) => {
    const item = itemsByBarcode.get(normalizeBarcode(code));
    if (!item) {
      playTone(false);
      setFeedback({ severity: "error", message: t("admin.picking.notInOrder", { code }) });
      return;
    }
    const remaining = item.quantity - pickedOf(item);
    if (remaining <= 0) {
      playTone(false);
      setFeedback({ severity: "warning", message: t("admin.picking.alreadyPicked", { name: item.nameHe }) });
      return;
    }
    updatePicked(item.productId, 1);
    playTone(true);
    setFeedback(
      remaining - 1 === 0
        ? { severity: "success", message: t("admin.picking.itemDone", { name: item.nameHe }) }
        : { severity: "success", message: t("admin.picking.scanned", { name: item.nameHe, remaining: remaining - 1 }) }
    );
  };

  const handleComplete = async () => {
    if (orderId == null || !allPicked) return;
    setCompleting(true);
    setCompleteError(null);
    try {
      await adminApi.completeOrderPicking(orderId);
      localStorage.removeItem(storageKey(orderId));
      onCompleted();
    } catch (e) {
      setCompleteError(
        isAxiosError(e) && typeof e.response?.data?.error === "string" ? e.response.data.error : t("common.error")
      );
    } finally {
      setCompleting(false);
    }
  };

  return (
    <>
      <Dialog open={open} onClose={onClose} fullWidth maxWidth="md" fullScreen={isMobile}>
        <DialogTitle sx={{ display: "flex", alignItems: "center", justifyContent: "space-between", gap: 2 }}>
          <span>{t("admin.picking.title", { id: orderId })}</span>
          <Button
            variant="contained"
            size="large"
            startIcon={<QrCodeScannerIcon />}
            onClick={() => setScannerOpen(true)}
            disabled={loading || items.length === 0 || allPicked}
          >
            {t("admin.picking.start")}
          </Button>
        </DialogTitle>
        <DialogContent dividers>
          {loading ? (
            <Box sx={{ display: "flex", justifyContent: "center", py: 6 }}>
              <CircularProgress />
            </Box>
          ) : loadError ? (
            <Alert severity="error">{t("common.error")}</Alert>
          ) : items.length === 0 ? (
            <Typography color="text.secondary" sx={{ textAlign: "center", py: 4 }}>
              {t("admin.picking.empty")}
            </Typography>
          ) : (
            <Stack spacing={2}>
              <Box>
                <Box sx={{ display: "flex", justifyContent: "space-between", mb: 0.5 }}>
                  <Typography variant="body2" sx={{ fontWeight: 600 }}>
                    {t("admin.picking.progress", { picked: pickedUnits, total: totalUnits })}
                  </Typography>
                  {allPicked && <Chip size="small" color="success" icon={<CheckCircleIcon />} label={t("admin.picking.allDone")} />}
                </Box>
                <LinearProgress
                  variant="determinate"
                  value={totalUnits ? (pickedUnits / totalUnits) * 100 : 0}
                  color={allPicked ? "success" : "primary"}
                  sx={{ height: 8, borderRadius: 4 }}
                />
              </Box>

              {feedback && !scannerOpen && (
                <Alert severity={feedback.severity} onClose={() => setFeedback(null)}>
                  {feedback.message}
                </Alert>
              )}

              {items.map((item) => {
                const done = pickedOf(item);
                const remaining = item.quantity - done;
                const complete = remaining === 0;
                return (
                  <Paper
                    key={item.productId}
                    variant="outlined"
                    sx={{
                      p: 1.5,
                      borderRadius: 2,
                      display: "flex",
                      gap: 2,
                      alignItems: "center",
                      flexWrap: { xs: "wrap", sm: "nowrap" },
                      borderColor: complete ? "success.main" : "divider",
                      bgcolor: complete ? alpha(theme.palette.success.main, 0.08) : "background.paper",
                      opacity: complete ? 0.75 : 1,
                    }}
                  >
                    <Box
                      sx={{
                        width: 72,
                        height: 72,
                        flexShrink: 0,
                        borderRadius: 1.5,
                        overflow: "hidden",
                        bgcolor: "grey.100",
                        display: "flex",
                        alignItems: "center",
                        justifyContent: "center",
                      }}
                    >
                      {item.imageUrl ? (
                        <img
                          src={item.imageUrl}
                          alt={item.nameHe}
                          style={{ width: "100%", height: "100%", objectFit: "cover" }}
                        />
                      ) : (
                        <ImageNotSupportedIcon sx={{ color: "text.disabled" }} />
                      )}
                    </Box>

                    <Box sx={{ flexGrow: 1, minWidth: 0 }}>
                      <Typography sx={{ fontWeight: 700 }}>{item.nameHe}</Typography>
                      {(item.locationStore || item.locationWarehouse) && (
                        <Typography variant="caption" color="text.secondary" component="div">
                          {[
                            item.locationStore && `${t("admin.picking.locationStore")}: ${item.locationStore}`,
                            item.locationWarehouse && `${t("admin.picking.locationWarehouse")}: ${item.locationWarehouse}`,
                          ]
                            .filter(Boolean)
                            .join(" · ")}
                        </Typography>
                      )}
                      {item.barcode ? (
                        <Box sx={{ mt: 1, maxWidth: 220 }}>
                          <BarcodeImage value={item.barcode} height={36} />
                          <Typography variant="caption" sx={{ fontFamily: "monospace", letterSpacing: 1 }} dir="ltr">
                            {item.barcode}
                          </Typography>
                        </Box>
                      ) : (
                        <Chip size="small" variant="outlined" label={t("admin.picking.noBarcode")} sx={{ mt: 1 }} />
                      )}
                    </Box>

                    <Box
                      sx={{
                        display: "flex",
                        flexDirection: "column",
                        alignItems: "center",
                        gap: 1,
                        minWidth: 130,
                      }}
                    >
                      {complete ? (
                        <Chip color="success" icon={<CheckCircleIcon />} label={t("admin.picking.done")} />
                      ) : (
                        <Box sx={{ textAlign: "center" }}>
                          <Typography variant="h5" sx={{ fontWeight: 800, lineHeight: 1 }}>
                            {remaining}
                          </Typography>
                          <Typography variant="caption" color="text.secondary">
                            {t("admin.picking.remainingOf", { count: item.quantity })}
                          </Typography>
                        </Box>
                      )}
                      <Box sx={{ display: "flex", gap: 0.5 }}>
                        {!item.barcode && (
                          <Button
                            size="small"
                            variant="outlined"
                            startIcon={<TouchAppIcon />}
                            disabled={complete}
                            onClick={() => updatePicked(item.productId, 1)}
                          >
                            {t("admin.picking.manualPick")}
                          </Button>
                        )}
                        <Tooltip title={t("admin.picking.undo")}>
                          <span>
                            <IconButton size="small" disabled={done === 0} onClick={() => updatePicked(item.productId, -1)}>
                              <UndoIcon fontSize="small" />
                            </IconButton>
                          </span>
                        </Tooltip>
                      </Box>
                    </Box>
                  </Paper>
                );
              })}

              {completeError && <Alert severity="error">{completeError}</Alert>}
            </Stack>
          )}
        </DialogContent>
        <DialogActions sx={{ px: 3, pb: 2, gap: 1 }}>
          {!allPicked && items.length > 0 && (
            <Typography variant="caption" color="text.secondary" sx={{ marginInlineEnd: "auto" }}>
              {t("admin.picking.completeHint")}
            </Typography>
          )}
          <Button onClick={onClose} disabled={completing}>
            {t("common.close")}
          </Button>
          <Button
            variant="contained"
            color="success"
            startIcon={<CheckCircleIcon />}
            onClick={handleComplete}
            disabled={!allPicked || completing}
          >
            {completing ? t("checkout.processing") : t("admin.picking.complete")}
          </Button>
        </DialogActions>
      </Dialog>

      <ProductBarcodeCaptureDialog
        open={scannerOpen}
        continuous
        title={t("admin.picking.scannerTitle", { id: orderId })}
        hint={t("admin.picking.scannerHint", { picked: pickedUnits, total: totalUnits })}
        feedback={feedback}
        onBarcode={handleScan}
        onClose={() => setScannerOpen(false)}
      />
    </>
  );
}
