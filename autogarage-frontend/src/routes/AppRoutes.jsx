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
const implementedRoutes = [
  ...inventoryRoutes.keys(),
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
