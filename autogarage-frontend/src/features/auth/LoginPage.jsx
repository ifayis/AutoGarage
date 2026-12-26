import { useState } from "react";
import { Navigate } from "react-router-dom";

import {
  UserRound,
  LockKeyhole,
  Eye,
  EyeOff,
  ArrowRight,
  Package,
  ReceiptText,
  ChartNoAxesCombined,
  AlertCircle,
} from "lucide-react";

import Logo from "../../components/common/Logo";
import Button from "../../components/ui/Button";
import Input from "../../components/ui/Input";
import useAuth from "../../hooks/useAuth";

const features = [
  {
    icon: ReceiptText,
    title: "Sales & Billing",
    description: "Manage invoices, payments and receipts.",
  },
  {
    icon: Package,
    title: "Inventory Management",
    description: "Track products, purchases and stock levels.",
  },
  {
    icon: ChartNoAxesCombined,
    title: "Business Reports",
    description: "Monitor sales, expenses and profitability.",
  },
];

function LoginPage() {
  const { login, isAuthenticated, sessionExpired } = useAuth();

  const [username, setUsername] = useState("");
  const [password, setPassword] = useState("");
  const [showPassword, setShowPassword] = useState(false);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState("");

  if (isAuthenticated) {
    return <Navigate to="/dashboard" replace />;
  }

  async function handleSubmit(event) {
    event.preventDefault();

    if (loading) return;

    setError("");

    if (!username.trim() || !password) {
      setError("Please enter your username and password.");
      return;
    }

    try {
      setLoading(true);

      await login({
        username,
        password,
      });
    } catch (err) {
      if (err.response?.status === 401) {
        setError("Invalid username or password.");
      } else if (err.response?.status === 429) {
        setError("Too many attempts. Please try again later.");
      } else if (err.code === "ECONNABORTED") {
        setError("The server took too long to respond.");
      } else if (!err.response && err.request) {
        setError("Unable to connect to the server.");
      } else {
        setError("Login failed. Please try again.");
      }
    } finally {
      setLoading(false);
    }
  }

  return (
    <main className="flex min-h-screen bg-white">
      {/* Branding panel */}
      <section
        className="relative hidden w-1/2 flex-col justify-between
                   overflow-hidden bg-sidebar p-14 lg:flex"
      >
        <div
          className="absolute -right-40 -top-40 h-[500px] w-[500px]
                     rounded-full bg-blue-600/15 blur-3xl"
        />

        <div
          className="absolute -bottom-48 -left-32 h-[450px] w-[450px]
                     rounded-full bg-blue-500/10 blur-3xl"
        />

        <div className="relative z-10">
          <Logo dark />
        </div>

        <div className="relative z-10 max-w-lg">
          <p className="mb-5 text-xs font-semibold uppercase
                        tracking-[0.2em] text-blue-400">
            Business Management
          </p>

          <h2 className="text-4xl font-bold leading-tight
                         tracking-tight text-white xl:text-5xl">
            Manage your shop
            <br />
            <span className="text-blue-400">
              with confidence.
            </span>
          </h2>

          <p className="mt-5 max-w-md text-base leading-7
                        text-slate-400">
            Keep your billing, inventory and daily business
            operations together in one place.
          </p>

          <div className="mt-10 space-y-6">
            {features.map(({ icon: Icon, title, description }) => (
              <div
                key={title}
                className="flex items-center gap-4"
              >
                <div
                  className="flex h-12 w-12 shrink-0 items-center
                             justify-center rounded-xl
                             border border-slate-700
                             bg-slate-800 text-blue-400"
                >
                  <Icon size={22} />
                </div>

                <div>
                  <h3 className="text-sm font-semibold text-white">
                    {title}
                  </h3>

                  <p className="mt-1 text-sm text-slate-400">
                    {description}
                  </p>
                </div>
              </div>
            ))}
          </div>
        </div>

        <p className="relative text-xs text-slate-400">
          © {new Date().getFullYear()} AutoGarage
        </p>
      </section>

      {/* Login form */}
      <section
        className="flex min-h-screen flex-1 items-center
                   justify-center px-6 py-10 sm:px-12"
      >
        <div className="w-full max-w-[400px]">
          <div className="mb-10 lg:hidden">
            <Logo />
          </div>

          <div className="mb-8">
            <h1 className="text-3xl font-bold tracking-tight
                           text-heading">
              Welcome back
            </h1>

            <p className="mt-2 text-sm text-muted">
              Sign in to your administrator account.
            </p>
          </div>

          {(error || sessionExpired) && (
            <div
              role="alert"
              className="mb-5 flex items-center gap-3 rounded-lg
                         border border-red-200 bg-red-50
                         px-4 py-3 text-sm text-red-700"
            >
              <AlertCircle size={18} className="shrink-0" />

              <span>
                {error || "Session expired. Please sign in again."}
              </span>
            </div>
          )}

          <form onSubmit={handleSubmit} className="space-y-5">
            <Input
              label="Username"
              name="username"
              placeholder="Enter your username"
              icon={UserRound}
              autoComplete="username"
              value={username}
              onChange={(event) => setUsername(event.target.value)}
              disabled={loading}
              required
            />

            <div className="relative">
              <Input
                label="Password"
                name="password"
                type={showPassword ? "text" : "password"}
                placeholder="Enter your password"
                icon={LockKeyhole}
                autoComplete="current-password"
                value={password}
                onChange={(event) => setPassword(event.target.value)}
                disabled={loading}
                className="pr-12"
                required
              />

              <button
                type="button"
                aria-label={
                  showPassword ? "Hide password" : "Show password"
                }
                onClick={() => setShowPassword(!showPassword)}
                className="absolute bottom-3 right-4 text-slate-400
                           hover:text-slate-700"
              >
                {showPassword ? (
                  <EyeOff size={19} />
                ) : (
                  <Eye size={19} />
                )}
              </button>
            </div>

            <Button
              type="submit"
              size="lg"
              loading={loading}
              className="mt-2 w-full"
            >
              {loading ? "Signing in..." : "Sign in"}

              {!loading && <ArrowRight size={18} />}
            </Button>
          </form>

          <p className="mt-8 text-center text-xs text-muted">
            Authorized administrator access only
          </p>
        </div>
      </section>
    </main>
  );
}

export default LoginPage;