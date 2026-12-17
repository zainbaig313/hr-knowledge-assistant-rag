import { apiRequest } from "./apiClient";

export const companyApi = {
  getMyCompany() {
    return apiRequest("/api/companies/me");
  },

  updateMyCompany(payload) {
    return apiRequest("/api/companies/me", {
      method: "PUT",
      body: payload
    });
  },

  listEmployees() {
    return apiRequest("/api/users");
  },

  createEmployee(payload) {
    return apiRequest("/api/users", {
      method: "POST",
      body: payload
    });
  },

  updateEmployee(id, payload) {
    return apiRequest(`/api/users/${id}`, {
      method: "PUT",
      body: payload
    });
  },

  deactivateEmployee(id) {
    return apiRequest(`/api/users/${id}/deactivate`, {
      method: "PATCH"
    });
  }
};
