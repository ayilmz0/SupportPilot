
const API_URL = "/api";
const CSRF_HEADER = "X-CSRF-Protection";

type SessionExpiredListener = () => void;

const sessionExpiredListeners = new Set<SessionExpiredListener>();

let refreshPromise: Promise<boolean> | null = null;

function notifySessionExpired(): void {
  sessionExpiredListeners.forEach((listener) => listener());
}

export function onSessionExpired(
  listener: SessionExpiredListener
): () => void {
  sessionExpiredListeners.add(listener);

  return () => {
    sessionExpiredListeners.delete(listener);
  };
}

function createHeaders(options?: HeadersInit): Headers {
  const headers = new Headers(options);

  // CSRF header'ını tüm API isteklerine ekliyoruz.
  headers.set(CSRF_HEADER, "1");

  return headers;
}

async function refreshAccessToken(): Promise<boolean> {
  if (refreshPromise) {
    return refreshPromise;
  }

  refreshPromise = (async () => {
    try {
      const response = await fetch(
        `${API_URL}/Authentication/refresh`,
        {
          method: "POST",
          headers: createHeaders(),
          credentials: "include",
        }
      );

      return response.ok;
    } catch {
      return false;
    } finally {
      refreshPromise = null;
    }
  })();

  return refreshPromise;
}

export async function apiRequest(
  endpoint: string,
  options: RequestInit = {}
): Promise<Response> {
  const response = await fetch(`${API_URL}${endpoint}`, {
    ...options,
    headers: createHeaders(options.headers),
    credentials: "include",
  });

  if (response.status !== 401) {
    return response;
  }

  const refreshSucceeded = await refreshAccessToken();

  if (!refreshSucceeded) {
    notifySessionExpired();
    return response;
  }

  const retryResponse = await fetch(`${API_URL}${endpoint}`, {
    ...options,
    headers: createHeaders(options.headers),
    credentials: "include",
  });

  if (retryResponse.status === 401) {
    notifySessionExpired();
  }

  return retryResponse;
}

