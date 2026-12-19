import Link from "next/link";
import { ArrowRight, Camera, HardDrive, Lock, QrCode, Sparkles } from "lucide-react";

const steps = [
  {
    icon: HardDrive,
    title: "1. Connect your Google Drive",
    description:
      "Link your Google account once. EveryPOV creates a private folder in your Drive for each event using least-privilege access."
  },
  {
    icon: QrCode,
    title: "2. Share your event QR code",
    description:
      "Guests scan the QR code or tap the link from any phone browser. No app install and no mandatory account creation."
  },
  {
    icon: Camera,
    title: "3. Collect every perspective",
    description:
      "Guests capture or pick photos and upload originals straight into your linked Google Drive, while a fast shared gallery brings moments together."
  }
];

export default function HomePage() {
  return (
    <>
      <section className="mx-auto max-w-6xl px-4 pb-20 pt-16 sm:px-6 sm:pt-24">
        <div className="max-w-3xl">
          <p className="inline-flex items-center gap-2 rounded-full border border-[var(--border)] bg-[var(--surface)] px-3.5 py-1 text-xs font-medium text-[var(--ink-muted)]">
            <HardDrive className="h-3.5 w-3.5 text-[var(--accent)]" aria-hidden="true" />
            Originals saved directly to your Google Drive
          </p>

          <h1 className="mt-6 text-4xl font-semibold tracking-tight text-[var(--ink)] sm:text-6xl sm:leading-[1.08]">
            One event. Many people. Countless perspectives.
          </h1>

          <p className="mt-5 max-w-2xl text-lg leading-relaxed text-[var(--ink-muted)]">
            EveryPOV gives organisers a single QR code so every guest can drop candid photos
            straight into one private collection — stored directly in the organiser&apos;s own
            Google Drive.
          </p>

          <div className="mt-9 flex flex-wrap items-center gap-3">
            <Link
              href="/register"
              className="inline-flex items-center gap-2 rounded-full bg-[var(--ink)] px-6 py-3 text-sm font-medium text-white transition hover:bg-stone-700"
            >
              Bring every perspective together
              <ArrowRight className="h-4 w-4" aria-hidden="true" />
            </Link>
            <Link
              href="/how-it-works"
              className="inline-flex items-center gap-2 rounded-full border border-[var(--border)] bg-[var(--surface)] px-6 py-3 text-sm font-medium text-[var(--ink)] transition hover:bg-[var(--surface-muted)]"
            >
              Explore how it works
            </Link>
          </div>
        </div>

        <div className="mt-16 grid gap-5 md:grid-cols-3">
          {steps.map(({ icon: Icon, title, description }) => (
            <article
              key={title}
              className="rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-6 shadow-xs"
            >
              <div className="flex h-10 w-10 items-center justify-center rounded-xl bg-[var(--surface-muted)] text-[var(--accent)]">
                <Icon className="h-5 w-5" aria-hidden="true" />
              </div>
              <h2 className="mt-4 text-base font-semibold tracking-tight">{title}</h2>
              <p className="mt-2 text-sm leading-relaxed text-[var(--ink-muted)]">{description}</p>
            </article>
          ))}
        </div>
      </section>

      <section className="border-t border-[var(--border)] bg-[var(--surface)]">
        <div className="mx-auto grid max-w-6xl gap-8 px-4 py-16 sm:px-6 md:grid-cols-2 md:items-center">
          <div>
            <h2 className="text-2xl font-semibold tracking-tight sm:text-3xl">
              Private by default. Simple on purpose.
            </h2>
            <p className="mt-3 text-sm leading-relaxed text-[var(--ink-muted)]">
              No social feeds, likes, followers, or public discovery. Guests only see what you
              allow, upload and viewing permissions stay separate, and your original photographs
              remain inside your Google Drive.
            </p>
          </div>
          <div className="grid gap-3 text-sm">
            <div className="flex items-start gap-3 rounded-xl border border-[var(--border)] bg-[var(--bg)] p-4">
              <Lock className="mt-0.5 h-4 w-4 shrink-0 text-[var(--accent)]" aria-hidden="true" />
              <div>
                <p className="font-medium">No Drive tokens exposed to guests</p>
                <p className="mt-0.5 text-[var(--ink-muted)]">
                  Uploads use short-lived server-initiated resumable sessions scoped to a single
                  event folder.
                </p>
              </div>
            </div>
            <div className="flex items-start gap-3 rounded-xl border border-[var(--border)] bg-[var(--bg)] p-4">
              <Sparkles className="mt-0.5 h-4 w-4 shrink-0 text-[var(--accent)]" aria-hidden="true" />
              <div>
                <p className="font-medium">Fast, privacy-clean galleries</p>
                <p className="mt-0.5 text-[var(--ink-muted)]">
                  Thumbnails are generated as lightweight WebP images with GPS metadata stripped.
                </p>
              </div>
            </div>
          </div>
        </div>
      </section>
    </>
  );
}
