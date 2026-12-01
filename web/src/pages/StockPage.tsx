import { useMemo, useState } from "react";
import { Link, useNavigate } from "react-router-dom";
import { Download, Layers, Package, Warehouse } from "lucide-react";
import { get } from "../api/client";
import type { ProductDto, ShelfOverview, StockResponse, StockRow } from "../api/types";
import { useWarehouse } from "../auth";
import { ShelfGlyph } from "../components/Layout";
import { Callout, DataView, Field, PageHeader, ProductCell, StatCard } from "../components/ui";
import { downloadCsv } from "../lib/csv";
import { dateTime, day, num, pct } from "../lib/format";
import { useApi } from "../lib/useApi";

type GroupBy = "product" | "location" | "batch";

export function StockPage() {
  const w = useWarehouse();
  const nav = useNavigate();
  const [groupBy, setGroupBy] = useState<GroupBy>("product");
  const [q, setQ] = useState("");
  const [query, setQuery] = useState("");
  const [productId, setProductId] = useState("");
  const [shelfId, setShelfId] = useState("");
  const products = useApi(() => get<ProductDto[]>("/products"), []);
  const shelves = useApi(() => get<ShelfOverview[]>(`/warehouses/${w.id}/insights/shelves`), [w.id]);
  const stock = useApi(() => get<StockResponse>(`/warehouses/${w.id}/insights/stock`, { groupBy, q: query, productId, shelfId }),
    [w.id, groupBy, query, productId, shelfId]);
  const productName = useMemo(() => new Map((products.data ?? []).map((p) => [p.id, p.canonicalCode])), [products.data]);

  function drill(r: StockRow) {
    const p = new URLSearchParams();
    if (r.productId && groupBy !== "location") p.set("productId", r.productId);
    if (r.locationId) p.set("locationId", r.locationId);
    if (shelfId) p.set("shelfId", shelfId);
    if (groupBy === "batch" && r.batchId) p.set("q", r.externalBatchCode ?? "");
    nav(`/boxes?${p.toString()}`);
  }

  function exportCsv(s: StockResponse) {
    const meta = [`Tồn kho ${w.code} · nhóm theo ${groupBy === "product" ? "sản phẩm" : groupBy === "location" ? "vị trí" : "lô"} · máy chủ lúc ${dateTime(s.asOf, w.businessTimeZone)}`,
      `Bộ lọc: tìm "${query}" · sản phẩm ${productName.get(productId) ?? "tất cả"} · kệ ${shelves.data?.find((x) => x.id === shelfId)?.code ?? "tất cả"}`];
    if (groupBy === "product")
      downloadCsv(`ton-kho-san-pham-${w.code}.csv`, ["Sản phẩm", "Tên", "Box còn hàng", "Box lẻ", "PCS thực tế", "Quy cách mặc định", "Kệ đang chứa"],
        s.rows.map((r) => [r.productCode, r.productName, r.boxes, r.looseBoxes, r.pcs, r.defaultPackSize, r.places.join(" ")]), meta);
    else if (groupBy === "location")
      downloadCsv(`ton-kho-vi-tri-${w.code}.csv`, ["Vị trí", "Kệ", "Tầng", "Box", "Box lẻ", "PCS thực tế", "Chỗ đã dùng", "Sức chứa", "Sản phẩm"],
        s.rows.map((r) => [r.locationCode, r.shelfCode, r.tierName, r.boxes, r.looseBoxes, r.pcs, r.occupiedSlots, r.capacitySlots, r.products.join(" ")]), meta);
    else
      downloadCsv(`ton-kho-lo-${w.code}.csv`, ["Sản phẩm", "Ngày nhập lô", "Mã lô ngoài", "Box", "Box lẻ", "PCS thực tế", "Vị trí"],
        s.rows.map((r) => [r.productCode, day(r.receivedDate), r.externalBatchCode, r.boxes, r.looseBoxes, r.pcs, r.places.join(" ")]), meta);
  }

  return (
    <>
      <PageHeader title="Tồn kho" subtitle="Nguồn số liệu: các phiếu đã ghi nhận thành công trên máy chủ."
        actions={<button className="btn primary" disabled={!stock.data} onClick={() => stock.data && exportCsv(stock.data)}><Download size={17} /> Xuất dữ liệu</button>} />
      {stock.data && (
        <div className="stats">
          <StatCard label="Tồn thực tế" value={num(stock.data.totals.pcs)} unit="pcs" hint="Tổng PCS thực tế của các box còn hàng" icon={<Layers size={20} />} />
          <StatCard label="Box còn hàng" value={num(stock.data.totals.boxes)} unit="box" hint="Không quy đổi trực tiếp từ PCS" icon={<Package size={20} />} />
          <StatCard label="Vị trí có hàng" value={num(stock.data.totals.locationsWithStock)} unit="tầng"
            hint={`Thuộc ${stock.data.totals.shelvesWithStock} kệ trong kho ${w.code}`} icon={<ShelfGlyph />} />
          <StatCard label="Mức sử dụng chỗ" value={pct(stock.data.totals.occupiedSlots, stock.data.totals.capacitySlots)}
            hint={`${num(stock.data.totals.occupiedSlots)} / ${num(stock.data.totals.capacitySlots)} chỗ chứa box`} icon={<Warehouse size={20} />} />
        </div>
      )}
      <section className="card">
        <form className="toolbar" onSubmit={(e) => { e.preventDefault(); setQuery(q.trim()); }}>
          <Field label="Tìm kiếm" className="grow" htmlFor="sq">
            <input id="sq" value={q} onChange={(e) => setQ(e.target.value)} placeholder="Sản phẩm, mã box, lô hoặc vị trí…" onBlur={() => setQuery(q.trim())} />
          </Field>
          <Field label="Sản phẩm" htmlFor="sp">
            <select id="sp" value={productId} onChange={(e) => setProductId(e.target.value)}>
              <option value="">Tất cả sản phẩm</option>
              {(products.data ?? []).map((p) => <option key={p.id} value={p.id}>{p.canonicalCode}{p.active ? "" : " (ngưng)"}</option>)}
            </select>
          </Field>
          <Field label="Kệ" htmlFor="sk">
            <select id="sk" value={shelfId} onChange={(e) => setShelfId(e.target.value)}>
              <option value="">Tất cả kệ</option>
              {(shelves.data ?? []).map((s) => <option key={s.id} value={s.id}>{s.code}</option>)}
            </select>
          </Field>
          <button className="btn" type="submit">Lọc</button>
        </form>
        <div className="tabs" role="tablist" aria-label="Nhóm tồn kho">
          {([["product", "Theo sản phẩm"], ["location", "Theo vị trí"], ["batch", "Theo lô"]] as [GroupBy, string][]).map(([k, label]) => (
            <button key={k} role="tab" aria-selected={groupBy === k} className={groupBy === k ? "on" : ""} onClick={() => setGroupBy(k)}>{label}</button>
          ))}
        </div>
        <DataView state={stock} empty={(s) => s.rows.length === 0}>
          {(s) => (
            <div className="table-wrap">
              <table className="data">
                {groupBy === "product" && <>
                  <thead><tr><th>Sản phẩm</th><th className="num">Box còn hàng</th><th className="num">Box lẻ</th><th className="num">PCS thực tế</th><th>Quy cách mặc định</th><th>Kệ đang chứa</th><th /></tr></thead>
                  <tbody>{s.rows.map((r) => (
                    <tr key={r.key} className="clickable" onClick={() => drill(r)}>
                      <td><ProductCell code={r.productCode} name={r.productName} /></td>
                      <td className="num strong">{num(r.boxes)}</td>
                      <td className="num">{num(r.looseBoxes)}</td>
                      <td className="num strong">{num(r.pcs)}</td>
                      <td style={{ color: "var(--muted)" }}>{r.defaultPackSize} PCS / box</td>
                      <td>{r.places.length ? r.places.slice(0, 4).map((p) => <span key={p} className="chip">{p}</span>) : <span className="sub">Không có trên kệ</span>}
                        {r.places.length > 4 && <span className="sub">+{r.places.length - 4} kệ khác</span>}</td>
                      <td><Link to="#" onClick={(e) => { e.preventDefault(); drill(r); }} aria-label={`Xem box ${r.productCode}`}>Box ›</Link></td>
                    </tr>
                  ))}</tbody>
                </>}
                {groupBy === "location" && <>
                  <thead><tr><th>Vị trí</th><th>Tầng</th><th className="num">Box</th><th className="num">PCS thực tế</th><th className="num">Chỗ dùng / sức chứa</th><th>Sản phẩm</th></tr></thead>
                  <tbody>{s.rows.map((r) => (
                    <tr key={r.key} className="clickable" onClick={() => drill(r)}>
                      <td className="strong">{r.locationCode ?? "Không rõ vị trí"}<span className="sub">Kệ {r.shelfCode}</span></td>
                      <td>{r.tierName}</td>
                      <td className="num strong">{num(r.boxes)}{r.looseBoxes > 0 && <span className="sub">{r.looseBoxes} box lẻ</span>}</td>
                      <td className="num strong">{num(r.pcs)}</td>
                      <td className="num">{num(r.occupiedSlots)} / {num(r.capacitySlots)}</td>
                      <td>{r.products.map((p) => <span key={p} className="chip">{p}</span>)}</td>
                    </tr>
                  ))}</tbody>
                </>}
                {groupBy === "batch" && <>
                  <thead><tr><th>Sản phẩm</th><th>Ngày nhập lô</th><th>Mã lô ngoài</th><th className="num">Box</th><th className="num">PCS thực tế</th><th>Vị trí</th></tr></thead>
                  <tbody>{s.rows.map((r) => (
                    <tr key={r.key} className="clickable" onClick={() => drill(r)}>
                      <td><ProductCell code={r.productCode} name={r.productName} /></td>
                      <td>{day(r.receivedDate)}</td>
                      <td>{r.externalBatchCode ?? <span className="sub">—</span>}</td>
                      <td className="num strong">{num(r.boxes)}{r.looseBoxes > 0 && <span className="sub">{r.looseBoxes} box lẻ</span>}</td>
                      <td className="num strong">{num(r.pcs)}</td>
                      <td>{r.places.slice(0, 5).map((p) => <span key={p} className="chip">{p}</span>)}{r.places.length > 5 && <span className="sub">+{r.places.length - 5}</span>}</td>
                    </tr>
                  ))}</tbody>
                </>}
              </table>
            </div>
          )}
        </DataView>
      </section>
      <Callout tone="info">
        PCS thực tế có thể khác Box × quy cách do có box lẻ; dữ liệu nháp trên điện thoại chưa được tính. Tồn chỉ thay đổi qua phiếu đã ghi nhận — web không có ô sửa tồn.
        {stock.data && <> Dữ liệu máy chủ lúc {dateTime(stock.data.asOf, w.businessTimeZone)}.</>}
      </Callout>
    </>
  );
}
