"use client";

import { useCallback, useEffect, useState } from "react";
import { UserMinus } from "lucide-react";
import { ConfirmDialog } from "@/components/common/ConfirmDialog";
import { participantsService } from "@/services/participants";
import { ApiClientError } from "@/services/api/client";
import type { ParticipantSummaryDto } from "@/types/api";

export function EventParticipantsPanel({ eventId }: { eventId: string }) {
  const [participants, setParticipants] = useState<ParticipantSummaryDto[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [removeTarget, setRemoveTarget] = useState<ParticipantSummaryDto | null>(null);
  const [removing, setRemoving] = useState(false);

  const loadParticipants = useCallback(async () => {
    try {
      const list = await participantsService.listParticipants(eventId);
      setParticipants(list);
    } catch (err) {
      setError(err instanceof ApiClientError ? err.message : "Could not load participants.");
    }
  }, [eventId]);

  useEffect(() => {
    void loadParticipants();
  }, [loadParticipants]);

  async function handleRemove() {
    if (!removeTarget) return;
    setRemoving(true);
    try {
      await participantsService.removeParticipant(eventId, removeTarget.id);
      setRemoveTarget(null);
      await loadParticipants();
    } catch (err) {
      setError(err instanceof ApiClientError ? err.message : "Could not remove participant.");
    } finally {
      setRemoving(false);
    }
  }

  return (
    <section className="rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-6 shadow-xs">
      <h2 className="text-base font-semibold">Participants</h2>
      <p className="mt-0.5 text-sm text-[var(--ink-muted)]">
        Removing a guest immediately revokes their active event session.
      </p>

      {error && (
        <div role="alert" className="mt-4 rounded-xl border border-red-200 bg-red-50 px-3.5 py-2.5 text-sm text-red-800">
          {error}
        </div>
      )}

      {participants.length === 0 ? (
        <p className="mt-4 text-sm text-[var(--ink-muted)]">No participants yet.</p>
      ) : (
        <div className="mt-4 overflow-x-auto">
          <table className="w-full text-left text-sm">
            <thead>
              <tr className="border-b border-[var(--border)] text-xs text-[var(--ink-muted)]">
                <th className="py-2 pr-4 font-medium">Name</th>
                <th className="py-2 pr-4 font-medium">Role</th>
                <th className="py-2 pr-4 font-medium">Photos</th>
                <th className="py-2 pr-4 font-medium">Joined</th>
                <th className="py-2 text-right font-medium">Action</th>
              </tr>
            </thead>
            <tbody>
              {participants.map((p) => (
                <tr key={p.id} className="border-b border-[var(--border)]/60 last:border-0">
                  <td className="py-2.5 pr-4 font-medium">
                    {p.displayName ?? "Anonymous guest"}
                    {p.status !== "Active" && (
                      <span className="ml-2 rounded-full bg-stone-100 px-2 py-0.5 text-[11px] font-normal text-stone-600">
                        {p.status}
                      </span>
                    )}
                  </td>
                  <td className="py-2.5 pr-4 text-[var(--ink-muted)]">{p.role}</td>
                  <td className="py-2.5 pr-4 text-[var(--ink-muted)]">{p.photoCount}</td>
                  <td className="py-2.5 pr-4 text-[var(--ink-muted)]">
                    {new Date(p.joinedAt).toLocaleDateString(undefined, { dateStyle: "medium" })}
                  </td>
                  <td className="py-2.5 text-right">
                    {p.role !== "Organiser" && p.status === "Active" ? (
                      <button
                        type="button"
                        onClick={() => setRemoveTarget(p)}
                        className="inline-flex items-center gap-1 rounded-full border border-red-200 px-3 py-1 text-xs font-medium text-red-700 hover:bg-red-50"
                      >
                        <UserMinus className="h-3 w-3" aria-hidden="true" />
                        Remove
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
        open={removeTarget !== null}
        title="Remove this participant?"
        description={`${removeTarget?.displayName ?? "This guest"} will lose access immediately. Photos already uploaded remain in the event unless deleted separately.`}
        confirmLabel="Remove participant"
        destructive
        busy={removing}
        onConfirm={handleRemove}
        onCancel={() => setRemoveTarget(null)}
      />
    </section>
  );
}
