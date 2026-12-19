import type { Metadata } from "next";
import Link from "next/link";
import { HardDrive, Plus } from "lucide-react";

export const metadata: Metadata = {
  title: "Organiser Dashboard",
  robots: { index: false, follow: false }
};

export default function DashboardPage() {
  return (
    <main className="mx-auto max-w-5xl px-4 py-12 sm:px-6">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <h1 className="text-2xl font-semibold tracking-tight">Organiser dashboard</h1>
          <p className="mt-1 text-sm text-[var(--ink-muted)]">
            Connect Google Drive to activate events and receive guest photos.
          </p>
        </div>
        <button
          type="button"
          disabled
          className="inline-flex cursor-not-allowed items-center gap-2 rounded-full bg-[var(--ink)]/50 px-5 py-2.5 text-sm font-medium text-white"
        >
          <Plus className="h-4 w-4" aria-hidden="true" />
          New event
        </button>
      </div>

      <section className="mt-8 rounded-2xl border border-amber-200 bg-amber-50/70 p-5 sm:p-6">
        <div className="flex flex-col gap-4 sm:flex-row sm:items-center sm:justify-between">
          <div className="flex items-start gap-3">
            <div className="flex h-10 w-10 shrink-0 items-center justify-center rounded-xl bg-white text-[var(--accent)] shadow-xs">
              <HardDrive className="h-5 w-5" aria-hidden="true" />
            </div>
            <div>
              <h2 className="text-sm font-semibold">Google Drive not connected yet</h2>
              <p className="mt-1 text-sm text-[var(--ink-muted)]">
                Required before any event can accept guest uploads. EveryPOV uses the
                least-privilege <code>drive.file</code> scope to save originals in your own
                Drive folder.
              </p>
            </div>
          </div>
          <Link
            href="/login"
            className="inline-flex shrink-0 items-center justify-center rounded-full border border-[var(--border)] bg-white px-4 py-2 text-sm font-medium text-[var(--ink)] transition hover:bg-[var(--surface-muted)]"
          >
            Connect Google Drive
          </Link>
        </div>
      </section>
    </main>
  );
}
