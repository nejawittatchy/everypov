import type { Metadata } from "next";
import { Calendar, Camera, Lock, MapPin } from "lucide-react";
import type { ApiResponse, PublicEventInfoDto } from "@/types/api";

export const metadata: Metadata = {
  title: "Event",
  robots: { index: false, follow: false }
};

const API_BASE_URL =
  process.env.NEXT_PUBLIC_API_BASE_URL?.replace(/\/$/, "") ??
  "http://localhost:5000/api/v1";

async function fetchPublicEvent(eventCode: string): Promise<PublicEventInfoDto | null> {
  try {
    const res = await fetch(`${API_BASE_URL}/events/by-code/${encodeURIComponent(eventCode)}`, {
      cache: "no-store"
    });
    if (!res.ok) return null;
    const payload = (await res.json()) as ApiResponse<PublicEventInfoDto>;
    return payload.data ?? null;
  } catch {
    return null;
  }
}

export default async function EventEntryPage({
  params
}: {
  params: Promise<{ eventCode: string }>;
}) {
  const { eventCode } = await params;
  const event = await fetchPublicEvent(eventCode);

  return (
    <main className="mx-auto flex min-h-dvh max-w-md flex-col justify-center px-4 py-12">
      <div className="rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-6 text-center shadow-xs sm:p-8">
        <div className="mx-auto flex h-12 w-12 items-center justify-center rounded-2xl bg-[var(--surface-muted)] text-[var(--accent)]">
          <Camera className="h-6 w-6" aria-hidden="true" />
        </div>

        <p className="mt-4 text-xs font-medium tracking-wider text-[var(--ink-muted)] uppercase">
          Event code · {event?.accessCode ?? eventCode.toUpperCase()}
        </p>

        {event ? (
          <>
            <h1 className="mt-2 text-2xl font-semibold tracking-tight">{event.name}</h1>
            {event.description && (
              <p className="mt-2 text-sm text-[var(--ink-muted)]">{event.description}</p>
            )}

            <dl className="mt-5 flex flex-wrap items-center justify-center gap-x-4 gap-y-2 text-xs text-[var(--ink-muted)]">
              <div className="inline-flex items-center gap-1.5">
                <Calendar className="h-3.5 w-3.5" aria-hidden="true" />
                <dd>{new Date(event.eventDate).toLocaleDateString(undefined, { dateStyle: "medium" })}</dd>
              </div>
              {event.location && (
                <div className="inline-flex items-center gap-1.5">
                  <MapPin className="h-3.5 w-3.5" aria-hidden="true" />
                  <dd>{event.location}</dd>
                </div>
              )}
              {event.requiresPassword && (
                <div className="inline-flex items-center gap-1.5">
                  <Lock className="h-3.5 w-3.5" aria-hidden="true" />
                  <dd>Password required</dd>
                </div>
              )}
            </dl>

            <div className="mt-6 rounded-xl border border-[var(--border)] bg-[var(--bg)] p-4 text-sm text-[var(--ink-muted)]">
              {event.acceptsContributionsNow
                ? "Guest check-in, camera capture, and direct Google Drive photo upload arrive next in Milestones 3–4."
                : event.status === "Draft"
                  ? "This event isn't open for guest uploads yet."
                  : "Uploads are currently closed for this event."}
            </div>
          </>
        ) : (
          <>
            <h1 className="mt-2 text-2xl font-semibold tracking-tight">Ready to share your POV?</h1>
            <p className="mt-2 text-sm text-[var(--ink-muted)]">
              We couldn&apos;t find an active event with this code (or the API isn&apos;t running yet).
            </p>
          </>
        )}
      </div>
    </main>
  );
}
