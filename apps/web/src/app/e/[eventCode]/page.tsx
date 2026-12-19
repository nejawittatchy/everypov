import type { Metadata } from "next";
import { Camera } from "lucide-react";

export const metadata: Metadata = {
  title: "Event",
  robots: { index: false, follow: false }
};

export default async function EventEntryPage({
  params
}: {
  params: Promise<{ eventCode: string }>;
}) {
  const { eventCode } = await params;

  return (
    <main className="mx-auto flex min-h-dvh max-w-md flex-col justify-center px-4 py-12">
      <div className="rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-6 text-center shadow-xs sm:p-8">
        <div className="mx-auto flex h-12 w-12 items-center justify-center rounded-2xl bg-[var(--surface-muted)] text-[var(--accent)]">
          <Camera className="h-6 w-6" aria-hidden="true" />
        </div>
        <p className="mt-4 text-xs font-medium tracking-wider text-[var(--ink-muted)] uppercase">
          Event code · {eventCode}
        </p>
        <h1 className="mt-2 text-2xl font-semibold tracking-tight">Ready to share your POV?</h1>
        <p className="mt-2 text-sm text-[var(--ink-muted)]">
          Guest join, camera capture, direct Google Drive resumable upload, and shared gallery
          will be wired in Milestones 3–5.
        </p>
      </div>
    </main>
  );
}
