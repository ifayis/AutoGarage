import {
  LayoutDashboard,
  ShoppingCart,
  ShoppingBag,
  Package,
  Boxes,
  Users,
  Truck,
  CarFront,
  Wallet,
  ChartColumn,
  DatabaseBackup,
  Settings,
} from "lucide-react";

export const navigation = [
  {
    section: "Main Menu",
    items: [
      {
        name: "Dashboard",
        icon: LayoutDashboard,
        path: "/dashboard",
      },
      {
        name: "Sales",
        icon: ShoppingCart,
        children: [
          { name: "New Sale", path: "/sales/new" },
          { name: "Sales History", path: "/sales" },
        ],
      },
      {
        name: "Purchases",
        icon: ShoppingBag,
        children: [
          { name: "New Purchase", path: "/purchases/new" },
          { name: "Purchase History", path: "/purchases" },
        ],
      },
    ],
  },

  {
    section: "Management",
    items: [
      {
        name: "Products",
        icon: Package,
        children: [
          { name: "All Products", path: "/products" },
          { name: "Categories", path: "/categories" },
        ],
      },
      {
        name: "Inventory",
        icon: Boxes,
        children: [
          { name: "Stock Balance", path: "/inventory" },
          { name: "Stock Movements", path: "/inventory/movements" },
          { name: "Low Stock", path: "/inventory/low-stock" },
          { name: "Store Rooms", path: "/inventory/store-rooms" },
          { name: "Locations", path: "/inventory/locations" },
        ],
      },
      {
        name: "Customers",
        icon: Users,
        path: "/customers",
      },
      {
        name: "Suppliers",
        icon: Truck,
        path: "/suppliers",
      },
      {
        name: "Vehicles",
        icon: CarFront,
        path: "/vehicles",
      },
    ],
  },

  {
    section: "Accounts",
    items: [
      {
        name: "Finance",
        icon: Wallet,
        children: [
          { name: "Finance Overview", path: "/finance" },
          { name: "Expenses", path: "/finance/expenses" },
          {
            name: "Expense Categories",
            path: "/finance/expense-categories",
          },
          { name: "Receivables", path: "/finance/receivables" },
          { name: "Payables", path: "/finance/payables" },
        ],
      },
      {
        name: "Reports",
        icon: ChartColumn,
        path: "/reports",
      },
    ],
  },

  {
    section: "System",
    items: [
      {
        name: "Backup & Restore",
        icon: DatabaseBackup,
        children: [
          { name: "Backup History", path: "/backups" },
          { name: "Backup Settings", path: "/backups/settings" },
        ],
      },
      {
        name: "Settings",
        icon: Settings,
        children: [
          { name: "Company Settings", path: "/settings/company" },
          { name: "Invoice Settings", path: "/settings/invoice" },
          { name: "VAT Settings", path: "/settings/vat" },
          { name: "System Settings", path: "/settings/system" },
        ],
      },
    ],
  },
];

export const navigationPages = navigation.flatMap((section) =>
  section.items.flatMap((item) =>
    item.children
      ? item.children.map((child) => ({
          ...child,
          parent: item.name,
        }))
      : [
          {
            name: item.name,
            path: item.path,
            parent: null,
          },
        ]
  )
);