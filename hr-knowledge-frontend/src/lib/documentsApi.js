import { apiRequest } from "./apiClient";

export const documentsApi = {
  upload(file) {
    const formData = new FormData();
    formData.append("file", file);
    return apiRequest("/api/documents", {
      method: "POST",
      body: formData,
      isFormData: true
    });
  },

  list() {
    return apiRequest("/api/documents");
  },

  getById(id) {
    return apiRequest(`/api/documents/${id}`);
  },

  getStatus(id) {
    return apiRequest(`/api/documents/${id}/status`);
  },

  remove(id) {
    return apiRequest(`/api/documents/${id}`, {
      method: "DELETE"
    });
  }
};
