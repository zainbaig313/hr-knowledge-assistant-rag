const API_BASE_URL = (process.env.NEXT_PUBLIC_API_BASE_URL || "http://localhost:5105").replace(/\/$/, "");

// Access token is stored strictly in memory (never localStorage/sessionStorage)
let inMemoryAccessToken = null;
let refreshPromise = null;
let unauthorizedHandler = null;

export function setAccessToken(token) {
  inMemoryAccessToken = token || null;
}

export function getAccessToken() {
  return inMemoryAccessToken;
}

export function clearAccessToken() {
  inMemoryAccessToken = null;
}

export function setUnauthorizedHandler(handler) {
  unauthorizedHandler = handler;
}

export class ApiError extends Error {
  constructor(message, status, problemDetails = null) {
    super(message);
    this.name = "ApiError";
    this.status = status;
    this.problemDetails = problemDetails;
  }
}

async function parseErrorResponse(response) {
  const contentType = response.headers.get("content-type") || "";
  if (contentType.includes("json")) {
    try {
      const data = await response.json();
      const message =
        data.detail ||
        data.title ||
        (data.errors ? Object.values(data.errors).flat().join(" ") : null) ||
        `Request failed with status ${response.status}`;
      return new ApiError(message, response.status, data);
    } catch {
      return new ApiError(`Request failed with status ${response.status}`, response.status);
    }
  }
  const text = await response.text().catch(() => "");
  return new ApiError(text || `Request failed with status ${response.status}`, response.status);
}

export async function refreshSession() {
  if (refreshPromise) return refreshPromise;

  refreshPromise = (async () => {
    try {
      const res = await fetch(`${API_BASE_URL}/api/auth/refresh`, {
        method: "POST",
        credentials: "include",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({})
      });
      if (!res.ok) {
        clearAccessToken();
        return null;
      }
      const data = await res.json();
      setAccessToken(data.accessToken);
      return data;
    } catch {
      clearAccessToken();
      return null;
    } finally {
      refreshPromise = null;
    }
  })();

  return refreshPromise;
}

export async function apiRequest(path, options = {}) {
  const {
    method = "GET",
    body,
    isFormData = false,
    skipAuth = false,
    retryOnUnauthorized = true
  } = options;

  const headers = {};
  if (!isFormData && body !== undefined) {
    headers["Content-Type"] = "application/json";
  }
  if (!skipAuth && inMemoryAccessToken) {
    headers["Authorization"] = `Bearer ${inMemoryAccessToken}`;
  }

  const response = await fetch(`${API_BASE_URL}${path}`, {
    method,
    credentials: "include",
    headers,
    body: body === undefined ? undefined : isFormData ? body : JSON.stringify(body)
  });

  if (response.status === 401 && !skipAuth && retryOnUnauthorized) {
    const refreshed = await refreshSession();
    if (refreshed?.accessToken) {
      return apiRequest(path, { ...options, retryOnUnauthorized: false });
    }
    if (unauthorizedHandler) unauthorizedHandler();
  }

  if (!response.ok) {
    throw await parseErrorResponse(response);
  }

  if (response.status === 204) return null;

  const contentType = response.headers.get("content-type") || "";
  if (contentType.includes("json")) {
    return response.json();
  }
  return response.text();
}
