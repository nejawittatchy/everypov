import type { Metadata } from "next";
import { Camera } from "lucide-react";
import { GuestEventGate } from "@/components/events/GuestEventGate";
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
  params,
  searchParams
}: {
  params: Promise<{ eventCode: string }>;
  searchParams: Promise<{ invite?: string }>;
}) {
  const { eventCode } = await params;
  const { invite } = await searchParams;
  const event = await fetchPublicEvent(eventCode);

  return (
    <main className="mx-auto flex min-h-dvh max-w-md flex-col justify-center px-4 py-10">
      {event ? (
        <GuestEventGate event={event} initialInviteToken={invite ?? ""} />
      ) : (
        <div className="rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-6 text-center shadow-xs sm:p-8">
          <div className="mx-auto flex h-12 w-12 items-center justify-center rounded-2xl bg-[var(--surface-muted)] text-[var(--accent)]">
            <Camera className="h-6 w-6" aria-hidden="true" />
          </div>
          <p className="mt-4 text-xs font-medium tracking-wider text-[var(--ink-muted)] uppercase">
            Event code · {eventCode.toUpperCase()}
          </p>
          <h1 className="mt-2 text-2xl font-semibold tracking-tight">Event unavailable</h1>
          <p className="mt-2 text-sm text-[var(--ink-muted)]">
            We couldn&apos;t find an active event with this code (or the API isn&apos;t running yet).
          </p>
        </div>
      )}
    </main>
  );
}
