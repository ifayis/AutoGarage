import { useNavigate } from "react-router-dom";

import {
  ShoppingCart,
  ShoppingBag,
  Package,
  Users,
  ArrowUpRight,
} from "lucide-react";

import useAuth from "../../hooks/useAuth";
import Card from "../../components/ui/Card";

const quickActions = [
  {
    title: "New Sale",
    description: "Create a sales invoice",
    icon: ShoppingCart,
    path: "/sales/new",
    color: "bg-blue-50 text-blue-600",
  },
  {
    title: "New Purchase",
    description: "Record purchased stock",
    icon: ShoppingBag,
    path: "/purchases/new",
    color: "bg-emerald-50 text-emerald-600",
  },
  {
    title: "Products",
    description: "Manage your products",
    icon: Package,
    path: "/products",
    color: "bg-violet-50 text-violet-600",
  },
  {
    title: "Customers",
    description: "Manage customer details",
    icon: Users,
    path: "/customers",
    color: "bg-amber-50 text-amber-600",
  },
];

function DashboardPage() {
  const { user } = useAuth();

  const navigate = useNavigate();

  return (
    <div className="space-y-7">
      <div>
        <h1
          className="text-2xl font-bold tracking-tight
                     text-heading"
        >
          Welcome back, {user.displayName || user.username}
        </h1>

        <p className="mt-1.5 text-sm text-muted">
          Manage your shop's daily operations.
        </p>
      </div>

      <div>
        <h2 className="mb-4 text-base font-semibold text-heading">
          Quick Actions
        </h2>

        <div
          className="grid grid-cols-1 gap-5
                     sm:grid-cols-2 xl:grid-cols-4"
        >
          {quickActions.map((action) => {
            const Icon = action.icon;

            return (
              <button
                type="button"
                key={action.title}
                onClick={() => navigate(action.path)}
                className="group rounded-xl border border-border
                           bg-white p-5 text-left shadow-card
                           transition-all duration-200
                           hover:border-primary-500
                           hover:shadow-md"
              >
                <div className="flex items-center justify-between">
                  <div
                    className={`
                      flex h-11 w-11 items-center
                      justify-center rounded-xl
                      ${action.color}
                    `}
                  >
                    <Icon size={22} />
                  </div>

                  <ArrowUpRight
                    size={19}
                    className="text-slate-300
                               transition-colors
                               group-hover:text-primary-600"
                  />
                </div>

                <h3 className="mt-4 font-semibold text-heading">
                  {action.title}
                </h3>

                <p className="mt-1 text-sm text-muted">
                  {action.description}
                </p>
              </button>
            );
          })}
        </div>
      </div>

      <Card
        title="Business Overview"
        description="Sales, purchases and inventory performance"
      >
        <div
          className="flex min-h-48 items-center
                     justify-center text-sm text-muted"
        >
          Dashboard data integration pending.
        </div>
      </Card>
    </div>
  );
}

export default DashboardPage;