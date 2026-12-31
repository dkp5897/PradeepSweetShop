import { useMemo, useRef, useState } from "react";
import {
  Alert,
  Box,
  Button,
  Chip,
  Dialog,
  DialogActions,
  DialogContent,
  DialogTitle,
  Grid,
  IconButton,
  InputAdornment,
  MenuItem,
  Paper,
  Select,
  Stack,
  Table,
  TableBody,
  TableCell,
  TableContainer,
  TableHead,
  TableRow,
  TextField,
  Tooltip,
  Typography,
  useTheme,
} from "@mui/material";
import { DataGrid } from "@mui/x-data-grid";
import {
  Clear,
  Close,
  ContentCopy,
  CurrencyRupee,
  FilterAltOff,
  PersonSearch,
  Phone,
  ReceiptLong,
  ShoppingCart,
  Visibility,
} from "@mui/icons-material";
import { api } from "../../api";
import { privateTrackingCode } from "../../checkout";

const STATUS_COLORS = {
  Pending: { bg: "#fef3c7", color: "#92400e", dot: "#f59e0b" },
  Confirmed: { bg: "#dbeafe", color: "#1e40af", dot: "#3b82f6" },
  Preparing: { bg: "#ede9fe", color: "#5b21b6", dot: "#8b5cf6" },
  OutForDelivery: { bg: "#fce7f3", color: "#9d174d", dot: "#ec4899" },
  Delivered: { bg: "#dcfce7", color: "#166534", dot: "#22c55e" },
  Cancelled: { bg: "#fee2e2", color: "#991b1b", dot: "#ef4444" },
};

const STATUS_OPTIONS = ["Pending", "Confirmed", "Preparing", "OutForDelivery", "Delivered", "Cancelled"];

const NEXT_STATUS = {
  Pending: ["Confirmed", "Cancelled"],
  Confirmed: ["Preparing", "Cancelled"],
  Preparing: ["OutForDelivery", "Cancelled"],
  OutForDelivery: ["Delivered", "Cancelled"],
  Delivered: [],
  Cancelled: [],
};

const FIELD_TO_SORT = {
  orderNumber: "ref",
  customerName: "customer",
  orderDate: "date",
  totalAmount: "amount",
  orderStatus: "status",
};

const SORT_TO_FIELD = {
  ref: "orderNumber",
  customer: "customerName",
  date: "orderDate",
  amount: "totalAmount",
  status: "orderStatus",
};

const formatStatusLabel = (status) => (status === "OutForDelivery" ? "Out For Delivery" : status);
const optionsFor = (status) => [status, ...(NEXT_STATUS[status] || [])];

const EMPTY_FILTERS = {
  status: "",
  customerName: "",
  orderNumber: "",
  dateFrom: "",
  dateTo: "",
  minAmount: "",
  maxAmount: "",
};

function toDateInputValue(date) {
  const year = date.getFullYear();
  const month = String(date.getMonth() + 1).padStart(2, "0");
  const day = String(date.getDate()).padStart(2, "0");
  return `${year}-${month}-${day}`;
}

function formatDateParts(value) {
  const date = new Date(value);
  return {
    day: date.toLocaleDateString("en-IN", { day: "2-digit", month: "short", year: "numeric" }),
    time: date.toLocaleTimeString("en-IN", { hour: "2-digit", minute: "2-digit" }),
  };
}

function formatCurrency(amount) {
  return `₹${Number(amount || 0).toLocaleString("en-IN", { minimumFractionDigits: 0, maximumFractionDigits: 2 })}`;
}

function StatusChip({ status }) {
  const s = STATUS_COLORS[status] || { bg: "#f1f5f9", color: "#475569", dot: "#94a3b8" };
  return (
    <Chip
      size="small"
      label={
        <Stack direction="row" spacing={0.75} sx={{ alignItems: "center" }}>
          <Box sx={{ width: 6, height: 6, borderRadius: "50%", bgcolor: s.dot }} />
          <span>{formatStatusLabel(status)}</span>
        </Stack>
      }
      sx={{ bgcolor: s.bg, color: s.color, fontWeight: 700, fontSize: 11, height: 26, border: "none" }}
    />
  );
}

