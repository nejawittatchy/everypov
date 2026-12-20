import { apiRequest } from "@/services/api/client";
import type { GoogleDriveConnectionDto, GoogleDriveConnectResponse } from "@/types/api";

export const googleDriveService = {
  getConnection: () =>
    apiRequest<GoogleDriveConnectionDto | null>("/integrations/google-drive"),

  startConnect: () =>
    apiRequest<GoogleDriveConnectResponse>("/integrations/google-drive/connect", {
      method: "POST"
    }),

  disconnect: () =>
    apiRequest<{ disconnected: boolean }>("/integrations/google-drive", {
      method: "DELETE"
    })
};
