"use client";

import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { Aperture, LayoutDashboard, LogOut, Settings } from "lucide-react";
import { authService } from "@/services/auth";
import type { UserProfileDto } from "@/types/api";

interface DashboardHeaderProps {
  user: UserProfileDto;
}

export function DashboardHeader({ user }: DashboardHeaderProps) {
  const pathname = usePathname();
  const router = useRouter();

  async function handleLogout() {
    try {
      await authService.logout();
    } finally {
      router.push("/login");
    }
  }

  return (
    <header className="sticky top-0 z-30 border-b border-[var(--border)] bg-[var(--surface)]/95 backdrop-blur-md">
      <div className="mx-auto flex max-w-6xl items-center justify-between gap-4 px-4 py-3 sm:px-6">
        <div className="flex items-center gap-6">
          <Link href="/dashboard" className="flex items-center gap-2 font-semibold tracking-tight">
            <span className="flex h-8 w-8 items-center justify-center rounded-lg bg-[var(--ink)] text-white">
              <Aperture className="h-4.5 w-4.5" aria-hidden="true" />
            </span>
            <span>EveryPOV</span>
          </Link>

          <nav aria-label="Dashboard" className="hidden items-center gap-1 sm:flex">
            <Link
              href="/dashboard"
              className={`inline-flex items-center gap-1.5 rounded-full px-3.5 py-1.5 text-sm font-medium transition ${
                pathname === "/dashboard" || pathname.startsWith("/dashboard/events")
                  ? "bg-[var(--surface-muted)] text-[var(--ink)]"
                  : "text-[var(--ink-muted)] hover:text-[var(--ink)]"
              }`}
            >
              <LayoutDashboard className="h-4 w-4" aria-hidden="true" />
              Events
            </Link>
            <Link
              href="/dashboard/settings"
              className={`inline-flex items-center gap-1.5 rounded-full px-3.5 py-1.5 text-sm font-medium transition ${
                pathname === "/dashboard/settings"
                  ? "bg-[var(--surface-muted)] text-[var(--ink)]"
                  : "text-[var(--ink-muted)] hover:text-[var(--ink)]"
              }`}
            >
              <Settings className="h-4 w-4" aria-hidden="true" />
              Settings
            </Link>
          </nav>
        </div>

        <div className="flex items-center gap-3 text-sm">
          <span className="hidden text-[var(--ink-muted)] md:inline">{user.displayName}</span>
          <Link
            href="/dashboard/settings"
            className="inline-flex h-8 w-8 items-center justify-center rounded-full border border-[var(--border)] text-[var(--ink-muted)] hover:text-[var(--ink)] sm:hidden"
            aria-label="Settings"
          >
            <Settings className="h-4 w-4" aria-hidden="true" />
          </Link>
          <button
            type="button"
            onClick={handleLogout}
            className="inline-flex items-center gap-1.5 rounded-full border border-[var(--border)] px-3.5 py-1.5 font-medium text-[var(--ink-muted)] transition hover:bg-[var(--surface-muted)] hover:text-[var(--ink)]"
          >
            <LogOut className="h-3.5 w-3.5" aria-hidden="true" />
            <span className="hidden sm:inline">Sign out</span>
          </button>
        </div>
      </div>
    </header>
  );
}
