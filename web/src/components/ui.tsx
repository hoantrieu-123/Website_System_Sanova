import { createContext, useCallback, useContext, useEffect, useRef, useState, type ReactNode } from "react";
import { AlertTriangle, CheckCircle2, Info, Inbox, Lock, Package, RefreshCw, WifiOff, X } from "lucide-react";
import { ApiError, NETWORK_ERROR } from "../api/client";
import { dateTime } from "../lib/format";

export function PageHeader({ title, subtitle, actions }: { title: string; subtitle?: ReactNode; actions?: ReactNode }) {
  return (
    <div className="page-head">
      <div>
        <h1>{title}</h1>
        {subtitle && <p>{subtitle}</p>}
      </div>
      {actions && <div className="actions no-print">{actions}</div>}
    </div>
  );
}

export function Card({ title, subtitle, actions, children, flush, className }: {
  title?: ReactNode; subtitle?: ReactNode; actions?: ReactNode; children: ReactNode; flush?: boolean; className?: string;
}) {
  return (
    <section className={"card " + (className ?? "")}>
      {(title || actions) && (
        <div className="card-head">
          <div>
            {title && <h2>{title}</h2>}
            {subtitle && <p>{subtitle}</p>}
          </div>
          {actions}
        </div>
      )}
      <div className={flush ? "card-body flush" : "card-body"}>{children}</div>
    </section>
  );
}

export function StatCard({ label, value, unit, hint, icon }: { label: string; value: ReactNode; unit?: string; hint?: ReactNode; icon?: ReactNode }) {
  return (
    <div className="card stat">
      <span className="label">{label}</span>
      <span className="value">{value}{unit && <small>{unit}</small>}</span>
      {hint && <span className="hint">{hint}</span>}
      {icon && <span className="ico" aria-hidden>{icon}</span>}
    </div>
  );
}

export type Tone = "ok" | "warn" | "info" | "error" | "muted";
export function Badge({ tone, children }: { tone: Tone; children: ReactNode }) {
  return <span className={`badge ${tone}`}>{children}</span>;
}

export function Callout({ tone = "info", children, action }: { tone?: Tone; children: ReactNode; action?: ReactNode }) {
  const Icon = tone === "error" || tone === "warn" ? AlertTriangle : tone === "ok" ? CheckCircle2 : Info;
  return (
    <div className={`callout ${tone}`} role={tone === "error" ? "alert" : "note"}>
      <Icon size={18} aria-hidden />
      <div className="grow">{children}</div>
      {action}
    </div>
  );
}

export function Loading({ label = "Đang tải dữ liệu…" }: { label?: string }) {
  return (
    <div className="state" role="status" aria-live="polite">
      <div className="spinner" aria-hidden />
      <span>{label}</span>
    </div>
  );
}

export function Empty({ title, hint, icon }: { title: string; hint?: ReactNode; icon?: ReactNode }) {
  return (
    <div className="state">
      {icon ?? <Inbox size={30} aria-hidden />}
      <b>{title}</b>
      {hint && <span>{hint}</span>}
    </div>
  );
}

/** Lỗi tải: không quyền / mất mạng / lỗi khác. Nếu đã có dữ liệu cũ thì nói rõ đang xem bản lúc nào. */
export function LoadError({ error, loadedAt, onRetry }: { error: ApiError; loadedAt?: Date | null; onRetry?: () => void }) {
  if (error.status === 403) {
    return <Empty icon={<Lock size={30} aria-hidden />} title="Bạn không có quyền xem mục này" hint={error.message} />;
  }
  const offline = error.code === NETWORK_ERROR;
  return (
    <div className={`callout ${offline ? "warn" : "error"} stale`} role="alert">
      {offline ? <WifiOff size={18} aria-hidden /> : <AlertTriangle size={18} aria-hidden />}
      <div className="grow">
        {error.message}
        {loadedAt && <> Đang hiển thị dữ liệu tải lúc {dateTime(loadedAt.toISOString())}.</>}
        {error.correlationId && <span className="sub">Mã tra cứu: {error.correlationId}</span>}
      </div>
      {onRetry && <button className="btn sm" onClick={onRetry}><RefreshCw size={14} aria-hidden /> Thử lại</button>}
    </div>
  );
}

/** Khung chuẩn: đang tải lần đầu → Loading; lỗi không có dữ liệu → LoadError; có dữ liệu (kể cả cũ) → nội dung + cảnh báo. */
export function DataView<T>({ state, children, empty, emptyTitle = "Không có dữ liệu phù hợp", emptyHint = "Thử bỏ bớt điều kiện lọc." }: {
  state: { data: T | undefined; error: ApiError | null; loading: boolean; loadedAt: Date | null; reload: () => void };
  children: (data: T) => ReactNode;
  empty?: (data: T) => boolean;
  emptyTitle?: string;
  emptyHint?: ReactNode;
}) {
  if (state.data === undefined) {
    if (state.error) return <LoadError error={state.error} onRetry={state.reload} />;
    return <Loading />;
  }
  return (
    <>
      {state.error && <LoadError error={state.error} loadedAt={state.loadedAt} onRetry={state.reload} />}
      {empty?.(state.data) ? <Empty title={emptyTitle} hint={emptyHint} /> : children(state.data)}
    </>
  );
}

