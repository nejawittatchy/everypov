"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useCallback, useEffect, useState } from "react";
import { Check, RefreshCw, ShieldAlert, Trash2 } from "lucide-react";
import { ConfirmDialog } from "@/components/common/ConfirmDialog";
import { adminService } from "@/services/admin";
import { ApiClientError } from "@/services/api/client";
import type {
  AdminDashboardDto,
  AdminEventSummaryDto,
  AdminUserSummaryDto,
  ReportSummaryDto
} from "@/types/api";

function formatMb(bytes: number): string {
  return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
}

export default function AdminPage() {
  const router = useRouter();
  const [dashboard, setDashboard] = useState<AdminDashboardDto | null>(null);
  const [users, setUsers] = useState<AdminUserSummaryDto[]>([]);
  const [events, setEvents] = useState<AdminEventSummaryDto[]>([]);
  const [reports, setReports] = useState<ReportSummaryDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [forbidden, setForbidden] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [busyReportId, setBusyReportId] = useState<string | null>(null);
  const [removeTarget, setRemoveTarget] = useState<ReportSummaryDto | null>(null);

  const loadAll = useCallback(async () => {
    setError(null);
    setForbidden(false);
    try {
      const [d, u, e, r] = await Promise.all([
        adminService.getDashboard(),
        adminService.listUsers(),
        adminService.listEvents(),
        adminService.listReports()
      ]);
      setDashboard(d);
      setUsers(u);
      setEvents(e);
      setReports(r);
    } catch (err) {
      if (err instanceof ApiClientError && err.status === 401) {
        router.replace("/login");
        return;
      }
      if (err instanceof ApiClientError && err.status === 403) {
        setForbidden(true);
        return;
      }
      setError(err instanceof ApiClientError ? err.message : "Could not load admin metrics.");
    } finally {
      setLoading(false);
    }
  }, [router]);

  useEffect(() => {
    void loadAll();
  }, [loadAll]);

  async function handleResolve(reportId: string, removePhoto: boolean) {
    setBusyReportId(reportId);
    setError(null);
    try {
      await adminService.resolveReport(reportId, {
        status: removePhoto ? "Resolved" : "Dismissed",
        removePhoto
      });
      setRemoveTarget(null);
      await loadAll();
    } catch (err) {
      setError(err instanceof ApiClientError ? err.message : "Moderation action failed.");
    } finally {
      setBusyReportId(null);
    }
  }

  if (loading) {
    return (
      <main className="mx-auto max-w-6xl px-4 py-16 text-sm text-[var(--ink-muted)] sm:px-6">
        Loading administration dashboard…
      </main>
    );
  }

  if (forbidden) {
    return (
      <main className="mx-auto max-w-lg px-4 py-16 sm:px-6">
        <div className="rounded-2xl border border-amber-200 bg-amber-50 p-6 text-center">
          <ShieldAlert className="mx-auto h-10 w-10 text-amber-700" aria-hidden="true" />
          <h1 className="mt-3 text-xl font-semibold tracking-tight">Administrator access required</h1>
          <p className="mt-2 text-sm text-[var(--ink-muted)]">
            Your account does not have the <code>Admin</code> role.
          </p>
          <Link
            href="/dashboard"
            className="mt-5 inline-flex rounded-full bg-[var(--ink)] px-5 py-2 text-sm font-medium text-white"
          >
            Back to dashboard
          </Link>
        </div>
      </main>
    );
  }

  return (
    <main className="mx-auto max-w-6xl space-y-8 px-4 py-10 sm:px-6">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <h1 className="text-2xl font-semibold tracking-tight">Platform administration</h1>
          <p className="mt-1 text-sm text-[var(--ink-muted)]">
            Overview of users, events, reports, processing health, and storage usage.
          </p>
        </div>
        <button
          type="button"
          onClick={() => void loadAll()}
          className="inline-flex items-center gap-1.5 rounded-full border border-[var(--border)] bg-white px-4 py-2 text-sm font-medium hover:bg-[var(--surface-muted)]"
        >
          <RefreshCw className="h-4 w-4" aria-hidden="true" />
          Refresh
        </button>
      </div>

      {error && (
        <div role="alert" className="rounded-xl border border-red-200 bg-red-50 px-4 py-3 text-sm text-red-800">
          {error}
        </div>
      )}

      {dashboard && (
        <section className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
          {[
            { label: "Total users", value: dashboard.totalUsers, sub: `${dashboard.suspendedUsers} suspended` },
            { label: "Events", value: dashboard.totalEvents, sub: `${dashboard.activeEvents} active · ${dashboard.closedEvents} closed` },
            { label: "Photos", value: dashboard.totalPhotos, sub: `${dashboard.readyPhotos} ready · ${formatMb(dashboard.totalStorageBytes)}` },
            { label: "Needs attention", value: dashboard.openReports + dashboard.failedOrDeadLetterJobs, sub: `${dashboard.openReports} reports · ${dashboard.failedOrDeadLetterJobs} failed jobs` }
          ].map((stat) => (
            <div key={stat.label} className="rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-5 shadow-xs">
              <p className="text-xs font-medium text-[var(--ink-muted)]">{stat.label}</p>
              <p className="mt-2 text-3xl font-semibold tracking-tight">{stat.value}</p>
              <p className="mt-1 text-xs text-[var(--ink-muted)]">{stat.sub}</p>
            </div>
          ))}
        </section>
      )}

      <section className="rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-6 shadow-xs">
        <h2 className="text-base font-semibold">Moderation reports</h2>
        {reports.length === 0 ? (
          <p className="mt-3 text-sm text-[var(--ink-muted)]">No reports submitted yet.</p>
        ) : (
          <div className="mt-4 space-y-2.5">
            {reports.map((report) => (
              <div
                key={report.id}
                className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-[var(--border)] bg-[var(--bg)] px-4 py-3 text-sm"
              >
                <div className="min-w-0">
                  <p className="font-medium">
                    {report.eventName} · {report.reason}{" "}
                    <span className="ml-1 rounded-full border border-[var(--border)] bg-white px-2 py-0.5 text-[11px] font-normal">
                      {report.status}
                    </span>
                  </p>
                  {report.photoFileName && (
                    <p className="mt-0.5 text-xs text-[var(--ink-muted)]">{report.photoFileName}</p>
                  )}
                </div>
                {(report.status === "Open" || report.status === "UnderReview") && (
                  <div className="flex shrink-0 items-center gap-2">
                    <button
                      type="button"
                      disabled={busyReportId === report.id}
                      onClick={() => handleResolve(report.id, false)}
                      className="inline-flex items-center gap-1 rounded-full border border-[var(--border)] bg-white px-3 py-1 text-xs font-medium hover:bg-[var(--surface-muted)]"
                    >
                      <Check className="h-3 w-3" aria-hidden="true" />
                      Dismiss
                    </button>
                    {report.photoId && (
                      <button
                        type="button"
                        disabled={busyReportId === report.id}
                        onClick={() => setRemoveTarget(report)}
                        className="inline-flex items-center gap-1 rounded-full border border-red-200 bg-red-50 px-3 py-1 text-xs font-medium text-red-700 hover:bg-red-100"
                      >
                        <Trash2 className="h-3 w-3" aria-hidden="true" />
                        Remove photo
                      </button>
                    )}
                  </div>
                )}
              </div>
            ))}
          </div>
        )}
      </section>

      <div className="grid gap-6 lg:grid-cols-2">
        <section className="rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-6 shadow-xs">
          <h2 className="text-base font-semibold">Recent users</h2>
          <div className="mt-4 overflow-x-auto">
            <table className="w-full text-left text-xs">
              <thead>
                <tr className="border-b border-[var(--border)] text-[var(--ink-muted)]">
                  <th className="py-2 pr-3 font-medium">User</th>
                  <th className="py-2 pr-3 font-medium">Status</th>
                  <th className="py-2 text-right font-medium">Events</th>
                </tr>
              </thead>
              <tbody>
                {users.map((u) => (
                  <tr key={u.id} className="border-b border-[var(--border)]/60 last:border-0">
                    <td className="py-2 pr-3">
                      <p className="font-medium text-[var(--ink)]">{u.displayName}</p>
                      <p className="text-[var(--ink-muted)]">{u.email}</p>
                    </td>
                    <td className="py-2 pr-3">{u.accountStatus}</td>
                    <td className="py-2 text-right">{u.eventCount}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </section>

        <section className="rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-6 shadow-xs">
          <h2 className="text-base font-semibold">Recent events</h2>
          <div className="mt-4 overflow-x-auto">
            <table className="w-full text-left text-xs">
              <thead>
                <tr className="border-b border-[var(--border)] text-[var(--ink-muted)]">
                  <th className="py-2 pr-3 font-medium">Event</th>
                  <th className="py-2 pr-3 font-medium">Status</th>
                  <th className="py-2 text-right font-medium">Photos</th>
                </tr>
              </thead>
              <tbody>
                {events.map((ev) => (
                  <tr key={ev.id} className="border-b border-[var(--border)]/60 last:border-0">
                    <td className="py-2 pr-3">
                      <p className="font-medium text-[var(--ink)]">{ev.name}</p>
                      <p className="font-mono text-[var(--ink-muted)]">{ev.accessCode}</p>
                    </td>
                    <td className="py-2 pr-3">{ev.status}</td>
                    <td className="py-2 text-right">{ev.photoCount}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </section>
      </div>

      <ConfirmDialog
        open={removeTarget !== null}
        title="Remove reported photo?"
        description="This action removes the photo from the gallery immediately and queues deletion of its stored files. The action is audit-logged."
        confirmLabel="Remove photo"
        destructive
        busy={busyReportId !== null}
        onConfirm={() => removeTarget && void handleResolve(removeTarget.id, true)}
        onCancel={() => setRemoveTarget(null)}
      />
    </main>
  );
}
