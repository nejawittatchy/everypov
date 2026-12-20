"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useEffect, useState, type FormEvent } from "react";
import { ArrowLeft } from "lucide-react";
import { DashboardHeader } from "@/components/dashboard/DashboardHeader";
import { authService } from "@/services/auth";
import { eventsService } from "@/services/events";
import { ApiClientError } from "@/services/api/client";
import type { EventVisibility, UserProfileDto } from "@/types/api";

function toLocalDateTimeInput(date: Date): string {
  const pad = (n: number) => String(n).padStart(2, "0");
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}`;
}

export default function NewEventPage() {
  const router = useRouter();
  const [user, setUser] = useState<UserProfileDto | null>(null);
  const [loading, setLoading] = useState(true);
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const defaultEventDate = new Date(Date.now() + 24 * 60 * 60 * 1000);
  const defaultCloseDate = new Date(Date.now() + 7 * 24 * 60 * 60 * 1000);

  const [name, setName] = useState("");
  const [description, setDescription] = useState("");
  const [eventDate, setEventDate] = useState(toLocalDateTimeInput(defaultEventDate));
  const [uploadEndsAt, setUploadEndsAt] = useState(toLocalDateTimeInput(defaultCloseDate));
  const [location, setLocation] = useState("");
  const [visibility, setVisibility] = useState<EventVisibility>("Unlisted");
  const [password, setPassword] = useState("");
  const [activateImmediately, setActivateImmediately] = useState(true);

  const [allowUploads, setAllowUploads] = useState(true);
  const [allowGalleryViewing, setAllowGalleryViewing] = useState(true);
  const [allowDownloads, setAllowDownloads] = useState(false);
  const [allowAnonymousDisplay, setAllowAnonymousDisplay] = useState(true);
  const [allowMultipleUploads, setAllowMultipleUploads] = useState(true);
  const [requireDisplayName, setRequireDisplayName] = useState(false);

  useEffect(() => {
    authService
      .getMe()
      .then((me) => {
        setUser(me);
        setActivateImmediately(me.googleDrive?.status === "Connected");
      })
      .catch((err) => {
        if (err instanceof ApiClientError && err.status === 401) {
          router.replace("/login");
          return;
        }
        setError("Could not load your account.");
      })
      .finally(() => setLoading(false));
  }, [router]);

  async function handleSubmit(e: FormEvent) {
    e.preventDefault();
    setError(null);
    setSubmitting(true);
    try {
      const tz = Intl.DateTimeFormat().resolvedOptions().timeZone || "UTC";
      const created = await eventsService.create({
        name: name.trim(),
        description: description.trim() || null,
        eventDate: new Date(eventDate).toISOString(),
        timeZoneId: tz,
        location: location.trim() || null,
        visibility,
        uploadEndsAt: new Date(uploadEndsAt).toISOString(),
        password: password || null,
        activateImmediately,
        permissions: {
          allowUploads,
          allowGalleryViewing,
          allowDownloads,
          allowAnonymousDisplay,
          requireApproval: false,
          allowMultipleUploads,
          requireDisplayName
        }
      });
      router.push(`/dashboard/events/${created.id}`);
    } catch (err) {
      setError(err instanceof ApiClientError ? err.message : "Could not create event.");
    } finally {
      setSubmitting(false);
    }
  }

  if (loading || !user) {
    return (
      <main className="mx-auto max-w-3xl px-4 py-16 text-sm text-[var(--ink-muted)] sm:px-6">
        {loading ? "Loading…" : error ?? "Redirecting…"}
      </main>
    );
  }

  const driveConnected = user.googleDrive?.status === "Connected";

  return (
    <>
      <DashboardHeader user={user} />
      <main className="mx-auto max-w-3xl px-4 py-10 sm:px-6">
        <Link
          href="/dashboard"
          className="inline-flex items-center gap-1.5 text-sm text-[var(--ink-muted)] hover:text-[var(--ink)]"
        >
          <ArrowLeft className="h-4 w-4" aria-hidden="true" />
          Back to events
        </Link>

        <h1 className="mt-4 text-2xl font-semibold tracking-tight">Create a new event</h1>
        <p className="mt-1 text-sm text-[var(--ink-muted)]">
          Keep it simple — you can adjust permissions, passwords, and dates anytime.
        </p>

        <form onSubmit={handleSubmit} className="mt-8 space-y-6 rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-6 shadow-xs sm:p-8">
          {error && (
            <div role="alert" className="rounded-xl border border-red-200 bg-red-50 px-4 py-3 text-sm text-red-800">
              {error}
            </div>
          )}

          <div>
            <label htmlFor="event-name" className="block text-sm font-medium">
              Event name
            </label>
            <input
              id="event-name"
              type="text"
              required
              maxLength={200}
              value={name}
              onChange={(e) => setName(e.target.value)}
              placeholder="Maya & Arjun's Wedding"
              className="field-input mt-1.5 block w-full rounded-xl border border-[var(--border)] bg-white px-3.5 py-2.5 text-sm focus:border-[var(--accent)] focus:outline-none"
            />
          </div>

          <div>
            <label htmlFor="event-description" className="block text-sm font-medium">
              Short description <span className="font-normal text-[var(--ink-muted)]">(optional)</span>
            </label>
            <textarea
              id="event-description"
              rows={3}
              maxLength={2000}
              value={description}
              onChange={(e) => setDescription(e.target.value)}
              placeholder="Drop your favorite candid shots from the day!"
              className="mt-1.5 block w-full rounded-xl border border-[var(--border)] bg-white px-3.5 py-2.5 text-sm focus:border-[var(--accent)] focus:outline-none"
            />
          </div>

          <div className="grid gap-4 sm:grid-cols-2">
            <div>
              <label htmlFor="event-date" className="block text-sm font-medium">
                Event date &amp; time
              </label>
              <input
                id="event-date"
                type="datetime-local"
                required
                value={eventDate}
                onChange={(e) => setEventDate(e.target.value)}
                className="mt-1.5 block w-full rounded-xl border border-[var(--border)] bg-white px-3.5 py-2.5 text-sm focus:border-[var(--accent)] focus:outline-none"
              />
            </div>
            <div>
              <label htmlFor="upload-ends-at" className="block text-sm font-medium">
                Upload closing date
              </label>
              <input
                id="upload-ends-at"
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
              <label htmlFor="event-location" className="block text-sm font-medium">
                Location <span className="font-normal text-[var(--ink-muted)]">(optional)</span>
              </label>
              <input
                id="event-location"
                type="text"
                maxLength={300}
                value={location}
                onChange={(e) => setLocation(e.target.value)}
                placeholder="City or venue"
                className="mt-1.5 block w-full rounded-xl border border-[var(--border)] bg-white px-3.5 py-2.5 text-sm focus:border-[var(--accent)] focus:outline-none"
              />
            </div>
            <div>
              <label htmlFor="event-visibility" className="block text-sm font-medium">
                Visibility
              </label>
              <select
                id="event-visibility"
                value={visibility}
                onChange={(e) => setVisibility(e.target.value as EventVisibility)}
                className="mt-1.5 block w-full rounded-xl border border-[var(--border)] bg-white px-3.5 py-2.5 text-sm focus:border-[var(--accent)] focus:outline-none"
              >
                <option value="Unlisted">Unlisted (anyone with link/QR)</option>
                <option value="Private">Private (invitation required)</option>
              </select>
            </div>
          </div>

          <div>
            <label htmlFor="event-password" className="block text-sm font-medium">
              Optional event password
            </label>
            <input
              id="event-password"
              type="password"
              autoComplete="new-password"
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              placeholder="Leave blank for link-only access"
              className="mt-1.5 block w-full rounded-xl border border-[var(--border)] bg-white px-3.5 py-2.5 text-sm focus:border-[var(--accent)] focus:outline-none"
            />
          </div>

          <fieldset className="space-y-3 border-t border-[var(--border)] pt-5">
            <legend className="text-sm font-semibold">Guest permissions</legend>
            {[
              { label: "Allow photo uploads", checked: allowUploads, set: setAllowUploads },
              { label: "Allow guests to view gallery", checked: allowGalleryViewing, set: setAllowGalleryViewing },
              { label: "Allow guests to download originals", checked: allowDownloads, set: setAllowDownloads },
              { label: "Allow multiple photos per upload", checked: allowMultipleUploads, set: setAllowMultipleUploads },
              { label: "Allow anonymous guest display", checked: allowAnonymousDisplay, set: setAllowAnonymousDisplay },
              { label: "Require guest display name", checked: requireDisplayName, set: setRequireDisplayName }
            ].map((item) => (
              <label key={item.label} className="flex items-center gap-3 text-sm text-[var(--ink)]">
                <input
                  type="checkbox"
                  checked={item.checked}
                  onChange={(e) => item.set(e.target.checked)}
                  className="h-4 w-4 rounded border-stone-300 accent-[var(--accent)]"
                />
                {item.label}
              </label>
            ))}
          </fieldset>

          <div className="border-t border-[var(--border)] pt-5">
            <label className={`flex items-start gap-3 text-sm ${!driveConnected ? "text-[var(--ink-muted)]" : ""}`}>
              <input
                type="checkbox"
                disabled={!driveConnected}
                checked={driveConnected && activateImmediately}
                onChange={(e) => setActivateImmediately(e.target.checked)}
                className="mt-0.5 h-4 w-4 rounded border-stone-300 accent-[var(--accent)]"
              />
              <span>
                <span className="font-medium">Activate immediately</span>
                <span className="block text-xs text-[var(--ink-muted)]">
                  {driveConnected
                    ? "Creates the Google Drive folder right away and opens uploads."
                    : "Connect Google Drive on the dashboard first; this event will be saved as a Draft."}
                </span>
              </span>
            </label>
          </div>

          <div className="flex flex-wrap justify-end gap-3 pt-2">
            <Link
              href="/dashboard"
              className="rounded-full border border-[var(--border)] px-5 py-2.5 text-sm font-medium text-[var(--ink)] transition hover:bg-[var(--surface-muted)]"
            >
              Cancel
            </Link>
            <button
              type="submit"
              disabled={submitting}
              className="rounded-full bg-[var(--ink)] px-6 py-2.5 text-sm font-medium text-white transition hover:bg-stone-700 disabled:opacity-60"
            >
              {submitting ? "Creating…" : "Create event"}
            </button>
          </div>
        </form>
      </main>
    </>
  );
}
