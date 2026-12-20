import type { Metadata } from "next";
import Link from "next/link";
import { ArrowLeft, Images } from "lucide-react";

export const metadata: Metadata = {
  title: "Event gallery",
  robots: { index: false, follow: false }
};

export default async function EventGalleryPage({
  params
}: {
  params: Promise<{ eventCode: string }>;
}) {
  const { eventCode } = await params;

  return (
    <main className="mx-auto max-w-5xl px-4 py-12">
      <Link
        href={`/e/${eventCode}`}
        className="inline-flex items-center gap-1.5 text-sm text-[var(--ink-muted)] hover:text-[var(--ink)]"
      >
        <ArrowLeft className="h-4 w-4" aria-hidden="true" />
        Back to event
      </Link>
      <div className="mt-6 rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-8 text-center shadow-xs">
        <Images className="mx-auto h-10 w-10 text-[var(--accent)]" aria-hidden="true" />
        <h1 className="mt-3 text-xl font-semibold tracking-tight">Event gallery</h1>
        <p className="mt-2 text-sm text-[var(--ink-muted)]">
          Responsive WebP thumbnail grid, full-screen lightbox viewer, downloads, and reporting
          will be wired in Milestone 5 (`EP-015` – `EP-018`).
        </p>
      </div>
    </main>
  );
}
