"use client";

import { useCallback, useEffect, useState } from "react";
import { RefreshCw } from "lucide-react";
import { photosService } from "@/services/photos";
import { ApiClientError } from "@/services/api/client";
import type { PhotoStatusDto } from "@/types/api";

export function EventUploadsStatusPanel({ eventId }: { eventId: string }) {
  const [photos, setPhotos] = useState<PhotoStatusDto[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [retryingId, setRetryingId] = useState<string | null>(null);

  const loadPhotos = useCallback(async () => {
    try {
      const list = await photosService.list(eventId);
      setPhotos(list);
    } catch (err) {
      setError(err instanceof ApiClientError ? err.message : "Could not load uploads.");
    }
  }, [eventId]);

  useEffect(() => {
    void loadPhotos();
  }, [loadPhotos]);

  async function handleRetry(photoId: string) {
    setRetryingId(photoId);
    setError(null);
    try {
      await photosService.retry(eventId, photoId);
      await loadPhotos();
    } catch (err) {
      setError(err instanceof ApiClientError ? err.message : "Could not retry processing.");
    } finally {
      setRetryingId(null);
    }
  }

  const readyCount = photos.filter((p) => p.status === "Ready").length;
  const pendingCount = photos.filter((p) => p.status === "Uploaded" || p.status === "Processing" || p.status === "Uploading" || p.status === "Pending").length;
  const issuePhotos = photos.filter((p) => p.status === "Failed" || p.status === "Quarantined" || p.status === "Rejected");

  return (
    <section className="rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-6 shadow-xs">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div>
          <h2 className="text-base font-semibold">Upload &amp; processing status</h2>
          <p className="mt-0.5 text-sm text-[var(--ink-muted)]">
            {readyCount} ready · {pendingCount} in progress · {issuePhotos.length} needing attention
          </p>
        </div>
        <button
          type="button"
          onClick={() => void loadPhotos()}
          className="inline-flex items-center gap-1.5 rounded-full border border-[var(--border)] bg-white px-3.5 py-1.5 text-xs font-medium hover:bg-[var(--surface-muted)]"
        >
          <RefreshCw className="h-3.5 w-3.5" aria-hidden="true" />
          Refresh
        </button>
      </div>

      {error && (
        <div role="alert" className="mt-4 rounded-xl border border-red-200 bg-red-50 px-3.5 py-2.5 text-sm text-red-800">
          {error}
        </div>
      )}

      {issuePhotos.length > 0 && (
        <ul className="mt-4 space-y-2">
          {issuePhotos.map((photo) => (
            <li
              key={photo.id}
              className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-amber-200 bg-amber-50/70 px-4 py-2.5 text-sm"
            >
              <div className="min-w-0">
                <p className="truncate font-medium">
                  {photo.originalFileName}{" "}
                  <span className="ml-1 rounded-full border border-amber-300 bg-white px-2 py-0.5 text-[11px]">
                    {photo.status}
                  </span>
                </p>
                {photo.statusReason && (
                  <p className="mt-0.5 text-xs text-[var(--ink-muted)]">{photo.statusReason}</p>
                )}
              </div>
              {photo.status === "Failed" && (
                <button
                  type="button"
                  disabled={retryingId === photo.id}
                  onClick={() => handleRetry(photo.id)}
                  className="inline-flex items-center gap-1 rounded-full bg-[var(--ink)] px-3 py-1 text-xs font-medium text-white hover:bg-stone-700 disabled:opacity-60"
                >
                  <RefreshCw className="h-3 w-3" aria-hidden="true" />
                  Retry
                </button>
              )}
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}
