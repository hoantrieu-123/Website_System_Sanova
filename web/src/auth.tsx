import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from "react";
import * as client from "./api/client";
import type { SessionResponse, UserDto, WarehouseAccess } from "./api/types";

/**
 * Phiên web. Chỉ quản trị hệ thống và Team Leader dùng web; nhân viên kho tiếp tục dùng Android.
 * Quyền thật luôn kiểm tra ở máy chủ: ẩn/hiện menu ở đây chỉ để giao diện gọn, không phải lớp bảo vệ.
 */
interface AuthState {
  status: "loading" | "anonymous" | "ready";
  user: UserDto | null;
  warehouses: WarehouseAccess[];
  warehouse: WarehouseAccess | null;
  lostReason: string | null;
  isAdmin: boolean;
  signIn: (username: string, password: string) => Promise<void>;
  signOut: () => Promise<void>;
  selectWarehouse: (id: string) => void;
}

const Ctx = createContext<AuthState | null>(null);
const WAREHOUSE_KEY = "sanova.web.warehouse";

export const NO_WEB_ACCESS = "NO_WEB_ACCESS";

function canUseWeb(s: { user: UserDto; warehouses: WarehouseAccess[] }) {
  return s.user.isAdmin || s.warehouses.some((w) => w.role === "TEAM_LEADER");
}

function webWarehouses(s: { user: UserDto; warehouses: WarehouseAccess[] }) {
  return s.user.isAdmin ? s.warehouses : s.warehouses.filter((w) => w.role === "TEAM_LEADER");
}

export function AuthProvider({ children }: { children: ReactNode }) {
  const [status, setStatus] = useState<AuthState["status"]>(client.hasStoredSession() ? "loading" : "anonymous");
  const [user, setUser] = useState<UserDto | null>(null);
  const [warehouses, setWarehouses] = useState<WarehouseAccess[]>([]);
  const [warehouseId, setWarehouseId] = useState<string | null>(() => {
    try { return localStorage.getItem(WAREHOUSE_KEY); } catch { return null; }
  });
  const [lostReason, setLostReason] = useState<string | null>(null);

  const apply = useCallback((s: SessionResponse) => {
    setUser(s.user);
    const list = webWarehouses(s);
    setWarehouses(list);
    // Mặc định kho SANOVA (kho chính); lựa chọn trước đó của người dùng được giữ nếu vẫn còn quyền.
    setWarehouseId((cur) => (cur && list.some((w) => w.id === cur) ? cur : (list.find((w) => w.code === "SANOVA") ?? list[0])?.id ?? null));
    setLostReason(null);
    setStatus("ready");
  }, []);

  const reset = useCallback((reason: string | null) => {
    client.setSession(null);
    setUser(null);
    setWarehouses([]);
    setLostReason(reason);
    setStatus("anonymous");
  }, []);

  useEffect(() => {
    client.setSessionLostHandler((reason) => reset(reason));
    if (client.hasStoredSession()) {
      client.refreshSession().then((s) => {
        if (s && canUseWeb(s)) apply(s);
        else reset(s ? NO_WEB_ACCESS : null);
      });
    }
  }, [apply, reset]);

  const signIn = useCallback(async (username: string, password: string) => {
    const s = await client.login(username, password);
    if (!canUseWeb(s)) {
      await client.logout();
      throw new client.ApiError(403, NO_WEB_ACCESS,
        "Tài khoản này chưa được cấp quyền dùng web quản trị. Nhân viên kho tiếp tục làm việc trên app Android; liên hệ quản trị nếu cần quyền.");
    }
    apply(s);
  }, [apply]);

  const signOut = useCallback(async () => {
    await client.logout();
    reset(null);
  }, [reset]);

  const selectWarehouse = useCallback((id: string) => {
    setWarehouseId(id);
    try { localStorage.setItem(WAREHOUSE_KEY, id); } catch { /* bỏ qua */ }
  }, []);

  const value = useMemo<AuthState>(() => ({
    status, user, warehouses, lostReason, isAdmin: !!user?.isAdmin,
    warehouse: warehouses.find((w) => w.id === warehouseId) ?? warehouses.find((w) => w.code === "SANOVA") ?? warehouses[0] ?? null,
    signIn, signOut, selectWarehouse,
  }), [status, user, warehouses, warehouseId, lostReason, signIn, signOut, selectWarehouse]);

  return <Ctx.Provider value={value}>{children}</Ctx.Provider>;
}

export function useAuth(): AuthState {
  const v = useContext(Ctx);
  if (!v) throw new Error("useAuth outside AuthProvider");
  return v;
}

/** Kho đang xem (luôn có khi đã đăng nhập web). */
export function useWarehouse(): WarehouseAccess {
  const { warehouse } = useAuth();
  if (!warehouse) throw new Error("No warehouse");
  return warehouse;
}
