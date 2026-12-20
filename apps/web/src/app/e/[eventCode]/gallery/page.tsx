import type { Metadata } from "next";
import Link from "next/link";
import { ArrowLeft } from "lucide-react";
import { EventGalleryView } from "@/components/gallery/EventGalleryView";

export const metadata: Metadata = {
  title: "Event gallery",
  robots: { index: false, follow: false }
};

export default async function EventGalleryPage({
  params
}: {
  params: Promise<{ eventCode: string }>;
}) {
  const { eventCode } = await params;

  return (
    <main className="mx-auto max-w-6xl px-4 py-8 sm:px-6 sm:py-12">
      <Link
        href={`/e/${eventCode}`}
        className="mb-5 inline-flex items-center gap-1.5 text-sm text-[var(--ink-muted)] hover:text-[var(--ink)]"
      >
        <ArrowLeft className="h-4 w-4" aria-hidden="true" />
        Back to event
      </Link>
      <EventGalleryView eventCode={eventCode} />
    </main>
  );
}
