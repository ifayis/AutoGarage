import { useEffect, useRef, useState } from "react";
import { useNavigate } from "react-router-dom";

import {
  ChevronDown,
  LogOut,
  Settings,
} from "lucide-react";

import useAuth from "../../hooks/useAuth";

function ProfileDropdown() {
  const { user, logout } = useAuth();

  const navigate = useNavigate();

  const [open, setOpen] = useState(false);

  const dropdownRef = useRef(null);

  const displayName =
    user?.displayName || user?.username || "Administrator";

  const initials = displayName
    .trim()
    .split(/\s+/)
    .slice(0, 2)
    .map((word) => word.charAt(0))
    .join("")
    .toUpperCase();

  useEffect(() => {
    function handleOutsideClick(event) {
      if (
        dropdownRef.current &&
        !dropdownRef.current.contains(event.target)
      ) {
        setOpen(false);
      }
    }

    function handleEscape(event) {
      if (event.key === "Escape") {
        setOpen(false);
      }
    }

    document.addEventListener("mousedown", handleOutsideClick);
    document.addEventListener("keydown", handleEscape);

    return () => {
      document.removeEventListener(
        "mousedown",
        handleOutsideClick
      );

      document.removeEventListener("keydown", handleEscape);
    };
  }, []);

  function handleLogout() {
    setOpen(false);
    logout();
    navigate("/login", { replace: true });
  }

  return (
    <div ref={dropdownRef} className="relative">
      <button
        type="button"
        aria-expanded={open}
        aria-label="Administrator menu"
        onClick={() => setOpen(!open)}
        className="flex items-center gap-3 rounded-lg
                   p-1.5 transition-colors hover:bg-slate-50"
      >
        <div
          className="flex h-10 w-10 items-center
                     justify-center rounded-full
                     bg-primary-100 text-sm font-semibold
                     text-primary-700"
        >
          {initials}
        </div>

        <div className="hidden text-left sm:block">
          <p
            className="max-w-44 truncate text-sm
                       font-semibold text-heading"
          >
            {displayName}
          </p>

          <p className="text-xs text-muted">
            Administrator
          </p>
        </div>

        <ChevronDown
          size={16}
          className={`
            hidden text-muted transition-transform sm:block
            ${open ? "rotate-180" : ""}
          `}
        />
      </button>

      {open && (
        <div
          className="absolute right-0 top-full z-50
                     mt-2 w-60 overflow-hidden rounded-xl
                     border border-border bg-white
                     shadow-lg"
        >
          <div className="border-b border-border px-4 py-4">
            <p className="truncate text-sm font-semibold text-heading">
              {displayName}
            </p>

            <p className="mt-1 truncate text-xs text-muted">
              @{user?.username}
            </p>
          </div>

          <div className="p-2">
            <button
              type="button"
              onClick={() => {
                navigate("/settings/system");
                setOpen(false);
              }}
              className="flex w-full items-center gap-3
                         rounded-lg px-3 py-2.5 text-sm
                         text-body hover:bg-slate-50"
            >
              <Settings size={17} />
              System Settings
            </button>
          </div>

          <div className="border-t border-border p-2">
            <button
              type="button"
              onClick={handleLogout}
              className="flex w-full items-center gap-3
                         rounded-lg px-3 py-2.5 text-sm
                         font-medium text-red-600
                         hover:bg-red-50"
            >
              <LogOut size={17} />
              Sign out
            </button>
          </div>
        </div>
      )}
    </div>
  );
}

export default ProfileDropdown;