function EmptyOrdersOverlay({ hasActiveFilters, onReset }) {
  return (
    <Stack spacing={1} sx={{ alignItems: "center", justifyContent: "center", height: "100%", py: 6, px: 2 }}>
      <ShoppingCart sx={{ fontSize: 42, color: "text.secondary", opacity: 0.2 }} />
      <Typography variant="subtitle2" sx={{ fontWeight: 700, color: "text.primary" }}>
        No matching orders found
      </Typography>
      <Typography variant="caption" sx={{ color: "text.secondary", textAlign: "center" }}>
        {hasActiveFilters
          ? "Try adjusting your search, date, amount, or status filters."
          : "New customer orders will appear here automatically."}
      </Typography>
      {hasActiveFilters && (
        <Button size="small" variant="outlined" onClick={onReset} sx={{ mt: 1 }}>
          Reset Filters
        </Button>
      )}
    </Stack>
  );
}

export default function AdminOrdersTab({
  adminOrders,
  fetchAdminData,
  orderFilter,
  setOrderFilter,
  orderPage,
  setOrderPage,
  orderTotal,
  ordersLoading = false,
  onNotice,
}) {
  const theme = useTheme();
  const isDark = theme.palette.mode === "dark";

  const [selectedOrder, setSelectedOrder] = useState(null);
  const [updatingId, setUpdatingId] = useState(null);
  const [actionError, setActionError] = useState("");
  const [draft, setDraft] = useState(null);
  const debounceTimer = useRef(null);

  const activeFilters = {
    status: orderFilter?.status || "",
    customerName: orderFilter?.customerName || "",
    orderNumber: orderFilter?.orderNumber || "",
    dateFrom: orderFilter?.dateFrom || "",
    dateTo: orderFilter?.dateTo || "",
    minAmount: orderFilter?.minAmount ?? "",
    maxAmount: orderFilter?.maxAmount ?? "",
    sortBy: orderFilter?.sortBy || "date",
    sortDir: orderFilter?.sortDir || "desc",
    pageSize: orderFilter?.pageSize || 5,
  };

  const formValues = draft ?? activeFilters;

  const commitFilters = (nextValues, immediate = true) => {
    if (debounceTimer.current) clearTimeout(debounceTimer.current);
    if (immediate) {
      setDraft(null);
      setOrderFilter((prev) => ({ ...prev, ...nextValues }));
      return;
    }
    setDraft(nextValues);
    debounceTimer.current = setTimeout(() => {
      setDraft(null);
      setOrderFilter((prev) => ({ ...prev, ...nextValues }));
    }, 350);
  };

  const handleFieldChange = (field, value, immediate = false) => {
    const next = { ...formValues, [field]: value };
    commitFilters(next, immediate);
  };

  const handleResetFilters = () => {
    commitFilters({ ...EMPTY_FILTERS }, true);
  };

  const applyDatePreset = (preset) => {
    const today = new Date();
    const to = toDateInputValue(today);
    let from = to;
    if (preset === "7d") {
      const d = new Date(today);
      d.setDate(d.getDate() - 6);
      from = toDateInputValue(d);
    } else if (preset === "month") {
      from = toDateInputValue(new Date(today.getFullYear(), today.getMonth(), 1));
    }
    commitFilters({ ...formValues, dateFrom: from, dateTo: to }, true);
  };

  const handleStatusChange = async (orderId, newStatus) => {
    if (updatingId === orderId) return;
    setUpdatingId(orderId);
    setActionError("");
    try {
      const response = await api.updateOrderStatus(orderId, newStatus);
      await fetchAdminData();
      if (selectedOrder && selectedOrder.id === orderId) {
        setSelectedOrder((prev) => ({ ...prev, orderStatus: response.status, paymentStatus: response.paymentStatus }));
      }
      onNotice?.(`Order status updated to ${formatStatusLabel(response.status)}.`);
    } catch (err) {
      setActionError(err.message || "Failed to update order status.");
    } finally {
      setUpdatingId(null);
    }
  };

  const copyText = async (text, label) => {
    try {
      await navigator.clipboard.writeText(text);
      onNotice?.(`${label} copied to clipboard.`);
    } catch {
      onNotice?.(`Could not copy ${label.toLowerCase()}.`);
    }
  };

  const sortModel = useMemo(() => {
    const field = SORT_TO_FIELD[activeFilters.sortBy] || "orderDate";
    return [{ field, sort: activeFilters.sortDir === "asc" ? "asc" : "desc" }];
  }, [activeFilters.sortBy, activeFilters.sortDir]);

  const paginationModel = useMemo(
    () => ({ page: Math.max(0, orderPage - 1), pageSize: activeFilters.pageSize }),
    [orderPage, activeFilters.pageSize]
  );

  const columns = useMemo(
    () => [
      {
        field: "orderNumber",
        headerName: "Order Ref",
        minWidth: 205,
        flex: 1.15,
        renderCell: ({ row }) => (
          <Stack direction="row" spacing={0.5} sx={{ alignItems: "center", height: "100%", minWidth: 0 }}>
            <Typography
              onClick={() => setSelectedOrder(row)}
              sx={{
                fontFamily: "monospace",
                fontWeight: 800,
                fontSize: 12.5,
                color: "primary.main",
                cursor: "pointer",
                overflow: "hidden",
                textOverflow: "ellipsis",
                "&:hover": { textDecoration: "underline" },
              }}
            >
              {row.orderNumber}
            </Typography>
            <Tooltip title="Copy Order Ref">
              <IconButton
                size="small"
                aria-label={`Copy ${row.orderNumber}`}
                onClick={(e) => {
                  e.stopPropagation();
                  copyText(row.orderNumber, "Order reference");
                }}
                sx={{ color: "text.secondary" }}
              >
                <ContentCopy sx={{ fontSize: 13 }} />
              </IconButton>
            </Tooltip>
          </Stack>
        ),
      },
      {
        field: "customerName",
        headerName: "Customer",
        minWidth: 185,
        flex: 1.1,
        valueGetter: (_, row) => `${row.customerName} (${row.customerPhone})`,
        renderCell: ({ row }) => (
          <Stack sx={{ justifyContent: "center", height: "100%", minWidth: 0 }}>
            <Typography sx={{ fontWeight: 700, fontSize: 13.5, color: "text.primary", lineHeight: 1.25 }} noWrap>
              {row.customerName}
            </Typography>
            <Stack direction="row" spacing={0.5} sx={{ alignItems: "center" }}>
              <Phone sx={{ fontSize: 11.5, color: "text.secondary" }} />
              <Typography
                component="a"
                href={`tel:${row.customerPhone}`}
                onClick={(e) => e.stopPropagation()}
                variant="caption"
                sx={{ color: "text.secondary", textDecoration: "none", "&:hover": { color: "primary.main" } }}
              >
                {row.customerPhone}
              </Typography>
            </Stack>
          </Stack>
        ),
      },
      {
        field: "items",
        headerName: "Items",
        minWidth: 215,
        flex: 1.25,
        sortable: false,
        valueGetter: (_, row) =>
          (row.orderItems || [])
            .map((i) => `${i.productName || "Sweet"}${i.unitName ? ` (${i.unitName})` : ""} x${i.quantity}`)
            .join(", "),
        renderCell: ({ row }) => {
          const items = row.orderItems || [];
          if (!items.length) return <Typography variant="caption" color="text.secondary">No items</Typography>;
          const first = items[0];
          const extra = items.length - 1;
          return (
            <Stack sx={{ justifyContent: "center", height: "100%", minWidth: 0 }}>
              <Stack direction="row" spacing={0.75} sx={{ alignItems: "center", minWidth: 0 }}>
                <Typography variant="body2" sx={{ fontSize: 12.5, fontWeight: 600, color: "text.primary" }} noWrap>
                  {first.productName || "Sweet"}
                  {first.unitName ? ` (${first.unitName})` : ""} × {first.quantity}
                </Typography>
                {extra > 0 && (
                  <Chip
                    size="small"
                    label={`+${extra}`}
                    sx={{ height: 19, fontSize: 10.5, fontWeight: 700, bgcolor: "action.selected", flexShrink: 0 }}
                  />
                )}
              </Stack>
              {row.orderNotes && (
                <Typography variant="caption" sx={{ color: "warning.main", fontStyle: "italic" }} noWrap>
                  Note: {row.orderNotes}
                </Typography>
              )}
            </Stack>
          );
        },
      },
      {
        field: "orderDate",
        headerName: "Date & Time",
        minWidth: 140,
        flex: 0.85,
        valueGetter: (value) => new Date(value).toLocaleString("en-IN"),
        renderCell: ({ row }) => {
          const { day, time } = formatDateParts(row.orderDate);
          return (
            <Stack sx={{ justifyContent: "center", height: "100%" }}>
              <Typography sx={{ fontSize: 12.5, fontWeight: 600, color: "text.primary", lineHeight: 1.25 }}>
                {day}
              </Typography>
              <Typography variant="caption" sx={{ color: "text.secondary", fontSize: 11 }}>
                {time}
              </Typography>
            </Stack>
          );
        },
      },
      {
        field: "totalAmount",
        headerName: "Amount",
        minWidth: 130,
        flex: 0.75,
        align: "right",
        headerAlign: "right",
        renderCell: ({ row }) => {
          const payColor =
            row.paymentStatus === "Completed"
              ? "success.main"
              : row.paymentStatus === "Cancelled"
                ? "error.main"
                : "text.secondary";
          const shortMethod = row.paymentMethod === "CashOnDelivery" ? "COD" : row.paymentMethod;
          return (
            <Stack sx={{ justifyContent: "center", alignItems: "flex-end", height: "100%" }}>
              <Typography sx={{ fontWeight: 800, fontSize: 14, color: "text.primary", lineHeight: 1.2 }}>
                {formatCurrency(row.totalAmount)}
              </Typography>
              <Typography variant="caption" sx={{ color: payColor, fontWeight: 600, fontSize: 11 }}>
                {shortMethod} · {row.paymentStatus}
              </Typography>
            </Stack>
          );
        },
      },
      {
        field: "orderStatus",
        headerName: "Status",
        minWidth: 145,
        flex: 0.85,
        valueFormatter: (value) => formatStatusLabel(value),
        renderCell: ({ row }) => (
          <Box sx={{ display: "flex", alignItems: "center", height: "100%" }}>
            <StatusChip status={row.orderStatus} />
          </Box>
        ),
      },
      {
        field: "actions",
        headerName: "Actions",
        minWidth: 195,
        flex: 1,
        sortable: false,
        disableExport: true,
        align: "right",
        headerAlign: "right",
        renderCell: ({ row }) => {
          const terminal = NEXT_STATUS[row.orderStatus]?.length === 0;
          return (
            <Stack
              direction="row"
              spacing={0.75}
              sx={{ alignItems: "center", justifyContent: "flex-end", height: "100%", width: "100%" }}
              onClick={(e) => e.stopPropagation()}
            >
              <Select
                size="small"
                disabled={terminal || updatingId === row.id}
                value={row.orderStatus}
                onChange={(e) => handleStatusChange(row.id, e.target.value)}
                sx={{ fontSize: 12, fontWeight: 600, borderRadius: 1.5, minWidth: 132, height: 32 }}
              >
                {optionsFor(row.orderStatus).map((s) => (
                  <MenuItem key={s} value={s} sx={{ fontSize: 12 }}>
                    {formatStatusLabel(s)}
                  </MenuItem>
                ))}
              </Select>
              <Tooltip title="View order details & tracking code">
                <IconButton
                  size="small"
                  color="primary"
                  aria-label={`Inspect order ${row.orderNumber}`}
                  onClick={() => setSelectedOrder(row)}
                >
                  <Visibility fontSize="small" />
                </IconButton>
              </Tooltip>
            </Stack>
          );
        },
      },
    ],
    // eslint-disable-next-line react-hooks/exhaustive-deps
    [updatingId]
  );

  const activeFilterCount = [
    activeFilters.orderNumber,
    activeFilters.customerName,
    activeFilters.status,
    activeFilters.dateFrom,
    activeFilters.dateTo,
    activeFilters.minAmount !== "" ? activeFilters.minAmount : "",
    activeFilters.maxAmount !== "" ? activeFilters.maxAmount : "",
  ].filter(Boolean).length;

  const hasActiveFilters = activeFilterCount > 0;
  const surfaceBg = isDark ? "#13151e" : "#fff";
  const subtleBg = isDark ? "rgba(255,255,255,0.03)" : "#f8fafc";
  const gridBorderColor = isDark ? "rgba(255,255,255,0.1)" : "#e2e8f0";

  return (
    <Stack spacing={1.25}>
      {actionError && (
        <Alert severity="error" onClose={() => setActionError("")} sx={{ py: 0.25, borderRadius: 2 }}>
          {actionError}
        </Alert>
      )}

      {/* Compact Top Strip: Status Pills + Quick Dates + Match Count + Reset */}
      <Stack
        direction="row"
        spacing={1}
        sx={{ alignItems: "center", flexWrap: "wrap", rowGap: 0.75, justifyContent: "space-between" }}
      >
        <Stack direction="row" spacing={0.5} sx={{ flexWrap: "wrap", rowGap: 0.5, alignItems: "center" }}>
          <Chip
            clickable
            size="small"
            label="All"
            variant={activeFilters.status === "" ? "filled" : "outlined"}
            color={activeFilters.status === "" ? "primary" : "default"}
            onClick={() => handleFieldChange("status", "", true)}
            sx={{ fontWeight: 700, fontSize: 11.5, height: 26 }}
          />
          {STATUS_OPTIONS.map((status) => {
            const selected = activeFilters.status === status;
            const s = STATUS_COLORS[status];
            return (
              <Chip
                key={status}
                clickable
                size="small"
                onClick={() => handleFieldChange("status", selected ? "" : status, true)}
                label={
                  <Stack direction="row" spacing={0.5} sx={{ alignItems: "center" }}>
                    <Box sx={{ width: 6, height: 6, borderRadius: "50%", bgcolor: s.dot }} />
                    <span>{formatStatusLabel(status)}</span>
                  </Stack>
                }
                variant={selected ? "filled" : "outlined"}
                sx={{
                  fontWeight: 700,
                  fontSize: 11.5,
                  height: 26,
                  bgcolor: selected ? s.bg : "transparent",
                  color: selected ? s.color : "text.secondary",
                  borderColor: selected ? s.dot : theme.palette.divider,
                  "&:hover": { bgcolor: selected ? s.bg : "action.hover" },
                }}
              />
            );
          })}
        </Stack>

        <Stack direction="row" spacing={0.75} sx={{ alignItems: "center", flexWrap: "wrap" }}>
          <Button size="small" variant="text" onClick={() => applyDatePreset("today")} sx={{ minWidth: 0, px: 0.75, py: 0.25, fontSize: 11.5, fontWeight: 700 }}>
            Today
          </Button>
          <Button size="small" variant="text" onClick={() => applyDatePreset("7d")} sx={{ minWidth: 0, px: 0.75, py: 0.25, fontSize: 11.5, fontWeight: 700 }}>
            7d
          </Button>
          <Button size="small" variant="text" onClick={() => applyDatePreset("month")} sx={{ minWidth: 0, px: 0.75, py: 0.25, fontSize: 11.5, fontWeight: 700 }}>
            Month
          </Button>
          <Chip
            size="small"
            label={`${orderTotal} ${orderTotal === 1 ? "order" : "orders"}`}
            sx={{ fontWeight: 700, fontSize: 11, height: 24, bgcolor: subtleBg }}
          />
          {hasActiveFilters && (
            <Button
              size="small"
              variant="outlined"
              color="inherit"
              startIcon={<FilterAltOff sx={{ fontSize: 14 }} />}
              onClick={handleResetFilters}
              sx={{ borderRadius: 1.5, px: 1, py: 0.25, fontWeight: 700, fontSize: 11.5, borderColor: gridBorderColor }}
            >
              Clear ({activeFilterCount})
            </Button>
          )}
        </Stack>
      </Stack>

      {/* Compact Single-Row Multi-Criteria Filter Bar */}
      <Paper
        elevation={0}
        component="form"
        onSubmit={(event) => {
          event.preventDefault();
          commitFilters(formValues, true);
        }}
        sx={{
          p: 1.25,
          borderRadius: 2.5,
          border: `1px solid ${gridBorderColor}`,
          bgcolor: surfaceBg,
        }}
      >
        <Grid container spacing={1} sx={{ alignItems: "center" }}>
          <Grid size={{ xs: 12, sm: 6, md: 2.5 }}>
            <TextField
              fullWidth
              size="small"
              label="Order Ref ID"
              placeholder="PSH-..."
              value={formValues.orderNumber}
              onChange={(e) => handleFieldChange("orderNumber", e.target.value)}
              slotProps={{
                input: {
                  sx: { fontSize: 13 },
                  startAdornment: (
                    <InputAdornment position="start">
                      <ReceiptLong sx={{ fontSize: 16, color: "text.secondary" }} />
                    </InputAdornment>
                  ),
                  endAdornment: formValues.orderNumber ? (
                    <InputAdornment position="end">
                      <IconButton
                        aria-label="Clear order reference filter"
                        size="small"
                        onClick={() => handleFieldChange("orderNumber", "", true)}
                      >
                        <Clear sx={{ fontSize: 15 }} />
                      </IconButton>
                    </InputAdornment>
                  ) : null,
                },
              }}
            />
          </Grid>

          <Grid size={{ xs: 12, sm: 6, md: 2.5 }}>
            <TextField
              fullWidth
              size="small"
              label="Customer / Phone"
              placeholder="Name or mobile"
              value={formValues.customerName}
              onChange={(e) => handleFieldChange("customerName", e.target.value)}
              slotProps={{
                input: {
                  sx: { fontSize: 13 },
                  startAdornment: (
                    <InputAdornment position="start">
                      <PersonSearch sx={{ fontSize: 16, color: "text.secondary" }} />
                    </InputAdornment>
                  ),
                  endAdornment: formValues.customerName ? (
                    <InputAdornment position="end">
                      <IconButton
                        aria-label="Clear customer filter"
                        size="small"
                        onClick={() => handleFieldChange("customerName", "", true)}
                      >
                        <Clear sx={{ fontSize: 15 }} />
                      </IconButton>
                    </InputAdornment>
                  ) : null,
                },
              }}
            />
          </Grid>

          <Grid size={{ xs: 6, sm: 3, md: 2 }}>
            <TextField
              fullWidth
              size="small"
              type="date"
              label="From Date"
              value={formValues.dateFrom}
              onChange={(e) => handleFieldChange("dateFrom", e.target.value, true)}
              slotProps={{ inputLabel: { shrink: true }, input: { sx: { fontSize: 12.5 } } }}
            />
          </Grid>

          <Grid size={{ xs: 6, sm: 3, md: 2 }}>
            <TextField
              fullWidth
              size="small"
              type="date"
              label="To Date"
              value={formValues.dateTo}
              onChange={(e) => handleFieldChange("dateTo", e.target.value, true)}
              slotProps={{ inputLabel: { shrink: true }, input: { sx: { fontSize: 12.5 } } }}
            />
          </Grid>

          <Grid size={{ xs: 6, sm: 3, md: 1.5 }}>
            <TextField
              fullWidth
              size="small"
              type="number"
              label="Min ₹"
              placeholder="0"
              value={formValues.minAmount}
              onChange={(e) => handleFieldChange("minAmount", e.target.value)}
              slotProps={{
                htmlInput: { min: 0, step: "any" },
                input: {
                  sx: { fontSize: 13 },
                  startAdornment: (
                    <InputAdornment position="start">
                      <CurrencyRupee sx={{ fontSize: 14, color: "text.secondary" }} />
                    </InputAdornment>
                  ),
                },
              }}
            />
          </Grid>

          <Grid size={{ xs: 6, sm: 3, md: 1.5 }}>
            <TextField
              fullWidth
              size="small"
              type="number"
              label="Max ₹"
              placeholder="Any"
              value={formValues.maxAmount}
              onChange={(e) => handleFieldChange("maxAmount", e.target.value)}
              slotProps={{
                htmlInput: { min: 0, step: "any" },
                input: {
                  sx: { fontSize: 13 },
                  startAdornment: (
                    <InputAdornment position="start">
                      <CurrencyRupee sx={{ fontSize: 14, color: "text.secondary" }} />
                    </InputAdornment>
                  ),
                },
              }}
            />
          </Grid>
        </Grid>
      </Paper>

      {/* MUI X DataGrid (Viewport-fitted single-screen laptop layout + scrollable grid on mobile) */}
      <Paper
        elevation={0}
        sx={{
          width: "100%",
          borderRadius: 2.5,
          border: `1px solid ${gridBorderColor}`,
          bgcolor: surfaceBg,
          overflow: "hidden",
        }}
      >
        <DataGrid
          rows={adminOrders}
          columns={columns}
          rowCount={orderTotal}
          loading={ordersLoading}
          paginationMode="server"
          sortingMode="server"
          paginationModel={paginationModel}
          onPaginationModelChange={(model) => {
            if (model.pageSize !== activeFilters.pageSize) {
              commitFilters({ ...formValues, pageSize: model.pageSize }, true);
            } else {
              setOrderPage(model.page + 1);
            }
          }}
          pageSizeOptions={[5, 10, 20, 50]}
          sortModel={sortModel}
          onSortModelChange={(model) => {
            const first = model[0];
            if (!first) {
              commitFilters({ ...formValues, sortBy: "date", sortDir: "desc" }, true);
              return;
            }
            const mapped = FIELD_TO_SORT[first.field] || "date";
            commitFilters({ ...formValues, sortBy: mapped, sortDir: first.sort || "desc" }, true);
          }}
          onRowDoubleClick={({ row }) => setSelectedOrder(row)}
          disableRowSelectionOnClick
          disableColumnFilter
          showCellVerticalBorder
          showColumnVerticalBorder
          showToolbar
          rowHeight={52}
          columnHeaderHeight={40}
          slots={{
            noRowsOverlay: EmptyOrdersOverlay,
          }}
          slotProps={{
            noRowsOverlay: {
              hasActiveFilters,
              onReset: handleResetFilters,
            },
            toolbar: {
              showQuickFilter: false,
              csvOptions: { fileName: "pradeep-sweets-orders" },
            },
            loadingOverlay: {
              variant: "linear-progress",
              noRowsVariant: "skeleton",
            },
          }}
          sx={{
            border: "none",
            height: { xs: 430, md: "calc(100vh - 205px)" },
            minHeight: 388,
            maxHeight: 620,
            "--DataGrid-rowBorderColor": gridBorderColor,
            "& .MuiDataGrid-toolbar": {
              px: 1.5,
              py: 0.5,
              minHeight: 40,
              borderBottom: `1px solid ${gridBorderColor}`,
              bgcolor: subtleBg,
            },
            "& .MuiDataGrid-columnHeaders": {
              borderBottom: `2px solid ${gridBorderColor}`,
            },
            "& .MuiDataGrid-columnHeader": {
              bgcolor: isDark ? "#1c2030" : "#f1f5f9",
              color: "text.secondary",
            },
            "& .MuiDataGrid-columnHeaderTitle": {
              fontWeight: 800,
              fontSize: 11.5,
              textTransform: "uppercase",
              letterSpacing: 0.5,
            },
            "& .MuiDataGrid-row:nth-of-type(even)": {
              bgcolor: isDark ? "rgba(255,255,255,0.015)" : "#fcfcfd",
            },
            "& .MuiDataGrid-row:hover": {
              bgcolor: isDark ? "rgba(180,83,9,0.1)" : "rgba(180,83,9,0.05)",
            },
            "& .MuiDataGrid-cell": {
              borderColor: gridBorderColor,
              py: 0.5,
            },
            "& .MuiDataGrid-cell:focus, & .MuiDataGrid-columnHeader:focus": {
              outline: "none",
            },
            "& .MuiDataGrid-footerContainer": {
              minHeight: 48,
              borderTop: `1px solid ${gridBorderColor}`,
              bgcolor: subtleBg,
              overflow: "hidden",
            },
            "& .MuiTablePagination-root": {
              overflow: "hidden",
            },
            "& .MuiTablePagination-toolbar": {
              minHeight: 48,
              py: 0,
              px: { xs: 1, sm: 2 },
            },
            "& .MuiTablePagination-selectLabel, & .MuiTablePagination-displayedRows": {
              m: 0,
              whiteSpace: "nowrap",
            },
            "& .MuiTablePagination-spacer": {
              display: { xs: "none", sm: "block" },
            },
          }}
        />
      </Paper>

      {/* Order Detail Dialog */}
      {selectedOrder && (
        <Dialog open={!!selectedOrder} onClose={() => setSelectedOrder(null)} maxWidth="sm" fullWidth>
          <DialogTitle sx={{ display: "flex", justifyContent: "space-between", alignItems: "center", pb: 1 }}>
            <Box>
              <Stack direction="row" spacing={1} sx={{ alignItems: "center", mb: 0.5 }}>
                <Typography variant="h6" sx={{ fontWeight: 800, fontFamily: "monospace", fontSize: 17 }}>
                  {selectedOrder.orderNumber}
                </Typography>
                <Tooltip title="Copy Order Ref">
                  <IconButton size="small" onClick={() => copyText(selectedOrder.orderNumber, "Order reference")}>
                    <ContentCopy sx={{ fontSize: 15 }} />
                  </IconButton>
                </Tooltip>
              </Stack>
              <StatusChip status={selectedOrder.orderStatus} />
            </Box>
            <IconButton onClick={() => setSelectedOrder(null)} size="small" aria-label="Close order dialog">
              <Close />
            </IconButton>
          </DialogTitle>
          <DialogContent dividers>
            <TextField
              fullWidth
              label="Customer private tracking code"
              value={privateTrackingCode(selectedOrder)}
              slotProps={{
                input: {
                  readOnly: true,
                  endAdornment: (
                    <InputAdornment position="end">
                      <Tooltip title="Copy tracking code">
                        <IconButton
                          size="small"
                          aria-label="Copy private tracking code"
                          onClick={() => copyText(privateTrackingCode(selectedOrder), "Tracking code")}
                        >
                          <ContentCopy sx={{ fontSize: 16 }} />
                        </IconButton>
                      </Tooltip>
                    </InputAdornment>
                  ),
                },
              }}
              helperText="Share only with the customer after verifying their order details."
              size="small"
              sx={{ mt: 1, mb: 2.5 }}
            />
            <Stack spacing={2.5}>
              <Paper
                elevation={0}
                sx={{
                  p: 2.5,
                  borderRadius: 2,
                  bgcolor: subtleBg,
                  border: `1px solid ${gridBorderColor}`,
                }}
              >
                <Typography sx={{ fontWeight: 700, fontSize: 11, color: "primary.main", mb: 1.5, textTransform: "uppercase", letterSpacing: 1 }}>
                  Customer Details
                </Typography>
                <Grid container spacing={1} sx={{ fontSize: 13 }}>
                  <Grid size={{ xs: 3 }}><strong>Name:</strong></Grid>
                  <Grid size={{ xs: 9 }}>{selectedOrder.customerName}</Grid>
                  <Grid size={{ xs: 3 }}><strong>Phone:</strong></Grid>
                  <Grid size={{ xs: 9 }}>{selectedOrder.customerPhone}</Grid>
                  <Grid size={{ xs: 3 }}><strong>Email:</strong></Grid>
                  <Grid size={{ xs: 9 }}>{selectedOrder.customerEmail || "--"}</Grid>
                  <Grid size={{ xs: 3 }}><strong>Address:</strong></Grid>
                  <Grid size={{ xs: 9 }}>{selectedOrder.deliveryAddress}</Grid>
                  {selectedOrder.orderNotes && (
                    <>
                      <Grid size={{ xs: 3 }}><strong>Notes:</strong></Grid>
                      <Grid size={{ xs: 9 }}><em>"{selectedOrder.orderNotes}"</em></Grid>
                    </>
                  )}
                </Grid>
              </Paper>

              <Stack direction="row" spacing={2} sx={{ alignItems: "center" }}>
                <Typography sx={{ fontWeight: 700, fontSize: 13 }}>Update Status:</Typography>
                <Select
                  size="small"
                  disabled={NEXT_STATUS[selectedOrder.orderStatus]?.length === 0 || updatingId === selectedOrder.id}
                  value={selectedOrder.orderStatus}
                  onChange={(e) => handleStatusChange(selectedOrder.id, e.target.value)}
                  sx={{ minWidth: 170, fontSize: 13, borderRadius: 2 }}
                >
                  {optionsFor(selectedOrder.orderStatus).map((s) => (
                    <MenuItem key={s} value={s} sx={{ fontSize: 13 }}>
                      {formatStatusLabel(s)}
                    </MenuItem>
                  ))}
                </Select>
              </Stack>

              <Box>
                <Typography sx={{ fontWeight: 700, fontSize: 11, color: "primary.main", mb: 1.5, textTransform: "uppercase", letterSpacing: 1 }}>
                  Items Ordered
                </Typography>
                <TableContainer component={Paper} elevation={0} sx={{ borderRadius: 2, border: `1px solid ${gridBorderColor}` }}>
                  <Table size="small">
                    <TableHead>
                      <TableRow>
                        <TableCell>Item</TableCell>
                        <TableCell>Variant</TableCell>
                        <TableCell align="center">Qty</TableCell>
                        <TableCell align="right">Price</TableCell>
                      </TableRow>
                    </TableHead>
                    <TableBody>
                      {selectedOrder.orderItems.map((item) => (
                        <TableRow key={item.id}>
                          <TableCell sx={{ fontWeight: 600, fontSize: 13 }}>{item.productName}</TableCell>
                          <TableCell sx={{ fontSize: 12 }}>{item.unitName}</TableCell>
                          <TableCell align="center" sx={{ fontSize: 13 }}>{item.quantity}</TableCell>
                          <TableCell align="right" sx={{ fontWeight: 700, fontSize: 13 }}>{formatCurrency(item.totalPrice)}</TableCell>
                        </TableRow>
                      ))}
                      <TableRow>
                        <TableCell colSpan={3} sx={{ fontSize: 12.5, color: "text.secondary" }}>
                          Delivery Fee
                        </TableCell>
                        <TableCell align="right" sx={{ fontSize: 12.5, fontWeight: 600 }}>
                          {selectedOrder.deliveryFee > 0 ? formatCurrency(selectedOrder.deliveryFee) : "FREE"}
                        </TableCell>
                      </TableRow>
                      <TableRow>
                        <TableCell colSpan={3} sx={{ fontWeight: 800, fontSize: 13, borderBottom: "none" }}>
                          Grand Total
                        </TableCell>
                        <TableCell align="right" sx={{ fontWeight: 900, fontSize: 15, color: "primary.main", borderBottom: "none" }}>
                          {formatCurrency(selectedOrder.totalAmount)}
                        </TableCell>
                      </TableRow>
                    </TableBody>
                  </Table>
                </TableContainer>
              </Box>
            </Stack>
          </DialogContent>
          <DialogActions sx={{ p: 2 }}>
            <Button onClick={() => setSelectedOrder(null)} variant="outlined" sx={{ borderRadius: 2 }}>
              Close
            </Button>
          </DialogActions>
        </Dialog>
      )}
    </Stack>
  );
}
