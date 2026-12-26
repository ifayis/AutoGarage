import { useLocation, useNavigate } from "react-router-dom";

import {
  Menu,
  ChevronRight,
  Plus,
  CalendarDays,
} from "lucide-react";

import ProfileDropdown from "./ProfileDropdown";
import Button from "../ui/Button";

import { navigationPages } from "../../constants/navigation";

function Header({ setMobileOpen }) {
  const location = useLocation();
  const navigate = useNavigate();

  const currentPage = navigationPages.find(
    (page) => page.path === location.pathname
  );

  const today = new Intl.DateTimeFormat("en-GB", {
    day: "2-digit",
    month: "short",
    year: "numeric",
    timeZone: "Asia/Muscat",
  }).format(new Date());

  return (
    <header
      className="sticky top-0 z-30 flex h-20 shrink-0
                 items-center justify-between gap-3
                 border-b border-border bg-white
                 px-4 sm:px-6 lg:px-8"
    >
      {/* Navigation */}

      <div className="flex min-w-0 items-center gap-3">
        <button
          type="button"
          aria-label="Open sidebar"
          onClick={() => setMobileOpen(true)}
          className="rounded-lg p-2 text-slate-600
                     hover:bg-slate-100 lg:hidden"
        >
          <Menu size={22} />
        </button>

        <div className="min-w-0">
          <div className="flex items-center gap-2 text-sm">
            {currentPage?.parent && (
              <>
                <span className="hidden text-muted md:block">
                  {currentPage.parent}
                </span>

                <ChevronRight
                  size={15}
                  className="hidden text-slate-400 md:block"
                />
              </>
            )}

            <h1 className="truncate text-base font-semibold text-heading">
              {currentPage?.name || "AutoGarage"}
            </h1>
          </div>
        </div>
      </div>

      {/* Quick actions */}

      <div className="flex shrink-0 items-center gap-3 lg:gap-5">
        <div
          className="hidden items-center gap-2
                     text-sm text-muted xl:flex"
        >
          <CalendarDays size={17} />
          {today}
        </div>

        {location.pathname !== "/sales/new" && (
          <Button
            icon={Plus}
            onClick={() => navigate("/sales/new")}
            className="hidden sm:inline-flex"
          >
            New Sale
          </Button>
        )}

        <div className="hidden h-8 w-px bg-border sm:block" />

        <ProfileDropdown />
      </div>
    </header>
  );
}

export default Header;