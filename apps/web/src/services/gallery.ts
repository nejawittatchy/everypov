import { apiRequest } from "@/services/api/client";
import type {
  CursorPage,
  GalleryPhotoDto,
  ReportStatus,
  ReportSummaryDto
} from "@/types/api";

const API_BASE_URL =
  process.env.NEXT_PUBLIC_API_BASE_URL?.replace(/\/$/, "") ??
  "http://localhost:5000/api/v1";

export const galleryService = {
  list: (eventId: string, cursor?: string | null, limit = 24) => {
    const qs = new URLSearchParams({ limit: String(limit) });
    if (cursor) qs.set("cursor", cursor);
    return apiRequest<CursorPage<GalleryPhotoDto>>(`/events/${eventId}/gallery?${qs.toString()}`);
  },

  getDownloadUrl: (eventId: string, photoId: string) =>
    `${API_BASE_URL}/events/${eventId}/photos/${photoId}/download`,

  async downloadOriginal(eventId: string, photoId: string, fileName: string): Promise<void> {
    const res = await fetch(this.getDownloadUrl(eventId, photoId), {
      credentials: "include"
    });
    if (!res.ok) {
      throw new Error(res.status === 403 ? "Downloads are disabled for this event." : "Could not download photo.");
    }
    const blob = await res.blob();
    const url = URL.createObjectURL(blob);
    const link = document.createElement("a");
    link.href = url;
    link.download = fileName;
    document.body.append(link);
    link.click();
    link.remove();
    URL.revokeObjectURL(url);
  },

  reportPhoto: (eventId: string, photoId: string, payload: { reason: string; description?: string | null }) =>
    apiRequest<{ id: string; status: ReportStatus }>(`/events/${eventId}/photos/${photoId}/report`, {
      method: "POST",
      body: JSON.stringify(payload)
    }),

  listEventReports: (eventId: string) =>
    apiRequest<ReportSummaryDto[]>(`/events/${eventId}/reports`),

  resolveEventReport: (
    eventId: string,
    reportId: string,
    payload: { status: ReportStatus; resolutionNote?: string | null; removePhoto: boolean }
  ) =>
    apiRequest<{ resolved: boolean; status: ReportStatus }>(
      `/events/${eventId}/reports/${reportId}/resolve`,
      {
        method: "POST",
        body: JSON.stringify(payload)
      }
    )
};