export function Field({ label, error, hint, children, className, htmlFor }: {
  label: string; error?: string | null; hint?: ReactNode; children: ReactNode; className?: string; htmlFor?: string;
}) {
  return (
    <div className={`field ${error ? "invalid" : ""} ${className ?? ""}`}>
      <label htmlFor={htmlFor}>{label}</label>
      {children}
      {error ? <span className="err" role="alert">{error}</span> : hint ? <span className="hint">{hint}</span> : null}
    </div>
  );
}

export function Modal({ title, onClose, children, footer, wide }: { title: string; onClose: () => void; children: ReactNode; footer?: ReactNode; wide?: boolean }) {
  const ref = useRef<HTMLDivElement>(null);
  useEffect(() => {
    const prev = document.activeElement as HTMLElement | null;
    const first = ref.current?.querySelector<HTMLElement>("input:not([disabled]), select:not([disabled]), textarea, button:not(.close)");
    first?.focus();
    const onKey = (e: KeyboardEvent) => { if (e.key === "Escape") onClose(); };
    document.addEventListener("keydown", onKey);
    return () => {
      document.removeEventListener("keydown", onKey);
      prev?.focus?.();
    };
  }, [onClose]);
  return (
    <div className="modal-backdrop" onMouseDown={(e) => { if (e.target === e.currentTarget) onClose(); }}>
      <div className={`modal ${wide ? "wide" : ""}`} role="dialog" aria-modal="true" aria-label={title} ref={ref}>
        <div className="modal-head">
          <h2>{title}</h2>
          <button className="icon-btn close" onClick={onClose} aria-label="Đóng"><X size={18} /></button>
        </div>
        <div className="modal-body">{children}</div>
        {footer && <div className="modal-foot">{footer}</div>}
      </div>
    </div>
  );
}

export function ConfirmDialog({ title, children, confirmLabel, danger, busy, error, onConfirm, onCancel }: {
  title: string; children: ReactNode; confirmLabel: string; danger?: boolean; busy?: boolean; error?: string | null; onConfirm: () => void; onCancel: () => void;
}) {
  return (
    <Modal title={title} onClose={onCancel} footer={<>
      <button className="btn" onClick={onCancel} disabled={busy}>Hủy</button>
      <button className={`btn ${danger ? "danger solid" : "primary"}`} onClick={onConfirm} disabled={busy}>{busy ? "Đang xử lý…" : confirmLabel}</button>
    </>}>
      {children}
      {error && <Callout tone="error">{error}</Callout>}
    </Modal>
  );
}

const PRODUCT_IMAGES = new Set(["GENTLEMAN", "LAVENDER", "LEMONGRASS", "MELON", "MOTION", "OCEAN", "PEACH", "VANI"]);
/** Ảnh chai icon_final đã chuẩn hóa kích thước bằng scripts/generate_product_icons.py. */
export function ProductThumb({ code, size = 40 }: { code: string | null | undefined; size?: number }) {
  if (code && PRODUCT_IMAGES.has(code)) return <img src={`/img/products/${code}.webp`} alt="" width={size} height={size} style={{ width: size, height: size }} />;
  return <span className="ph" style={{ width: size, height: size }} aria-hidden><Package size={Math.round(size * 0.5)} /></span>;
}

export function ProductCell({ code, name, sub }: { code: string | null; name?: string | null; sub?: ReactNode }) {
  return (
    <div className="prod">
      <ProductThumb code={code} />
      <div>
        <b>{code ?? "—"}</b>
        {(sub ?? name) && <span className="sub">{sub ?? name}</span>}
      </div>
    </div>
  );
}

export function UsageBar({ used, total }: { used: number; total: number }) {
  const ratio = total > 0 ? Math.min(1, used / total) : 0;
  return (
    <div className={`bar ${ratio >= 0.9 ? "high" : ""}`} role="meter" aria-valuemin={0} aria-valuemax={total} aria-valuenow={used} aria-label={`${used}/${total} chỗ`}>
      <i style={{ width: `${ratio * 100}%` }} />
    </div>
  );
}

export function MoreButton({ hasMore, loading, onClick }: { hasMore: boolean; loading: boolean; onClick: () => void }) {
  if (!hasMore) return null;
  return <div className="pager"><button className="btn" onClick={onClick} disabled={loading}>{loading ? "Đang tải…" : "Tải thêm"}</button></div>;
}

// ---- Thông báo ngắn (lưu thành công...) ----
const ToastCtx = createContext<(msg: string) => void>(() => {});
export function ToastProvider({ children }: { children: ReactNode }) {
  const [items, setItems] = useState<{ id: number; msg: string }[]>([]);
  const push = useCallback((msg: string) => {
    const id = Date.now() + Math.random();
    setItems((xs) => [...xs, { id, msg }]);
    setTimeout(() => setItems((xs) => xs.filter((x) => x.id !== id)), 3500);
  }, []);
  return (
    <ToastCtx.Provider value={push}>
      {children}
      <div className="toast-host" aria-live="polite">
        {items.map((t) => <div key={t.id} className="toast"><CheckCircle2 size={16} aria-hidden /> {t.msg}</div>)}
      </div>
    </ToastCtx.Provider>
  );
}
export const useToast = () => useContext(ToastCtx);

/** Thông báo lỗi lưu: lỗi chung + lỗi theo trường (fields từ máy chủ). */
export function saveErrorText(e: unknown): string {
  if (e instanceof ApiError) {
    if (e.code === "VERSION_CONFLICT") return e.message + " Đóng hộp thoại và mở lại để xem bản mới nhất.";
    return e.message;
  }
  return "Không lưu được. Thử lại.";
}
