import { apiRequest } from "@/services/api/client";
import type {
  CreatedInvitationDto,
  GuestSessionDto,
  InvitationSummaryDto,
  JoinEventRequest,
  ParticipantSummaryDto,
  ValidateInvitationResultDto
} from "@/types/api";

const API_BASE_URL =
  process.env.NEXT_PUBLIC_API_BASE_URL?.replace(/\/$/, "") ??
  "http://localhost:5000/api/v1";

export const participantsService = {
  joinByCode: (eventCode: string, payload: JoinEventRequest) =>
    apiRequest<GuestSessionDto>(`/events/by-code/${encodeURIComponent(eventCode)}/join`, {
      method: "POST",
      body: JSON.stringify(payload)
    }),

  getGuestSessionByCode: (eventCode: string) =>
    apiRequest<GuestSessionDto | null>(`/events/by-code/${encodeURIComponent(eventCode)}/guest-session`),

  leaveGuestSession: (eventId: string) =>
    apiRequest<{ left: boolean }>(`/events/${eventId}/guest-session/leave`, {
      method: "POST"
    }),

  listParticipants: (eventId: string) =>
    apiRequest<ParticipantSummaryDto[]>(`/events/${eventId}/participants`),

  removeParticipant: (eventId: string, participantId: string) =>
    apiRequest<{ removed: boolean }>(`/events/${eventId}/participants/${participantId}`, {
      method: "DELETE"
    }),

  listInvitations: (eventId: string) =>
    apiRequest<InvitationSummaryDto[]>(`/events/${eventId}/invitations`),

  createInvitation: (eventId: string, payload: { expiresAt?: string | null; maxUses?: number | null }) =>
    apiRequest<CreatedInvitationDto>(`/events/${eventId}/invitations`, {
      method: "POST",
      body: JSON.stringify(payload)
    }),

  revokeInvitation: (eventId: string, invitationId: string) =>
    apiRequest<{ revoked: boolean }>(`/events/${eventId}/invitations/${invitationId}`, {
      method: "DELETE"
    }),

  validateInvitation: (token: string) =>
    apiRequest<ValidateInvitationResultDto>(`/invitations/${encodeURIComponent(token)}/validate`, {
      method: "POST"
    }),

  getQrUrl: (eventId: string, format: "png" | "svg", download = false) =>
    `${API_BASE_URL}/events/${eventId}/qr?format=${format}${download ? "&download=true" : ""}`,

  async downloadQrFile(eventId: string, accessCode: string, format: "png" | "svg"): Promise<void> {
    const res = await fetch(this.getQrUrl(eventId, format, true), {
      credentials: "include"
    });
    if (!res.ok) {
      throw new Error("Could not download QR code.");
    }
    const blob = await res.blob();
    const objectUrl = URL.createObjectURL(blob);
    const link = document.createElement("a");
    link.href = objectUrl;
    link.download = `everypov-${accessCode}.${format}`;
    document.body.append(link);
    link.click();
    link.remove();
    URL.revokeObjectURL(objectUrl);
  },

  async fetchQrPreviewObjectUrl(eventId: string): Promise<string | null> {
    try {
      const res = await fetch(this.getQrUrl(eventId, "svg", false), {
        credentials: "include"
      });
      if (!res.ok) return null;
      const blob = await res.blob();
      return URL.createObjectURL(blob);
    } catch {
      return null;
    }
  }
};
