import { Construction } from "lucide-react";

function PagePlaceholder({ title }) {
  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold text-heading">
          {title}
        </h1>
      </div>

      <div
        className="flex min-h-80 flex-col items-center
                   justify-center rounded-xl border
                   border-border bg-white p-8 shadow-card"
      >
        <div
          className="mb-5 flex h-16 w-16 items-center
                     justify-center rounded-2xl
                     bg-primary-50 text-primary-600"
        >
          <Construction size={30} />
        </div>

        <h2 className="text-lg font-semibold text-heading">
          {title}
        </h2>

        <p className="mt-2 text-center text-sm text-muted">
          This module is under development.
        </p>
      </div>
    </div>
  );
}

export default PagePlaceholder;