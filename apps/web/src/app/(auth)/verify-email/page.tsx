"use client";

import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { Suspense, useEffect, useState } from "react";
import { authService } from "@/services/auth";
import { ApiClientError } from "@/services/api/client";

function VerifyEmailInner() {
  const searchParams = useSearchParams();
  const userId = searchParams.get("userId") ?? "";
  const token = searchParams.get("token") ?? "";
  const [status, setStatus] = useState<"loading" | "ok" | "error">("loading");
  const [message, setMessage] = useState("Verifying your email address…");

  useEffect(() => {
    if (!userId || !token) {
      setStatus("error");
      setMessage("Verification link is missing required parameters.");
      return;
    }

    authService
      .verifyEmail({ userId, token })
      .then(() => {
        setStatus("ok");
        setMessage("Your email address is verified.");
      })
      .catch((err) => {
        setStatus("error");
        setMessage(err instanceof ApiClientError ? err.message : "Verification failed.");
      });
  }, [userId, token]);

  return (
    <div>
      <div
        role={status === "error" ? "alert" : "status"}
        className={`rounded-xl border p-4 text-sm ${
          status === "ok"
            ? "border-emerald-200 bg-emerald-50 text-emerald-900"
            : status === "error"
              ? "border-red-200 bg-red-50 text-red-800"
              : "border-[var(--border)] bg-[var(--bg)] text-[var(--ink-muted)]"
        }`}
      >
        {message}
      </div>
      <Link
        href={status === "ok" ? "/dashboard" : "/login"}
        className="mt-5 inline-flex w-full justify-center rounded-full bg-[var(--ink)] px-5 py-2.5 text-sm font-medium text-white transition hover:bg-stone-700"
      >
        {status === "ok" ? "Go to dashboard" : "Back to sign in"}
      </Link>
    </div>
  );
}

export default function VerifyEmailPage() {
  return (
    <div>
      <h1 className="text-xl font-semibold tracking-tight">Email verification</h1>
      <div className="mt-5">
        <Suspense fallback={<p className="text-sm text-[var(--ink-muted)]">Loading…</p>}>
          <VerifyEmailInner />
        </Suspense>
      </div>
    </div>
  );
}
