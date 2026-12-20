import { apiRequest } from "@/services/api/client";
import type {
  AdminDashboardDto,
  AdminEventSummaryDto,
  AdminUserSummaryDto,
  ReportStatus,
  ReportSummaryDto
} from "@/types/api";

export const adminService = {
  getDashboard: () => apiRequest<AdminDashboardDto>("/admin/dashboard"),
  listUsers: () => apiRequest<AdminUserSummaryDto[]>("/admin/users"),
  listEvents: () => apiRequest<AdminEventSummaryDto[]>("/admin/events"),
  listReports: () => apiRequest<ReportSummaryDto[]>("/admin/reports"),

  resolveReport: (
    reportId: string,
    payload: { status: ReportStatus; resolutionNote?: string | null; removePhoto: boolean }
  ) =>
    apiRequest<{ resolved: boolean; status: ReportStatus }>(`/admin/reports/${reportId}/resolve`, {
      method: "POST",
      body: JSON.stringify(payload)
    }),

  removePhoto: (photoId: string) =>
    apiRequest<{ removed: boolean }>(`/admin/photos/${photoId}/remove`, {
      method: "POST"
    })
};
