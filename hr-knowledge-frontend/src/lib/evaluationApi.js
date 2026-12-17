import { apiRequest } from "./apiClient";

export const evaluationApi = {
  run() {
    return apiRequest("/api/evaluation/run", {
      method: "POST"
    });
  },

  getResults() {
    return apiRequest("/api/evaluation/results");
  }
};
