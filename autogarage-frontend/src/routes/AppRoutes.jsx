import Admin, { adminPath } from "../features/admin/Admin";
import Finance, { financePages } from "../features/finance/Finance";
import Sales from "../features/sales/Sales";
import Checkout from "../features/sales/Checkout";
import Records from "../features/records/Records";
import Storage from "../features/inventory/Storage";
import Inventory from "../features/inventory/Inventory";
import { Routes, Route, Navigate } from "react-router-dom";
import LoginPage from "../features/auth/LoginPage";
import DashboardPage from "../features/dashboard/DashboardPage";
import CatalogPage from "../features/catalog/CatalogPage";
import Suppliers from "../features/buying/Suppliers";
import Purchases from "../features/buying/Purchases";
import NewPurchase from "../features/buying/NewPurchase";
import ProtectedRoute from "./ProtectedRoute";
import MainLayout from "../layouts/MainLayout";
import PagePlaceholder from "../components/common/PagePlaceholder";
import { navigationPages } from "../constants/navigation";
const inventoryRoutes = new Map([
  ["/store-rooms", "rooms"],
  ["/store-room-locations", "locations"],
  ["/inventory/store-rooms", "rooms"],
  ["/inventory/locations", "locations"],
  ["/stock-balances", "balances"],
  ["/low-stock", "low"],
  ["/stock-movements", "movements"],
  ["/inventory", "balances"],
]);
for (const { path, name } of navigationPages) {
  const label = name?.trim().toLowerCase();
  if (
    label === "store rooms" ||
    label === "locations" ||
    label === "store room locations"
  ) {
    inventoryRoutes.set(path, label === "store rooms" ? "rooms" : "locations");
    continue;
  }
  if (!/^\/(inventory|stock|low-stock)(\/|-|$)/.test(path)) continue;
  const key = (name + " " + path).toLowerCase().replace(/[-_]/g, " ");
  if (/stock movements?|inventory\/movements/.test(key))
    inventoryRoutes.set(path, "movements");
  else if (/low stock/.test(key)) inventoryRoutes.set(path, "low");
  else if (
    /stock balances?|current stock|stock overview|inventory overview|inventory\/stock|^stock |^all stock /.test(
      key,
    )
  )
    inventoryRoutes.set(path, "balances");
}
const historyPaths = new Set([
  "/sales",
  "/sales/history",
  ...navigationPages
    .filter((p) => /^sales? history$|^all sales$/i.test(p.name))
    .map((p) => p.path),
]);
const financeRoutes = new Map(financePages.map(([key]) => ["/" + key, key]));
for (const { name, path } of navigationPages) {
  const k = (name + " " + path).toLowerCase().replace(/[-_/]/g, " ");
  if (
    !/^\/(finance|expenses?|reports?|payables|receivables|accounts)(\/|-|$)/.test(
      path,
    )
  )
    continue;
  const section = /expense categor/.test(k)
    ? "expense-categories"
    : /report/.test(k)
      ? "reports"
      : /receivable/.test(k)
        ? "receivables"
        : /payable/.test(k)
          ? "payables"
          : /expense/.test(k)
            ? "expenses"
            : "finance";
  financeRoutes.set(path, section);
}
const adminRoutes = new Map([
  ["/settings", "company"],
  ["/backups", "backups"],
  ...[
    "company",
    "invoice",
    "system",
    "vat",
    "number-sequences",
    "scheduling",
    "retention",
    "backup-history",
  ].map((k) => ["/settings/" + k, k === "backup-history" ? "backups" : k]),
]);
for (const p of navigationPages) {
  const section = adminPath(p);
  if (section) adminRoutes.set(p.path, section);
}
const implementedRoutes = [
  ...adminRoutes.keys(),
  ...financeRoutes.keys(),
  "/sales/new",
  ...historyPaths,
  ...inventoryRoutes.keys(),
  "/customers",
  "/vehicles",
  "/dashboard",
  "/categories",
  "/products",
  "/suppliers",
  "/purchases",
  "/purchases/new",
];
export default function AppRoutes() {
  return (
    <Routes>
      <Route path="/login" element={<LoginPage />} />
      <Route element={<ProtectedRoute />}>
        <Route element={<MainLayout />}>
          <Route path="/dashboard" element={<DashboardPage />} />
          <Route
            path="/categories"
            element={<CatalogPage key="categories" kind="categories" />}
          />
          <Route
            path="/products"
            element={<CatalogPage key="products" kind="products" />}
          />
          <Route path="/customers" element={<Records key="customers" />} />
          <Route
            path="/vehicles"
            element={<Records key="vehicles" vehicle />}
          />
          <Route path="/sales/new" element={<Checkout />} />
          {Array.from(historyPaths, (path) => (
            <Route key={path} path={path} element={<Sales />} />
          ))}
          {Array.from(adminRoutes, ([path, section]) => (
            <Route
              key={path}
              path={path}
              element={<Admin key={path} section={section} />}
            />
          ))}
          {Array.from(financeRoutes, ([path, section]) => (
            <Route
              key={path}
              path={path}
              element={<Finance key={path} section={section} route={path} />}
            />
          ))}
          <Route path="/suppliers" element={<Suppliers />} />
          <Route path="/purchases" element={<Purchases />} />
          <Route path="/purchases/new" element={<NewPurchase />} />
          {Array.from(inventoryRoutes, ([path, mode]) => (
            <Route
              key={path}
              path={path}
              element={
                mode === "rooms" || mode === "locations" ? (
                  <Storage key={path} place={mode === "locations"} />
                ) : (
                  <Inventory key={path} mode={mode} />
                )
              }
            />
          ))}
          {navigationPages
            .filter((page) => !implementedRoutes.includes(page.path))
            .map((page) => (
              <Route
                key={page.path}
                path={page.path}
                element={<PagePlaceholder title={page.name} />}
              />
            ))}
        </Route>
      </Route>
      <Route path="*" element={<Navigate to="/dashboard" replace />} />
    </Routes>
  );
}
