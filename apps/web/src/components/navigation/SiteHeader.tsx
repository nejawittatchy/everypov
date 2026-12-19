import Link from "next/link";
import { Aperture } from "lucide-react";

export function SiteHeader() {
  return (
    <header className="sticky top-0 z-30 border-b border-[var(--border)] bg-[var(--bg)]/90 backdrop-blur-md">
      <div className="mx-auto flex max-w-6xl items-center justify-between px-4 py-3.5 sm:px-6">
        <Link href="/" className="flex items-center gap-2 font-semibold tracking-tight">
          <span className="flex h-8 w-8 items-center justify-center rounded-lg bg-[var(--ink)] text-white">
            <Aperture className="h-4.5 w-4.5" aria-hidden="true" />
          </span>
          <span className="text-base">EveryPOV</span>
        </Link>

        <nav aria-label="Primary" className="hidden items-center gap-6 text-sm text-[var(--ink-muted)] md:flex">
          <Link href="/how-it-works" className="transition hover:text-[var(--ink)]">
            How it works
          </Link>
          <Link href="/features" className="transition hover:text-[var(--ink)]">
            Features
          </Link>
          <Link href="/pricing" className="transition hover:text-[var(--ink)]">
            Pricing
          </Link>
          <Link href="/about" className="transition hover:text-[var(--ink)]">
            About
          </Link>
        </nav>

        <div className="flex items-center gap-2.5 text-sm">
          <Link
            href="/login"
            className="rounded-full px-3.5 py-2 font-medium text-[var(--ink-muted)] transition hover:text-[var(--ink)]"
          >
            Sign in
          </Link>
          <Link
            href="/register"
            className="rounded-full bg-[var(--ink)] px-4 py-2 font-medium text-white transition hover:bg-stone-700"
          >
            Create an event
          </Link>
        </div>
      </div>
    </header>
  );
}
