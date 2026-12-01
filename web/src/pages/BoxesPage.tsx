import { useEffect, useMemo, useState } from "react";
import { Link, useNavigate, useSearchParams } from "react-router-dom";
import { Download } from "lucide-react";
import { fetchAllPages, get } from "../api/client";
import type { BoxDto, Page, ProductDto, ShelfOverview } from "../api/types";
import { useWarehouse } from "../auth";
import { Badge, Callout, Card, DataView, Field, MoreButton, PageHeader, ProductCell, saveErrorText } from "../components/ui";
import { downloadCsv } from "../lib/csv";
import { dateTime, day, num } from "../lib/format";
import { useApi } from "../lib/useApi";

export function boxStateBadge(b: BoxDto) {
  if (b.state === "ISSUED") return <Badge tone="info">Đã xuất cho bộ phận</Badge>;
  if (b.onShelfPcs < b.packSize) return <Badge tone="warn">Box lẻ trên kệ</Badge>;
  return <Badge tone="ok">Trên kệ</Badge>;
}

export function useLocationCodes(wid: string) {
  const shelves = useApi(() => get<ShelfOverview[]>(`/warehouses/${wid}/insights/shelves`), [wid]);
  return useMemo(() => {
    const m = new Map<string, { code: string; shelfId: string }>();
    for (const s of shelves.data ?? []) for (const t of s.tiers) m.set(t.id, { code: t.code, shelfId: s.id });
    return { map: m, shelves: shelves.data ?? [] };
  }, [shelves.data]);
}

