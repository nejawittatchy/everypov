import type { Metadata } from "next";
import Link from "next/link";
import { ArrowLeft } from "lucide-react";
import { GuestPhotoUploader } from "@/components/upload/GuestPhotoUploader";

export const metadata: Metadata = {
  title: "Upload photos",
  robots: { index: false, follow: false }
};

export default async function EventUploadPage({
  params
}: {
  params: Promise<{ eventCode: string }>;
}) {
  const { eventCode } = await params;

  return (
    <main className="mx-auto max-w-2xl px-4 py-8 sm:px-6 sm:py-12">
      <Link
        href={`/e/${eventCode}`}
        className="mb-5 inline-flex items-center gap-1.5 text-sm text-[var(--ink-muted)] hover:text-[var(--ink)]"
      >
        <ArrowLeft className="h-4 w-4" aria-hidden="true" />
        Back to event
      </Link>
      <GuestPhotoUploader eventCode={eventCode} />
    </main>
  );
}
