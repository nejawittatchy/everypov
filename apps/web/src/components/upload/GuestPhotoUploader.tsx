"use client";

import Link from "next/link";
import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import {
  AlertCircle,
  ArrowLeft,
  Camera,
  CheckCircle2,
  ImagePlus,
  Images,
  RefreshCw,
  Upload,
  X
} from "lucide-react";
import { authService } from "@/services/auth";
import { participantsService } from "@/services/participants";
import { photosService } from "@/services/photos";
import { ApiClientError } from "@/services/api/client";
import type { GuestSessionDto, SystemConfig } from "@/types/api";

type ItemState =
  | "ready"
  | "invalid"
  | "preparing"
  | "uploading"
  | "verifying"
  | "done"
  | "failed";

interface QueuedPhotoItem {
  localId: string;
  idempotencyKey: string;
  file: File;
  previewUrl: string;
  progress: number;
  state: ItemState;
  error: string | null;
  photoId?: string;
}

function formatBytes(bytes: number): string {
  if (bytes < 1024) return `${bytes} B`;
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(0)} KB`;
  return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
}

export function GuestPhotoUploader({ eventCode }: { eventCode: string }) {
  const [session, setSession] = useState<GuestSessionDto | null>(null);
  const [config, setConfig] = useState<SystemConfig | null>(null);
  const [loading, setLoading] = useState(true);
  const [items, setItems] = useState<QueuedPhotoItem[]>([]);
  const [uploading, setUploading] = useState(false);
  const [bannerError, setBannerError] = useState<string | null>(null);

  const cameraInputRef = useRef<HTMLInputElement>(null);
  const galleryInputRef = useRef<HTMLInputElement>(null);
  const previewsRef = useRef<string[]>([]);

  useEffect(() => {
    Promise.all([
      participantsService.getGuestSessionByCode(eventCode),
      authService.getSystemConfig().catch(() => null)
    ])
      .then(([guestSession, sysConfig]) => {
        setSession(guestSession);
        setConfig(sysConfig);
      })
      .catch(() => {
        setBannerError("Could not verify your event session. Please check that the API is running.");
      })
      .finally(() => setLoading(false));

    const tracked = previewsRef.current;
    return () => {
      for (const url of tracked) {
        URL.revokeObjectURL(url);
      }
    };
  }, [eventCode]);

  const maxFileSizeBytes = config?.uploadLimits.maxFileSizeBytes ?? 20 * 1024 * 1024;
  const maxPhotosPerBatch = config?.uploadLimits.maxPhotosPerBatch ?? 10;
  const maxConcurrency = Math.max(1, config?.uploadLimits.maxConcurrentUploads ?? 3);
  const allowedContentTypes = useMemo(
    () => config?.uploadLimits.allowedContentTypes ?? ["image/jpeg", "image/png", "image/webp"],
    [config]
  );

  const addFiles = useCallback(
    (fileList: FileList | null) => {
      if (!fileList || fileList.length === 0) return;
      setBannerError(null);

      const incoming = Array.from(fileList);
      setItems((prev) => {
        const remainingSlots =
          session?.role === "Guest" && session.permissions && !session.permissions.allowMultipleUploads
            ? Math.max(0, 1 - prev.filter((i) => i.state !== "invalid").length)
            : Math.max(0, maxPhotosPerBatch - prev.filter((i) => i.state !== "done").length);

        const next: QueuedPhotoItem[] = [...prev];
        incoming.forEach((file, index) => {
          const previewUrl = URL.createObjectURL(file);
          previewsRef.current.push(previewUrl);

          let error: string | null = null;
          if (!allowedContentTypes.includes(file.type.toLowerCase())) {
            error = "Unsupported format. Choose a JPEG, PNG, or WebP photo.";
          } else if (file.size <= 0 || file.size > maxFileSizeBytes) {
            error = `Photo exceeds the ${Math.round(maxFileSizeBytes / (1024 * 1024))} MB limit.`;
          } else if (index >= remainingSlots) {
            error =
              remainingSlots === 0 && session && !session.permissions.allowMultipleUploads && session.role === "Guest"
                ? "This event allows only one photo per guest."
                : `Batch limit is ${maxPhotosPerBatch} photos at a time.`;
          }

          next.push({
            localId: crypto.randomUUID(),
            idempotencyKey: crypto.randomUUID(),
            file,
            previewUrl,
            progress: 0,
            state: error ? "invalid" : "ready",
            error
          });
        });
        return next;
      });

      if (cameraInputRef.current) cameraInputRef.current.value = "";
      if (galleryInputRef.current) galleryInputRef.current.value = "";
    },
    [allowedContentTypes, maxFileSizeBytes, maxPhotosPerBatch, session]
  );

  const removeItem = (localId: string) => {
    setItems((prev) => {
      const target = prev.find((i) => i.localId === localId);
      if (target) {
        URL.revokeObjectURL(target.previewUrl);
      }
      return prev.filter((i) => i.localId !== localId);
    });
  };

  const updateItem = (localId: string, patch: Partial<QueuedPhotoItem>) => {
    setItems((prev) => prev.map((item) => (item.localId === localId ? { ...item, ...patch } : item)));
  };

  const uploadSingleItem = async (item: QueuedPhotoItem) => {
    if (!session) return;
    try {
      updateItem(item.localId, { state: "preparing", error: null, progress: 0 });
      const uploadSession = await photosService.createUploadSession(session.eventId, {
        fileName: item.file.name,
        contentType: item.file.type,
        fileSizeBytes: item.file.size,
        idempotencyKey: item.idempotencyKey
      });

      if (uploadSession.alreadyUploaded) {
        updateItem(item.localId, {
          state: "done",
          progress: 100,
          photoId: uploadSession.photoId
        });
        return;
      }

      if (!uploadSession.uploadUrl) {
        throw new Error("Server did not return a Google Drive upload URL.");
      }

      updateItem(item.localId, {
        state: "uploading",
        photoId: uploadSession.photoId
      });

      const driveFileId = await photosService.uploadDirectToDrive(
        uploadSession.uploadUrl,
        item.file,
        uploadSession.requiredHeaders,
        (percent) => updateItem(item.localId, { progress: percent })
      );

      updateItem(item.localId, { state: "verifying", progress: 100 });
      await photosService.completeUpload(session.eventId, uploadSession.photoId, driveFileId);
      updateItem(item.localId, { state: "done", progress: 100, error: null });
    } catch (err) {
      const message =
        err instanceof ApiClientError
          ? err.message
          : err instanceof Error
            ? err.message
            : "Upload failed. Please retry.";
      updateItem(item.localId, { state: "failed", error: message });
    }
  };

  const runQueue = async (targetStates: ItemState[]) => {
    if (!session || uploading) return;
    const queue = items.filter((item) => targetStates.includes(item.state));
    if (queue.length === 0) return;

    setUploading(true);
    setBannerError(null);
    let nextIndex = 0;

    const worker = async () => {
      while (nextIndex < queue.length) {
        const current = queue[nextIndex];
        nextIndex += 1;
        await uploadSingleItem(current);
      }
    };

    try {
      const workerCount = Math.min(maxConcurrency, queue.length);
      await Promise.all(Array.from({ length: workerCount }, () => worker()));
    } finally {
      setUploading(false);
    }
  };

  if (loading) {
    return (
      <div className="rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-8 text-center text-sm text-[var(--ink-muted)]">
        Preparing uploader…
      </div>
    );
  }

  if (!session) {
    return (
      <div className="rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-6 text-center shadow-xs sm:p-8">
        <h1 className="text-xl font-semibold tracking-tight">Check in first</h1>
        <p className="mt-2 text-sm text-[var(--ink-muted)]">
          Enter the event and accept the participation notice before uploading photos.
        </p>
        <Link
          href={`/e/${eventCode}`}
          className="mt-5 inline-flex items-center justify-center rounded-full bg-[var(--ink)] px-5 py-2.5 text-sm font-medium text-white hover:bg-stone-700"
        >
          Go to event check-in
        </Link>
      </div>
    );
  }

  if (!session.acceptsContributionsNow || (session.role === "Guest" && !session.permissions.allowUploads)) {
    return (
      <div className="rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-6 text-center shadow-xs sm:p-8">
        <h1 className="text-xl font-semibold tracking-tight">Uploads are closed</h1>
        <p className="mt-2 text-sm text-[var(--ink-muted)]">
          This event is not currently accepting new photos.
        </p>
        <Link
          href={`/e/${eventCode}`}
          className="mt-5 inline-flex items-center gap-1.5 text-sm font-medium text-[var(--accent)]"
        >
          <ArrowLeft className="h-4 w-4" aria-hidden="true" />
          Back to event
        </Link>
      </div>
    );
  }

  const readyCount = items.filter((i) => i.state === "ready").length;
  const failedCount = items.filter((i) => i.state === "failed").length;
  const doneCount = items.filter((i) => i.state === "done").length;
  const allDone = items.length > 0 && doneCount === items.length;

  return (
    <div className="space-y-5">
      <div className="rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-6 shadow-xs">
        <div className="flex flex-wrap items-center justify-between gap-2">
          <div>
            <h1 className="text-xl font-semibold tracking-tight">Share your perspective</h1>
            <p className="mt-1 text-xs text-[var(--ink-muted)]">
              JPEG, PNG, or WebP · up to {Math.round(maxFileSizeBytes / (1024 * 1024))} MB each · max{" "}
              {maxPhotosPerBatch} per batch. Saved straight to the organiser&apos;s Google Drive.
            </p>
          </div>
          {config?.storage.googleDriveMode === "mock" && (
            <span className="rounded-full border border-stone-300 bg-stone-100 px-2.5 py-0.5 text-[11px] font-medium text-stone-700">
              Mock Drive mode
            </span>
          )}
        </div>

        <div className="mt-5 grid gap-3 sm:grid-cols-2">
          <input
            ref={cameraInputRef}
            type="file"
            accept={allowedContentTypes.join(",")}
            capture="environment"
            className="hidden"
            onChange={(e) => addFiles(e.target.files)}
          />
          <input
            ref={galleryInputRef}
            type="file"
            accept={allowedContentTypes.join(",")}
            multiple={session.role === "Organiser" || session.permissions.allowMultipleUploads}
            className="hidden"
            onChange={(e) => addFiles(e.target.files)}
          />

          <button
            type="button"
            disabled={uploading}
            onClick={() => cameraInputRef.current?.click()}
            className="flex items-center justify-center gap-2 rounded-2xl bg-[var(--ink)] px-5 py-4 text-sm font-medium text-white transition hover:bg-stone-700 disabled:opacity-60"
          >
            <Camera className="h-5 w-5" aria-hidden="true" />
            Take a photo
          </button>

          <button
            type="button"
            disabled={uploading}
            onClick={() => galleryInputRef.current?.click()}
            className="flex items-center justify-center gap-2 rounded-2xl border border-[var(--border)] bg-white px-5 py-4 text-sm font-medium text-[var(--ink)] transition hover:bg-[var(--surface-muted)] disabled:opacity-60"
          >
            <ImagePlus className="h-5 w-5" aria-hidden="true" />
            Choose from gallery
          </button>
        </div>

        {bannerError && (
          <div role="alert" className="mt-4 rounded-xl border border-red-200 bg-red-50 px-3.5 py-2.5 text-sm text-red-800">
            {bannerError}
          </div>
        )}
      </div>

      {allDone && (
        <div role="status" className="rounded-2xl border border-emerald-200 bg-emerald-50 p-5 text-sm text-emerald-900">
          <div className="flex items-start gap-3">
            <CheckCircle2 className="mt-0.5 h-5 w-5 shrink-0 text-emerald-700" aria-hidden="true" />
            <div>
              <p className="font-semibold">
                {doneCount} {doneCount === 1 ? "photo" : "photos"} uploaded!
              </p>
              <p className="mt-1 text-emerald-800/90">
                Originals are saved in the organiser&apos;s Google Drive and thumbnails are being prepared for the gallery.
              </p>
              {(session.permissions.allowGalleryViewing || session.role === "Organiser") && (
                <Link
                  href={`/e/${eventCode}/gallery`}
                  className="mt-3 inline-flex items-center gap-1.5 rounded-full bg-emerald-800 px-4 py-1.5 text-xs font-medium text-white hover:bg-emerald-900"
                >
                  <Images className="h-3.5 w-3.5" aria-hidden="true" />
                  View event gallery
                </Link>
              )}
            </div>
          </div>
        </div>
      )}

      {items.length > 0 && (
        <div className="rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-5 shadow-xs">
          <div className="flex flex-wrap items-center justify-between gap-3">
            <h2 className="text-sm font-semibold">
              Selected photos ({items.length})
            </h2>
            <div className="flex flex-wrap items-center gap-2">
              {failedCount > 0 && (
                <button
                  type="button"
                  disabled={uploading}
                  onClick={() => runQueue(["failed"])}
                  className="inline-flex items-center gap-1.5 rounded-full border border-red-200 bg-red-50 px-3.5 py-1.5 text-xs font-medium text-red-800 hover:bg-red-100 disabled:opacity-60"
                >
                  <RefreshCw className="h-3.5 w-3.5" aria-hidden="true" />
                  Retry failed ({failedCount})
                </button>
              )}
              {readyCount > 0 && (
                <button
                  type="button"
                  disabled={uploading}
                  onClick={() => runQueue(["ready"])}
                  className="inline-flex items-center gap-1.5 rounded-full bg-[var(--ink)] px-4 py-1.5 text-xs font-medium text-white hover:bg-stone-700 disabled:opacity-60"
                >
                  <Upload className="h-3.5 w-3.5" aria-hidden="true" />
                  {uploading ? "Uploading…" : `Upload ${readyCount} ${readyCount === 1 ? "photo" : "photos"}`}
                </button>
              )}
            </div>
          </div>

          <ul className="mt-4 grid gap-3 sm:grid-cols-2">
            {items.map((item) => (
              <li
                key={item.localId}
                className="flex items-start gap-3 rounded-xl border border-[var(--border)] bg-[var(--bg)] p-2.5"
              >
                {/* eslint-disable-next-line @next/next/no-img-element */}
                <img
                  src={item.previewUrl}
                  alt={item.file.name}
                  className="h-16 w-16 shrink-0 rounded-lg object-cover"
                />

                <div className="min-w-0 flex-1">
                  <div className="flex items-start justify-between gap-2">
                    <p className="truncate text-xs font-medium text-[var(--ink)]">{item.file.name}</p>
                    {!uploading && item.state !== "done" && (
                      <button
                        type="button"
                        onClick={() => removeItem(item.localId)}
                        aria-label={`Remove ${item.file.name}`}
                        className="text-[var(--ink-muted)] hover:text-[var(--ink)]"
                      >
                        <X className="h-4 w-4" aria-hidden="true" />
                      </button>
                    )}
                  </div>
                  <p className="mt-0.5 text-[11px] text-[var(--ink-muted)]">{formatBytes(item.file.size)}</p>

                  {(item.state === "preparing" || item.state === "uploading" || item.state === "verifying") && (
                    <div className="mt-2">
                      <div className="h-1.5 w-full overflow-hidden rounded-full bg-stone-200">
                        <div
                          className="h-full rounded-full bg-[var(--accent)] transition-all"
                          style={{ width: `${item.progress}%` }}
                        />
                      </div>
                      <p className="mt-1 text-[11px] text-[var(--ink-muted)]">
                        {item.state === "preparing"
                          ? "Preparing Drive session…"
                          : item.state === "verifying"
                            ? "Verifying upload…"
                            : `Uploading ${item.progress}%`}
                      </p>
                    </div>
                  )}

                  {item.state === "done" && (
                    <p className="mt-1.5 inline-flex items-center gap-1 text-[11px] font-medium text-emerald-700">
                      <CheckCircle2 className="h-3.5 w-3.5" aria-hidden="true" />
                      Saved — processing thumbnail
                    </p>
                  )}

                  {(item.state === "invalid" || item.state === "failed") && item.error && (
                    <p className="mt-1.5 inline-flex items-start gap-1 text-[11px] text-red-700">
                      <AlertCircle className="mt-0.5 h-3.5 w-3.5 shrink-0" aria-hidden="true" />
                      {item.error}
                    </p>
                  )}
                </div>
              </li>
            ))}
          </ul>
        </div>
      )}
    </div>
  );
}
