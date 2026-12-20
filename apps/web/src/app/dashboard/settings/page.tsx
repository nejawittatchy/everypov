"use client";

import { useRouter } from "next/navigation";
import { useEffect, useState, type FormEvent } from "react";
import { HardDrive } from "lucide-react";
import { ConfirmDialog } from "@/components/common/ConfirmDialog";
import { DashboardHeader } from "@/components/dashboard/DashboardHeader";
import { authService } from "@/services/auth";
import { googleDriveService } from "@/services/googleDrive";
import { ApiClientError } from "@/services/api/client";
import type { UserProfileDto } from "@/types/api";

export default function SettingsPage() {
  const router = useRouter();
  const [user, setUser] = useState<UserProfileDto | null>(null);
  const [displayName, setDisplayName] = useState("");
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [notice, setNotice] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [deleteOpen, setDeleteOpen] = useState(false);
  const [deleting, setDeleting] = useState(false);

  useEffect(() => {
    authService
      .getMe()
      .then((me) => {
        setUser(me);
        setDisplayName(me.displayName);
      })
      .catch((err) => {
        if (err instanceof ApiClientError && err.status === 401) {
          router.replace("/login");
          return;
        }
        setError("Could not load settings.");
      })
      .finally(() => setLoading(false));
  }, [router]);

  async function handleSaveProfile(e: FormEvent) {
    e.preventDefault();
    setSaving(true);
    setError(null);
    setNotice(null);
    try {
      const updated = await authService.updateMe(displayName.trim());
      setUser(updated);
      setNotice("Profile updated.");
    } catch (err) {
      setError(err instanceof ApiClientError ? err.message : "Could not update profile.");
    } finally {
      setSaving(false);
    }
  }

  async function handleConnectDrive() {
    setError(null);
    try {
      const { authorizationUrl } = await googleDriveService.startConnect();
      window.location.assign(authorizationUrl);
    } catch (err) {
      setError(err instanceof ApiClientError ? err.message : "Could not start Google Drive connection.");
    }
  }

  async function handleDeleteAccount() {
    setDeleting(true);
    try {
      await authService.deleteAccount();
      router.push("/");
    } catch (err) {
      setError(err instanceof ApiClientError ? err.message : "Could not delete account.");
      setDeleting(false);
    }
  }

  if (loading || !user) {
    return (
      <main className="mx-auto max-w-3xl px-4 py-16 text-sm text-[var(--ink-muted)] sm:px-6">
        {loading ? "Loading settings…" : error ?? "Redirecting…"}
      </main>
    );
  }

  const drive = user.googleDrive;

  return (
    <>
      <DashboardHeader user={user} />
      <main className="mx-auto max-w-3xl space-y-6 px-4 py-10 sm:px-6">
        <h1 className="text-2xl font-semibold tracking-tight">Account settings</h1>

        {notice && (
          <div role="status" className="rounded-xl border border-emerald-200 bg-emerald-50 px-4 py-3 text-sm text-emerald-900">
            {notice}
          </div>
        )}
        {error && (
          <div role="alert" className="rounded-xl border border-red-200 bg-red-50 px-4 py-3 text-sm text-red-800">
            {error}
          </div>
        )}

        <form onSubmit={handleSaveProfile} className="space-y-4 rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-6 shadow-xs">
          <h2 className="text-base font-semibold">Profile</h2>
          <div>
            <label htmlFor="settings-name" className="block text-sm font-medium">
              Full name
            </label>
            <input
              id="settings-name"
              type="text"
              required
              maxLength={120}
              autoComplete="name"
              value={displayName}
              onChange={(e) => setDisplayName(e.target.value)}
              className="field-input mt-1.5 block w-full rounded-xl border border-[var(--border)] bg-white px-3.5 py-2.5 text-sm"
            />
          </div>
          <div>
            <p className="text-sm font-medium">Email address</p>
            <p className="mt-1 text-sm text-[var(--ink-muted)]">
              {user.email} · {user.isEmailVerified ? "Verified" : "Verification pending"}
            </p>
          </div>
          <div className="flex justify-end">
            <button
              type="submit"
              disabled={saving}
              className="rounded-full bg-[var(--ink)] px-5 py-2 text-sm font-medium text-white transition hover:bg-stone-700 disabled:opacity-60"
            >
              {saving ? "Saving…" : "Save profile"}
            </button>
          </div>
        </form>

        <section className="rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-6 shadow-xs">
          <div className="flex flex-wrap items-center justify-between gap-4">
            <div className="flex items-start gap-3">
              <HardDrive className="mt-0.5 h-5 w-5 text-[var(--accent)]" aria-hidden="true" />
              <div>
                <h2 className="text-base font-semibold">Google Drive connection</h2>
                <p className="mt-1 text-sm text-[var(--ink-muted)]">
                  {drive?.status === "Connected"
                    ? `Connected to ${drive.googleAccountEmail}.`
                    : "Not connected. Required to activate events and receive guest photos."}
                </p>
              </div>
            </div>
            <button
              type="button"
              onClick={handleConnectDrive}
              className="rounded-full border border-[var(--border)] bg-white px-4 py-2 text-sm font-medium transition hover:bg-[var(--surface-muted)]"
            >
              {drive?.status === "Connected" ? "Reconnect Google Drive" : "Connect Google Drive"}
            </button>
          </div>
        </section>

        <section className="rounded-2xl border border-red-200 bg-red-50/40 p-6">
          <h2 className="text-base font-semibold text-red-900">Danger zone</h2>
          <p className="mt-1 text-sm text-red-800/80">
            Deleting your account disconnects Google Drive and marks your EveryPOV account for removal.
          </p>
          <button
            type="button"
            onClick={() => setDeleteOpen(true)}
            className="mt-4 rounded-full bg-red-600 px-4 py-2 text-sm font-medium text-white transition hover:bg-red-700"
          >
            Delete account
          </button>
        </section>
      </main>

      <ConfirmDialog
        open={deleteOpen}
        title="Delete your EveryPOV account?"
        description="Your Google Drive connection will be revoked immediately and you will be signed out. Existing photos inside your Google Drive remain in your Drive."
        confirmLabel="Delete account"
        destructive
        busy={deleting}
        onConfirm={handleDeleteAccount}
        onCancel={() => setDeleteOpen(false)}
      />
    </>
  );
}
