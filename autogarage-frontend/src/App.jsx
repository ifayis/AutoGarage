import {
  Plus,
  Trash2,
  Save,
  Search,
  Package,
  ShoppingCart,
  LayoutDashboard,
  Users,
} from "lucide-react";

import Button from "./components/ui/Button";
import Input from "./components/ui/Input";
import Card from "./components/ui/Card";
import Badge from "./components/ui/Badge";
import Logo from "./components/common/Logo";
import { formatCurrency } from "./utils/formatCurrency";

function App() {
  return (
    <div className="flex min-h-screen bg-background">
      {/* Sidebar preview */}
      <aside className="hidden w-64 shrink-0 bg-sidebar p-5 md:block">
        <Logo dark />

        <div className="mt-10 space-y-2">
          <p className="mb-4 px-3 text-xs font-semibold
                        uppercase tracking-wider text-slate-400">
            Main Menu
          </p>

          <div className="flex items-center gap-3 rounded-lg
                          bg-primary-600 px-4 py-3
                          text-sm font-medium text-white">
            <LayoutDashboard size={19} />
            Dashboard
          </div>

          {[
            { name: "Sales", icon: ShoppingCart },
            { name: "Products", icon: Package },
            { name: "Customers", icon: Users },
          ].map(({ name, icon: Icon }) => (
            <div
              key={name}
              className="flex items-center gap-3 rounded-lg
                         px-4 py-3 text-sm font-medium
                         text-slate-300 hover:bg-sidebar-hover"
            >
              <Icon size={19} />
              {name}
            </div>
          ))}
        </div>
      </aside>

      {/* Main content */}
      <main className="min-w-0 flex-1">
        <header className="flex h-16 items-center justify-between
                           border-b border-border bg-white px-6">
          <h2 className="font-semibold text-heading">
            Dashboard
          </h2>

          <div className="flex items-center gap-3">
            <div className="flex h-9 w-9 items-center justify-center
                            rounded-full bg-primary-100
                            font-semibold text-primary-700">
              A
            </div>

            <span className="text-sm font-medium text-heading">
              Administrator
            </span>
          </div>
        </header>

        <div className="space-y-6 p-5 lg:p-8">
          <div>
            <h1 className="text-2xl font-bold text-heading">
              Design System
            </h1>

            <p className="mt-1 text-sm text-muted">
              AutoGarage component preview
            </p>
          </div>

          {/* Summary cards */}
          <div className="grid gap-5 sm:grid-cols-2 xl:grid-cols-3">
            <Card>
              <p className="text-sm font-medium text-muted">
                Today's Sales
              </p>

              <h2 className="mt-3 text-2xl font-bold text-heading">
                {formatCurrency(1250.75)}
              </h2>

              <div className="mt-3">
                <Badge variant="success">Paid</Badge>
              </div>
            </Card>

            <Card>
              <p className="text-sm font-medium text-muted">
                Total Products
              </p>

              <h2 className="mt-3 text-2xl font-bold text-heading">
                1,248
              </h2>

              <div className="mt-3">
                <Badge variant="info">In Stock</Badge>
              </div>
            </Card>

            <Card>
              <p className="text-sm font-medium text-muted">
                Low Stock Items
              </p>

              <h2 className="mt-3 text-2xl font-bold text-heading">
                18
              </h2>

              <div className="mt-3">
                <Badge variant="warning">Needs Attention</Badge>
              </div>
            </Card>
          </div>

          {/* Buttons */}
          <Card title="Buttons">
            <div className="flex flex-wrap gap-3">
              <Button icon={Plus}>Add Product</Button>

              <Button variant="secondary">
                Cancel
              </Button>

              <Button variant="success" icon={Save}>
                Save
              </Button>

              <Button variant="danger" icon={Trash2}>
                Delete
              </Button>

              <Button loading>
                Processing
              </Button>
            </div>
          </Card>

          {/* Inputs */}
          <Card title="Form Controls">
            <div className="grid gap-5 md:grid-cols-2">
              <Input
                label="Product Name"
                placeholder="Enter product name"
                required
              />

              <Input
                label="Search"
                placeholder="Search products..."
                icon={Search}
              />
            </div>
          </Card>

          {/* Status badges */}
          <Card title="Status Indicators">
            <div className="flex flex-wrap gap-3">
              <Badge variant="success">Completed</Badge>
              <Badge variant="warning">Pending</Badge>
              <Badge variant="danger">Out of Stock</Badge>
              <Badge variant="info">Active</Badge>
              <Badge variant="neutral">Inactive</Badge>
            </div>
          </Card>
        </div>
      </main>
    </div>
  );
}

export default App;