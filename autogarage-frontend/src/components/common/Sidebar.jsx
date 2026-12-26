import { useState } from "react";
import { NavLink, useLocation } from "react-router-dom";
import {
  ChevronDown,
  ChevronLeft,
  ChevronRight,
  X,
} from "lucide-react";

import Logo from "./Logo";
import { navigation } from "../../constants/navigation";

function Sidebar({
  collapsed,
  setCollapsed,
  mobileOpen,
  setMobileOpen,
}) {
  const location = useLocation();

  const [expanded, setExpanded] = useState({});

  const compact = collapsed && !mobileOpen;

  function toggleMenu(name, isActive) {
    if (compact) {
      setCollapsed(false);

      setExpanded((previous) => ({
        ...previous,
        [name]: true,
      }));

      return;
    }

    setExpanded((previous) => ({
      ...previous,
      [name]: !(previous[name] ?? isActive),
    }));
  }

  function closeMobile() {
    setMobileOpen(false);
  }

  return (
    <>
      {mobileOpen && (
        <button
          type="button"
          aria-label="Close navigation"
          onClick={closeMobile}
          className="fixed inset-0 z-40 bg-slate-950/50 lg:hidden"
        />
      )}

      <aside
        className={`
          fixed inset-y-0 left-0 z-50
          flex flex-col bg-sidebar text-white
          transition-all duration-300
          ${compact ? "w-20" : "w-64"}
          ${mobileOpen ? "translate-x-0" : "-translate-x-full"}
          lg:translate-x-0
        `}
      >
        {/* Logo */}

        <div
          className={`
            flex h-20 shrink-0 items-center
            border-b border-slate-800
            ${compact ? "justify-center" : "justify-between px-5"}
          `}
        >
          <Logo dark collapsed={compact} />

          <button
            type="button"
            onClick={closeMobile}
            aria-label="Close sidebar"
            className="rounded-lg p-1 text-slate-400
                       hover:bg-slate-800 lg:hidden"
          >
            <X size={20} />
          </button>
        </div>

        {/* Navigation */}

        <nav
          aria-label="Main navigation"
          className="hide-scrollbar flex-1 overflow-y-auto
                     overflow-x-hidden px-3 py-5"
        >
          {navigation.map((group, groupIndex) => (
            <div key={group.section} className="mb-6">
              {!compact ? (
                <p
                  className="mb-2 px-3 text-[11px]
                             font-semibold uppercase
                             tracking-wider text-slate-400"
                >
                  {group.section}
                </p>
              ) : (
                groupIndex > 0 && (
                  <div className="mb-4 border-t border-slate-700" />
                )
              )}

              <div className="space-y-1">
                {group.items.map((item) => {
                  const Icon = item.icon;

                  const hasChildren = Boolean(item.children);

                  const isActive = hasChildren
                    ? item.children.some(
                        (child) => child.path === location.pathname
                      )
                    : item.path === location.pathname;

                  const isExpanded =
                    expanded[item.name] ?? isActive;

                  const menuClass = `
                    flex min-h-11 w-full items-center
                    rounded-lg text-sm font-medium
                    transition-colors duration-150
                    ${compact ? "justify-center" : "gap-3 px-3"}
                    ${
                      isActive
                        ? "bg-primary-600 text-white"
                        : "text-slate-300 hover:bg-sidebar-hover hover:text-white"
                    }
                  `;

                  if (!hasChildren) {
                    return (
                      <NavLink
                        key={item.name}
                        to={item.path}
                        end
                        title={compact ? item.name : undefined}
                        aria-label={item.name}
                        onClick={closeMobile}
                        className={menuClass}
                      >
                        <Icon size={19} />

                        {!compact && <span>{item.name}</span>}
                      </NavLink>
                    );
                  }

                  return (
                    <div key={item.name}>
                      <button
                        type="button"
                        onClick={() =>
                          toggleMenu(item.name, isActive)
                        }
                        title={compact ? item.name : undefined}
                        aria-label={item.name}
                        aria-expanded={!compact && isExpanded}
                        className={menuClass}
                      >
                        <Icon size={19} />

                        {!compact && (
                          <>
                            <span className="flex-1 text-left">
                              {item.name}
                            </span>

                            <ChevronDown
                              size={16}
                              className={`
                                transition-transform duration-200
                                ${isExpanded ? "rotate-180" : ""}
                              `}
                            />
                          </>
                        )}
                      </button>

                      {!compact && isExpanded && (
                        <div
                          className="ml-5 mt-1 space-y-1
                                     border-l border-slate-700
                                     py-1 pl-3"
                        >
                          {item.children.map((child) => (
                            <NavLink
                              key={child.path}
                              to={child.path}
                              end
                              onClick={closeMobile}
                              className={({ isActive }) => `
                                block rounded-lg px-3 py-2.5
                                text-[13px] font-medium
                                transition-colors
                                ${
                                  isActive
                                    ? "bg-blue-500/15 text-blue-300"
                                    : "text-slate-400 hover:bg-slate-800 hover:text-white"
                                }
                              `}
                            >
                              {child.name}
                            </NavLink>
                          ))}
                        </div>
                      )}
                    </div>
                  );
                })}
              </div>
            </div>
          ))}
        </nav>

        {/* Collapse control */}

        <div
          className="hidden shrink-0 border-t
                     border-slate-800 p-3 lg:block"
        >
          <button
            type="button"
            onClick={() => setCollapsed((value) => !value)}
            aria-label={compact ? "Expand sidebar" : "Collapse sidebar"}
            className={`
              flex h-11 w-full items-center
              rounded-lg text-sm text-slate-400
              transition-colors
              hover:bg-slate-800 hover:text-white
              ${compact ? "justify-center" : "gap-3 px-3"}
            `}
          >
            {compact ? (
              <ChevronRight size={20} />
            ) : (
              <>
                <ChevronLeft size={20} />
                Collapse sidebar
              </>
            )}
          </button>
        </div>
      </aside>
    </>
  );
}

export default Sidebar;