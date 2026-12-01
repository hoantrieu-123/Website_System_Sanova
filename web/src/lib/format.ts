import type { ReceiptType } from "../api/types";

const nf = new Intl.NumberFormat("vi-VN");

/** Số theo kiểu Việt Nam (23.832). null/undefined = chưa đủ dữ liệu, không bao giờ hiển thị thành 0. */
export function num(v: number | null | undefined, missing = "Chưa đủ dữ liệu"): string {
  return v === null || v === undefined ? missing : nf.format(v);
}

export function pct(part: number, total: number): string {
  if (!total) return "0%";
  return new Intl.NumberFormat("vi-VN", { maximumFractionDigits: 1 }).format((part / total) * 100) + "%";
}

/** "2026-11-24" → "24/11/2026" (ngày nghiệp vụ, không đổi múi giờ). */
export function day(d: string | null | undefined): string {
  if (!d) return "—";
  const [y, m, dd] = d.slice(0, 10).split("-");
  return `${dd}/${m}/${y}`;
}

export function shortDay(d: string): string {
  const [, m, dd] = d.slice(0, 10).split("-");
  return `${dd}/${m}`;
}

/** Thời điểm hiển thị theo múi giờ kho (mặc định Asia/Manila), không theo máy người dùng. */
export function dateTime(iso: string | null | undefined, tz = "Asia/Manila"): string {
  if (!iso) return "—";
  return new Intl.DateTimeFormat("vi-VN", { timeZone: tz, day: "2-digit", month: "2-digit", year: "numeric", hour: "2-digit", minute: "2-digit", hour12: false })
    .format(new Date(iso));
}

export function timeOnly(iso: string, tz = "Asia/Manila"): string {
  return new Intl.DateTimeFormat("vi-VN", { timeZone: tz, hour: "2-digit", minute: "2-digit", hour12: false }).format(new Date(iso));
}

/** Ngày hôm nay theo múi giờ kho, dạng yyyy-MM-dd. */
export function todayIn(tz = "Asia/Manila"): string {
  return new Intl.DateTimeFormat("en-CA", { timeZone: tz, year: "numeric", month: "2-digit", day: "2-digit" }).format(new Date());
}

export function addDays(d: string, n: number): string {
  const t = new Date(d + "T00:00:00Z");
  t.setUTCDate(t.getUTCDate() + n);
  return t.toISOString().slice(0, 10);
}

/** Độ lệch UTC của một múi giờ, ví dụ "UTC+8". */
export function utcOffset(tz: string): string {
  try {
    const part = new Intl.DateTimeFormat("en-US", { timeZone: tz, timeZoneName: "shortOffset" }).formatToParts(new Date())
      .find((p) => p.type === "timeZoneName")?.value ?? "";
    return part.replace("GMT", "UTC") || "UTC";
  } catch {
    return "";
  }
}

export function browserTimeZone(): string {
  return Intl.DateTimeFormat().resolvedOptions().timeZone;
}

export const receiptTypeLabel: Record<ReceiptType, string> = {
  INBOUND: "Nhập kho",
  ISSUE: "Xuất kho",
  TRANSFER: "Điều chuyển",
  RETURN: "Hoàn hàng",
};

export const movementKindLabel: Record<string, string> = {
  RECEIVE: "Nhập kho",
  OPENING: "Tồn đầu kỳ",
  ISSUE: "Xuất kho",
  TRANSFER_OUT: "Chuyển đi",
  TRANSFER_IN: "Chuyển đến",
  RETURN: "Hoàn hàng",
};

export const roleLabel: Record<string, string> = { EMPLOYEE: "Nhân viên kho", TEAM_LEADER: "Team Leader", ADMIN: "Quản trị hệ thống" };

export const auditActionLabel: Record<string, string> = {
  LOGIN: "Đăng nhập",
  LOGIN_FAILED: "Đăng nhập thất bại",
  CREATE: "Tạo mới",
  UPDATE: "Cập nhật",
  DELETE: "Xóa",
  DEACTIVATE: "Ngưng sử dụng",
  ACTIVATE: "Dùng lại",
  LOCK: "Tạm khóa",
  UNLOCK: "Mở khóa",
  RESET_PASSWORD: "Đặt lại mật khẩu",
  GRANT_ADMIN: "Cấp quyền quản trị",
  REVOKE_ADMIN: "Thu hồi quyền quản trị",
};

export const entityLabel: Record<string, string> = {
  SESSION: "Phiên đăng nhập",
  USER: "Tài khoản",
  PRODUCT: "Sản phẩm",
  SHELF: "Kệ",
  LOCATION: "Tầng / vị trí",
};

export function receiptNumber(r: { serverDisplayNumber: string | null; localDisplayNumber: string }): string {
  return r.serverDisplayNumber ?? r.localDisplayNumber;
}

export function initials(name: string): string {
  const parts = name.trim().split(/\s+/).filter(Boolean);
  if (parts.length === 0) return "?";
  const a = parts[0][0] ?? "";
  const b = parts.length > 1 ? parts[parts.length - 1][0] : "";
  return (a + b).toUpperCase();
}
