import { getAdminToken, clearAdminSession } from "./storage";

const API_BASE_URL = (import.meta.env.VITE_API_URL || "/api").replace(/\/$/, "");
const HUB_URL = import.meta.env.VITE_HUB_URL || "/hubs/orders";

async function apiRequest(endpoint, options = {}) {
  const customer = options.customer || endpoint.startsWith("/customer/");
  const { includeTotal, ...requestOptions } = options;
  delete requestOptions.customer;
  const token = customer ? null : getAdminToken();
  const headers = { ...options.headers };
  const isFormData = typeof FormData !== "undefined" && options.body instanceof FormData;
  if (options.body && !isFormData) headers["Content-Type"] = "application/json";
  if (token) headers.Authorization = `Bearer ${token}`;
  let response;
  try {
    if (customer && options.method && !["GET", "HEAD"].includes(options.method)) {
      const csrf = await fetch(`${API_BASE_URL}/customer/csrf`, { credentials: "include", signal: AbortSignal.timeout(20000) });
      if (!csrf.ok) throw new Error("Unable to secure this request. Refresh and try again.");
      headers["X-CSRF-TOKEN"] = (await csrf.json()).token;
    }
    response = await fetch(`${API_BASE_URL}${endpoint}`, {
      ...requestOptions, credentials: "include", headers, signal: options.signal || AbortSignal.timeout(20000),
    });
  } catch (error) {
    if (error.name === "AbortError") throw error;
    throw new Error("Unable to reach the shop. Please check your connection and try again.", { cause: error });
  }
  if (!response.ok) {
    if (response.status === 401 && customer) window.dispatchEvent(new Event("customer-session-expired"));
    if (response.status === 401 && token) {
      clearAdminSession();
      window.dispatchEvent(new Event("admin-session-expired"));
    }
    const data = await response.json().catch(() => ({}));
    const validation = data.errors ? Object.values(data.errors).flat().join(" ") : "";
    const error = new Error(data.message || validation ||
      (response.status === 429 ? "Too many requests. Please wait a minute and try again." :
      response.status >= 500 ? "The shop could not complete this request. Please try again." : data.title || "Request failed."));
    error.status = response.status;
    throw error;
  }
  if (response.status === 204) return null;
  const items = await response.json();
  return includeTotal ? { items, total: Number(response.headers.get("X-Total-Count") || items.length) } : items;
}
const json = (method, data) => ({ method, body: JSON.stringify(data) });
export const api = {
  getCategories: () => apiRequest("/categories"),
  getShop: () => apiRequest("/shop"),
  updateShopStatus: (isOpen, closedMessage = null) => apiRequest("/shop/status", json("PUT", { isOpen, closedMessage })),
  getProducts: (categoryId = null, search = "", page = 1) => {
    const params = new URLSearchParams({ page, pageSize: 24 });
    if (categoryId) params.set("categoryId", categoryId);
    if (search) params.set("search", search);
    return apiRequest(`/products?${params}`, { includeTotal: true });
  },
  getProduct: id => apiRequest(`/products/${id}`),
  placeOrder: (data, key) => apiRequest("/orders", { ...json("POST", data), customer: true, headers: { "Idempotency-Key": key } }),
  recoverOrder: key => apiRequest("/orders/receipt", { customer: true, headers: { "X-Checkout-Key": key } }),
  trackOrder: (number, token) => apiRequest(`/orders/track/${encodeURIComponent(number)}`, {
    headers: { "X-Tracking-Token": token },
  }),
  loginAdmin: (username, password) => apiRequest("/auth/login", json("POST", { username, password })),
  changeAdminPassword: (currentPassword, newPassword) => apiRequest("/auth/password", json("PUT", { currentPassword, newPassword })),
  getAdminCategories: () => apiRequest("/categories/admin"),
  createCategory: data => apiRequest("/categories", json("POST", data)),
  updateCategory: (id, data) => apiRequest(`/categories/${id}`, json("PUT", data)),
  deleteCategory: id => apiRequest(`/categories/${id}`, { method: "DELETE" }),
  getAdminProducts: () => apiRequest("/products/admin"),
  uploadProductImage: (file, metadata = {}) => {
    const form = new FormData();
    form.append("file", file);
    if (metadata.productId) form.append("productId", String(metadata.productId));
    if (metadata.productName?.trim()) form.append("productName", metadata.productName.trim());
    return apiRequest("/products/upload-image", { method: "POST", body: form });
  },
  createProduct: data => apiRequest("/products", json("POST", data)),
  updateProduct: (id, data) => apiRequest(`/products/${id}`, json("PUT", data)),
  deleteProduct: id => apiRequest(`/products/${id}`, { method: "DELETE" }),
  getProductReviews: (id, page = 1) => apiRequest(`/products/${id}/reviews?page=${page}&pageSize=10`, { includeTotal: true }),
  submitReview: (id, data) => apiRequest(`/products/${id}/reviews`, json("POST", data)),
  getAdminReviews: (page = 1) => apiRequest(`/reviews/admin?page=${page}&pageSize=20`, { includeTotal: true }),
  approveReview: (id, approved) => apiRequest(`/reviews/${id}/approval`, json("PUT", { isApproved: approved })),
  deleteReview: id => apiRequest(`/reviews/${id}`, { method: "DELETE" }),
  getAdminOrders: (filters = {}, page = 1) => {
    const f = typeof filters === "string" ? { status: filters } : (filters || {});
    const params = new URLSearchParams({ page, pageSize: f.pageSize || 5 });
    if (f.status) params.set("status", f.status);
    if (f.customerName?.trim()) params.set("customerName", f.customerName.trim());
    if (f.orderNumber?.trim()) params.set("orderNumber", f.orderNumber.trim());
    if (f.dateFrom) {
      const [y, m, d] = f.dateFrom.split("-").map(Number);
      if (y && m && d) params.set("dateFrom", new Date(y, m - 1, d, 0, 0, 0, 0).toISOString());
    }
    if (f.dateTo) {
      const [y, m, d] = f.dateTo.split("-").map(Number);
      if (y && m && d) params.set("dateTo", new Date(y, m - 1, d, 23, 59, 59, 999).toISOString());
    }
    if (f.minAmount !== "" && f.minAmount != null && !Number.isNaN(Number(f.minAmount)))
      params.set("minAmount", String(f.minAmount));
    if (f.maxAmount !== "" && f.maxAmount != null && !Number.isNaN(Number(f.maxAmount)))
      params.set("maxAmount", String(f.maxAmount));
    if (f.sortBy) params.set("sortBy", f.sortBy);
    if (f.sortDir) params.set("sortDir", f.sortDir);
    return apiRequest(`/orders?${params}`, { includeTotal: true });
  },
  getOrderSummary: () => apiRequest("/orders/summary"),
  updateOrderStatus: (id, status) => apiRequest(`/orders/${id}/status`, json("PUT", { status })),
  customerMe: () => apiRequest("/customer/me"),
  customerChallenge: (data, linking = false) => apiRequest(linking ? "/customer/contacts/challenges" : "/customer/challenges", json("POST", data)),
  customerVerify: data => apiRequest("/customer/verify", json("POST", data)),
  customerLogout: (all = false) => apiRequest(all ? "/customer/logout-all" : "/customer/logout", json("POST", {})),
  updateCustomer: data => apiRequest("/customer/me", json("PUT", data)),
  customerAddresses: () => apiRequest("/customer/addresses"),
  saveCustomerAddress: (data, id) => apiRequest(id ? `/customer/addresses/${id}` : "/customer/addresses", json(id ? "PUT" : "POST", data)),
  deleteCustomerAddress: id => apiRequest(`/customer/addresses/${id}`, { method: "DELETE" }),
  removeCustomerContact: id => apiRequest(`/customer/contacts/${id}`, { method: "DELETE" }),
  customerOrders: (page = 1) => apiRequest(`/orders/mine?page=${page}`, { customer: true, includeTotal: true }),
};

export async function createHubConnection(admin = false) {
  const { HubConnectionBuilder } = await import("@microsoft/signalr");
  return new HubConnectionBuilder().withUrl(HUB_URL, {
    accessTokenFactory: () => admin ? getAdminToken() || "" : "",
  }).withAutomaticReconnect().build();
}
