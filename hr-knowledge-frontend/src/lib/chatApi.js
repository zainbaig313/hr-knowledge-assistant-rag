import { apiRequest } from "./apiClient";

export const chatApi = {
  ask(payload) {
    return apiRequest("/api/chat/ask", {
      method: "POST",
      body: payload
    });
  },

  listConversations() {
    return apiRequest("/api/chat/conversations");
  },

  getConversation(id) {
    return apiRequest(`/api/chat/conversations/${id}`);
  },

  deleteConversation(id) {
    return apiRequest(`/api/chat/conversations/${id}`, {
      method: "DELETE"
    });
  }
};
