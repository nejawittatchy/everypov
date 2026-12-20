import { apiRequest } from "@/services/api/client";
import type { PhotoStatusDto, UploadSessionResponse } from "@/types/api";

export const photosService = {
  createUploadSession: (
    eventId: string,
    payload: {
      fileName: string;
      contentType: string;
      fileSizeBytes: number;
      idempotencyKey: string;
    }
  ) =>
    apiRequest<UploadSessionResponse>(`/events/${eventId}/photos/upload-session`, {
      method: "POST",
      headers: { "Idempotency-Key": payload.idempotencyKey },
      body: JSON.stringify(payload)
    }),

  completeUpload: (eventId: string, photoId: string, driveFileId: string) =>
    apiRequest<PhotoStatusDto>(`/events/${eventId}/photos/${photoId}/complete`, {
      method: "POST",
      body: JSON.stringify({ driveFileId })
    }),

  list: (eventId: string) => apiRequest<PhotoStatusDto[]>(`/events/${eventId}/photos`),

  get: (eventId: string, photoId: string) =>
    apiRequest<PhotoStatusDto>(`/events/${eventId}/photos/${photoId}`),

  retry: (eventId: string, photoId: string) =>
    apiRequest<PhotoStatusDto>(`/events/${eventId}/photos/${photoId}/retry`, {
      method: "POST"
    }),

  delete: (eventId: string, photoId: string) =>
    apiRequest<{ deleted: boolean }>(`/events/${eventId}/photos/${photoId}`, {
      method: "DELETE"
    }),

  /**
   * Uploads file bytes directly to the server-initiated Google Drive resumable session URI
   * (or local dev mock endpoint) using XMLHttpRequest for byte-level progress reporting.
   */
  uploadDirectToDrive(
    uploadUrl: string,
    file: File,
    requiredHeaders: Record<string, string> | null,
    onProgress: (percent: number) => void,
    signal?: AbortSignal
  ): Promise<string> {
    return new Promise((resolve, reject) => {
      const xhr = new XMLHttpRequest();
      xhr.open("PUT", uploadUrl, true);

      if (requiredHeaders) {
        for (const [key, value] of Object.entries(requiredHeaders)) {
          xhr.setRequestHeader(key, value);
        }
      }

      xhr.upload.onprogress = (event) => {
        if (event.lengthComputable && event.total > 0) {
          onProgress(Math.min(100, Math.round((event.loaded / event.total) * 100)));
        }
      };

      xhr.onload = () => {
        if (xhr.status >= 200 && xhr.status < 300) {
          try {
            const parsed = JSON.parse(xhr.responseText) as { id?: string };
            if (!parsed.id) {
              reject(new Error("Upload finished, but Google Drive did not return a file ID."));
              return;
            }
            resolve(parsed.id);
          } catch {
            reject(new Error("Upload finished, but response could not be parsed."));
          }
          return;
        }
        reject(new Error(`Direct upload failed with status ${xhr.status}. Please retry.`));
      };

      xhr.onerror = () => {
        reject(new Error("Network connection dropped during upload. Check your connection and retry."));
      };

      xhr.onabort = () => {
        reject(new Error("Upload cancelled."));
      };

      if (signal) {
        if (signal.aborted) {
          xhr.abort();
          return;
        }
        signal.addEventListener("abort", () => xhr.abort(), { once: true });
      }

      xhr.send(file);
    });
  }
};
