"use client";

import Link from "next/link";
import { useEffect, useState, type FormEvent } from "react";
import { Calendar, Camera, Images, Lock, LogOut, MapPin, ShieldCheck, Upload } from "lucide-react";
import { participantsService } from "@/services/participants";
import { ApiClientError } from "@/services/api/client";
import type { GuestSessionDto, PublicEventInfoDto } from "@/types/api";

interface GuestEventGateProps {
  event: PublicEventInfoDto;
  initialInviteToken?: string;
}

export function GuestEventGate({ event, initialInviteToken = "" }: GuestEventGateProps) {
  const [session, setSession] = useState<GuestSessionDto | null>(null);
  const [checkingSession, setCheckingSession] = useState(true);
  const [displayName, setDisplayName] = useState("");
  const [password, setPassword] = useState("");
  const [invitationToken, setInvitationToken] = useState(initialInviteToken);
  const [consentAccepted, setConsentAccepted] = useState(false);
  const [inviteStatus, setInviteStatus] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);

  useEffect(() => {
    participantsService
      .getGuestSessionByCode(event.accessCode)
      .then((existing) => setSession(existing))
      .catch(() => setSession(null))
      .finally(() => setCheckingSession(false));
  }, [event.accessCode]);

  useEffect(() => {
    if (!initialInviteToken) return;
    participantsService
      .validateInvitation(initialInviteToken)
      .then((res) => {
        if (!res.valid) {
          setInviteStatus(res.reason ?? "This invitation link is not valid.");
        }
      })
      .catch(() => null);
  }, [initialInviteToken]);

  async function handleJoin(e: FormEvent) {
    e.preventDefault();
    setError(null);
    setSubmitting(true);
    try {
      const joined = await participantsService.joinByCode(event.accessCode, {
        displayName: displayName.trim() || null,
        password: password || null,
        invitationToken: invitationToken.trim() || null,
        consentAccepted
      });
      setSession(joined);
    } catch (err) {
      setError(err instanceof ApiClientError ? err.message : "Could not enter event right now.");
    } finally {
      setSubmitting(false);
    }
  }

  async function handleLeave() {
    if (!session) return;
    try {
      await participantsService.leaveGuestSession(session.eventId);
    } finally {
      setSession(null);
      setConsentAccepted(false);
    }
  }

  return (
    <div className="rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-6 shadow-xs sm:p-8">
      <div className="text-center">
        <div className="mx-auto flex h-12 w-12 items-center justify-center rounded-2xl bg-[var(--surface-muted)] text-[var(--accent)]">
          <Camera className="h-6 w-6" aria-hidden="true" />
        </div>
        <p className="mt-4 text-xs font-medium tracking-wider text-[var(--ink-muted)] uppercase">
          {event.accessCode}
        </p>
        <h1 className="mt-1.5 text-2xl font-semibold tracking-tight">{event.name}</h1>
        {event.description && (
          <p className="mt-2 text-sm text-[var(--ink-muted)]">{event.description}</p>
        )}

        <dl className="mt-4 flex flex-wrap items-center justify-center gap-x-4 gap-y-2 text-xs text-[var(--ink-muted)]">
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
              <dd>Password protected</dd>
            </div>
          )}
        </dl>
      </div>

      {checkingSession ? (
        <p className="mt-8 text-center text-sm text-[var(--ink-muted)]">Checking event access…</p>
      ) : session ? (
        <div className="mt-8 space-y-3">
          <div className="rounded-xl border border-emerald-200 bg-emerald-50 px-4 py-3 text-center text-sm text-emerald-900">
            Checked in as{" "}
            <strong className="font-semibold">{session.displayName ?? "Guest"}</strong>
          </div>

          {session.acceptsContributionsNow && session.permissions.allowUploads ? (
            <Link
              href={`/e/${event.accessCode}/upload`}
              className="flex w-full items-center justify-center gap-2 rounded-full bg-[var(--ink)] px-5 py-3 text-sm font-medium text-white transition hover:bg-stone-700"
            >
              <Upload className="h-4 w-4" aria-hidden="true" />
              Capture or upload photos
            </Link>
          ) : (
            <p className="rounded-xl border border-[var(--border)] bg-[var(--bg)] p-3 text-center text-xs text-[var(--ink-muted)]">
              {event.status === "Draft"
                ? "This event is not open for uploads yet."
                : "Uploads are currently closed for this event."}
            </p>
          )}

          {(session.permissions.allowGalleryViewing || session.role === "Organiser") && (
            <Link
              href={`/e/${event.accessCode}/gallery`}
              className="flex w-full items-center justify-center gap-2 rounded-full border border-[var(--border)] bg-white px-5 py-3 text-sm font-medium text-[var(--ink)] transition hover:bg-[var(--surface-muted)]"
            >
              <Images className="h-4 w-4" aria-hidden="true" />
              Open event gallery
            </Link>
          )}

          {session.role === "Guest" && (
            <button
              type="button"
              onClick={handleLeave}
              className="mt-2 flex w-full items-center justify-center gap-1.5 py-2 text-xs font-medium text-[var(--ink-muted)] hover:text-[var(--ink)]"
            >
              <LogOut className="h-3.5 w-3.5" aria-hidden="true" />
              Leave event on this device
            </button>
          )}
        </div>
      ) : (
        <form onSubmit={handleJoin} className="mt-7 space-y-4">
          {inviteStatus && (
            <div role="alert" className="rounded-xl border border-amber-200 bg-amber-50 px-3.5 py-2.5 text-sm text-amber-900">
              {inviteStatus}
            </div>
          )}
          {error && (
            <div role="alert" className="rounded-xl border border-red-200 bg-red-50 px-3.5 py-2.5 text-sm text-red-800">
              {error}
            </div>
          )}

          <div>
            <label htmlFor="guest-display-name" className="block text-sm font-medium">
              Display name{" "}
              {!event.requiresDisplayName && (
                <span className="font-normal text-[var(--ink-muted)]">(optional)</span>
              )}
            </label>
            <input
              id="guest-display-name"
              type="text"
              required={event.requiresDisplayName}
              maxLength={120}
              autoComplete="nickname"
              value={displayName}
              onChange={(e) => setDisplayName(e.target.value)}
              placeholder={event.requiresDisplayName ? "Your name" : "Guest"}
              className="field-input mt-1.5 block w-full rounded-xl border border-[var(--border)] bg-white px-3.5 py-2.5 text-sm focus:border-[var(--accent)] focus:outline-none"
            />
          </div>

          {event.requiresPassword && (
            <div>
              <label htmlFor="guest-event-password" className="block text-sm font-medium">
                Event password
              </label>
              <input
                id="guest-event-password"
                type="password"
                required
                value={password}
                onChange={(e) => setPassword(e.target.value)}
                className="field-input mt-1.5 block w-full rounded-xl border border-[var(--border)] bg-white px-3.5 py-2.5 text-sm focus:border-[var(--accent)] focus:outline-none"
              />
            </div>
          )}

          {event.visibility === "Private" && (
            <div>
              <label htmlFor="guest-invite-token" className="block text-sm font-medium">
                Invitation token
              </label>
              <input
                id="guest-invite-token"
                type="text"
                required
                value={invitationToken}
                onChange={(e) => setInvitationToken(e.target.value)}
                placeholder="Paste invitation token"
                className="field-input mt-1.5 block w-full rounded-xl border border-[var(--border)] bg-white px-3.5 py-2.5 font-mono text-xs focus:border-[var(--accent)] focus:outline-none"
              />
            </div>
          )}

          <div className="rounded-xl border border-[var(--border)] bg-[var(--bg)] p-3.5 text-xs leading-relaxed text-[var(--ink-muted)]">
            <p className="flex items-center gap-1.5 font-medium text-[var(--ink)]">
              <ShieldCheck className="h-3.5 w-3.5 text-[var(--accent)]" aria-hidden="true" />
              Privacy &amp; participation
            </p>
            <p className="mt-1">
              Original photos you upload are saved directly to the organiser&apos;s Google Drive.
              {event.allowsGalleryViewing
                ? " Approved photos are visible to permitted event participants."
                : " Only the organiser can view uploaded photos."}
              {event.allowsDownloads
                ? " Downloads are enabled by the organiser."
                : " Guest downloads are disabled."}
            </p>
          </div>

          <label className="flex items-start gap-2.5 text-xs text-[var(--ink)]">
            <input
              type="checkbox"
              required
              checked={consentAccepted}
              onChange={(e) => setConsentAccepted(e.target.checked)}
              className="mt-0.5 h-4 w-4 accent-[var(--accent)]"
            />
            <span>I agree to the event participation rules and privacy notice above.</span>
          </label>

          <button
            type="submit"
            disabled={submitting}
            className="w-full rounded-full bg-[var(--ink)] px-5 py-3 text-sm font-medium text-white transition hover:bg-stone-700 disabled:opacity-60"
          >
            {submitting ? "Entering event…" : "Enter event"}
          </button>
        </form>
      )}
    </div>
  );
}
