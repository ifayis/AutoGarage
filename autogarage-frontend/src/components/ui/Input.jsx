import { useId } from "react";

function Input({
  label,
  error,
  icon: Icon,
  className = "",
  id,
  required = false,
  ...props
}) {
  const generatedId = useId();
  const inputId = id || generatedId;

  return (
    <div className="w-full">
      {label && (
        <label
          htmlFor={inputId}
          className="mb-1.5 block text-sm font-medium text-heading"
        >
          {label}

          {required && (
            <span className="ml-1 text-danger">*</span>
          )}
        </label>
      )}

      <div className="relative">
        {Icon && (
          <Icon
            size={18}
            className="pointer-events-none absolute left-3 top-1/2
                       -translate-y-1/2 text-muted"
          />
        )}

        <input
          id={inputId}
          required={required}
          aria-invalid={Boolean(error)}
          aria-describedby={error ? `${inputId}-error` : undefined}
          className={`
            h-11 w-full rounded-lg border
            bg-white px-3 text-sm text-heading
            outline-none transition-colors
            placeholder:text-slate-400
            focus:ring-2
            disabled:bg-slate-100
            disabled:cursor-not-allowed
            ${Icon ? "pl-10" : ""}
            ${
              error
                ? "border-red-500 focus:ring-red-100"
                : "border-border focus:border-primary-500 focus:ring-primary-100"
            }
            ${className}
          `}
          {...props}
        />
      </div>

      {error && (
        <p
          id={`${inputId}-error`}
          className="mt-1 text-xs text-danger"
        >
          {error}
        </p>
      )}
    </div>
  );
}

export default Input;