import { apiRequest, clearAccessToken, refreshSession, setAccessToken } from "./apiClient";

export const authApi = {
  async registerCompany(payload) {
    const data = await apiRequest("/api/auth/register-company", {
      method: "POST",
      body: payload,
      skipAuth: true
    });
    setAccessToken(data.accessToken);
    return data;
  },

  async login(payload) {
    const data = await apiRequest("/api/auth/login", {
      method: "POST",
      body: payload,
      skipAuth: true
    });
    setAccessToken(data.accessToken);
    return data;
  },

  async refresh() {
    return refreshSession();
  },

  async logout() {
    try {
      await apiRequest("/api/auth/logout", {
        method: "POST",
        body: {},
        retryOnUnauthorized: false
      });
    } finally {
      clearAccessToken();
    }
  },

  me() {
    return apiRequest("/api/auth/me");
  }
};
