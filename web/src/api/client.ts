import type { ProblemBody, SessionResponse } from "./types";

/**
 * Gọi API cùng tên miền (/api/v1). Access token chỉ giữ trong bộ nhớ; refresh token giữ trong sessionStorage
 * (mất khi đóng tab) để giảm rủi ro lộ phiên. Hết hạn access token thì tự làm mới đúng một lần rồi gửi lại.
 */
export class ApiError extends Error {
  constructor(public status: number, public code: string, message: string, public details?: unknown, public correlationId?: string) {
    super(message);
  }
  get fields(): string[] {
    const d = this.details as { fields?: (string | null)[]; field?: string } | undefined;
    if (!d) return [];
    if (Array.isArray(d.fields)) return d.fields.filter((f): f is string => !!f);
    return d.field ? [d.field] : [];
  }
}

export const NETWORK_ERROR = "NETWORK_ERROR";

const REFRESH_KEY = "sanova.web.refresh";
const DEVICE_KEY = "sanova.web.device";

let accessToken: string | null = null;
let refreshing: Promise<SessionResponse | null> | null = null;
let onSessionLost: ((reason: string) => void) | null = null;

function storage(kind: "local" | "session"): Storage | null {
  try {
    return kind === "local" ? window.localStorage : window.sessionStorage;
  } catch {
    return null;
  }
}

export function deviceId(): string {
  const s = storage("local");
  let id = s?.getItem(DEVICE_KEY) ?? null;
  if (!id) {
    id = "web-" + crypto.randomUUID();
    try { s?.setItem(DEVICE_KEY, id); } catch { /* trình duyệt chặn lưu trữ: dùng id tạm */ }
  }
  return id;
}

export function deviceName(): string {
  const ua = navigator.userAgent;
  const browser = /Edg\//.test(ua) ? "Edge" : /Chrome\//.test(ua) ? "Chrome" : /Firefox\//.test(ua) ? "Firefox" : /Safari\//.test(ua) ? "Safari" : "Trình duyệt";
  return `Web ${browser}`;
}

export function setSession(s: SessionResponse | null) {
  accessToken = s?.accessToken ?? null;
  try {
    if (s) storage("session")?.setItem(REFRESH_KEY, s.refreshToken);
    else storage("session")?.removeItem(REFRESH_KEY);
  } catch { /* bỏ qua */ }
}

export function hasStoredSession(): boolean {
  return !!storage("session")?.getItem(REFRESH_KEY);
}

export function setSessionLostHandler(fn: (reason: string) => void) {
  onSessionLost = fn;
}

async function parseError(res: Response): Promise<ApiError> {
  let body: Partial<ProblemBody> = {};
  try { body = await res.json(); } catch { /* không phải JSON */ }
  const fallback = res.status === 403 ? "Bạn không có quyền thực hiện chức năng này." : res.status >= 500 ? "Máy chủ đang gặp sự cố. Thử lại sau." : `Lỗi ${res.status}.`;
  return new ApiError(res.status, body.code ?? `HTTP_${res.status}`, body.message ?? fallback, body.details, body.correlationId);
}

export async function refreshSession(): Promise<SessionResponse | null> {
  const token = storage("session")?.getItem(REFRESH_KEY);
  if (!token) return null;
  if (!refreshing) {
    refreshing = (async () => {
      try {
        const res = await fetch("/api/v1/auth/refresh", {
          method: "POST", headers: { "Content-Type": "application/json" },
          body: JSON.stringify({ refreshToken: token, deviceId: deviceId() }),
        });
        if (!res.ok) {
          setSession(null);
          return null;
        }
        const s = (await res.json()) as SessionResponse;
        setSession(s);
        return s;
      } catch {
        return null; // mất mạng: giữ refresh token để thử lại sau
      } finally {
        refreshing = null;
      }
    })();
  }
  return refreshing;
}

export async function login(username: string, password: string): Promise<SessionResponse> {
  let res: Response;
  try {
    res = await fetch("/api/v1/auth/login", {
      method: "POST", headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ username, password, deviceId: deviceId(), deviceName: deviceName() }),
    });
  } catch {
    throw new ApiError(0, NETWORK_ERROR, "Không kết nối được máy chủ. Kiểm tra mạng rồi thử lại.");
  }
  if (!res.ok) throw await parseError(res);
  const s = (await res.json()) as SessionResponse;
  setSession(s);
  return s;
}

export async function logout() {
  try {
    if (accessToken) await fetch("/api/v1/auth/logout", { method: "POST", headers: { Authorization: `Bearer ${accessToken}` } });
  } catch { /* phiên sẽ tự hết hạn */ }
  setSession(null);
}

type Query = Record<string, string | number | boolean | null | undefined>;

export function withQuery(path: string, q?: Query): string {
  if (!q) return path;
  const p = new URLSearchParams();
  for (const [k, v] of Object.entries(q)) if (v !== undefined && v !== null && v !== "") p.set(k, String(v));
  const s = p.toString();
  return s ? `${path}?${s}` : path;
}

export async function api<T>(method: string, path: string, body?: unknown, query?: Query): Promise<T> {
  const url = "/api/v1" + withQuery(path, query);
  const send = () =>
    fetch(url, {
      method,
      headers: { ...(body !== undefined ? { "Content-Type": "application/json" } : {}), ...(accessToken ? { Authorization: `Bearer ${accessToken}` } : {}) },
      body: body !== undefined ? JSON.stringify(body) : undefined,
    });
  let res: Response;
  try {
    res = await send();
    if (res.status === 401) {
      const s = await refreshSession();
      if (!s) {
        onSessionLost?.("SESSION_EXPIRED");
        throw await parseError(res);
      }
      res = await send();
      if (res.status === 401) {
        onSessionLost?.("SESSION_EXPIRED");
        throw await parseError(res);
      }
    }
  } catch (e) {
    if (e instanceof ApiError) throw e;
    throw new ApiError(0, NETWORK_ERROR, "Không kết nối được máy chủ. Dữ liệu đang hiển thị có thể chưa mới.");
  }
  if (!res.ok) throw await parseError(res);
  if (res.status === 204) return undefined as T;
  return (await res.json()) as T;
}

export const get = <T>(path: string, query?: Query) => api<T>("GET", path, undefined, query);
export const post = <T>(path: string, body?: unknown) => api<T>("POST", path, body ?? {});
export const put = <T>(path: string, body: unknown) => api<T>("PUT", path, body);
export const del = <T>(path: string, query?: Query) => api<T>("DELETE", path, undefined, query);

/** Tải lần lượt mọi trang (cùng bộ lọc) để xuất file; dừng ở giới hạn để không treo trình duyệt. */
export async function fetchAllPages<T>(path: string, query: Query, max = 5000): Promise<{ items: T[]; truncated: boolean }> {
  const items: T[] = [];
  let cursor: string | null = null;
  do {
    const page: { items: T[]; nextCursor: string | null } = await get(path, { ...query, cursor, limit: 200 });
    items.push(...page.items);
    cursor = page.nextCursor;
  } while (cursor && items.length < max);
  return { items, truncated: !!cursor };
}
