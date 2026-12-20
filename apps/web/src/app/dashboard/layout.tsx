import type { Metadata } from "next";

export const metadata: Metadata = {
  title: {
    default: "Organiser Dashboard",
    template: "%s | EveryPOV Dashboard"
  },
  robots: { index: false, follow: false }
};

export default function DashboardLayout({
  children
}: Readonly<{
  children: React.ReactNode;
}>) {
  return <div className="min-h-dvh bg-[var(--bg)]">{children}</div>;
}
