export interface ApiError {
  code: string;
  message: string;
  details?: Record<string, string[]>;
}

export interface ApiResponse<T> {
  success: boolean;
  data?: T;
  error?: ApiError;
  traceId?: string;
}

export interface CursorPage<T> {
  items: T[];
  nextCursor: string | null;
  hasMore: boolean;
}

export interface SystemConfig {
  product: string;
  version: string;
  storage: {
    originalsProvider: "GoogleDrive";
    googleDriveRequired: boolean;
    googleDriveMode: "mock" | "live";
    thumbnailsMode: "mock" | "s3";
  };
  uploadLimits: {
    maxFileSizeBytes: number;
    maxPhotosPerBatch: number;
    maxConcurrentUploads: number;
    allowedContentTypes: string[];
  };
}

export type EventStatus =
  | "Draft"
  | "Active"
  | "Closed"
  | "Archived"
  | "DeletionPending"
  | "Deleted";

export type EventVisibility = "Private" | "Unlisted";

export type StorageConnectionStatus =
  | "Connected"
  | "Revoked"
  | "Error"
  | "Disconnected";

export interface GoogleDriveConnectionSummary {
  id: string;
  googleAccountEmail: string;
  status: StorageConnectionStatus;
  connectedAt: string;
}
