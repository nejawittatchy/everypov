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

export type ParticipantRole = "Organiser" | "Guest";
export type ParticipantStatus = "Active" | "Removed" | "Blocked";
export type InvitationStatus = "Active" | "Expired" | "Revoked" | "Exhausted";

export interface JoinEventRequest {
  displayName?: string | null;
  password?: string | null;
  invitationToken?: string | null;
  consentAccepted: boolean;
}

export interface GuestSessionDto {
  eventId: string;
  accessCode: string;
  participantId: string;
  displayName: string | null;
  role: ParticipantRole;
  expiresAt: string;
  permissions: EventPermissionsDto;
  acceptsContributionsNow: boolean;
}

export interface ParticipantSummaryDto {
  id: string;
  displayName: string | null;
  role: ParticipantRole;
  status: ParticipantStatus;
  photoCount: number;
  joinedAt: string;
}

export interface CreatedInvitationDto {
  id: string;
  inviteUrl: string;
  token: string;
  expiresAt: string | null;
  maxUses: number | null;
  status: InvitationStatus;
  createdAt: string;
}

export interface InvitationSummaryDto {
  id: string;
  expiresAt: string | null;
  maxUses: number | null;
  usageCount: number;
  status: InvitationStatus;
  createdAt: string;
}

export interface ValidateInvitationResultDto {
  valid: boolean;
  reason: string | null;
  eventAccessCode: string | null;
  eventName: string | null;
}

export type PhotoStatus =
  | "Pending"
  | "Uploading"
  | "Uploaded"
  | "Processing"
  | "Ready"
  | "Failed"
  | "Rejected"
  | "Quarantined"
  | "Deleted";

export interface UploadSessionResponse {
  photoId: string;
  status: PhotoStatus;
  alreadyUploaded: boolean;
  uploadUrl: string | null;
  uploadMethod: string | null;
  requiredHeaders: Record<string, string> | null;
  expiresAt: string | null;
}

export interface PhotoStatusDto {
  id: string;
  eventId: string;
  participantId: string;
  originalFileName: string;
  contentType: string;
  fileSizeBytes: number;
  width: number | null;
  height: number | null;
  status: PhotoStatus;
  statusReason: string | null;
  contributorName: string | null;
  createdAt: string;
  uploadedAt: string | null;
  processedAt: string | null;
}

export interface GalleryPhotoDto {
  id: string;
  thumbnailUrl: string;
  originalFileName: string;
  width: number | null;
  height: number | null;
  contributorName: string | null;
  canDownload: boolean;
  canDelete: boolean;
  uploadedAt: string;
}

export type ReportStatus = "Open" | "UnderReview" | "Resolved" | "Dismissed";

export interface ReportSummaryDto {
  id: string;
  eventId: string;
  eventName: string;
  photoId: string | null;
  photoFileName: string | null;
  reason: string;
  description: string | null;
  status: ReportStatus;
  resolutionNote: string | null;
  createdAt: string;
  resolvedAt: string | null;
}

export interface AdminDashboardDto {
  totalUsers: number;
  suspendedUsers: number;
  totalEvents: number;
  activeEvents: number;
  closedEvents: number;
  totalPhotos: number;
  readyPhotos: number;
  failedOrDeadLetterJobs: number;
  openReports: number;
  totalStorageBytes: number;
}

export interface AdminUserSummaryDto {
  id: string;
  email: string;
  displayName: string;
  isEmailVerified: boolean;
  accountStatus: AccountStatus;
  eventCount: number;
  createdAt: string;
}

export interface AdminEventSummaryDto {
  id: string;
  name: string;
  accessCode: string;
  status: EventStatus;
  visibility: EventVisibility;
  driveConnected: boolean;
  photoCount: number;
  storageBytes: number;
  createdAt: string;
}
