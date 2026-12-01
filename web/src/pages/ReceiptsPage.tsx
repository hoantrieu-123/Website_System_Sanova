import { useEffect, useState } from "react";
import { Link, useNavigate, useSearchParams } from "react-router-dom";
import { Download } from "lucide-react";
import { fetchAllPages, get } from "../api/client";
import type { DeviceUser, Page, ProductDto, Receipt } from "../api/types";
import { useWarehouse } from "../auth";
import { Badge, Callout, Card, DataView, Field, MoreButton, PageHeader, saveErrorText } from "../components/ui";
import { downloadCsv } from "../lib/csv";
import { addDays, dateTime, day, num, receiptNumber, receiptTypeLabel, todayIn } from "../lib/format";
import { useApi } from "../lib/useApi";

export function ReceiptStatusBadge({ r }: { r: Pick<Receipt, "status"> }) {
  return r.status === "SYNCED" ? <Badge tone="ok">Đã ghi nhận</Badge> : <Badge tone="warn">Cần xử lý</Badge>;
}

export function ReceiptsPage() {
  const w = useWarehouse();
  const nav = useNavigate();
  const [params, setParams] = useSearchParams();
  const today = todayIn(w.businessTimeZone);
  const f = {
    from: params.get("from") ?? addDays(today, -29), to: params.get("to") ?? today, type: params.get("type") ?? "", status: params.get("status") ?? "",
    productId: params.get("productId") ?? "", creatorId: params.get("creatorId") ?? "",
  };
  const key = JSON.stringify(f);
  const products = useApi(() => get<ProductDto[]>("/products"), []);
  const people = useApi(() => get<DeviceUser[]>(`/warehouses/${w.id}/insights/devices`), [w.id]);
  const first = useApi(() => get<Page<Receipt>>(`/warehouses/${w.id}/receipts`, { ...f, limit: 50 }), [w.id, key]);
  const [extra, setExtra] = useState<Receipt[]>([]);
  const [cursor, setCursor] = useState<string | null>(null);
  const [more, setMore] = useState(false);
  const [exportMsg, setExportMsg] = useState<string | null>(null);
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
      const p = await get<Page<Receipt>>(`/warehouses/${w.id}/receipts`, { ...f, cursor: next, limit: 50 });
      setExtra((x) => [...x, ...p.items]);
      setCursor(p.nextCursor);
    } finally {
      setMore(false);
    }
  }
  async function exportCsv() {
    setExportMsg("Đang tải toàn bộ phiếu theo bộ lọc…");
    try {
      const { items: all, truncated } = await fetchAllPages<Receipt>(`/warehouses/${w.id}/receipts`, f);
      downloadCsv(`phieu-${w.code}-${f.from}-${f.to}.csv`,
        ["Mã phiếu", "Loại", "Ngày nghiệp vụ", "Người lập", "Mã NV", "Số dòng", "PCS", "Nghiệp vụ", "Máy chủ nhận lúc", "Ghi nhận lúc", "Lý do", "Lỗi"],
        all.map((r) => [receiptNumber(r), receiptTypeLabel[r.type], day(r.businessDate), r.creatorName, r.creatorCode, r.lineCount, r.totalPcs,
          r.status === "SYNCED" ? "Đã ghi nhận" : "Cần xử lý", dateTime(r.serverReceivedAt, w.businessTimeZone), dateTime(r.committedAt, w.businessTimeZone),
          r.reason, r.errors.map((e) => e.code).join(" ")]),
        [`Phiếu kho ${w.code} · ${day(f.from)}–${day(f.to)}${truncated ? " · ĐÃ CẮT ở 5.000 dòng" : ""}`]);
      setExportMsg(null);
    } catch (e) {
      setExportMsg(saveErrorText(e));
    }
  }

  return (
    <>
      <PageHeader title="Phiếu kho" subtitle="Chỉ phiếu máy chủ đã nhận. Nháp và phiếu chưa gửi trên điện thoại không xuất hiện ở đây."
        actions={<button className="btn primary" onClick={exportCsv}><Download size={17} /> Xuất danh sách</button>} />
      {exportMsg && <Callout tone={exportMsg.startsWith("Đang") ? "info" : "error"}>{exportMsg}</Callout>}
      <section className="card">
        <div className="toolbar">
          <Field label="Từ ngày" htmlFor="rf"><input id="rf" type="date" value={f.from} max={f.to} onChange={(e) => set("from", e.target.value)} /></Field>
          <Field label="Đến ngày" htmlFor="rt"><input id="rt" type="date" value={f.to} min={f.from} onChange={(e) => set("to", e.target.value)} /></Field>
          <Field label="Loại phiếu" htmlFor="rty">
            <select id="rty" value={f.type} onChange={(e) => set("type", e.target.value)}>
              <option value="">Tất cả</option>
              {Object.entries(receiptTypeLabel).map(([k, v]) => <option key={k} value={k}>{v}</option>)}
            </select>
          </Field>
          <Field label="Nghiệp vụ" htmlFor="rs">
            <select id="rs" value={f.status} onChange={(e) => set("status", e.target.value)}>
              <option value="">Tất cả</option><option value="SYNCED">Đã ghi nhận</option><option value="REJECTED">Cần xử lý</option>
            </select>
          </Field>
          <Field label="Sản phẩm" htmlFor="rp">
            <select id="rp" value={f.productId} onChange={(e) => set("productId", e.target.value)}>
              <option value="">Tất cả</option>
              {(products.data ?? []).map((p) => <option key={p.id} value={p.id}>{p.canonicalCode}</option>)}
            </select>
          </Field>
          <Field label="Người lập" htmlFor="rc">
            <select id="rc" value={f.creatorId} onChange={(e) => set("creatorId", e.target.value)}>
              <option value="">Tất cả</option>
              {(people.data ?? []).map((u) => <option key={u.userId} value={u.userId}>{u.displayName}</option>)}
            </select>
          </Field>
        </div>
        <Card flush>
          <DataView state={first} empty={() => items.length === 0}>
            {() => (
              <>
                <div className="table-wrap">
                  <table className="data">
                    <thead><tr><th>Mã phiếu</th><th>Loại phiếu</th><th>Ngày nghiệp vụ</th><th>Người lập</th><th className="num">Dòng</th><th className="num">PCS</th><th>Truyền nhận</th><th>Nghiệp vụ</th></tr></thead>
                    <tbody>
                      {items.map((r) => (
                        <tr key={r.id} className="clickable" onClick={() => nav(`/receipts/${r.id}`)}>
                          <td><Link to={`/receipts/${r.id}`} className="strong">{receiptNumber(r)}</Link>{r.replacesOperationId && <span className="sub">Phiếu thay thế</span>}</td>
                          <td>{receiptTypeLabel[r.type]}</td>
                          <td>{day(r.businessDate)}</td>
                          <td>{r.creatorName}<span className="sub">{r.creatorCode}</span></td>
                          <td className="num">{num(r.lineCount)}</td>
                          <td className="num strong">{num(r.totalPcs)}</td>
                          <td><span style={{ fontSize: 13 }}>Máy chủ đã nhận</span><span className="sub">{dateTime(r.serverReceivedAt, w.businessTimeZone)}</span></td>
                          <td><ReceiptStatusBadge r={r} /></td>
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
    </>
  );
}
