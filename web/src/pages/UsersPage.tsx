import { useState } from "react";
import { KeyRound, Lock, LockOpen, Plus } from "lucide-react";
import { ApiError, get, post, put } from "../api/client";
import type { AdminUser, Role } from "../api/types";
import { useAuth } from "../auth";
import { Badge, Callout, Card, ConfirmDialog, DataView, Field, Modal, PageHeader, saveErrorText, useToast } from "../components/ui";
import { dateTime, roleLabel } from "../lib/format";
import { useApi } from "../lib/useApi";

export function UsersPage() {
  const { user: me } = useAuth();
  const toast = useToast();
  const users = useApi(() => get<AdminUser[]>("/admin/users"), []);
  const [editing, setEditing] = useState<AdminUser | "new" | null>(null);
  const [locking, setLocking] = useState<AdminUser | null>(null);
  const [resetting, setResetting] = useState<AdminUser | null>(null);
  const [busy, setBusy] = useState(false);
  const [err, setErr] = useState<string | null>(null);
  const [q, setQ] = useState("");

  async function toggleLock(u: AdminUser) {
    setBusy(true);
    setErr(null);
    try {
      await post(`/admin/users/${u.id}/lock`, { locked: !u.locked, version: u.version });
      toast(u.locked ? `Đã mở khóa ${u.username}.` : `Đã khóa ${u.username}; mọi phiên đăng nhập đã bị thu hồi.`);
      setLocking(null);
      users.reload();
    } catch (e) {
      setErr(saveErrorText(e));
    } finally {
      setBusy(false);
    }
  }

  return (
    <>
      <PageHeader title="Tài khoản và quyền" subtitle="Vai trò theo từng kho, quyền quản trị web và trạng thái tài khoản. Mật khẩu hiện có không bao giờ hiển thị."
        actions={<button className="btn primary" onClick={() => setEditing("new")}><Plus size={17} /> Cấp tài khoản</button>} />
      <Card flush title="Tài khoản" actions={<input className="input" style={{ width: 240 }} placeholder="Tìm tên, mã nhân viên…" value={q} onChange={(e) => setQ(e.target.value)} aria-label="Tìm tài khoản" />}>
        <DataView state={users} empty={(l) => l.length === 0}>
          {(list) => (
            <div className="table-wrap">
              <table className="data">
                <thead><tr><th>Tài khoản</th><th>Mã NV</th><th>Vai trò theo kho</th><th>Trạng thái</th><th>Hoạt động gần nhất</th><th /></tr></thead>
                <tbody>
                  {list.filter((u) => !q || `${u.username} ${u.displayName} ${u.employeeCode}`.toLowerCase().includes(q.toLowerCase())).map((u) => (
                    <tr key={u.id}>
                      <td><b>{u.displayName}</b>{u.id === me?.id && <> <Badge tone="info">Bạn</Badge></>}<span className="sub">{u.username}</span></td>
                      <td className="mono">{u.employeeCode}</td>
                      <td>
                        {u.isAdmin && <div><Badge tone="info">Quản trị hệ thống</Badge> <span className="sub" style={{ display: "inline" }}>xem mọi kho</span></div>}
                        {u.roles.map((r) => <span key={r.warehouseId} className="chip">{r.warehouseCode}: {roleLabel[r.role]}</span>)}
                        {!u.isAdmin && u.roles.length === 0 && <span className="sub">Chưa được cấp kho</span>}
                      </td>
                      <td>{u.locked ? <Badge tone="error">Tạm khóa</Badge> : !u.active ? <Badge tone="muted">Ngừng hoạt động</Badge>
                        : u.lockoutUntil && new Date(u.lockoutUntil) > new Date() ? <Badge tone="warn">Khóa tạm do sai mật khẩu</Badge> : <Badge tone="ok">Hoạt động</Badge>}</td>
                      <td>{u.lastSeenAt ? dateTime(u.lastSeenAt) : <span className="sub">Chưa đăng nhập</span>}<span className="sub">{u.openSessions} phiên còn hiệu lực</span></td>
                      <td style={{ whiteSpace: "nowrap" }}>
                        <button className="btn sm" onClick={() => setEditing(u)}>Sửa</button>{" "}
                        <button className="btn sm" onClick={() => setResetting(u)} disabled={u.id === me?.id} title="Đặt mật khẩu tạm"><KeyRound size={14} /></button>{" "}
                        <button className={`btn sm ${u.locked ? "" : "danger"}`} onClick={() => { setErr(null); setLocking(u); }} disabled={u.id === me?.id}
                          title={u.locked ? "Mở khóa" : "Tạm khóa"}>{u.locked ? <LockOpen size={14} /> : <Lock size={14} />}</button>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </DataView>
      </Card>
      <Callout tone="info">
        Nhân viên kho giữ nguyên quyền trên Android (chỉ thấy phiếu của mình). Quản trị hệ thống xem mọi kho như Team Leader nhưng không tạo phiếu kho — tác nghiệp dùng tài khoản nhân viên riêng.
        Đổi quyền có hiệu lực ngay ở lần gọi máy chủ kế tiếp.
      </Callout>
      {editing && <UserForm user={editing === "new" ? null : editing} isSelf={editing !== "new" && editing.id === me?.id}
        onClose={() => setEditing(null)} onSaved={() => { setEditing(null); users.reload(); }} />}
      {locking && (
        <ConfirmDialog title={locking.locked ? `Mở khóa ${locking.username}?` : `Tạm khóa ${locking.username}?`} confirmLabel={locking.locked ? "Mở khóa" : "Tạm khóa"}
          danger={!locking.locked} busy={busy} error={err} onCancel={() => setLocking(null)} onConfirm={() => toggleLock(locking)}>
          {locking.locked
            ? <p style={{ margin: 0 }}>Tài khoản đăng nhập lại được bằng mật khẩu hiện có; bộ đếm sai mật khẩu được xóa.</p>
            : <p style={{ margin: 0 }}>Mọi phiên trên Android và web bị thu hồi ngay ({locking.openSessions} phiên còn hiệu lực). Phiếu đang chờ gửi trên điện thoại vẫn được giữ trên máy, sẽ gửi được sau khi mở khóa. Lịch sử phiếu không thay đổi.</p>}
        </ConfirmDialog>
      )}
      {resetting && <ResetPassword user={resetting} onClose={() => setResetting(null)} onDone={() => { setResetting(null); users.reload(); }} />}
    </>
  );
}

function UserForm({ user, isSelf, onClose, onSaved }: { user: AdminUser | null; isSelf: boolean; onClose: () => void; onSaved: () => void }) {
  const { warehouses } = useAuth();
  const toast = useToast();
  const [f, setF] = useState({
    username: user?.username ?? "", displayName: user?.displayName ?? "", employeeCode: user?.employeeCode ?? "", password: "", isAdmin: user?.isAdmin ?? false,
    roles: Object.fromEntries((user?.roles ?? []).map((r) => [r.warehouseId, r.role])) as Record<string, Role | "">,
  });
  const [errors, setErrors] = useState<Record<string, string>>({});
  const [formError, setFormError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [confirm, setConfirm] = useState(false);
  const roles = Object.entries(f.roles).filter(([, r]) => r).map(([warehouseId, role]) => ({ warehouseId, role }));
  const adminChanged = user && user.isAdmin !== f.isAdmin;

  function validate() {
    const e: Record<string, string> = {};
    if (!user && !/^[a-z0-9][a-z0-9._-]{2,63}$/.test(f.username.trim().toLowerCase())) e.username = "3–64 ký tự: chữ thường, số, dấu chấm, gạch.";
    if (!f.displayName.trim()) e.displayName = "Nhập tên hiển thị.";
    if (!/^[A-Z0-9][A-Z0-9_-]{0,31}$/.test(f.employeeCode.trim().toUpperCase())) e.employeeCode = "Chữ in hoa, số, gạch; tối đa 32 ký tự.";
    if (!user && (f.password.length < 8 || f.password.length > 128)) e.password = "Mật khẩu tạm 8–128 ký tự.";
    if (!f.isAdmin && roles.length === 0) e.roles = "Chọn vai trò ở ít nhất một kho (hoặc cấp quyền quản trị).";
    return e;
  }

  async function save(confirmed = false) {
    const e = validate();
    setErrors(e);
    setFormError(null);
    if (Object.keys(e).length) return;
    if (adminChanged && !confirmed) { setConfirm(true); return; }
    setConfirm(false);
    setBusy(true);
    try {
      if (user) await put(`/admin/users/${user.id}`, { displayName: f.displayName.trim(), employeeCode: f.employeeCode.trim().toUpperCase(), isAdmin: f.isAdmin, roles, version: user.version });
      else await post("/admin/users", { username: f.username.trim().toLowerCase(), displayName: f.displayName.trim(), employeeCode: f.employeeCode.trim().toUpperCase(), password: f.password, isAdmin: f.isAdmin, roles });
      toast(user ? `Đã lưu ${user.username}.` : `Đã cấp tài khoản ${f.username.trim().toLowerCase()}. Gửi mật khẩu tạm cho người dùng qua kênh riêng.`);
      onSaved();
    } catch (x) {
      if (x instanceof ApiError && x.fields.length) setErrors(Object.fromEntries(x.fields.map((k) => [k, x.message])));
      setFormError(saveErrorText(x));
    } finally {
      setBusy(false);
    }
  }

  return (
    <>
      <Modal title={user ? `Sửa tài khoản ${user.username}` : "Cấp tài khoản"} onClose={onClose} wide footer={<>
        <button className="btn" onClick={onClose} disabled={busy}>Hủy</button>
        <button className="btn primary" onClick={() => save()} disabled={busy}>{busy ? "Đang lưu…" : "Lưu"}</button>
      </>}>
        {formError && <Callout tone="error">{formError}</Callout>}
        <div className="form-grid">
          <Field label="Tên đăng nhập" error={errors.username} hint={user ? "Không đổi sau khi tạo." : undefined} htmlFor="uu">
            <input id="uu" value={f.username} disabled={!!user} autoComplete="off" onChange={(e) => setF({ ...f, username: e.target.value.toLowerCase() })} />
          </Field>
          <Field label="Tên hiển thị" error={errors.displayName} htmlFor="ud"><input id="ud" value={f.displayName} onChange={(e) => setF({ ...f, displayName: e.target.value })} /></Field>
          <Field label="Mã nhân viên" error={errors.employeeCode} htmlFor="ue"><input id="ue" value={f.employeeCode} onChange={(e) => setF({ ...f, employeeCode: e.target.value.toUpperCase() })} /></Field>
          {!user && (
            <Field label="Mật khẩu tạm" error={errors.password} hint="Người dùng nên đổi sau khi nhận. Không được ghi vào nhật ký." htmlFor="up">
              <input id="up" type="password" autoComplete="new-password" value={f.password} onChange={(e) => setF({ ...f, password: e.target.value })} />
            </Field>
          )}
          <div className="field full">
            <label>Vai trò theo kho</label>
            <div className="table-wrap" style={{ border: "1px solid var(--line)", borderRadius: 8 }}>
              <table className="data">
                <thead><tr><th>Kho</th><th>Vai trò</th></tr></thead>
                <tbody>
                  {warehouses.map((w) => (
                    <tr key={w.id}>
                      <td><b>{w.code}</b><span className="sub">{w.name}</span></td>
                      <td>
                        <select className="input" value={f.roles[w.id] ?? ""} onChange={(e) => setF({ ...f, roles: { ...f.roles, [w.id]: e.target.value as Role | "" } })} aria-label={`Vai trò ở kho ${w.code}`}>
                          <option value="">Không có quyền</option><option value="EMPLOYEE">Nhân viên kho</option><option value="TEAM_LEADER">Team Leader</option>
                        </select>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            {errors.roles && <span className="err">{errors.roles}</span>}
          </div>
          <label className="check full">
            <input type="checkbox" checked={f.isAdmin} disabled={isSelf} onChange={(e) => setF({ ...f, isAdmin: e.target.checked })} />
            <span>Quản trị hệ thống (web)
              <span className="sub">Quản lý sản phẩm, tài khoản, nhật ký; xem mọi kho như Team Leader. Không tạo phiếu kho.{isSelf && " Không tự bỏ quyền của chính mình."}</span></span>
          </label>
        </div>
      </Modal>
      {confirm && (
        <ConfirmDialog title={f.isAdmin ? "Cấp quyền quản trị hệ thống?" : "Thu hồi quyền quản trị hệ thống?"} confirmLabel="Xác nhận" danger={!f.isAdmin} busy={busy}
          onCancel={() => setConfirm(false)} onConfirm={() => save(true)}>
          <p style={{ margin: 0 }}>{f.isAdmin
            ? "Người này sẽ quản lý được danh mục, tài khoản và xem dữ liệu mọi kho. Thao tác được ghi vào nhật ký."
            : "Người này mất quyền quản trị ngay ở lần gọi máy chủ kế tiếp và chỉ còn vai trò theo kho đã chọn."}</p>
        </ConfirmDialog>
      )}
    </>
  );
}

function ResetPassword({ user, onClose, onDone }: { user: AdminUser; onClose: () => void; onDone: () => void }) {
  const toast = useToast();
  const [pw, setPw] = useState("");
  const [pw2, setPw2] = useState("");
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  async function save() {
    if (pw.length < 8 || pw.length > 128) { setError("Mật khẩu tạm 8–128 ký tự."); return; }
    if (pw !== pw2) { setError("Hai lần nhập không khớp."); return; }
    setBusy(true);
    setError(null);
    try {
      await post(`/admin/users/${user.id}/password`, { password: pw, version: user.version });
      toast(`Đã đặt mật khẩu tạm cho ${user.username}; các phiên cũ đã bị thu hồi.`);
      onDone();
    } catch (e) {
      setError(saveErrorText(e));
    } finally {
      setBusy(false);
    }
  }
  return (
    <Modal title={`Đặt mật khẩu tạm cho ${user.username}`} onClose={onClose} footer={<>
      <button className="btn" onClick={onClose} disabled={busy}>Hủy</button>
      <button className="btn primary" onClick={save} disabled={busy}>{busy ? "Đang lưu…" : "Đặt mật khẩu"}</button>
    </>}>
      {error && <Callout tone="error">{error}</Callout>}
      <Callout tone="warn">Mọi phiên đang mở của tài khoản (Android và web) bị thu hồi; người dùng đăng nhập lại bằng mật khẩu mới. Phiếu chờ gửi trên điện thoại vẫn giữ nguyên.</Callout>
      <Field label="Mật khẩu tạm" htmlFor="rp1"><input id="rp1" type="password" autoComplete="new-password" value={pw} onChange={(e) => setPw(e.target.value)} /></Field>
      <Field label="Nhập lại" htmlFor="rp2"><input id="rp2" type="password" autoComplete="new-password" value={pw2} onChange={(e) => setPw2(e.target.value)} /></Field>
    </Modal>
  );
}
