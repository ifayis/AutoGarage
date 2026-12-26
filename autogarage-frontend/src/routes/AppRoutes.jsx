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
const implementedRoutes = [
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
