import Link from "next/link";

export default function RegisterPage() {
  return (
    <div>
      <h1 className="text-xl font-semibold tracking-tight">Create your organiser account</h1>
      <p className="mt-1.5 text-sm text-[var(--ink-muted)]">
        After signing up, you&apos;ll connect Google Drive so guests can upload directly to
        your event folders.
      </p>
      <p className="mt-6 rounded-xl border border-[var(--border)] bg-[var(--bg)] p-4 text-sm text-[var(--ink-muted)]">
        Registration &amp; Google Drive OAuth flow are queued for Milestones 2–3 (`EP-005`,
        `EP-007`).
      </p>
      <p className="mt-6 text-center text-sm text-[var(--ink-muted)]">
        Already have an account?{" "}
        <Link href="/login" className="font-medium text-[var(--accent)] hover:text-[var(--accent-hover)]">
          Sign in
        </Link>
      </p>
    </div>
  );
}
