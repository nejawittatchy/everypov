"use client";

import Link from "next/link";
import { useRouter, useSearchParams } from "next/navigation";
import { Suspense, useCallback, useEffect, useState } from "react";
import {
  Calendar,
  CheckCircle2,
  ExternalLink,
  HardDrive,
  Image as ImageIcon,
  Plus,
  Users
} from "lucide-react";
import { ConfirmDialog } from "@/components/common/ConfirmDialog";
import { DashboardHeader } from "@/components/dashboard/DashboardHeader";
import { EventStatusBadge } from "@/components/events/EventStatusBadge";
import { authService } from "@/services/auth";
import { eventsService } from "@/services/events";
import { googleDriveService } from "@/services/googleDrive";
import { ApiClientError } from "@/services/api/client";
import type { EventSummaryDto, SystemConfig, UserProfileDto } from "@/types/api";

function DashboardInner() {
  const router = useRouter();
  const searchParams = useSearchParams();
  const driveQueryStatus = searchParams.get("drive");
  const driveQueryReason = searchParams.get("reason");

  const [user, setUser] = useState<UserProfileDto | null>(null);
  const [config, setConfig] = useState<SystemConfig | null>(null);
  const [events, setEvents] = useState<EventSummaryDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [connectingDrive, setConnectingDrive] = useState(false);
  const [confirmDisconnectOpen, setConfirmDisconnectOpen] = useState(false);
  const [disconnecting, setDisconnecting] = useState(false);

  const loadData = useCallback(async () => {
    setError(null);
    try {
      const [me, eventList, sysConfig] = await Promise.all([
        authService.getMe(),
        eventsService.list(),
        authService.getSystemConfig().catch(() => null)
      ]);
      setUser(me);
      setEvents(eventList);
      setConfig(sysConfig);
    } catch (err) {
      if (err instanceof ApiClientError && err.status === 401) {
        router.replace("/login");
        return;
      }
      setError(
        err instanceof ApiClientError
          ? err.message
          : "Unable to load dashboard. Verify that the API and PostgreSQL are running."
      );
    } finally {
      setLoading(false);
    }
  }, [router]);

  useEffect(() => {
    void loadData();
  }, [loadData]);

  async function handleConnectDrive() {
    setConnectingDrive(true);
    setError(null);
    try {
      const { authorizationUrl } = await googleDriveService.startConnect();
      window.location.assign(authorizationUrl);
    } catch (err) {
      setError(err instanceof ApiClientError ? err.message : "Could not start Google Drive connection.");
      setConnectingDrive(false);
    }
  }

  async function handleDisconnectDrive() {
    setDisconnecting(true);
    try {
      await googleDriveService.disconnect();
      setConfirmDisconnectOpen(false);
      await loadData();
    } catch (err) {
      setError(err instanceof ApiClientError ? err.message : "Could not disconnect Google Drive.");
    } finally {
      setDisconnecting(false);
    }
  }

  if (loading) {
    return (
      <main className="mx-auto max-w-6xl px-4 py-16 text-sm text-[var(--ink-muted)] sm:px-6">
        Loading your dashboard…
      </main>
    );
  }

  if (!user) {
    return (
      <main className="mx-auto max-w-xl px-4 py-16 sm:px-6">
        <div role="alert" className="rounded-2xl border border-red-200 bg-red-50 p-6 text-sm text-red-800">
          <p className="font-semibold">Could not load dashboard</p>
          <p className="mt-1">{error ?? "Please sign in again."}</p>
          <Link href="/login" className="mt-4 inline-block font-medium underline">
            Go to sign in
          </Link>
        </div>
      </main>
    );
  }

  const drive = user.googleDrive;
  const isDriveConnected = drive?.status === "Connected";

  return (
    <>
      <DashboardHeader user={user} />

      <main className="mx-auto max-w-6xl px-4 py-10 sm:px-6">
        <div className="flex flex-wrap items-center justify-between gap-4">
          <div>
            <h1 className="text-2xl font-semibold tracking-tight">Your events</h1>
            <p className="mt-1 text-sm text-[var(--ink-muted)]">
              Create an event, share its QR code, and collect guest photos straight in your Google Drive.
            </p>
          </div>
          <Link
            href="/dashboard/events/new"
            className="inline-flex items-center gap-2 rounded-full bg-[var(--ink)] px-5 py-2.5 text-sm font-medium text-white transition hover:bg-stone-700"
          >
            <Plus className="h-4 w-4" aria-hidden="true" />
            New event
          </Link>
        </div>

        {driveQueryStatus === "connected" && (
          <div role="status" className="mt-6 rounded-xl border border-emerald-200 bg-emerald-50 px-4 py-3 text-sm text-emerald-900">
            Google Drive connected successfully. Events can now be activated to accept guest uploads.
          </div>
        )}

        {driveQueryStatus === "error" && (
          <div role="alert" className="mt-6 rounded-xl border border-red-200 bg-red-50 px-4 py-3 text-sm text-red-800">
            Could not connect Google Drive ({driveQueryReason ?? "unknown_error"}). Please try again.
          </div>
        )}

        {error && (
          <div role="alert" className="mt-6 rounded-xl border border-red-200 bg-red-50 px-4 py-3 text-sm text-red-800">
            {error}
          </div>
        )}

        <section
          className={`mt-6 rounded-2xl border p-5 sm:p-6 ${
            isDriveConnected
              ? "border-emerald-200 bg-[var(--surface)]"
              : "border-amber-200 bg-amber-50/70"
          }`}
        >
          <div className="flex flex-col gap-4 sm:flex-row sm:items-center sm:justify-between">
            <div className="flex items-start gap-3">
              <div
                className={`flex h-10 w-10 shrink-0 items-center justify-center rounded-xl ${
                  isDriveConnected
                    ? "bg-emerald-50 text-emerald-700"
                    : "bg-white text-[var(--accent)] shadow-xs"
                }`}
              >
                {isDriveConnected ? (
                  <CheckCircle2 className="h-5 w-5" aria-hidden="true" />
                ) : (
                  <HardDrive className="h-5 w-5" aria-hidden="true" />
                )}
              </div>
              <div>
                <div className="flex flex-wrap items-center gap-2">
                  <h2 className="text-sm font-semibold">
                    {isDriveConnected ? "Google Drive connected" : "Connect Google Drive to start collecting photos"}
                  </h2>
                  {config?.storage.googleDriveMode === "mock" && (
                    <span className="rounded-full border border-stone-300 bg-stone-100 px-2 py-0.5 text-[11px] font-medium text-stone-700">
                      Local mock mode
                    </span>
                  )}
                </div>
                <p className="mt-1 text-sm text-[var(--ink-muted)]">
                  {isDriveConnected
                    ? `Originals are saved under EveryPOV/ in ${drive.googleAccountEmail}.`
                    : "Required before any event can go live. EveryPOV uses the least-privilege drive.file scope so we only access folders we create."}
                </p>
              </div>
            </div>

            <div className="flex shrink-0 items-center gap-2.5">
              {isDriveConnected ? (
                <button
                  type="button"
                  onClick={() => setConfirmDisconnectOpen(true)}
                  className="rounded-full border border-[var(--border)] bg-white px-4 py-2 text-sm font-medium text-[var(--ink)] transition hover:bg-[var(--surface-muted)]"
                >
                  Disconnect
                </button>
              ) : (
                <button
                  type="button"
                  disabled={connectingDrive}
                  onClick={handleConnectDrive}
                  className="rounded-full bg-[var(--ink)] px-5 py-2 text-sm font-medium text-white transition hover:bg-stone-700 disabled:opacity-60"
                >
                  {connectingDrive ? "Connecting…" : "Connect Google Drive"}
                </button>
              )}
            </div>
          </div>
        </section>

        <section className="mt-10">
          {events.length === 0 ? (
            <div className="rounded-2xl border border-dashed border-[var(--border)] bg-[var(--surface)] px-6 py-14 text-center">
              <p className="text-base font-medium">No events yet</p>
              <p className="mt-1.5 text-sm text-[var(--ink-muted)]">
                Create your first event to generate a shareable link and prepare your Google Drive folder.
              </p>
              <Link
                href="/dashboard/events/new"
                className="mt-6 inline-flex items-center gap-2 rounded-full bg-[var(--ink)] px-5 py-2.5 text-sm font-medium text-white transition hover:bg-stone-700"
              >
                <Plus className="h-4 w-4" aria-hidden="true" />
                Create your first event
              </Link>
            </div>
          ) : (
            <div className="grid gap-4 md:grid-cols-2 lg:grid-cols-3">
              {events.map((ev) => (
                <article
                  key={ev.id}
                  className="flex flex-col rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-5 shadow-xs transition hover:border-stone-300"
                >
                  <div className="flex items-start justify-between gap-3">
                    <div className="min-w-0">
                      <Link
                        href={`/dashboard/events/${ev.id}`}
                        className="block truncate text-base font-semibold tracking-tight hover:text-[var(--accent)]"
                      >
                        {ev.name}
                      </Link>
                      <p className="mt-0.5 text-xs font-medium tracking-wide text-[var(--ink-muted)] uppercase">
                        {ev.accessCode}
                      </p>
                    </div>
                    <EventStatusBadge status={ev.status} />
                  </div>

                  <dl className="mt-4 space-y-1.5 text-sm text-[var(--ink-muted)]">
                    <div className="flex items-center gap-2">
                      <Calendar className="h-3.5 w-3.5 shrink-0" aria-hidden="true" />
                      <dd>{new Date(ev.eventDate).toLocaleDateString(undefined, { dateStyle: "medium" })}</dd>
                    </div>
                    <div className="flex items-center gap-4 pt-1">
                      <span className="inline-flex items-center gap-1.5">
                        <ImageIcon className="h-3.5 w-3.5" aria-hidden="true" />
                        {ev.photoCount} photos
                      </span>
                      <span className="inline-flex items-center gap-1.5">
                        <Users className="h-3.5 w-3.5" aria-hidden="true" />
                        {ev.participantCount} guests
                      </span>
                    </div>
                  </dl>

                  <div className="mt-5 flex items-center justify-between border-t border-[var(--border)] pt-4 text-sm">
                    <Link
                      href={`/dashboard/events/${ev.id}`}
                      className="font-medium text-[var(--accent)] hover:text-[var(--accent-hover)]"
                    >
                      Manage event
                    </Link>
                    <Link
                      href={`/e/${ev.accessCode}`}
                      target="_blank"
                      rel="noopener noreferrer"
                      className="inline-flex items-center gap-1 text-[var(--ink-muted)] hover:text-[var(--ink)]"
                    >
                      Guest view
                      <ExternalLink className="h-3.5 w-3.5" aria-hidden="true" />
                    </Link>
                  </div>
                </article>
              ))}
            </div>
          )}
        </section>
      </main>

      <ConfirmDialog
        open={confirmDisconnectOpen}
        title="Disconnect Google Drive?"
        description="Active events will stop accepting new guest uploads until Google Drive is reconnected. Existing photos already saved inside your Drive are not deleted."
        confirmLabel="Disconnect Drive"
        destructive
        busy={disconnecting}
        onConfirm={handleDisconnectDrive}
        onCancel={() => setConfirmDisconnectOpen(false)}
      />
    </>
  );
}

export default function DashboardPage() {
  return (
    <Suspense
      fallback={
        <main className="mx-auto max-w-6xl px-4 py-16 text-sm text-[var(--ink-muted)] sm:px-6">
          Loading your dashboard…
        </main>
      }
    >
      <DashboardInner />
    </Suspense>
  );
}
