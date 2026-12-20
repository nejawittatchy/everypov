import { apiRequest, clearCsrfToken } from "@/services/api/client";
import type { SystemConfig, UserProfileDto } from "@/types/api";

export const authService = {
  getSystemConfig: () => apiRequest<SystemConfig>("/system/config"),

  register: async (payload: { email: string; password: string; displayName: string }) => {
    const profile = await apiRequest<UserProfileDto>("/auth/register", {
      method: "POST",
      body: JSON.stringify(payload)
    });
    clearCsrfToken();
    return profile;
  },

  login: async (payload: { email: string; password: string; rememberMe?: boolean }) => {
    const profile = await apiRequest<UserProfileDto>("/auth/login", {
      method: "POST",
      body: JSON.stringify(payload)
    });
    clearCsrfToken();
    return profile;
  },

  logout: async () => {
    await apiRequest<{ signedOut: boolean }>("/auth/logout", { method: "POST" });
    clearCsrfToken();
  },

  verifyEmail: (payload: { userId: string; token: string }) =>
    apiRequest<{ verified: boolean }>("/auth/verify-email", {
      method: "POST",
      body: JSON.stringify(payload)
    }),

  forgotPassword: (email: string) =>
    apiRequest<{ message: string }>("/auth/forgot-password", {
      method: "POST",
      body: JSON.stringify({ email })
    }),

  resetPassword: (payload: { email: string; token: string; newPassword: string }) =>
    apiRequest<{ reset: boolean }>("/auth/reset-password", {
      method: "POST",
      body: JSON.stringify(payload)
    }),

  getMe: () => apiRequest<UserProfileDto>("/users/me"),

  updateMe: (displayName: string) =>
    apiRequest<UserProfileDto>("/users/me", {
      method: "PUT",
      body: JSON.stringify({ displayName })
    }),

  deleteAccount: async () => {
    await apiRequest<{ deletionRequested: boolean }>("/users/me", { method: "DELETE" });
    clearCsrfToken();
  }
};
