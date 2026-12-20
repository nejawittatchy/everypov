"use client";

import Link from "next/link";
import { useCallback, useEffect, useId, useRef, useState, type FormEvent } from "react";
import {
  Camera,
  ChevronLeft,
  ChevronRight,
  Download,
  Flag,
  Trash2,
  X
} from "lucide-react";
import { ConfirmDialog } from "@/components/common/ConfirmDialog";
import { galleryService } from "@/services/gallery";
import { participantsService } from "@/services/participants";
import { photosService } from "@/services/photos";
import { ApiClientError } from "@/services/api/client";
import type { GalleryPhotoDto, GuestSessionDto } from "@/types/api";

export function EventGalleryView({ eventCode }: { eventCode: string }) {
  const [session, setSession] = useState<GuestSessionDto | null>(null);
  const [photos, setPhotos] = useState<GalleryPhotoDto[]>([]);
  const [nextCursor, setNextCursor] = useState<string | null>(null);
  const [hasMore, setHasMore] = useState(false);
  const [loading, setLoading] = useState(true);
  const [loadingMore, setLoadingMore] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const [selectedIndex, setSelectedIndex] = useState<number | null>(null);
  const [downloading, setDownloading] = useState(false);
  const [actionNotice, setActionNotice] = useState<string | null>(null);
  const [reportOpen, setReportOpen] = useState(false);
  const [reportReason, setReportReason] = useState("Inappropriate content");
  const [reportDescription, setReportDescription] = useState("");
  const [reporting, setReporting] = useState(false);
  const [deleteDialogOpen, setDeleteDialogOpen] = useState(false);
  const [deleting, setDeleting] = useState(false);

  const lightboxRef = useRef<HTMLDialogElement>(null);
  const lightboxTitleId = useId();

  const loadInitial = useCallback(async () => {
    setError(null);
    try {
      const guestSession = await participantsService.getGuestSessionByCode(eventCode);
      setSession(guestSession);
      if (!guestSession) return;

      const page = await galleryService.list(guestSession.eventId);
      setPhotos(page.items);
      setNextCursor(page.nextCursor);
      setHasMore(page.hasMore);
    } catch (err) {
      setError(err instanceof ApiClientError ? err.message : "Could not load gallery.");
    } finally {
      setLoading(false);
    }
  }, [eventCode]);

  useEffect(() => {
    void loadInitial();
  }, [loadInitial]);

  useEffect(() => {
    const dialog = lightboxRef.current;
    if (!dialog) return;

    if (selectedIndex !== null && !dialog.open) {
      dialog.showModal();
    } else if (selectedIndex === null && dialog.open) {
      dialog.close();
    }
  }, [selectedIndex]);

  useEffect(() => {
    if (selectedIndex === null) return;
    const onKeyDown = (e: KeyboardEvent) => {
      if (e.key === "ArrowLeft") {
        setSelectedIndex((idx) => (idx !== null && idx > 0 ? idx - 1 : idx));
      } else if (e.key === "ArrowRight") {
        setSelectedIndex((idx) => (idx !== null && idx < photos.length - 1 ? idx + 1 : idx));
      }
    };
    window.addEventListener("keydown", onKeyDown);
    return () => window.removeEventListener("keydown", onKeyDown);
  }, [selectedIndex, photos.length]);

  async function handleLoadMore() {
    if (!session || !nextCursor || loadingMore) return;
    setLoadingMore(true);
    try {
      const page = await galleryService.list(session.eventId, nextCursor);
      setPhotos((prev) => [...prev, ...page.items]);
      setNextCursor(page.nextCursor);
      setHasMore(page.hasMore);
    } catch (err) {
      setError(err instanceof ApiClientError ? err.message : "Could not load more photos.");
    } finally {
      setLoadingMore(false);
    }
  }

  const activePhoto = selectedIndex !== null ? photos[selectedIndex] ?? null : null;

  async function handleDownload() {
    if (!session || !activePhoto) return;
    setDownloading(true);
    setActionNotice(null);
    try {
      await galleryService.downloadOriginal(session.eventId, activePhoto.id, activePhoto.originalFileName);
    } catch (err) {
      setActionNotice(err instanceof Error ? err.message : "Could not download photo.");
    } finally {
      setDownloading(false);
    }
  }

  async function handleReportSubmit(e: FormEvent) {
    e.preventDefault();
    if (!session || !activePhoto) return;
    setReporting(true);
    setActionNotice(null);
    try {
      await galleryService.reportPhoto(session.eventId, activePhoto.id, {
        reason: reportReason,
        description: reportDescription.trim() || null
      });
      setReportOpen(false);
      setReportDescription("");
      setActionNotice("Thanks — this photo has been reported for organiser review.");
    } catch (err) {
      setActionNotice(err instanceof ApiClientError ? err.message : "Could not submit report.");
    } finally {
      setReporting(false);
    }
  }

  async function handleDelete() {
    if (!session || !activePhoto) return;
    setDeleting(true);
    try {
      await photosService.delete(session.eventId, activePhoto.id);
      const removedId = activePhoto.id;
      setDeleteDialogOpen(false);
      setSelectedIndex(null);
      setPhotos((prev) => prev.filter((p) => p.id !== removedId));
    } catch (err) {
      setActionNotice(err instanceof ApiClientError ? err.message : "Could not delete photo.");
    } finally {
      setDeleting(false);
    }
  }

  if (loading) {
    return (
      <div className="rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-12 text-center text-sm text-[var(--ink-muted)]">
        Loading gallery…
      </div>
    );
  }

  if (!session) {
    return (
      <div className="mx-auto max-w-md rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-8 text-center shadow-xs">
        <h1 className="text-xl font-semibold tracking-tight">Check in to view photos</h1>
        <p className="mt-2 text-sm text-[var(--ink-muted)]">
          This event gallery is private. Enter the event first to view permitted photos.
        </p>
        <Link
          href={`/e/${eventCode}`}
          className="mt-5 inline-flex rounded-full bg-[var(--ink)] px-5 py-2.5 text-sm font-medium text-white hover:bg-stone-700"
        >
          Go to event check-in
        </Link>
      </div>
    );
  }

  if (error) {
    return (
      <div role="alert" className="rounded-2xl border border-red-200 bg-red-50 p-6 text-sm text-red-800">
        {error}
      </div>
    );
  }

  return (
    <div>
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <h1 className="text-2xl font-semibold tracking-tight">Event gallery</h1>
          <p className="mt-1 text-sm text-[var(--ink-muted)]">
            {photos.length === 0
              ? "No processed photos yet."
              : `Showing ${photos.length} shared ${photos.length === 1 ? "moment" : "moments"}`}
          </p>
        </div>

        {session.acceptsContributionsNow && (session.role === "Organiser" || session.permissions.allowUploads) && (
          <Link
            href={`/e/${eventCode}/upload`}
            className="inline-flex items-center gap-2 rounded-full bg-[var(--ink)] px-5 py-2.5 text-sm font-medium text-white transition hover:bg-stone-700"
          >
            <Camera className="h-4 w-4" aria-hidden="true" />
            Add photos
          </Link>
        )}
      </div>

      {photos.length === 0 ? (
        <div className="mt-8 rounded-2xl border border-dashed border-[var(--border)] bg-[var(--surface)] px-6 py-16 text-center">
          <p className="text-base font-medium">Waiting for the first perspective</p>
          <p className="mt-1.5 text-sm text-[var(--ink-muted)]">
            Once photos finish uploading and processing, they appear here chronologically.
          </p>
        </div>
      ) : (
        <>
          <div className="mt-6 columns-2 gap-3 space-y-3 sm:columns-3 sm:gap-4 sm:space-y-4 lg:columns-4">
            {photos.map((photo, index) => (
              <figure key={photo.id} className="break-inside-avoid overflow-hidden rounded-2xl border border-[var(--border)] bg-[var(--surface)] shadow-xs">
                <button
                  type="button"
                  onClick={() => {
                    setActionNotice(null);
                    setReportOpen(false);
                    setSelectedIndex(index);
                  }}
                  className="block w-full text-left"
                >
                  {/* eslint-disable-next-line @next/next/no-img-element */}
                  <img
                    src={photo.thumbnailUrl}
                    alt={photo.contributorName ? `Photo by ${photo.contributorName}` : photo.originalFileName}
                    loading="lazy"
                    className="w-full object-cover transition duration-300 hover:scale-[1.02]"
                  />
                </button>
                {(photo.contributorName || photo.uploadedAt) && (
                  <figcaption className="flex items-center justify-between gap-2 px-3 py-2 text-xs text-[var(--ink-muted)]">
                    <span className="truncate font-medium text-[var(--ink)]">
                      {photo.contributorName ?? "Guest"}
                    </span>
                    <span className="shrink-0">
                      {new Date(photo.uploadedAt).toLocaleTimeString(undefined, { hour: "2-digit", minute: "2-digit" })}
                    </span>
                  </figcaption>
                )}
              </figure>
            ))}
          </div>

          {hasMore && (
            <div className="mt-8 text-center">
              <button
                type="button"
                disabled={loadingMore}
                onClick={handleLoadMore}
                className="rounded-full border border-[var(--border)] bg-white px-6 py-2.5 text-sm font-medium text-[var(--ink)] transition hover:bg-[var(--surface-muted)] disabled:opacity-60"
              >
                {loadingMore ? "Loading…" : "Load more photos"}
              </button>
            </div>
          )}
        </>
      )}

      {/* Full-screen native modal lightbox */}
      <dialog
        ref={lightboxRef}
        aria-labelledby={lightboxTitleId}
        onClose={(e) => {
          e.currentTarget.returnValue = "";
          setSelectedIndex(null);
          setReportOpen(false);
        }}
        className="m-auto w-[min(100%-1.5rem,64rem)] rounded-2xl border border-stone-800 bg-stone-950 p-4 text-stone-100 shadow-2xl sm:p-6"
      >
        {activePhoto && (
          <div className="flex flex-col gap-4">
            <div className="flex items-center justify-between gap-4">
              <div className="min-w-0">
                <h1 id={lightboxTitleId} className="truncate text-sm font-semibold">
                  {activePhoto.contributorName ?? "Guest"} ·{" "}
                  {new Date(activePhoto.uploadedAt).toLocaleString(undefined, {
                    dateStyle: "medium",
                    timeStyle: "short"
                  })}
                </h1>
                <p className="truncate text-xs text-stone-400">{activePhoto.originalFileName}</p>
              </div>
              <button
                type="button"
                autoFocus
                onClick={() => setSelectedIndex(null)}
                aria-label="Close viewer"
                className="rounded-full bg-stone-800 p-2 text-stone-200 hover:bg-stone-700"
              >
                <X className="h-4 w-4" aria-hidden="true" />
              </button>
            </div>

            <div className="relative flex min-h-[45vh] items-center justify-center overflow-hidden rounded-xl bg-black">
              {/* eslint-disable-next-line @next/next/no-img-element */}
              <img
                src={activePhoto.thumbnailUrl}
                alt={activePhoto.originalFileName}
                className="max-h-[68vh] w-auto object-contain"
              />

              {selectedIndex !== null && selectedIndex > 0 && (
                <button
                  type="button"
                  onClick={() => setSelectedIndex(selectedIndex - 1)}
                  aria-label="Previous photo"
                  className="absolute left-3 rounded-full bg-stone-900/80 p-2 text-white hover:bg-stone-800"
                >
                  <ChevronLeft className="h-5 w-5" aria-hidden="true" />
                </button>
              )}

              {selectedIndex !== null && selectedIndex < photos.length - 1 && (
                <button
                  type="button"
                  onClick={() => setSelectedIndex(selectedIndex + 1)}
                  aria-label="Next photo"
                  className="absolute right-3 rounded-full bg-stone-900/80 p-2 text-white hover:bg-stone-800"
                >
                  <ChevronRight className="h-5 w-5" aria-hidden="true" />
                </button>
              )}
            </div>

            {actionNotice && (
              <p role="status" className="rounded-xl bg-stone-800 px-3.5 py-2 text-xs text-stone-100">
                {actionNotice}
              </p>
            )}

            <div className="flex flex-wrap items-center justify-between gap-2">
              <div className="flex flex-wrap items-center gap-2">
                {activePhoto.canDownload && (
                  <button
                    type="button"
                    disabled={downloading}
                    onClick={handleDownload}
                    className="inline-flex items-center gap-1.5 rounded-full bg-white px-4 py-2 text-xs font-medium text-stone-900 hover:bg-stone-200 disabled:opacity-60"
                  >
                    <Download className="h-3.5 w-3.5" aria-hidden="true" />
                    {downloading ? "Downloading…" : "Download original"}
                  </button>
                )}
                <button
                  type="button"
                  onClick={() => setReportOpen((prev) => !prev)}
                  className="inline-flex items-center gap-1.5 rounded-full border border-stone-700 px-4 py-2 text-xs font-medium text-stone-200 hover:bg-stone-800"
                >
                  <Flag className="h-3.5 w-3.5" aria-hidden="true" />
                  Report
                </button>
              </div>

              {activePhoto.canDelete && (
                <button
                  type="button"
                  onClick={() => setDeleteDialogOpen(true)}
                  className="inline-flex items-center gap-1.5 rounded-full border border-red-800 px-4 py-2 text-xs font-medium text-red-300 hover:bg-red-950"
                >
                  <Trash2 className="h-3.5 w-3.5" aria-hidden="true" />
                  Remove
                </button>
              )}
            </div>

            {reportOpen && (
              <form onSubmit={handleReportSubmit} className="space-y-3 rounded-xl border border-stone-800 bg-stone-900 p-4 text-xs">
                <div>
                  <label htmlFor="report-reason" className="block font-medium text-stone-200">
                    Reason
                  </label>
                  <select
                    id="report-reason"
                    value={reportReason}
                    onChange={(e) => setReportReason(e.target.value)}
                    className="mt-1 block w-full rounded-lg border border-stone-700 bg-stone-950 px-3 py-2 text-stone-100"
                  >
                    <option>Inappropriate content</option>
                    <option>Privacy concern</option>
                    <option>Not related to this event</option>
                    <option>Duplicate or blurry</option>
                    <option>Other</option>
                  </select>
                </div>
                <div>
                  <label htmlFor="report-desc" className="block font-medium text-stone-200">
                    Additional context (optional)
                  </label>
                  <textarea
                    id="report-desc"
                    rows={2}
                    maxLength={1000}
                    value={reportDescription}
                    onChange={(e) => setReportDescription(e.target.value)}
                    className="mt-1 block w-full rounded-lg border border-stone-700 bg-stone-950 px-3 py-2 text-stone-100"
                  />
                </div>
                <div className="flex justify-end gap-2">
                  <button
                    type="button"
                    onClick={() => setReportOpen(false)}
                    className="rounded-full border border-stone-700 px-3.5 py-1.5 text-stone-300"
                  >
                    Cancel
                  </button>
                  <button
                    type="submit"
                    disabled={reporting}
                    className="rounded-full bg-amber-600 px-3.5 py-1.5 font-medium text-white hover:bg-amber-700 disabled:opacity-60"
                  >
                    {reporting ? "Sending…" : "Submit report"}
                  </button>
                </div>
              </form>
            )}
          </div>
        )}
      </dialog>

      <ConfirmDialog
        open={deleteDialogOpen}
        title="Remove this photo?"
        description="The photo will disappear from the gallery immediately and background jobs will delete its thumbnail and Google Drive copy."
        confirmLabel="Remove photo"
        destructive
        busy={deleting}
        onConfirm={handleDelete}
        onCancel={() => setDeleteDialogOpen(false)}
      />
    </div>
  );
}
