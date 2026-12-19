import { SiteHeader } from "@/components/navigation/SiteHeader";

export default function MarketingLayout({
  children
}: Readonly<{
  children: React.ReactNode;
}>) {
  return (
    <div className="flex min-h-dvh flex-col">
      <SiteHeader />
      <main className="flex-1">{children}</main>
      <footer className="border-t border-[var(--border)] bg-[var(--surface)]">
        <div className="mx-auto flex max-w-6xl flex-col items-center justify-between gap-3 px-4 py-8 text-sm text-[var(--ink-muted)] sm:flex-row sm:px-6">
          <p className="font-medium text-[var(--ink)]">EveryPOV · NOYEQ</p>
          <p>One event. Many people. Countless perspectives.</p>
        </div>
      </footer>
    </div>
  );
}
