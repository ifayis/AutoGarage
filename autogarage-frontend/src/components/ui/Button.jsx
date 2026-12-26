import { LoaderCircle } from "lucide-react";

const variants = {
  primary:
    "bg-primary-600 text-white hover:bg-primary-700",

  secondary:
    "bg-white text-slate-700 border border-border hover:bg-slate-50",

  danger:
    "bg-red-600 text-white hover:bg-red-700",

  success:
    "bg-green-600 text-white hover:bg-green-700",

  ghost:
    "bg-transparent text-slate-600 hover:bg-slate-100",
};

const sizes = {
  sm: "h-8 px-3 text-xs",
  md: "h-10 px-4 text-sm",
  lg: "h-12 px-5 text-base",
};

function Button({
  children,
  variant = "primary",
  size = "md",
  type = "button",
  loading = false,
  disabled = false,
  icon: Icon,
  className = "",
  ...props
}) {
  return (
    <button
      type={type}
      disabled={disabled || loading}
      aria-busy={loading}
      className={`
        inline-flex items-center justify-center gap-2
        rounded-lg font-medium
        transition-colors duration-200
        focus-visible:outline-none
        focus-visible:ring-2
        focus-visible:ring-primary-500
        focus-visible:ring-offset-2
        disabled:opacity-50
        ${variants[variant]}
        ${sizes[size]}
        ${className}
      `}
      {...props}
    >
      {loading ? (
        <LoaderCircle size={18} className="animate-spin" />
      ) : (
        Icon && <Icon size={18} />
      )}

      {children}
    </button>
  );
}

export default Button;