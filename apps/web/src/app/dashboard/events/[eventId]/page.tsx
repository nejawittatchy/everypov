"use client";

import Link from "next/link";
import { useParams, useRouter } from "next/navigation";
import { useCallback, useEffect, useState, type FormEvent } from "react";
import {
  ArrowLeft,
  Check,
  Copy,
  ExternalLink,
  HardDrive,
  Trash2
} from "lucide-react";
import { ConfirmDialog } from "@/components/common/ConfirmDialog";
import { DashboardHeader } from "@/components/dashboard/DashboardHeader";
import { EventStatusBadge } from "@/components/events/EventStatusBadge";
import { authService } from "@/services/auth";
import { eventsService } from "@/services/events";
import { ApiClientError } from "@/services/api/client";
import type { EventDetailDto, EventPermissionsDto, EventVisibility, UserProfileDto } from "@/types/api";

function toLocalDateTimeInput(iso: string): string {
  const date = new Date(iso);
  const pad = (n: number) => String(n).padStart(2, "0");
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}`;
}

export default function EventDetailPage() {
  const params = useParams<{ eventId: string }>();
  const router = useRouter();
  const eventId = params.eventId;

  const [user, setUser] = useState<UserProfileDto | null>(null);
  const [event, setEvent] = useState<EventDetailDto | null>(null);
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [actionBusy, setActionBusy] = useState(false);
  const [copied, setCopied] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);
  const [deleteDialogOpen, setDeleteDialogOpen] = useState(false);

  const [name, setName] = useState("");
  const [description, setDescription] = useState("");
  const [eventDate, setEventDate] = useState("");
  const [uploadEndsAt, setUploadEndsAt] = useState("");
  const [location, setLocation] = useState("");
  const [visibility, setVisibility] = useState<EventVisibility>("Unlisted");
  const [newPassword, setNewPassword] = useState("");
  const [clearPassword, setClearPassword] = useState(false);
  const [permissions, setPermissions] = useState<EventPermissionsDto>({
    allowUploads: true,
    allowGalleryViewing: true,
    allowDownloads: false,
    allowAnonymousDisplay: true,
    requireApproval: false,
    allowMultipleUploads: true,
    requireDisplayName: false
  });

  const hydrateForm = (detail: EventDetailDto) => {
    setEvent(detail);
    setName(detail.name);
    setDescription(detail.description ?? "");
    setEventDate(toLocalDateTimeInput(detail.eventDate));
    setUploadEndsAt(toLocalDateTimeInput(detail.uploadEndsAt));
    setLocation(detail.location ?? "");
    setVisibility(detail.visibility);
    setPermissions(detail.permissions);
    setNewPassword("");
    setClearPassword(false);
  };

  const loadData = useCallback(async () => {
    try {
      const [me, detail] = await Promise.all([authService.getMe(), eventsService.get(eventId)]);
      setUser(me);
      hydrateForm(detail);
    } catch (err) {
      if (err instanceof ApiClientError && err.status === 401) {
        router.replace("/login");
        return;
      }
      setError(err instanceof ApiClientError ? err.message : "Could not load event.");
    } finally {
      setLoading(false);
    }
  }, [eventId, router]);

  useEffect(() => {
    void loadData();
  }, [loadData]);

  async function handleSave(e: FormEvent) {
    e.preventDefault();
    if (!event) return;
    setSaving(true);
    setError(null);
    setNotice(null);
    try {
      const updated = await eventsService.update(event.id, {
        name: name.trim(),
        description: description.trim() || null,
        eventDate: new Date(eventDate).toISOString(),
        timeZoneId: event.timeZoneId,
        location: location.trim() || null,
        visibility,
        uploadEndsAt: new Date(uploadEndsAt).toISOString(),
        clearPassword,
        newPassword: newPassword || null,
        permissions
      });
      hydrateForm(updated);
      setNotice("Event settings saved.");
    } catch (err) {
      setError(err instanceof ApiClientError ? err.message : "Could not save changes.");
    } finally {
      setSaving(false);
    }
  }

  async function runLifecycle(action: "activate" | "close" | "reopen") {
    if (!event) return;
    setActionBusy(true);
    setError(null);
    setNotice(null);
    try {
      const updated =
        action === "activate"
          ? await eventsService.activate(event.id)
          : action === "close"
            ? await eventsService.close(event.id)
            : await eventsService.reopen(event.id);
      hydrateForm(updated);
      setNotice(
        action === "activate"
          ? "Event is now live and accepting uploads."
          : action === "close"
            ? "Event closed — new uploads are stopped."
            : "Event reopened."
      );
    } catch (err) {
      setError(err instanceof ApiClientError ? err.message : `Could not ${action} event.`);
    } finally {
      setActionBusy(false);
    }
  }

  async function handleDelete() {
    if (!event) return;
    setActionBusy(true);
    try {
      await eventsService.delete(event.id);
      setDeleteDialogOpen(false);
      router.push("/dashboard");
    } catch (err) {
      setError(err instanceof ApiClientError ? err.message : "Could not delete event.");
      setActionBusy(false);
    }
  }

  async function handleCopyLink() {
    if (!event) return;
    await navigator.clipboard.writeText(event.shareUrl);
    setCopied(true);
    setTimeout(() => setCopied(false), 2000);
  }

  if (loading || !user) {
    return (
      <main className="mx-auto max-w-4xl px-4 py-16 text-sm text-[var(--ink-muted)] sm:px-6">
        {loading ? "Loading event…" : error ?? "Redirecting…"}
      </main>
    );
  }

  if (!event) {
    return (
      <>
        <DashboardHeader user={user} />
        <main className="mx-auto max-w-4xl px-4 py-16 sm:px-6">
          <div role="alert" className="rounded-2xl border border-red-200 bg-red-50 p-6 text-sm text-red-800">
            {error ?? "Event not found."}
          </div>
          <Link href="/dashboard" className="mt-4 inline-flex items-center gap-1.5 text-sm font-medium text-[var(--accent)]">
            <ArrowLeft className="h-4 w-4" aria-hidden="true" />
            Back to events
          </Link>
        </main>
      </>
    );
  }

  return (
    <>
      <DashboardHeader user={user} />
      <main className="mx-auto max-w-4xl px-4 py-10 sm:px-6">
        <Link
          href="/dashboard"
          className="inline-flex items-center gap-1.5 text-sm text-[var(--ink-muted)] hover:text-[var(--ink)]"
        >
          <ArrowLeft className="h-4 w-4" aria-hidden="true" />
          Back to events
        </Link>

        <div className="mt-4 flex flex-wrap items-start justify-between gap-4">
          <div>
            <div className="flex flex-wrap items-center gap-2.5">
              <h1 className="text-2xl font-semibold tracking-tight">{event.name}</h1>
              <EventStatusBadge status={event.status} />
            </div>
            <p className="mt-1 text-sm text-[var(--ink-muted)]">
              Code <span className="font-mono font-medium text-[var(--ink)]">{event.accessCode}</span> ·{" "}
              {event.photoCount} photos · {event.participantCount} guests
            </p>
          </div>

          <div className="flex flex-wrap items-center gap-2">
            {event.status === "Draft" && (
              <button
                type="button"
                disabled={actionBusy}
                onClick={() => runLifecycle("activate")}
                className="rounded-full bg-[var(--ink)] px-5 py-2 text-sm font-medium text-white transition hover:bg-stone-700 disabled:opacity-60"
              >
                Activate event
              </button>
            )}
            {event.status === "Active" && (
              <button
                type="button"
                disabled={actionBusy}
                onClick={() => runLifecycle("close")}
                className="rounded-full border border-[var(--border)] bg-white px-4 py-2 text-sm font-medium transition hover:bg-[var(--surface-muted)] disabled:opacity-60"
              >
                Close uploads
              </button>
            )}
            {event.status === "Closed" && (
              <button
                type="button"
                disabled={actionBusy}
                onClick={() => runLifecycle("reopen")}
                className="rounded-full bg-[var(--ink)] px-5 py-2 text-sm font-medium text-white transition hover:bg-stone-700 disabled:opacity-60"
              >
                Reopen uploads
              </button>
            )}
          </div>
        </div>

        {notice && (
          <div role="status" className="mt-6 rounded-xl border border-emerald-200 bg-emerald-50 px-4 py-3 text-sm text-emerald-900">
            {notice}
          </div>
        )}

        {error && (
          <div role="alert" className="mt-6 rounded-xl border border-red-200 bg-red-50 px-4 py-3 text-sm text-red-800">
            {error}
          </div>
        )}

        <div className="mt-6 grid gap-4 md:grid-cols-2">
          <section className="rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-5">
            <h2 className="text-sm font-semibold">Share link</h2>
            <p className="mt-1 text-xs text-[var(--ink-muted)]">
              QR code download (PNG/SVG) and invitations arrive in Milestone 3 (`EP-009`, `EP-010`).
            </p>
            <div className="mt-3 flex items-center gap-2">
              <input
                type="text"
                readOnly
                value={event.shareUrl}
                aria-label="Event share link"
                className="min-w-0 flex-1 rounded-xl border border-[var(--border)] bg-[var(--bg)] px-3 py-2 font-mono text-xs text-[var(--ink)]"
              />
              <button
                type="button"
                onClick={handleCopyLink}
                className="inline-flex shrink-0 items-center gap-1.5 rounded-xl border border-[var(--border)] bg-white px-3 py-2 text-xs font-medium hover:bg-[var(--surface-muted)]"
              >
                {copied ? <Check className="h-3.5 w-3.5 text-emerald-700" aria-hidden="true" /> : <Copy className="h-3.5 w-3.5" aria-hidden="true" />}
                {copied ? "Copied" : "Copy"}
              </button>
            </div>
            <Link
              href={`/e/${event.accessCode}`}
              target="_blank"
              rel="noopener noreferrer"
              className="mt-3 inline-flex items-center gap-1 text-xs font-medium text-[var(--accent)] hover:text-[var(--accent-hover)]"
            >
              Open guest page
              <ExternalLink className="h-3 w-3" aria-hidden="true" />
            </Link>
          </section>

          <section className="rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-5">
            <div className="flex items-start gap-3">
              <HardDrive className="mt-0.5 h-5 w-5 shrink-0 text-[var(--accent)]" aria-hidden="true" />
              <div>
                <h2 className="text-sm font-semibold">Google Drive storage</h2>
                <p className="mt-1 text-sm text-[var(--ink-muted)]">
                  {event.driveConnected
                    ? `Connected to ${event.driveAccountEmail ?? "your Google Drive"}. ${
                        event.hasDriveFolder
                          ? "Event folder is ready."
                          : "Event folder will be created on activation."
                      }`
                    : "Not connected yet. Connect Google Drive from the dashboard before activating this event."}
                </p>
              </div>
            </div>
          </section>
        </div>

        <form onSubmit={handleSave} className="mt-6 space-y-6 rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-6 shadow-xs">
          <h2 className="text-base font-semibold">Event settings &amp; permissions</h2>

          <div>
            <label htmlFor="edit-name" className="block text-sm font-medium">
              Event name
            </label>
            <input
              id="edit-name"
              type="text"
              required
              maxLength={200}
              value={name}
              onChange={(e) => setName(e.target.value)}
              className="field-input mt-1.5 block w-full rounded-xl border border-[var(--border)] bg-white px-3.5 py-2.5 text-sm focus:border-[var(--accent)] focus:outline-none"
            />
          </div>

          <div>
            <label htmlFor="edit-description" className="block text-sm font-medium">
              Description
            </label>
            <textarea
              id="edit-description"
              rows={3}
              maxLength={2000}
              value={description}
              onChange={(e) => setDescription(e.target.value)}
              className="mt-1.5 block w-full rounded-xl border border-[var(--border)] bg-white px-3.5 py-2.5 text-sm focus:border-[var(--accent)] focus:outline-none"
            />
          </div>

          <div className="grid gap-4 sm:grid-cols-2">
            <div>
              <label htmlFor="edit-date" className="block text-sm font-medium">
                Event date &amp; time
              </label>
              <input
                id="edit-date"
                type="datetime-local"
                required
                value={eventDate}
                onChange={(e) => setEventDate(e.target.value)}
                className="mt-1.5 block w-full rounded-xl border border-[var(--border)] bg-white px-3.5 py-2.5 text-sm focus:border-[var(--accent)] focus:outline-none"
              />
            </div>
            <div>
              <label htmlFor="edit-upload-ends" className="block text-sm font-medium">
                Upload closing date
              </label>
              <input
                id="edit-upload-ends"
                type="datetime-local"
                required
                value={uploadEndsAt}
                onChange={(e) => setUploadEndsAt(e.target.value)}
                className="mt-1.5 block w-full rounded-xl border border-[var(--border)] bg-white px-3.5 py-2.5 text-sm focus:border-[var(--accent)] focus:outline-none"
              />
            </div>
          </div>

          <div className="grid gap-4 sm:grid-cols-2">
            <div>
              <label htmlFor="edit-location" className="block text-sm font-medium">
                Location
              </label>
              <input
                id="edit-location"
                type="text"
                maxLength={300}
                value={location}
                onChange={(e) => setLocation(e.target.value)}
                className="mt-1.5 block w-full rounded-xl border border-[var(--border)] bg-white px-3.5 py-2.5 text-sm focus:border-[var(--accent)] focus:outline-none"
              />
            </div>
            <div>
              <label htmlFor="edit-visibility" className="block text-sm font-medium">
                Visibility
              </label>
              <select
                id="edit-visibility"
                value={visibility}
                onChange={(e) => setVisibility(e.target.value as EventVisibility)}
                className="mt-1.5 block w-full rounded-xl border border-[var(--border)] bg-white px-3.5 py-2.5 text-sm focus:border-[var(--accent)] focus:outline-none"
              >
                <option value="Unlisted">Unlisted (anyone with link/QR)</option>
                <option value="Private">Private (invitation required)</option>
              </select>
            </div>
          </div>

          <div className="space-y-2 border-t border-[var(--border)] pt-5">
            <label htmlFor="edit-password" className="block text-sm font-medium">
              Event password {event.hasPassword ? "(currently protected)" : "(none set)"}
            </label>
            <input
              id="edit-password"
              type="password"
              autoComplete="new-password"
              disabled={clearPassword}
              value={newPassword}
              onChange={(e) => setNewPassword(e.target.value)}
              placeholder={event.hasPassword ? "Enter new password to replace" : "Set optional event password"}
              className="mt-1 block w-full rounded-xl border border-[var(--border)] bg-white px-3.5 py-2.5 text-sm disabled:bg-stone-100"
            />
            {event.hasPassword && (
              <label className="flex items-center gap-2 text-xs text-[var(--ink-muted)]">
                <input
                  type="checkbox"
                  checked={clearPassword}
                  onChange={(e) => setClearPassword(e.target.checked)}
                  className="h-3.5 w-3.5 accent-[var(--accent)]"
                />
                Remove password requirement
              </label>
            )}
          </div>

          <fieldset className="space-y-3 border-t border-[var(--border)] pt-5">
            <legend className="text-sm font-semibold">Guest permissions</legend>
            {(
              [
                ["allowUploads", "Allow photo uploads"],
                ["allowGalleryViewing", "Allow guests to view gallery"],
                ["allowDownloads", "Allow guests to download originals"],
                ["allowMultipleUploads", "Allow multiple photos per upload"],
                ["allowAnonymousDisplay", "Allow anonymous guest display"],
                ["requireDisplayName", "Require guest display name"]
              ] as const
            ).map(([key, label]) => (
              <label key={key} className="flex items-center gap-3 text-sm">
                <input
                  type="checkbox"
                  checked={permissions[key]}
                  onChange={(e) => setPermissions((prev) => ({ ...prev, [key]: e.target.checked }))}
                  className="h-4 w-4 accent-[var(--accent)]"
                />
                {label}
              </label>
            ))}
          </fieldset>

          <div className="flex flex-wrap items-center justify-between gap-3 border-t border-[var(--border)] pt-5">
            <button
              type="button"
              onClick={() => setDeleteDialogOpen(true)}
              className="inline-flex items-center gap-1.5 rounded-full border border-red-200 px-4 py-2 text-sm font-medium text-red-700 transition hover:bg-red-50"
            >
              <Trash2 className="h-4 w-4" aria-hidden="true" />
              Delete event
            </button>
            <button
              type="submit"
              disabled={saving}
              className="rounded-full bg-[var(--ink)] px-6 py-2.5 text-sm font-medium text-white transition hover:bg-stone-700 disabled:opacity-60"
            >
              {saving ? "Saving…" : "Save changes"}
            </button>
          </div>
        </form>
      </main>

      <ConfirmDialog
        open={deleteDialogOpen}
        title={`Delete "${event.name}"?`}
        description="Guest sessions and invitations will be revoked immediately, and background jobs will delete all associated thumbnails and event photos from storage. This cannot be undone."
        confirmLabel="Delete event"
        destructive
        busy={actionBusy}
        onConfirm={handleDelete}
        onCancel={() => setDeleteDialogOpen(false)}
      />
    </>
  );
}
