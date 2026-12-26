function Card({
  children,
  className = "",
  title,
  description,
  action,
}) {
  return (
    <div
      className={`
        rounded-xl border border-border
        bg-surface shadow-card
        ${className}
      `}
    >
      {(title || action || description) && (
        <div className="flex items-center justify-between gap-4
                        border-b border-border px-5 py-4">
          <div>
            {title && (
              <h2 className="text-base font-semibold text-heading">
                {title}
              </h2>
            )}

            {description && (
              <p className="mt-1 text-sm text-muted">
                {description}
              </p>
            )}
          </div>

          {action}
        </div>
      )}

      <div className="p-5">{children}</div>
    </div>
  );
}

export default Card;