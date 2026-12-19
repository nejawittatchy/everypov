import type { Metadata } from "next";

export const metadata: Metadata = {
  title: "Admin",
  robots: { index: false, follow: false }
};

export default function AdminPage() {
  return (
    <main className="mx-auto max-w-5xl px-4 py-12 sm:px-6">
      <h1 className="text-2xl font-semibold tracking-tight">Platform administration</h1>
      <p className="mt-2 text-sm text-[var(--ink-muted)]">
        RBAC-protected metrics, reports, failed worker jobs, and platform health will be wired
        in Milestone 5 (`EP-018`).
      </p>
    </main>
  );
}
