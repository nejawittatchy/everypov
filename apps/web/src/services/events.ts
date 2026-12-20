import { apiRequest } from "@/services/api/client";
import type {
  CreateEventRequest,
  EventDetailDto,
  EventSummaryDto,
  PublicEventInfoDto,
  UpdateEventRequest
} from "@/types/api";

export const eventsService = {
  list: () => apiRequest<EventSummaryDto[]>("/events"),

  get: (eventId: string) => apiRequest<EventDetailDto>(`/events/${eventId}`),

  getPublicByCode: (eventCode: string) =>
    apiRequest<PublicEventInfoDto>(`/events/by-code/${encodeURIComponent(eventCode)}`),

  create: (payload: CreateEventRequest) =>
    apiRequest<EventDetailDto>("/events", {
      method: "POST",
      body: JSON.stringify(payload)
    }),

  update: (eventId: string, payload: UpdateEventRequest) =>
    apiRequest<EventDetailDto>(`/events/${eventId}`, {
      method: "PUT",
      body: JSON.stringify(payload)
    }),

  activate: (eventId: string) =>
    apiRequest<EventDetailDto>(`/events/${eventId}/activate`, { method: "POST" }),

  close: (eventId: string) =>
    apiRequest<EventDetailDto>(`/events/${eventId}/close`, { method: "POST" }),

  reopen: (eventId: string) =>
    apiRequest<EventDetailDto>(`/events/${eventId}/reopen`, { method: "POST" }),

  delete: (eventId: string) =>
    apiRequest<{ status: string }>(`/events/${eventId}`, { method: "DELETE" })
};
