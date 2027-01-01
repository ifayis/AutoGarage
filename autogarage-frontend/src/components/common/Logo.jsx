import { CarFront } from "lucide-react";

function Logo({
  collapsed = false,
  dark = false,
}) {
  return (
    <div className="flex items-center gap-3">
      <div className="flex h-10 w-10 shrink-0 items-center
                      justify-center rounded-xl bg-primary-600
                      text-white">
        <CarFront size={24} strokeWidth={2} />
      </div>

      {!collapsed && (
        <div>
          <h1
            className={`
              text-xl font-bold tracking-tight
              ${dark ? "text-white" : "text-heading"}
            `}
          >
            Car{" "}<span className={dark ? "text-blue-400" : "text-primary-600"}>
              Care
            </span>
          </h1>

          <p className="text-[10px] font-medium uppercase
                        tracking-widest text-slate-400">
            Billing & Inventory
          </p>
        </div>
      )}
    </div>
  );
}

export default Logo;