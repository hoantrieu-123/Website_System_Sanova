import { useState, type FormEvent } from "react";
import { Navigate, useLocation } from "react-router-dom";
import { Eye, EyeOff, Package } from "lucide-react";
import { ApiError } from "../api/client";
import { NO_WEB_ACCESS, useAuth } from "../auth";
import { Callout, Field } from "../components/ui";
import { dateTime } from "../lib/format";

const SCENTS = ["LEMONGRASS", "PEACH", "OCEAN", "LAVENDER", "VANI", "MELON", "GENTLEMAN", "MOTION"];

export function LoginPage() {
  const { status, signIn, lostReason } = useAuth();
  const loc = useLocation();
  const [username, setUsername] = useState("");
  const [password, setPassword] = useState("");
  const [show, setShow] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [fieldErr, setFieldErr] = useState<{ username?: string; password?: string }>({});

  if (status === "ready") {
    const from = (loc.state as { from?: string } | null)?.from;
    return <Navigate to={from && from !== "/login" ? from : "/"} replace />;
  }

  async function submit(e: FormEvent) {
    e.preventDefault();
    const fe: typeof fieldErr = {};
    if (!username.trim()) fe.username = "Nhập tên đăng nhập.";
    if (!password) fe.password = "Nhập mật khẩu.";
    setFieldErr(fe);
    setError(null);
    if (fe.username || fe.password) return;
    setBusy(true);
    try {
      await signIn(username.trim(), password);
    } catch (err) {
      setPassword("");
      if (err instanceof ApiError) {
        if (err.code === "ACCOUNT_TEMPORARILY_LOCKED") {
          const until = (err.details as { retryAfter?: string } | undefined)?.retryAfter;
          setError(`Đăng nhập sai quá nhiều lần. Thử lại sau${until ? " " + dateTime(until) : " ít phút"}.`);
        } else setError(err.message);
      } else setError("Không đăng nhập được. Thử lại.");
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="login">
      <section className="login-art" aria-hidden>
        <div className="brand">
          <span className="brand-mark" style={{ background: "rgba(255,255,255,.16)" }}><Package size={20} /></span>
          <span className="brand-name" style={{ color: "#fff" }}>SANOVA</span>
        </div>
        <div style={{ display: "grid", gap: 14 }}>
          <h2>Quản trị kho SANOVA trên máy tính</h2>
          <p>Danh mục sản phẩm, kho và kệ, tài khoản, phiếu và tồn kho. Dữ liệu dùng chung máy chủ với app Android; tác nghiệp quét QR vẫn làm trên điện thoại.</p>
          <div className="boxes">{SCENTS.map((s) => <img key={s} src={`/img/products/${s}.webp`} alt="" />)}</div>
        </div>
        <small>SANOVA WMS · Web quản trị</small>
      </section>
      <section className="login-form">
        <form className="login-card" onSubmit={submit} noValidate>
          <div>
            <h1>Đăng nhập quản trị</h1>
            <p style={{ color: "var(--text-2)", margin: "6px 0 0" }}>Dùng tài khoản được cấp quyền quản trị hệ thống hoặc Team Leader.</p>
          </div>
          {lostReason === "SESSION_EXPIRED" && !error && <Callout tone="warn">Phiên làm việc đã hết hạn hoặc đã bị thu hồi. Đăng nhập lại để tiếp tục.</Callout>}
          {lostReason === NO_WEB_ACCESS && !error && <Callout tone="warn">Tài khoản không còn quyền dùng web quản trị.</Callout>}
          {error && <Callout tone="error">{error}</Callout>}
          <Field label="Tên đăng nhập" error={fieldErr.username} htmlFor="u">
            <input id="u" autoComplete="username" value={username} onChange={(e) => setUsername(e.target.value)} autoFocus />
          </Field>
          <Field label="Mật khẩu" error={fieldErr.password} htmlFor="p">
            <div className="pw">
              <input id="p" type={show ? "text" : "password"} autoComplete="current-password" value={password} onChange={(e) => setPassword(e.target.value)} />
              <button type="button" onClick={() => setShow((s) => !s)} aria-label={show ? "Ẩn mật khẩu" : "Hiện mật khẩu"}>
                {show ? <EyeOff size={17} /> : <Eye size={17} />}
              </button>
            </div>
          </Field>
          <button className="btn primary" type="submit" disabled={busy} style={{ height: 44 }}>{busy ? "Đang đăng nhập…" : "Đăng nhập"}</button>
          <small style={{ color: "var(--muted)" }}>
            Quyền được kiểm tra ở máy chủ cho từng thao tác. Quên mật khẩu: liên hệ quản trị hệ thống để đặt lại.
          </small>
        </form>
      </section>
    </div>
  );
}
