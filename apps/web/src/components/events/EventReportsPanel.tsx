"use client";

import { useCallback, useEffect, useState } from "react";
import { Check, Trash2 } from "lucide-react";
import { ConfirmDialog } from "@/components/common/ConfirmDialog";
import { galleryService } from "@/services/gallery";
import { ApiClientError } from "@/services/api/client";
import type { ReportSummaryDto } from "@/types/api";

export function EventReportsPanel({ eventId }: { eventId: string }) {
  const [reports, setReports] = useState<ReportSummaryDto[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [busyId, setBusyId] = useState<string | null>(null);
  const [removeTarget, setRemoveTarget] = useState<ReportSummaryDto | null>(null);

  const loadReports = useCallback(async () => {
    try {
      const list = await galleryService.listEventReports(eventId);
      setReports(list);
    } catch (err) {
      setError(err instanceof ApiClientError ? err.message : "Could not load reports.");
    }
  }, [eventId]);

  useEffect(() => {
    void loadReports();
  }, [loadReports]);

  async function handleDismiss(reportId: string) {
    setBusyId(reportId);
    setError(null);
    try {
      await galleryService.resolveEventReport(eventId, reportId, {
        status: "Dismissed",
        removePhoto: false
      });
      await loadReports();
    } catch (err) {
      setError(err instanceof ApiClientError ? err.message : "Could not dismiss report.");
    } finally {
      setBusyId(null);
    }
  }

  async function handleRemovePhoto() {
    if (!removeTarget) return;
    setBusyId(removeTarget.id);
    setError(null);
    try {
      await galleryService.resolveEventReport(eventId, removeTarget.id, {
        status: "Resolved",
        removePhoto: true
      });
      setRemoveTarget(null);
      await loadReports();
    } catch (err) {
      setError(err instanceof ApiClientError ? err.message : "Could not remove reported photo.");
    } finally {
      setBusyId(null);
    }
  }

  const openCount = reports.filter((r) => r.status === "Open" || r.status === "UnderReview").length;

  return (
    <section className="rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-6 shadow-xs">
      <h2 className="text-base font-semibold">
        Photo reports{" "}
        {openCount > 0 && (
          <span className="ml-1.5 rounded-full bg-amber-100 px-2 py-0.5 text-xs font-medium text-amber-900">
            {openCount} open
          </span>
        )}
      </h2>
      <p className="mt-0.5 text-sm text-[var(--ink-muted)]">
        Review photos flagged by guests and dismiss or remove them from the gallery.
      </p>

      {error && (
        <div role="alert" className="mt-4 rounded-xl border border-red-200 bg-red-50 px-3.5 py-2.5 text-sm text-red-800">
          {error}
        </div>
      )}

      {reports.length === 0 ? (
        <p className="mt-4 text-sm text-[var(--ink-muted)]">No reported photos for this event.</p>
      ) : (
        <ul className="mt-4 space-y-2.5">
          {reports.map((report) => (
            <li
              key={report.id}
              className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-[var(--border)] bg-[var(--bg)] px-4 py-3 text-sm"
            >
              <div className="min-w-0">
                <p className="font-medium">
                  {report.reason}{" "}
                  <span className="ml-1.5 rounded-full border border-[var(--border)] bg-white px-2 py-0.5 text-[11px] font-normal">
                    {report.status}
                  </span>
                </p>
                {report.photoFileName && (
                  <p className="mt-0.5 text-xs text-[var(--ink-muted)]">{report.photoFileName}</p>
                )}
                {report.description && (
                  <p className="mt-1 text-xs text-[var(--ink-muted)]">{report.description}</p>
                )}
              </div>

              {(report.status === "Open" || report.status === "UnderReview") && (
                <div className="flex shrink-0 items-center gap-2">
                  <button
                    type="button"
                    disabled={busyId === report.id}
                    onClick={() => handleDismiss(report.id)}
                    className="inline-flex items-center gap-1 rounded-full border border-[var(--border)] bg-white px-3 py-1 text-xs font-medium hover:bg-[var(--surface-muted)] disabled:opacity-60"
                  >
                    <Check className="h-3 w-3" aria-hidden="true" />
                    Dismiss
                  </button>
                  {report.photoId && (
                    <button
                      type="button"
                      disabled={busyId === report.id}
                      onClick={() => setRemoveTarget(report)}
                      className="inline-flex items-center gap-1 rounded-full border border-red-200 bg-red-50 px-3 py-1 text-xs font-medium text-red-700 hover:bg-red-100 disabled:opacity-60"
                    >
                      <Trash2 className="h-3 w-3" aria-hidden="true" />
                      Remove photo
                    </button>
                  )}
                </div>
              )}
            </li>
          ))}
        </ul>
      )}

      <ConfirmDialog
        open={removeTarget !== null}
        title="Remove reported photo?"
        description="The photo will be removed from the gallery and queued for deletion from storage, and the report will be marked resolved."
        confirmLabel="Remove photo"
        destructive
        busy={busyId !== null}
        onConfirm={handleRemovePhoto}
        onCancel={() => setRemoveTarget(null)}
      />
    </section>
  );
}
