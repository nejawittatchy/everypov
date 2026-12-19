import type { Metadata, Viewport } from "next";
import "./globals.css";

export const metadata: Metadata = {
  title: {
    default: "EveryPOV — Every moment has more than one perspective",
    template: "%s | EveryPOV"
  },
  description:
    "Collect every guest's perspective from your event into one shared gallery, saved directly to your Google Drive.",
  manifest: "/manifest.json"
};

export const viewport: Viewport = {
  themeColor: "#1c1917",
  width: "device-width",
  initialScale: 1
};

export default function RootLayout({
  children
}: Readonly<{
  children: React.ReactNode;
}>) {
  return (
    <html lang="en">
      <body className="min-h-dvh bg-[var(--bg)] text-[var(--ink)]">{children}</body>
    </html>
  );
}
