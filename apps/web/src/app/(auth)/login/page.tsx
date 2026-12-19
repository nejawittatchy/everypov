import Link from "next/link";

export default function LoginPage() {
  return (
    <div>
      <h1 className="text-xl font-semibold tracking-tight">Sign in to EveryPOV</h1>
      <p className="mt-1.5 text-sm text-[var(--ink-muted)]">
        Manage your events, Google Drive storage connection, and guest galleries.
      </p>
      <p className="mt-6 rounded-xl border border-[var(--border)] bg-[var(--bg)] p-4 text-sm text-[var(--ink-muted)]">
        Authentication API wiring is coming next in Milestone 2 (`EP-005`).
      </p>
      <div className="mt-6 flex items-center justify-between text-sm">
        <Link href="/forgot-password" className="text-[var(--ink-muted)] hover:text-[var(--ink)]">
          Forgot password?
        </Link>
        <Link href="/register" className="font-medium text-[var(--accent)] hover:text-[var(--accent-hover)]">
          Create account
        </Link>
      </div>
    </div>
  );
}
