import Link from "next/link";
import { Aperture } from "lucide-react";

export default function AuthLayout({
  children
}: Readonly<{
  children: React.ReactNode;
}>) {
  return (
    <div className="flex min-h-dvh flex-col items-center justify-center px-4 py-12">
      <Link href="/" className="mb-8 flex items-center gap-2 font-semibold tracking-tight">
        <span className="flex h-8 w-8 items-center justify-center rounded-lg bg-[var(--ink)] text-white">
          <Aperture className="h-4.5 w-4.5" aria-hidden="true" />
        </span>
        <span>EveryPOV</span>
      </Link>
      <div className="w-full max-w-md rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-6 shadow-xs sm:p-8">
        {children}
      </div>
    </div>
  );
}
