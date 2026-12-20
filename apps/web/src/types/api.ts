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

export type AccountStatus = "Active" | "Suspended" | "PendingDeletion" | "Deleted";

export type EventStatus =
  | "Draft"
  | "Active"
  | "Closed"
  | "Archived"
  | "DeletionPending"
  | "Deleted";

export type EventVisibility = "Private" | "Unlisted";

export type StorageProviderType = "GoogleDrive" | "S3Compatible";

export type StorageConnectionStatus =
  | "Connected"
  | "Revoked"
  | "Error"
  | "Disconnected";

export interface GoogleDriveConnectionDto {
  id: string;
  googleAccountEmail: string;
  status: StorageConnectionStatus;
  hasRootFolder: boolean;
  lastError: string | null;
  connectedAt: string;
  updatedAt: string;
}

export interface GoogleDriveConnectResponse {
  authorizationUrl: string;
  mode: "mock" | "live";
}

export interface UserProfileDto {
  id: string;
  email: string;
  displayName: string;
  isEmailVerified: boolean;
  accountStatus: AccountStatus;
  createdAt: string;
  googleDrive: GoogleDriveConnectionDto | null;
}

export interface EventPermissionsDto {
  allowUploads: boolean;
  allowGalleryViewing: boolean;
  allowDownloads: boolean;
  allowAnonymousDisplay: boolean;
  requireApproval: boolean;
  allowMultipleUploads: boolean;
  requireDisplayName: boolean;
}

export interface EventSummaryDto {
  id: string;
  name: string;
  accessCode: string;
  shareUrl: string;
  eventDate: string;
  timeZoneId: string;
  location: string | null;
  visibility: EventVisibility;
  status: EventStatus;
  uploadEndsAt: string;
  hasPassword: boolean;
  driveConnected: boolean;
  photoCount: number;
  participantCount: number;
  createdAt: string;
}

export interface EventDetailDto {
  id: string;
  name: string;
  description: string | null;
  accessCode: string;
  shareUrl: string;
  eventDate: string;
  timeZoneId: string;
  location: string | null;
  visibility: EventVisibility;
  status: EventStatus;
  uploadEndsAt: string;
  hasPassword: boolean;
  storageProvider: StorageProviderType;
  driveConnected: boolean;
  driveAccountEmail: string | null;
  hasDriveFolder: boolean;
  permissions: EventPermissionsDto;
  photoCount: number;
  participantCount: number;
  createdAt: string;
  updatedAt: string;
}

export interface PublicEventInfoDto {
  accessCode: string;
  name: string;
  description: string | null;
  eventDate: string;
  timeZoneId: string;
  location: string | null;
  status: EventStatus;
  visibility: EventVisibility;
  uploadEndsAt: string;
  requiresPassword: boolean;
  requiresDisplayName: boolean;
  allowsUploads: boolean;
  allowsGalleryViewing: boolean;
  allowsDownloads: boolean;
  acceptsContributionsNow: boolean;
}

export interface CreateEventRequest {
  name: string;
  description?: string | null;
  eventDate: string;
  timeZoneId?: string;
  location?: string | null;
  visibility: EventVisibility;
  uploadEndsAt: string;
  password?: string | null;
  activateImmediately: boolean;
  permissions?: EventPermissionsDto;
}

export interface UpdateEventRequest {
  name: string;
  description?: string | null;
  eventDate: string;
  timeZoneId: string;
  location?: string | null;
  visibility: EventVisibility;
  uploadEndsAt: string;
  clearPassword: boolean;
  newPassword?: string | null;
  permissions: EventPermissionsDto;
}
