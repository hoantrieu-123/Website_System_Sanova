import { useEffect, useState } from "react";
import { Link, useSearchParams } from "react-router-dom";
import { Search } from "lucide-react";
import { get } from "../api/client";
import type { DeviceUser, IntakeItem, IntakePage as IntakeData } from "../api/types";
import { useWarehouse } from "../auth";
import { Badge, Callout, Card, DataView, Field, MoreButton, PageHeader, StatCard } from "../components/ui";
import { addDays, dateTime, num, receiptTypeLabel, roleLabel, todayIn } from "../lib/format";
import { useApi } from "../lib/useApi";

function ResultBadge({ i }: { i: IntakeItem }) {
  if (i.result === "COMMITTED") return <Badge tone="ok">Đã ghi nhận</Badge>;
  if (i.result === "PROCESSING") return <Badge tone="info">Đang xử lý</Badge>;
  return i.replaced ? <Badge tone="muted">Bị từ chối · đã thay thế</Badge> : <Badge tone="warn">Bị từ chối · cần xử lý</Badge>;
}

export function IntakePage() {
  const w = useWarehouse();
  const [params, setParams] = useSearchParams();
  const today = todayIn(w.businessTimeZone);
  const f = { from: params.get("from") ?? addDays(today, -6), to: params.get("to") ?? today, result: params.get("result") ?? "", userId: params.get("userId") ?? "", operationId: params.get("operationId") ?? "" };
  const key = JSON.stringify(f);
  const [opInput, setOpInput] = useState(f.operationId);
  const [opError, setOpError] = useState<string | null>(null);
  const first = useApi(() => get<IntakeData>(`/warehouses/${w.id}/insights/intake`, f.operationId ? { operationId: f.operationId } : { ...f, limit: 50 }), [w.id, key]);
  const devices = useApi(() => get<DeviceUser[]>(`/warehouses/${w.id}/insights/devices`), [w.id]);
  const [extra, setExtra] = useState<IntakeItem[]>([]);
  const [cursor, setCursor] = useState<string | null>(null);
  const [more, setMore] = useState(false);
  useEffect(() => { setExtra([]); setCursor(null); }, [w.id, key]);
  const items = [...(first.data?.items ?? []), ...extra];
  const next = extra.length ? cursor : first.data?.nextCursor ?? null;

  function set(k: string, v: string) {
    const p = new URLSearchParams(params);
    if (v) p.set(k, v); else p.delete(k);
    setParams(p, { replace: true });
  }
  async function loadMore() {
    if (!next) return;
    setMore(true);
    try {
      const p = await get<IntakeData>(`/warehouses/${w.id}/insights/intake`, { ...f, cursor: next, limit: 50 });
      setExtra((x) => [...x, ...p.items]);
      setCursor(p.nextCursor);
    } finally {
      setMore(false);
    }
  }
  function lookup() {
    const v = opInput.trim();
    if (v && !/^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(v)) { setOpError("Mã operation có dạng 8-4-4-4-12 ký tự (UUID)."); return; }
    setOpError(null);
    set("operationId", v);
  }

  const s = first.data?.summary;
  return (
    <>
      <PageHeader title="Tiếp nhận từ thiết bị" subtitle="Operation máy chủ đã nhận và kết quả nghiệp vụ. Nháp chưa upload trên điện thoại không hiển thị ở đây." />
      {s && (
        <div className="stats">
          <StatCard label="Đã ghi nhận" value={num(s.committed)} unit="phiếu" hint="Trong khoảng ngày đang lọc" />
          <StatCard label="Bị từ chối" value={num(s.rejected)} unit="phiếu" hint="Lỗi nghiệp vụ, tồn không đổi" />
          <StatCard label="Đang xử lý" value={num(s.processing)} unit="phiếu" hint="Chưa có kết quả; chưa cộng/trừ tồn" />
          <StatCard label="Cần xử lý (toàn kho)" value={num(s.rejectedOpen)} unit="phiếu" hint="Bị từ chối, chưa có phiếu thay thế" />
        </div>
      )}
      <Card title="Xác minh theo mã operation" subtitle="Khi điện thoại báo kết quả chưa rõ: tra đúng mã operation trước khi tạo phiếu thay thế hoặc gửi lại, để không ghi nhận trùng.">
        <form style={{ display: "flex", gap: 10, flexWrap: "wrap", alignItems: "flex-end" }} onSubmit={(e) => { e.preventDefault(); lookup(); }}>
          <Field label="Mã operation" error={opError} className="grow" htmlFor="op">
            <input id="op" className="mono" value={opInput} onChange={(e) => setOpInput(e.target.value)} placeholder="ví dụ 3f2b9c1e-…" style={{ minWidth: 340 }} />
          </Field>
          <button className="btn primary" type="submit"><Search size={16} /> Tra cứu</button>
          {f.operationId && <button className="btn" type="button" onClick={() => { setOpInput(""); set("operationId", ""); }}>Bỏ tra cứu</button>}
        </form>
        {f.operationId && first.data && first.data.items.length === 0 && (
          <div style={{ marginTop: 12 }}><Callout tone="warn">Máy chủ chưa nhận operation này trong kho {w.code}. Điện thoại có thể gửi lại đúng nội dung cũ (cùng mã) — máy chủ xử lý idempotent, không ghi trùng.</Callout></div>
        )}
      </Card>
      <section className="card">
        {!f.operationId && (
          <div className="toolbar">
            <Field label="Từ ngày (máy chủ nhận)" htmlFor="if"><input id="if" type="date" value={f.from} max={f.to} onChange={(e) => set("from", e.target.value)} /></Field>
            <Field label="Đến ngày" htmlFor="it"><input id="it" type="date" value={f.to} min={f.from} onChange={(e) => set("to", e.target.value)} /></Field>
            <Field label="Kết quả" htmlFor="ir">
              <select id="ir" value={f.result} onChange={(e) => set("result", e.target.value)}>
                <option value="">Tất cả</option><option value="COMMITTED">Đã ghi nhận</option><option value="REJECTED">Bị từ chối</option><option value="PROCESSING">Đang xử lý</option>
              </select>
            </Field>
            <Field label="Người gửi" htmlFor="iu">
              <select id="iu" value={f.userId} onChange={(e) => set("userId", e.target.value)}>
                <option value="">Tất cả</option>
                {(devices.data ?? []).map((u) => <option key={u.userId} value={u.userId}>{u.displayName}</option>)}
              </select>
            </Field>
          </div>
        )}
        <Card flush>
          <DataView state={first} empty={() => items.length === 0}>
            {() => (
              <>
                <div className="table-wrap">
                  <table className="data">
                    <thead><tr><th>Máy chủ nhận lúc</th><th>Người gửi</th><th>Phiếu</th><th className="num">PCS</th><th>Kết quả nghiệp vụ</th><th>Lỗi</th><th>Mã operation</th></tr></thead>
                    <tbody>
                      {items.map((i) => (
                        <tr key={i.operationId}>
                          <td>{dateTime(i.receivedAt, w.businessTimeZone)}{i.completedAt && <span className="sub">Xử lý xong {dateTime(i.completedAt, w.businessTimeZone)}</span>}</td>
                          <td>{i.ownerName}<span className="sub">{i.ownerCode}</span></td>
                          <td>{i.receiptId ? <Link to={`/receipts/${i.receiptId}`} className="strong">{i.receiptNumber}</Link> : <span className="sub">Chưa có phiếu</span>}
                            {i.receiptType && <span className="sub">{receiptTypeLabel[i.receiptType]}</span>}</td>
                          <td className="num">{num(i.totalPcs, "—")}</td>
                          <td><ResultBadge i={i} /></td>
                          <td style={{ maxWidth: 320 }}>{i.errors.slice(0, 2).map((e, k) => <span key={k} className="sub"><b className="mono">{e.code}</b> {e.message}</span>)}
                            {i.errors.length > 2 && <span className="sub">+{i.errors.length - 2} lỗi khác</span>}</td>
                          <td className="mono" style={{ fontSize: 11.5 }}>{i.operationId}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
                <MoreButton hasMore={!!next} loading={more} onClick={loadMore} />
              </>
            )}
          </DataView>
        </Card>
      </section>
      <Card flush title="Người dùng và phiên đăng nhập" subtitle="Lần làm mới phiên là thời điểm đăng nhập/làm mới token gần nhất — không có nghĩa điện thoại đang online.">
        <DataView state={devices} empty={(d) => d.length === 0} emptyTitle="Kho chưa có người dùng" emptyHint="Cấp vai trò ở màn Tài khoản và quyền.">
          {(list) => (
            <div className="table-wrap">
              <table className="data">
                <thead><tr><th>Người dùng</th><th>Vai trò</th><th>Lần gửi gần nhất</th><th className="num">Cần xử lý</th><th>Thiết bị / phiên</th></tr></thead>
                <tbody>
                  {list.map((u) => (
                    <tr key={u.userId}>
                      <td><b>{u.displayName}</b><span className="sub">{u.username} · {u.employeeCode}</span>{u.locked && <Badge tone="error">Đã khóa</Badge>}</td>
                      <td>{roleLabel[u.role]}</td>
                      <td>{u.lastOperationAt ? <>{dateTime(u.lastOperationAt, w.businessTimeZone)}<span className="sub">{u.lastOperationResult === "COMMITTED" ? "Đã ghi nhận" : u.lastOperationResult === "REJECTED" ? "Bị từ chối" : "Đang xử lý"}</span></> : <span className="sub">Chưa gửi phiếu</span>}</td>
                      <td className="num">{u.rejectedOpenCount ? <Badge tone="warn">{u.rejectedOpenCount}</Badge> : "0"}{u.processingCount > 0 && <span className="sub">{u.processingCount} đang xử lý</span>}</td>
                      <td>{u.sessions.length === 0 ? <span className="sub">Chưa đăng nhập</span> : u.sessions.slice(0, 3).map((x) => (
                        <span key={x.sessionId} className="sub">
                          {x.deviceName ?? "Thiết bị"} <span className="mono">{x.deviceIdHint}</span> · làm mới {dateTime(x.lastSeenAt, w.businessTimeZone)} · {x.open ? "phiên còn hiệu lực" : x.revokedAt ? "đã thu hồi" : "hết hạn"}
                        </span>
                      ))}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </DataView>
      </Card>
    </>
  );
}
