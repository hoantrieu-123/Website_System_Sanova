import { useEffect, useState } from "react";
import { useSearchParams } from "react-router-dom";
import { Download } from "lucide-react";
import { fetchAllPages, get } from "../api/client";
import type { AuditEntry, Page } from "../api/types";
import { useAuth } from "../auth";
import { Badge, Callout, Card, DataView, Field, Modal, MoreButton, PageHeader, saveErrorText } from "../components/ui";
import { downloadCsv } from "../lib/csv";
import { addDays, auditActionLabel, dateTime, entityLabel, todayIn } from "../lib/format";
import { useApi } from "../lib/useApi";

export function AuditPage() {
  const { warehouses } = useAuth();
  const [params, setParams] = useSearchParams();
  const today = todayIn();
  const f = {
    from: params.get("from") ?? addDays(today, -6), to: params.get("to") ?? today, entityType: params.get("entityType") ?? "", action: params.get("action") ?? "",
    result: params.get("result") ?? "", warehouseId: params.get("warehouseId") ?? "", q: params.get("q") ?? "",
  };
  const key = JSON.stringify(f);
  const [q, setQ] = useState(f.q);
  const first = useApi(() => get<Page<AuditEntry>>("/admin/audit", { ...f, limit: 50 }), [key]);
  const [extra, setExtra] = useState<AuditEntry[]>([]);
  const [cursor, setCursor] = useState<string | null>(null);
  const [more, setMore] = useState(false);
  const [detail, setDetail] = useState<AuditEntry | null>(null);
  const [msg, setMsg] = useState<string | null>(null);
  useEffect(() => { setExtra([]); setCursor(null); }, [key]);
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
      const p = await get<Page<AuditEntry>>("/admin/audit", { ...f, cursor: next, limit: 50 });
      setExtra((x) => [...x, ...p.items]);
      setCursor(p.nextCursor);
    } finally {
      setMore(false);
    }
  }
  async function exportCsv() {
    setMsg("Đang tải nhật ký theo bộ lọc…");
    try {
      const { items: all, truncated } = await fetchAllPages<AuditEntry>("/admin/audit", f);
      downloadCsv(`nhat-ky-${f.from}-${f.to}.csv`, ["Thời điểm", "Người thực hiện", "Hành động", "Đối tượng", "Định danh", "Kho", "Kết quả", "Chi tiết"],
        all.map((a) => [dateTime(a.at), a.actorName, auditActionLabel[a.action] ?? a.action, entityLabel[a.entityType] ?? a.entityType, a.entityLabel ?? a.entityId, a.warehouseCode, a.result, a.detailJson]),
        [`Nhật ký hệ thống ${f.from} – ${f.to}${truncated ? " · ĐÃ CẮT ở 5.000 dòng" : ""}`]);
      setMsg(null);
    } catch (e) {
      setMsg(saveErrorText(e));
    }
  }

  return (
    <>
      <PageHeader title="Nhật ký hệ thống" subtitle="Ai, khi nào, làm gì, trên đối tượng nào và kết quả. Chi tiết đã được làm sạch: không có mật khẩu, khóa ký hay token."
        actions={<button className="btn primary" onClick={exportCsv}><Download size={17} /> Xuất nhật ký</button>} />
      {msg && <Callout tone={msg.startsWith("Đang") ? "info" : "error"}>{msg}</Callout>}
      <section className="card">
        <form className="toolbar" onSubmit={(e) => { e.preventDefault(); set("q", q.trim()); }}>
          <Field label="Từ ngày" htmlFor="af"><input id="af" type="date" value={f.from} max={f.to} onChange={(e) => set("from", e.target.value)} /></Field>
          <Field label="Đến ngày" htmlFor="at"><input id="at" type="date" value={f.to} min={f.from} onChange={(e) => set("to", e.target.value)} /></Field>
          <Field label="Đối tượng" htmlFor="ae">
            <select id="ae" value={f.entityType} onChange={(e) => set("entityType", e.target.value)}>
              <option value="">Tất cả</option>
              {Object.entries(entityLabel).map(([k, v]) => <option key={k} value={k}>{v}</option>)}
            </select>
          </Field>
          <Field label="Hành động" htmlFor="aa">
            <select id="aa" value={f.action} onChange={(e) => set("action", e.target.value)}>
              <option value="">Tất cả</option>
              {Object.entries(auditActionLabel).map(([k, v]) => <option key={k} value={k}>{v}</option>)}
            </select>
          </Field>
          <Field label="Kết quả" htmlFor="ar">
            <select id="ar" value={f.result} onChange={(e) => set("result", e.target.value)}>
              <option value="">Tất cả</option><option value="OK">Thành công</option><option value="FAILED">Thất bại</option>
            </select>
          </Field>
          <Field label="Kho" htmlFor="aw">
            <select id="aw" value={f.warehouseId} onChange={(e) => set("warehouseId", e.target.value)}>
              <option value="">Tất cả</option>
              {warehouses.map((w) => <option key={w.id} value={w.id}>{w.code}</option>)}
            </select>
          </Field>
          <Field label="Người / đối tượng" className="grow" htmlFor="aq"><input id="aq" value={q} onChange={(e) => setQ(e.target.value)} onBlur={() => set("q", q.trim())} /></Field>
        </form>
        <Card flush>
          <DataView state={first} empty={() => items.length === 0}>
            {() => (
              <>
                <div className="table-wrap">
                  <table className="data">
                    <thead><tr><th>Thời điểm</th><th>Người thực hiện</th><th>Hành động</th><th>Đối tượng</th><th>Phạm vi</th><th>Kết quả</th><th /></tr></thead>
                    <tbody>
                      {items.map((a) => (
                        <tr key={a.id}>
                          <td>{dateTime(a.at)}</td>
                          <td>{a.actorName}</td>
                          <td>{auditActionLabel[a.action] ?? a.action}</td>
                          <td>{entityLabel[a.entityType] ?? a.entityType}<span className="sub">{a.entityLabel ?? ""}</span></td>
                          <td>{a.warehouseCode ? `Kho ${a.warehouseCode}` : "Toàn hệ thống"}</td>
                          <td>{a.result === "OK" ? <Badge tone="ok">Thành công</Badge> : <Badge tone="error">Thất bại</Badge>}</td>
                          <td><button className="btn sm" onClick={() => setDetail(a)}>Chi tiết</button></td>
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
      {detail && (
        <Modal title={`${auditActionLabel[detail.action] ?? detail.action} · ${entityLabel[detail.entityType] ?? detail.entityType}`} onClose={() => setDetail(null)} wide>
          <dl className="kv">
            <dt>Thời điểm</dt><dd>{dateTime(detail.at)}</dd>
            <dt>Người thực hiện</dt><dd>{detail.actorName}</dd>
            <dt>Đối tượng</dt><dd>{detail.entityLabel ?? ""} <span className="mono sub">{detail.entityId}</span></dd>
            <dt>Nguồn</dt><dd>{detail.source === "CATALOG" ? "Nhật ký kệ / tầng" : "Nhật ký quản trị"}</dd>
          </dl>
          <BeforeAfter json={detail.detailJson} />
        </Modal>
      )}
    </>
  );
}

function BeforeAfter({ json }: { json: string }) {
  let data: unknown;
  try { data = JSON.parse(json); } catch { data = json; }
  const d = data as { before?: Record<string, unknown>; after?: Record<string, unknown> } | null;
  if (d && typeof d === "object" && (d.before || d.after)) {
    const keys = Array.from(new Set([...Object.keys(d.before ?? {}), ...Object.keys(d.after ?? {})]));
    return (
      <div className="table-wrap" style={{ border: "1px solid var(--line)", borderRadius: 8 }}>
        <table className="data">
          <thead><tr><th>Trường</th><th>Trước</th><th>Sau</th></tr></thead>
          <tbody>
            {keys.map((k) => {
              const a = JSON.stringify(d.before?.[k] ?? null), b = JSON.stringify(d.after?.[k] ?? null);
              return <tr key={k}><td>{k}</td><td className="mono">{d.before ? a : "—"}</td><td className="mono" style={{ fontWeight: a !== b ? 700 : 400 }}>{b}</td></tr>;
            })}
          </tbody>
        </table>
      </div>
    );
  }
  return <pre className="mono" style={{ background: "var(--surface-2)", padding: 12, borderRadius: 8, overflow: "auto", margin: 0 }}>{JSON.stringify(data, null, 2)}</pre>;
}
