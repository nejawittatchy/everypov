"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState, type FormEvent } from "react";
import { Eye, EyeOff } from "lucide-react";
import { authService } from "@/services/auth";
import { ApiClientError } from "@/services/api/client";

export default function RegisterPage() {
  const router = useRouter();
  const [displayName, setDisplayName] = useState("");
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [showPassword, setShowPassword] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);

  async function handleSubmit(e: FormEvent) {
    e.preventDefault();
    setError(null);
    setSubmitting(true);
    try {
      await authService.register({
        displayName: displayName.trim(),
        email: email.trim(),
        password
      });
      router.push("/dashboard");
    } catch (err) {
      if (err instanceof ApiClientError) {
        const detailLines = err.details ? Object.values(err.details).flat() : [];
        setError(detailLines.length > 0 ? detailLines.join(" ") : err.message);
      } else {
        setError("Unable to create account right now. Check that the API is running.");
      }
    } finally {
      setSubmitting(false);
    }
  }

  return (
    <div>
      <h1 className="text-xl font-semibold tracking-tight">Create your organiser account</h1>
      <p className="mt-1.5 text-sm text-[var(--ink-muted)]">
        After signing up, you&apos;ll connect Google Drive so guests can upload directly to
        your event folders.
      </p>

      <form onSubmit={handleSubmit} className="mt-6 space-y-4">
        {error && (
          <div role="alert" className="rounded-xl border border-red-200 bg-red-50 px-3.5 py-2.5 text-sm text-red-800">
            {error}
          </div>
        )}

        <div>
          <label htmlFor="full-name" className="block text-sm font-medium text-[var(--ink)]">
            Full name
          </label>
          <input
            id="full-name"
            name="full-name"
            type="text"
            required
            maxLength={120}
            autoComplete="name"
            enterKeyHint="next"
            value={displayName}
            onChange={(e) => setDisplayName(e.target.value)}
            className="field-input mt-1.5 block w-full rounded-xl border border-[var(--border)] bg-white px-3.5 py-2.5 text-sm text-[var(--ink)] transition focus:border-[var(--accent)] focus:outline-none"
          />
        </div>

        <div>
          <label htmlFor="email" className="block text-sm font-medium text-[var(--ink)]">
            Email address
          </label>
          <input
            id="email"
            name="email"
            type="email"
            required
            autoComplete="username"
            spellCheck={false}
            enterKeyHint="next"
            value={email}
            onChange={(e) => setEmail(e.target.value)}
            className="field-input mt-1.5 block w-full rounded-xl border border-[var(--border)] bg-white px-3.5 py-2.5 text-sm text-[var(--ink)] transition focus:border-[var(--accent)] focus:outline-none"
          />
        </div>

        <div>
          <label htmlFor="new-password" className="block text-sm font-medium text-[var(--ink)]">
            Password
          </label>
          <p id="password-hint" className="mt-1 text-xs text-[var(--ink-muted)]">
            At least 8 characters with a lowercase letter and a number.
          </p>
          <div className="relative mt-1.5">
            <input
              id="new-password"
              name="new-password"
              type={showPassword ? "text" : "password"}
              required
              minLength={8}
              pattern="(?=.*\d)(?=.*[a-z]).{8,}"
              autoComplete="new-password"
              enterKeyHint="done"
              aria-describedby="password-hint"
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              className="field-input block w-full rounded-xl border border-[var(--border)] bg-white py-2.5 pl-3.5 pr-11 text-sm text-[var(--ink)] transition focus:border-[var(--accent)] focus:outline-none"
            />
            <button
              type="button"
              onClick={() => setShowPassword((prev) => !prev)}
              aria-label={showPassword ? "Hide password" : "Show password"}
              aria-pressed={showPassword}
              className="absolute inset-y-0 right-0 flex items-center px-3 text-[var(--ink-muted)] hover:text-[var(--ink)]"
            >
              {showPassword ? <EyeOff className="h-4 w-4" aria-hidden="true" /> : <Eye className="h-4 w-4" aria-hidden="true" />}
            </button>
          </div>
        </div>

        <button
          type="submit"
          disabled={submitting}
          className="w-full rounded-full bg-[var(--ink)] px-5 py-2.5 text-sm font-medium text-white transition hover:bg-stone-700 disabled:opacity-60"
        >
          {submitting ? "Creating account…" : "Create account"}
        </button>
      </form>

      <p className="mt-6 text-center text-sm text-[var(--ink-muted)]">
        Already have an account?{" "}
        <Link href="/login" className="font-medium text-[var(--accent)] hover:text-[var(--accent-hover)]">
          Sign in
        </Link>
      </p>
    </div>
  );
}
