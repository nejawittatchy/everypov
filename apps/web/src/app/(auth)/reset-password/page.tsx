"use client";

import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { Suspense, useState, type FormEvent } from "react";
import { authService } from "@/services/auth";
import { ApiClientError } from "@/services/api/client";

function ResetPasswordForm() {
  const searchParams = useSearchParams();
  const email = searchParams.get("email") ?? "";
  const token = searchParams.get("token") ?? "";
  const [newPassword, setNewPassword] = useState("");
  const [done, setDone] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  async function handleSubmit(e: FormEvent) {
    e.preventDefault();
    setError(null);
    setBusy(true);
    try {
      await authService.resetPassword({ email, token, newPassword });
      setDone(true);
    } catch (err) {
      setError(err instanceof ApiClientError ? err.message : "Could not reset password.");
    } finally {
      setBusy(false);
    }
  }

  if (!email || !token) {
    return (
      <div className="text-sm text-[var(--ink-muted)]">
        <p>This password reset link is incomplete.</p>
        <Link href="/forgot-password" className="mt-4 inline-block font-medium text-[var(--accent)]">
          Request a new reset link
        </Link>
      </div>
    );
  }

  return done ? (
    <div>
      <div role="status" className="rounded-xl border border-emerald-200 bg-emerald-50 p-4 text-sm text-emerald-900">
        Your password has been updated.
      </div>
      <Link
        href="/login"
        className="mt-5 inline-flex w-full justify-center rounded-full bg-[var(--ink)] px-5 py-2.5 text-sm font-medium text-white transition hover:bg-stone-700"
      >
        Sign in
      </Link>
    </div>
  ) : (
    <form onSubmit={handleSubmit} className="space-y-4">
      {error && (
        <div role="alert" className="rounded-xl border border-red-200 bg-red-50 px-3.5 py-2.5 text-sm text-red-800">
          {error}
        </div>
      )}
      <div>
        <label htmlFor="new-password" className="block text-sm font-medium text-[var(--ink)]">
          New password
        </label>
        <p id="reset-hint" className="mt-1 text-xs text-[var(--ink-muted)]">
          At least 8 characters with a lowercase letter and a number.
        </p>
        <input
          id="new-password"
          name="new-password"
          type="password"
          required
          minLength={8}
          pattern="(?=.*\d)(?=.*[a-z]).{8,}"
          autoComplete="new-password"
          aria-describedby="reset-hint"
          value={newPassword}
          onChange={(e) => setNewPassword(e.target.value)}
          className="field-input mt-1.5 block w-full rounded-xl border border-[var(--border)] bg-white px-3.5 py-2.5 text-sm text-[var(--ink)] focus:border-[var(--accent)] focus:outline-none"
        />
      </div>
      <button
        type="submit"
        disabled={busy}
        className="w-full rounded-full bg-[var(--ink)] px-5 py-2.5 text-sm font-medium text-white transition hover:bg-stone-700 disabled:opacity-60"
      >
        {busy ? "Updating…" : "Update password"}
      </button>
    </form>
  );
}

export default function ResetPasswordPage() {
  return (
    <div>
      <h1 className="text-xl font-semibold tracking-tight">Choose a new password</h1>
      <div className="mt-5">
        <Suspense fallback={<p className="text-sm text-[var(--ink-muted)]">Loading…</p>}>
          <ResetPasswordForm />
        </Suspense>
      </div>
    </div>
  );
}
