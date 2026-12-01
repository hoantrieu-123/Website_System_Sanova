import { useState } from "react";
import { Link } from "react-router-dom";
import { Download } from "lucide-react";
import { get } from "../api/client";
import type { MovementReport, ProductDto, ShelfStockReport } from "../api/types";
import { useWarehouse } from "../auth";
import { Badge, Callout, DataView, Field, PageHeader, ProductCell } from "../components/ui";
import { downloadCsv } from "../lib/csv";
import { addDays, dateTime, day, num, todayIn } from "../lib/format";
import { useApi } from "../lib/useApi";

type Tab = "stock" | "daily";
const COMPLETENESS: Record<string, [string, "ok" | "warn" | "error"]> = {
  COMPLETE: ["Đủ dữ liệu", "ok"], PARTIAL: ["Thiếu một phần", "warn"], OPENING_UNKNOWN: ["Chưa đủ dữ liệu tồn đầu kỳ", "warn"], INSUFFICIENT: ["Chưa đủ dữ liệu", "error"], INSUFFICIENT_DATA: ["Chưa đủ dữ liệu", "error"],
};

export function ReportsPage() {
  const w = useWarehouse();
  const today = todayIn(w.businessTimeZone);
  const [tab, setTab] = useState<Tab>("stock");
  const [from, setFrom] = useState(addDays(today, -6));
  const [to, setTo] = useState(today);
  const [productId, setProductId] = useState("");
  const products = useApi(() => get<ProductDto[]>("/products"), []);
  const valid = from <= to;
  const stock = useApi(valid && tab === "stock" ? () => get<ShelfStockReport>(`/warehouses/${w.id}/reports/shelf-stock`, { from, to, productId }) : null, [w.id, tab, from, to, productId]);
  const daily = useApi(valid && tab === "daily" ? () => get<MovementReport>(`/warehouses/${w.id}/insights/movements`, { from, to, productId }) : null, [w.id, tab, from, to, productId]);
  const productCode = products.data?.find((p) => p.id === productId)?.canonicalCode ?? "Tất cả";
  const meta = [`Kho ${w.code} · ${day(from)} – ${day(to)} · sản phẩm ${productCode}`, "Ô trống = chưa đủ dữ liệu (không phải 0)."];

  return (
    <>
      <PageHeader title="Báo cáo kho" subtitle="Tồn trên kệ theo kỳ và nhập–xuất–hoàn theo ngày, chỉ từ phiếu đã ghi nhận. Thiếu dữ liệu nền được nêu rõ, không thay bằng 0."
        actions={<>
          <Link className="btn" to="/stock">Tồn hiện tại</Link>
          <Link className="btn" to="/receipts">Phiếu</Link>
          <Link className="btn" to="/reconciliation">Đối soát</Link>
        </>} />
      <section className="card">
        <div className="toolbar">
          <Field label="Từ ngày" htmlFor="pf"><input id="pf" type="date" value={from} max={to} onChange={(e) => setFrom(e.target.value)} /></Field>
          <Field label="Đến ngày" htmlFor="pt"><input id="pt" type="date" value={to} min={from} max={today} onChange={(e) => setTo(e.target.value)} /></Field>
          <Field label="Sản phẩm" htmlFor="pp">
            <select id="pp" value={productId} onChange={(e) => setProductId(e.target.value)}>
              <option value="">Tất cả</option>
              {(products.data ?? []).map((p) => <option key={p.id} value={p.id}>{p.canonicalCode}</option>)}
            </select>
          </Field>
          {!valid && <span className="err" style={{ color: "var(--err)" }}>Ngày bắt đầu phải trước ngày kết thúc.</span>}
        </div>
        <div className="tabs" role="tablist">
          <button role="tab" aria-selected={tab === "stock"} className={tab === "stock" ? "on" : ""} onClick={() => setTab("stock")}>Tồn trên kệ theo kỳ</button>
          <button role="tab" aria-selected={tab === "daily"} className={tab === "daily" ? "on" : ""} onClick={() => setTab("daily")}>Nhập – xuất – hoàn theo ngày</button>
        </div>
        {tab === "stock" && (
          <DataView state={stock}>
            {(r) => (
              <div style={{ display: "grid", gap: 12, padding: 16 }}>
                <div style={{ display: "flex", gap: 10, flexWrap: "wrap", alignItems: "center", justifyContent: "space-between" }}>
                  <span>
                    <Badge tone={COMPLETENESS[r.completeness]?.[1] ?? "warn"}>{COMPLETENESS[r.completeness]?.[0] ?? r.completeness}</Badge>
                    <span className="sub" style={{ display: "inline", marginLeft: 8 }}>Mốc sổ {day(r.ledgerStartDate)} · {num(r.sourceReceiptCount)} phiếu nguồn · dữ liệu lúc {dateTime(r.asOf, w.businessTimeZone)}</span>
                  </span>
                  <button className="btn" onClick={() => downloadCsv(`ton-tren-ke-${w.code}-${from}-${to}.csv`,
                    ["Sản phẩm", "Tồn đầu kỳ", "Nhập", "Hoàn", "Xuất cho bộ phận", "Điều chuyển (nội bộ)", "Tồn cuối kỳ (PCS)", "Box cuối kỳ"],
                    [...r.products.map((p) => [p.productCode, p.openingPcs, p.inboundPcs, p.returnPcs, p.issuedPcs, p.transferredPcs, p.closingPcs, p.closingBoxes]),
                      ["TỔNG", r.totals.openingPcs, r.totals.inboundPcs, r.totals.returnPcs, r.totals.issuedPcs, r.totals.transferredPcs, r.totals.closingPcs, r.totals.closingBoxes]],
                    [...meta, r.missingReason ?? ""])}><Download size={16} /> Xuất file</button>
                </div>
                {r.missingReason && <Callout tone="warn">{r.missingReason}</Callout>}
                <div className="table-wrap" style={{ border: "1px solid var(--line)", borderRadius: 10 }}>
                  <table className="data">
                    <thead><tr><th>Sản phẩm</th><th className="num">Tồn đầu kỳ</th><th className="num">Nhập</th><th className="num">Hoàn</th><th className="num">Xuất</th><th className="num">Điều chuyển</th><th className="num">Tồn cuối (PCS)</th><th className="num">Box cuối</th></tr></thead>
                    <tbody>
                      {r.products.map((p) => (
                        <tr key={p.productCode}>
                          <td><ProductCell code={p.productCode} /></td>
                          <td className="num">{num(p.openingPcs)}</td>
                          <td className="num">{num(p.inboundPcs)}</td>
                          <td className="num">{num(p.returnPcs)}</td>
                          <td className="num">{num(p.issuedPcs)}</td>
                          <td className="num">{num(p.transferredPcs)}</td>
                          <td className="num strong">{num(p.closingPcs)}</td>
                          <td className="num">{num(p.closingBoxes)}</td>
                        </tr>
                      ))}
                      <tr style={{ background: "var(--surface-2)" }}>
                        <td className="strong">Tổng</td>
                        <td className="num strong">{num(r.totals.openingPcs)}</td><td className="num strong">{num(r.totals.inboundPcs)}</td>
                        <td className="num strong">{num(r.totals.returnPcs)}</td><td className="num strong">{num(r.totals.issuedPcs)}</td>
                        <td className="num strong">{num(r.totals.transferredPcs)}</td><td className="num strong">{num(r.totals.closingPcs)}</td>
                        <td className="num strong">{num(r.totals.closingBoxes)}</td>
                      </tr>
                    </tbody>
                  </table>
                </div>
                <span className="sub">Tồn cuối = tồn đầu + nhập + hoàn − xuất cho bộ phận. Điều chuyển trong cùng kho không đổi tổng.</span>
              </div>
            )}
          </DataView>
        )}
        {tab === "daily" && (
          <DataView state={daily}>
            {(r) => (
              <div style={{ display: "grid", gap: 12, padding: 16 }}>
                <div style={{ display: "flex", gap: 10, flexWrap: "wrap", alignItems: "center", justifyContent: "space-between" }}>
                  <Badge tone={COMPLETENESS[r.completeness]?.[1] ?? "warn"}>{COMPLETENESS[r.completeness]?.[0] ?? r.completeness}</Badge>
                  <button className="btn" onClick={() => downloadCsv(`nhap-xuat-hoan-${w.code}-${from}-${to}.csv`,
                    ["Ngày", "Đủ dữ liệu", "Nhập (PCS)", "Xuất (PCS)", "Hoàn (PCS)", "Điều chuyển (PCS)", "Số phiếu"],
                    [...r.days.map((d) => [day(d.date), d.complete, d.inboundPcs, d.issuedPcs, d.returnPcs, d.transferPcs, d.receipts]),
                      ["TỔNG", r.totals.complete, r.totals.inboundPcs, r.totals.issuedPcs, r.totals.returnPcs, r.totals.transferPcs, r.totals.receipts]],
                    [...meta, r.missingReason ?? ""])}><Download size={16} /> Xuất file</button>
                </div>
                {r.missingReason && <Callout tone="warn">{r.missingReason}</Callout>}
                <div className="table-wrap" style={{ border: "1px solid var(--line)", borderRadius: 10 }}>
                  <table className="data">
                    <thead><tr><th>Ngày</th><th className="num">Nhập</th><th className="num">Xuất</th><th className="num">Hoàn</th><th className="num">Điều chuyển</th><th className="num">Số phiếu</th></tr></thead>
                    <tbody>
                      {r.days.map((d) => (
                        <tr key={d.date}>
                          <td>{day(d.date)}{!d.complete && <span className="sub">Trước mốc sổ</span>}</td>
                          <td className="num">{num(d.inboundPcs)}</td><td className="num">{num(d.issuedPcs)}</td>
                          <td className="num">{num(d.returnPcs)}</td><td className="num">{num(d.transferPcs)}</td>
                          <td className="num">{num(d.receipts)}</td>
                        </tr>
                      ))}
                      <tr style={{ background: "var(--surface-2)" }}>
                        <td className="strong">Tổng kỳ</td>
                        <td className="num strong">{num(r.totals.inboundPcs)}</td><td className="num strong">{num(r.totals.issuedPcs)}</td>
                        <td className="num strong">{num(r.totals.returnPcs)}</td><td className="num strong">{num(r.totals.transferPcs)}</td>
                        <td className="num strong">{num(r.totals.receipts)}</td>
                      </tr>
                    </tbody>
                  </table>
                </div>
              </div>
            )}
          </DataView>
        )}
      </section>
    </>
  );
}
