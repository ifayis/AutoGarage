import { LogOut } from "lucide-react";

import useAuth from "../../hooks/useAuth";
import Button from "../../components/ui/Button";
import Card from "../../components/ui/Card";
import Logo from "../../components/common/Logo";

function DashboardPage() {
  const { user, logout } = useAuth();

  return (
    <div className="min-h-screen bg-background">
      <header
        className="flex items-center justify-between
                   bg-sidebar px-6 py-4"
      >
        <Logo dark />

        <Button
          variant="secondary"
          icon={LogOut}
          onClick={logout}
        >
          Logout
        </Button>
      </header>

      <main className="p-8">
        <Card title="Dashboard">
          <h2 className="text-xl font-semibold text-heading">
            Welcome, {user.displayName || user.username}
          </h2>

          <p className="mt-2 text-sm text-success">
            Authentication successful
          </p>

          <p className="mt-4 text-sm text-muted">
            Signed in as {user.username}
          </p>
        </Card>
      </main>
    </div>
  );
}

export default DashboardPage;