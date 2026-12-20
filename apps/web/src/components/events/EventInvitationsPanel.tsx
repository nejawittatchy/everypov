"use client";

import { useCallback, useEffect, useState, type FormEvent } from "react";
import { Check, Copy, Link2, Trash2 } from "lucide-react";
import { ConfirmDialog } from "@/components/common/ConfirmDialog";
import { participantsService } from "@/services/participants";
import { ApiClientError } from "@/services/api/client";
import type { CreatedInvitationDto, EventVisibility, InvitationSummaryDto } from "@/types/api";

interface EventInvitationsPanelProps {
  eventId: string;
  visibility: EventVisibility;
}

export function EventInvitationsPanel({ eventId, visibility }: EventInvitationsPanelProps) {
  const [invitations, setInvitations] = useState<InvitationSummaryDto[]>([]);
  const [latestCreated, setLatestCreated] = useState<CreatedInvitationDto | null>(null);
  const [maxUses, setMaxUses] = useState("");
  const [expiresAt, setExpiresAt] = useState("");
  const [creating, setCreating] = useState(false);
  const [copied, setCopied] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [revokeTargetId, setRevokeTargetId] = useState<string | null>(null);
  const [revoking, setRevoking] = useState(false);

  const loadInvitations = useCallback(async () => {
    try {
      const list = await participantsService.listInvitations(eventId);
      setInvitations(list);
    } catch (err) {
      setError(err instanceof ApiClientError ? err.message : "Could not load invitations.");
    }
  }, [eventId]);

  useEffect(() => {
    void loadInvitations();
  }, [loadInvitations]);

  async function handleCreate(e: FormEvent) {
    e.preventDefault();
    setCreating(true);
    setError(null);
    try {
      const created = await participantsService.createInvitation(eventId, {
        maxUses: maxUses.trim() ? Number(maxUses) : null,
        expiresAt: expiresAt ? new Date(expiresAt).toISOString() : null
      });
      setLatestCreated(created);
      setMaxUses("");
      setExpiresAt("");
      await loadInvitations();
    } catch (err) {
      setError(err instanceof ApiClientError ? err.message : "Could not create invitation.");
    } finally {
      setCreating(false);
    }
  }

  async function handleRevoke() {
    if (!revokeTargetId) return;
    setRevoking(true);
    try {
      await participantsService.revokeInvitation(eventId, revokeTargetId);
      setRevokeTargetId(null);
      await loadInvitations();
    } catch (err) {
      setError(err instanceof ApiClientError ? err.message : "Could not revoke invitation.");
    } finally {
      setRevoking(false);
    }
  }

  async function handleCopyInvite() {
    if (!latestCreated) return;
    await navigator.clipboard.writeText(latestCreated.inviteUrl);
    setCopied(true);
    setTimeout(() => setCopied(false), 2000);
  }

  return (
    <section className="rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-6 shadow-xs">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div>
          <h2 className="text-base font-semibold">Invitations</h2>
          <p className="mt-0.5 text-sm text-[var(--ink-muted)]">
            {visibility === "Private"
              ? "Required for guests to enter this private event."
              : "Optional tracked invite links with expiry and usage limits."}
          </p>
        </div>
      </div>

      {error && (
        <div role="alert" className="mt-4 rounded-xl border border-red-200 bg-red-50 px-3.5 py-2.5 text-sm text-red-800">
          {error}
        </div>
      )}

      <form onSubmit={handleCreate} className="mt-4 flex flex-wrap items-end gap-3">
        <div>
          <label htmlFor="invite-max-uses" className="block text-xs font-medium text-[var(--ink-muted)]">
            Max uses (optional)
          </label>
          <input
            id="invite-max-uses"
            type="number"
            min={1}
            max={10000}
            value={maxUses}
            onChange={(e) => setMaxUses(e.target.value)}
            placeholder="Unlimited"
            className="mt-1 w-32 rounded-xl border border-[var(--border)] bg-white px-3 py-2 text-sm"
          />
        </div>
        <div>
          <label htmlFor="invite-expiry" className="block text-xs font-medium text-[var(--ink-muted)]">
            Expires at (optional)
          </label>
          <input
            id="invite-expiry"
            type="datetime-local"
            value={expiresAt}
            onChange={(e) => setExpiresAt(e.target.value)}
            className="mt-1 rounded-xl border border-[var(--border)] bg-white px-3 py-2 text-sm"
          />
        </div>
        <button
          type="submit"
          disabled={creating}
          className="inline-flex items-center gap-1.5 rounded-full bg-[var(--ink)] px-4 py-2 text-sm font-medium text-white transition hover:bg-stone-700 disabled:opacity-60"
        >
          <Link2 className="h-4 w-4" aria-hidden="true" />
          {creating ? "Creating…" : "Create invite link"}
        </button>
      </form>

      {latestCreated && (
        <div role="status" className="mt-4 rounded-xl border border-emerald-200 bg-emerald-50 p-4">
          <p className="text-xs font-semibold text-emerald-900">
            Copy this invite link now — only its hash is stored, so it won&apos;t be shown again.
          </p>
          <div className="mt-2 flex items-center gap-2">
            <input
              type="text"
              readOnly
              value={latestCreated.inviteUrl}
              aria-label="New invitation link"
              className="min-w-0 flex-1 rounded-lg border border-emerald-200 bg-white px-3 py-1.5 font-mono text-xs text-[var(--ink)]"
            />
            <button
              type="button"
              onClick={handleCopyInvite}
              className="inline-flex shrink-0 items-center gap-1 rounded-lg bg-emerald-800 px-3 py-1.5 text-xs font-medium text-white hover:bg-emerald-900"
            >
              {copied ? <Check className="h-3.5 w-3.5" aria-hidden="true" /> : <Copy className="h-3.5 w-3.5" aria-hidden="true" />}
              {copied ? "Copied" : "Copy"}
            </button>
          </div>
        </div>
      )}

      {invitations.length === 0 ? (
        <p className="mt-5 text-sm text-[var(--ink-muted)]">No invitations created yet.</p>
      ) : (
        <div className="mt-5 overflow-x-auto">
          <table className="w-full text-left text-sm">
            <thead>
              <tr className="border-b border-[var(--border)] text-xs text-[var(--ink-muted)]">
                <th className="py-2 pr-4 font-medium">Status</th>
                <th className="py-2 pr-4 font-medium">Uses</th>
                <th className="py-2 pr-4 font-medium">Expires</th>
                <th className="py-2 text-right font-medium">Action</th>
              </tr>
            </thead>
            <tbody>
              {invitations.map((inv) => (
                <tr key={inv.id} className="border-b border-[var(--border)]/60 last:border-0">
                  <td className="py-2.5 pr-4 font-medium">{inv.status}</td>
                  <td className="py-2.5 pr-4 text-[var(--ink-muted)]">
                    {inv.usageCount} / {inv.maxUses ?? "∞"}
                  </td>
                  <td className="py-2.5 pr-4 text-[var(--ink-muted)]">
                    {inv.expiresAt
                      ? new Date(inv.expiresAt).toLocaleString(undefined, { dateStyle: "medium", timeStyle: "short" })
                      : "Never"}
                  </td>
                  <td className="py-2.5 text-right">
                    {inv.status === "Active" ? (
                      <button
                        type="button"
                        onClick={() => setRevokeTargetId(inv.id)}
                        className="inline-flex items-center gap-1 rounded-full border border-red-200 px-3 py-1 text-xs font-medium text-red-700 hover:bg-red-50"
                      >
                        <Trash2 className="h-3 w-3" aria-hidden="true" />
                        Revoke
                      </button>
                    ) : (
                      <span className="text-xs text-[var(--ink-muted)]">—</span>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      <ConfirmDialog
        open={revokeTargetId !== null}
        title="Revoke this invitation?"
        description="Anyone who tries to join with this invitation link afterwards will be blocked."
        confirmLabel="Revoke invitation"
        destructive
        busy={revoking}
        onConfirm={handleRevoke}
        onCancel={() => setRevokeTargetId(null)}
      />
    </section>
  );
}
