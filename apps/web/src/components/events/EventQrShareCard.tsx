"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { Check, Copy, Download, ExternalLink, QrCode, Share2 } from "lucide-react";
import { participantsService } from "@/services/participants";

interface EventQrShareCardProps {
  eventId: string;
  eventName: string;
  accessCode: string;
  shareUrl: string;
}

export function EventQrShareCard({
  eventId,
  eventName,
  accessCode,
  shareUrl
}: EventQrShareCardProps) {
  const [qrPreviewUrl, setQrPreviewUrl] = useState<string | null>(null);
  const [copied, setCopied] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [canNativeShare, setCanNativeShare] = useState(false);

  useEffect(() => {
    setCanNativeShare(typeof navigator !== "undefined" && typeof navigator.share === "function");
    let activeUrl: string | null = null;
    let cancelled = false;

    participantsService.fetchQrPreviewObjectUrl(eventId).then((url) => {
      if (cancelled) {
        if (url) URL.revokeObjectURL(url);
        return;
      }
      activeUrl = url;
      setQrPreviewUrl(url);
    });

    return () => {
      cancelled = true;
      if (activeUrl) URL.revokeObjectURL(activeUrl);
    };
  }, [eventId]);

  async function handleCopy() {
    await navigator.clipboard.writeText(shareUrl);
    setCopied(true);
    setTimeout(() => setCopied(false), 2000);
  }

  async function handleDownload(format: "png" | "svg") {
    setError(null);
    try {
      await participantsService.downloadQrFile(eventId, accessCode, format);
    } catch {
      setError(`Could not download ${format.toUpperCase()} QR code.`);
    }
  }

  async function handleNativeShare() {
    try {
      await navigator.share({
        title: eventName,
        text: `Share your photos from ${eventName} on EveryPOV.`,
        url: shareUrl
      });
    } catch {
      // User dismissed share sheet.
    }
  }

  return (
    <section className="rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-5 shadow-xs">
      <div className="flex flex-col gap-5 sm:flex-row sm:items-start">
        <div className="flex h-36 w-36 shrink-0 items-center justify-center overflow-hidden rounded-xl border border-[var(--border)] bg-white p-2">
          {qrPreviewUrl ? (
            // eslint-disable-next-line @next/next/no-img-element
            <img
              src={qrPreviewUrl}
              alt={`QR code for ${eventName}`}
              className="h-full w-full object-contain"
            />
          ) : (
            <QrCode className="h-12 w-12 text-stone-300" aria-hidden="true" />
          )}
        </div>

        <div className="min-w-0 flex-1">
          <h2 className="text-sm font-semibold">QR code &amp; share link</h2>
          <p className="mt-1 text-xs text-[var(--ink-muted)]">
            Encodes only the public event link — never tokens or organiser credentials.
          </p>

          <div className="mt-3 flex items-center gap-2">
            <input
              type="text"
              readOnly
              value={shareUrl}
              aria-label="Event share link"
              className="min-w-0 flex-1 rounded-xl border border-[var(--border)] bg-[var(--bg)] px-3 py-2 font-mono text-xs text-[var(--ink)]"
            />
            <button
              type="button"
              onClick={handleCopy}
              className="inline-flex shrink-0 items-center gap-1.5 rounded-xl border border-[var(--border)] bg-white px-3 py-2 text-xs font-medium hover:bg-[var(--surface-muted)]"
            >
              {copied ? (
                <Check className="h-3.5 w-3.5 text-emerald-700" aria-hidden="true" />
              ) : (
                <Copy className="h-3.5 w-3.5" aria-hidden="true" />
              )}
              {copied ? "Copied" : "Copy"}
            </button>
          </div>

          <div className="mt-3 flex flex-wrap items-center gap-2">
            <button
              type="button"
              onClick={() => handleDownload("png")}
              className="inline-flex items-center gap-1.5 rounded-full bg-[var(--ink)] px-3.5 py-1.5 text-xs font-medium text-white transition hover:bg-stone-700"
            >
              <Download className="h-3.5 w-3.5" aria-hidden="true" />
              PNG
            </button>
            <button
              type="button"
              onClick={() => handleDownload("svg")}
              className="inline-flex items-center gap-1.5 rounded-full border border-[var(--border)] bg-white px-3.5 py-1.5 text-xs font-medium text-[var(--ink)] transition hover:bg-[var(--surface-muted)]"
            >
              <Download className="h-3.5 w-3.5" aria-hidden="true" />
              SVG
            </button>
            {canNativeShare && (
              <button
                type="button"
                onClick={handleNativeShare}
                className="inline-flex items-center gap-1.5 rounded-full border border-[var(--border)] bg-white px-3.5 py-1.5 text-xs font-medium text-[var(--ink)] transition hover:bg-[var(--surface-muted)]"
              >
                <Share2 className="h-3.5 w-3.5" aria-hidden="true" />
                Share
              </button>
            )}
            <Link
              href={`/e/${accessCode}`}
              target="_blank"
              rel="noopener noreferrer"
              className="inline-flex items-center gap-1 px-2 py-1.5 text-xs font-medium text-[var(--accent)] hover:text-[var(--accent-hover)]"
            >
              Open guest page
              <ExternalLink className="h-3 w-3" aria-hidden="true" />
            </Link>
          </div>

          {error && (
            <p role="alert" className="mt-2 text-xs text-red-700">
              {error}
            </p>
          )}
        </div>
      </div>
    </section>
  );
}
