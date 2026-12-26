import {
  Routes,
  Route,
  Navigate,
} from "react-router-dom";

import LoginPage from "../features/auth/LoginPage";
import DashboardPage from "../features/dashboard/DashboardPage";

import ProtectedRoute from "./ProtectedRoute";
import MainLayout from "../layouts/MainLayout";

import PagePlaceholder from "../components/common/PagePlaceholder";

import { navigationPages } from "../constants/navigation";

function AppRoutes() {
  return (
    <Routes>
      {/* Public routes */}

      <Route path="/login" element={<LoginPage />} />

      {/* Protected routes */}

      <Route element={<ProtectedRoute />}>
        <Route element={<MainLayout />}>
          <Route
            path="/dashboard"
            element={<DashboardPage />}
          />

          {navigationPages
            .filter((page) => page.path !== "/dashboard")
            .map((page) => (
              <Route
                key={page.path}
                path={page.path}
                element={
                  <PagePlaceholder title={page.name} />
                }
              />
            ))}
        </Route>
      </Route>

      {/* Default navigation */}

      <Route
        path="*"
        element={<Navigate to="/dashboard" replace />}
      />
    </Routes>
  );
}

export default AppRoutes;