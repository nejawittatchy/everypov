import Link from "next/link";

export default function ForgotPasswordPage() {
  return (
    <div>
      <h1 className="text-xl font-semibold tracking-tight">Reset your password</h1>
      <p className="mt-1.5 text-sm text-[var(--ink-muted)]">
        Enter your email address to receive a password reset link once email auth is wired in
        Milestone 2.
      </p>
      <p className="mt-6 text-sm">
        <Link href="/login" className="font-medium text-[var(--accent)] hover:text-[var(--accent-hover)]">
          Back to sign in
        </Link>
      </p>
    </div>
  );
}