export function BoxesPage() {
  const w = useWarehouse();
  const nav = useNavigate();
  const [params, setParams] = useSearchParams();
  const [q, setQ] = useState(params.get("q") ?? "");
  const filters = { q: params.get("q") ?? "", productId: params.get("productId") ?? "", shelfId: params.get("shelfId") ?? "", locationId: params.get("locationId") ?? "", state: params.get("state") ?? "ON_SHELF" };
  const products = useApi(() => get<ProductDto[]>("/products"), []);
  const locs = useLocationCodes(w.id);
  const [pages, setPages] = useState<BoxDto[]>([]);
  const [cursor, setCursor] = useState<string | null>(null);
  const [more, setMore] = useState(false);
  const [exporting, setExporting] = useState<string | null>(null);
  const key = JSON.stringify(filters);
  const first = useApi(() => get<Page<BoxDto>>(`/warehouses/${w.id}/boxes`, { ...filters, limit: 50 }), [w.id, key]);
  useEffect(() => { setPages([]); setCursor(null); }, [w.id, key]);
  useEffect(() => { setQ(params.get("q") ?? ""); }, [params]);

  const items = [...(first.data?.items ?? []), ...pages];
  const next = pages.length ? cursor : first.data?.nextCursor ?? null;

  async function loadMore() {
    if (!next) return;
    setMore(true);
    try {
      const p = await get<Page<BoxDto>>(`/warehouses/${w.id}/boxes`, { ...filters, cursor: next, limit: 50 });
      setPages((x) => [...x, ...p.items]);
      setCursor(p.nextCursor);
    } finally {
      setMore(false);
    }
  }

  function setFilter(k: string, v: string) {
    const p = new URLSearchParams(params);
    if (v) p.set(k, v); else p.delete(k);
    if (k === "state" && v === "ON_SHELF") p.delete("state");
    setParams(p, { replace: true });
  }

  async function exportCsv() {
    setExporting("Đang tải toàn bộ box theo bộ lọc…");
    try {
      const { items: all, truncated } = await fetchAllPages<BoxDto>(`/warehouses/${w.id}/boxes`, filters);
      downloadCsv(`box-${w.code}.csv`, ["Mã box", "Sản phẩm", "Ngày nhập lô", "Mã lô ngoài", "Ngày lên kệ", "Vị trí hiện tại", "PCS còn lại", "Quy cách", "Trạng thái"],
        all.map((b) => [b.boxCode, b.productCode, day(b.receivedDate), b.externalBatchCode, day(b.shelvedDate), locs.map.get(b.locationId ?? "")?.code ?? "",
          b.onShelfPcs, b.packSize, b.state === "ISSUED" ? "Đã xuất" : b.onShelfPcs < b.packSize ? "Box lẻ" : "Trên kệ"]),
        [`Box kho ${w.code} · xuất lúc ${dateTime(new Date().toISOString(), w.businessTimeZone)}${truncated ? " · ĐÃ CẮT ở 5.000 dòng, thu hẹp bộ lọc để xuất đủ" : ""}`]);
      setExporting(null);
    } catch (e) {
      setExporting(saveErrorText(e));
    }
  }

  return (
    <>
      <PageHeader title="Lô hàng và box" subtitle="Mã box thực tế, lô, vị trí hiện tại và PCS còn lại. Vị trí hiện tại tách khỏi vị trí tại thời điểm từng phiếu (xem chi tiết box)."
        actions={<button className="btn primary" onClick={exportCsv} disabled={!!exporting && exporting.startsWith("Đang")}><Download size={17} /> Xuất danh sách</button>} />
      {exporting && <Callout tone={exporting.startsWith("Đang") ? "info" : "error"}>{exporting}</Callout>}
      <section className="card">
        <form className="toolbar" onSubmit={(e) => { e.preventDefault(); setFilter("q", q.trim()); }}>
          <Field label="Mã box hoặc sản phẩm" className="grow" htmlFor="bq"><input id="bq" value={q} onChange={(e) => setQ(e.target.value)} placeholder="Ví dụ PE015 hoặc PEACH" /></Field>
          <Field label="Sản phẩm" htmlFor="bp">
            <select id="bp" value={filters.productId} onChange={(e) => setFilter("productId", e.target.value)}>
              <option value="">Tất cả</option>
              {(products.data ?? []).map((p) => <option key={p.id} value={p.id}>{p.canonicalCode}</option>)}
            </select>
          </Field>
          <Field label="Kệ" htmlFor="bs">
            <select id="bs" value={filters.shelfId} onChange={(e) => { setFilter("shelfId", e.target.value); }}>
              <option value="">Tất cả</option>
              {locs.shelves.map((s) => <option key={s.id} value={s.id}>{s.code}</option>)}
            </select>
          </Field>
          <Field label="Vị trí" htmlFor="bl">
            <select id="bl" value={filters.locationId} onChange={(e) => setFilter("locationId", e.target.value)}>
              <option value="">Tất cả</option>
              {locs.shelves.filter((s) => !filters.shelfId || s.id === filters.shelfId).flatMap((s) => s.tiers).map((t) => <option key={t.id} value={t.id}>{t.code}</option>)}
            </select>
          </Field>
          <Field label="Trạng thái" htmlFor="bst">
            <select id="bst" value={filters.state} onChange={(e) => setFilter("state", e.target.value)}>
              <option value="ON_SHELF">Trên kệ</option>
              <option value="ISSUED">Đã xuất cho bộ phận</option>
            </select>
          </Field>
          <button className="btn" type="submit">Tìm</button>
        </form>
        <Card flush>
          <DataView state={first} empty={() => items.length === 0}>
            {() => (
              <>
                <div className="table-wrap">
                  <table className="data">
                    <thead><tr><th>Mã box</th><th>Sản phẩm</th><th>Lô (ngày nhập)</th><th>Ngày lên kệ</th><th>Vị trí hiện tại</th><th className="num">PCS còn lại</th><th>Trạng thái</th></tr></thead>
                    <tbody>
                      {items.map((b) => (
                        <tr key={b.id} className="clickable" onClick={() => nav(`/boxes/${b.id}`)}>
                          <td><Link to={`/boxes/${b.id}`} className="strong mono">{b.boxCode}</Link></td>
                          <td><ProductCell code={b.productCode} sub={`${b.packSize} PCS / box`} /></td>
                          <td>{day(b.receivedDate)}{b.externalBatchCode && <span className="sub">Lô {b.externalBatchCode}</span>}</td>
                          <td>{day(b.shelvedDate)}</td>
                          <td>{b.locationId ? <span className="chip">{locs.map.get(b.locationId)?.code ?? "…"}</span> : <span className="sub">Không ở trên kệ</span>}</td>
                          <td className="num strong">{num(b.onShelfPcs)}<span className="sub">/ {b.packSize}</span></td>
                          <td>{boxStateBadge(b)}</td>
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
