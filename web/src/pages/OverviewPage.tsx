import { Link, useNavigate } from "react-router-dom";
import { AlertTriangle, ChevronRight, Download, Layers, Package, RefreshCw } from "lucide-react";
import { get } from "../api/client";
import type { Overview, Page, Receipt } from "../api/types";
import { useWarehouse } from "../auth";
import { InOutChart } from "../components/BarChart";
import { ShelfGlyph } from "../components/Layout";
import { Badge, Card, DataView, Empty, PageHeader, StatCard, UsageBar } from "../components/ui";
import { downloadCsv } from "../lib/csv";
import { dateTime, day, num, pct, receiptNumber, receiptTypeLabel } from "../lib/format";
import { useApi } from "../lib/useApi";
import { ReceiptStatusBadge } from "./ReceiptsPage";

export function OverviewPage() {
  const w = useWarehouse();
  const nav = useNavigate();
  const ov = useApi(() => get<Overview>(`/warehouses/${w.id}/insights/overview`, { days: 7 }), [w.id]);
  const recent = useApi(() => get<Page<Receipt>>(`/warehouses/${w.id}/receipts`, { limit: 5 }), [w.id]);

  function exportCsv(o: Overview) {
    downloadCsv(`tong-quan-${o.warehouseCode}-${o.businessDate}.csv`,
      ["Ngày", "Đủ dữ liệu", "Nhập (PCS)", "Xuất (PCS)", "Hoàn (PCS)", "Điều chuyển (PCS)", "Số phiếu"],
      o.daily.map((d) => [day(d.date), d.complete, d.inboundPcs, d.issuedPcs, d.returnPcs, d.transferPcs, d.receipts]),
      [`Kho ${o.warehouseCode} · dữ liệu máy chủ lúc ${dateTime(o.asOf, o.timeZone)}`, `Tồn hiện tại: ${o.totals.pcs} PCS / ${o.totals.boxes} box`]);
  }

  return (
    <DataView state={ov}>
      {(o) => {
        // Chỉ nêu kệ khi đã dùng từ 70% sức chứa trở lên (cần chú ý thật sự).
        const top = o.shelves.find((s) => s.capacitySlots > 0 && s.occupiedSlots / s.capacitySlots >= 0.7);
        const first = o.daily[0]?.date, last = o.daily[o.daily.length - 1]?.date;
        return (
          <>
            <PageHeader title="Tổng quan kho" subtitle={`Theo dõi tồn kho và những việc cần xử lý tại kho ${o.warehouseCode}.`}
              actions={<button className="btn primary" onClick={() => exportCsv(o)}><Download size={17} /> Xuất báo cáo</button>} />
            <div className="stats">
              <StatCard label="PCS thực tế" value={num(o.totals.pcs)} unit="pcs" hint="Số lượng đang ghi nhận trên máy chủ" icon={<Layers size={20} />} />
              <StatCard label="Box còn hàng" value={num(o.totals.boxes)} unit="box" hint="Gồm box nguyên và box lẻ" icon={<Package size={20} />} />
              <StatCard label="Sản phẩm" value={num(o.totals.productsInStock)} unit="sản phẩm"
                hint={`Có hàng trên kệ · ${o.totals.activeProducts} sản phẩm đang dùng`} icon={<Package size={20} />} />
              <StatCard label="Phiếu cần xử lý" value={num(o.rejectedOpen)} unit="phiếu" hint="Máy chủ đã nhận và trả về lỗi nghiệp vụ" icon={<AlertTriangle size={20} />} />
            </div>
            <div className="grid-2">
              <Card title="Nhập - xuất trong 7 ngày" subtitle={`Số PCS đã ghi nhận · ${day(first)} – ${day(last)}`}
                actions={<div className="legend"><span><i style={{ background: "var(--chart-a)" }} />Nhập</span><span><i style={{ background: "var(--chart-b)" }} />Xuất</span></div>}>
                <InOutChart days={o.daily} />
              </Card>
              <Card title="Cần chú ý" subtitle="Các sự kiện đã có trên máy chủ">
                <Link className="attn" to="/intake?result=REJECTED">
                  <AlertTriangle size={20} color="#c27c1a" aria-hidden />
                  <div><b>{o.rejectedOpen} phiếu cần xử lý</b><span>Bị từ chối, chưa có phiếu thay thế từ điện thoại.</span></div>
                  <ChevronRight size={18} color="var(--muted)" aria-hidden />
                </Link>
                <Link className="attn" to="/intake?result=PROCESSING">
                  <RefreshCw size={20} color="var(--info)" aria-hidden />
                  <div><b>{o.processing} phiếu đang xử lý</b><span>Máy chủ đã nhận, chưa có kết quả; chưa cộng/trừ tồn.</span></div>
                  <ChevronRight size={18} color="var(--muted)" aria-hidden />
                </Link>
                {!top && (
                  <Link className="attn" to="/shelves">
                    <span style={{ color: "var(--brand)" }}><ShelfGlyph /></span>
                    <div><b>Không có kệ nào từ 70% sức chứa</b><span>Toàn kho dùng {pct(o.totals.occupiedSlots, o.totals.capacitySlots)} chỗ chứa box.</span></div>
                    <ChevronRight size={18} color="var(--muted)" aria-hidden />
                  </Link>
                )}
                {top && (
                  <Link className="attn" to={`/shelves/${top.shelfId}`}>
                    <span style={{ color: "var(--brand)" }}><ShelfGlyph /></span>
                    <div><b>Kệ {top.code} sử dụng {pct(top.occupiedSlots, top.capacitySlots)} chỗ</b>
                      <span>{num(top.occupiedSlots)} / {num(top.capacitySlots)} chỗ đang chứa box.</span></div>
                    <ChevronRight size={18} color="var(--muted)" aria-hidden />
                  </Link>
                )}
              </Card>
            </div>
            <div className="grid-2">
              <Card title="Phiếu gần đây" subtitle="Chỉ phiếu máy chủ đã nhận, thuộc kho đang chọn" flush
                actions={<Link to="/receipts" className="link-btn">Xem tất cả</Link>}>
                <DataView state={recent} empty={(p) => p.items.length === 0} emptyTitle="Kho chưa có phiếu nào máy chủ đã nhận"
                  emptyHint="Phiếu tạo trên điện thoại sẽ hiện ở đây sau khi gửi lên máy chủ.">
                  {(p) => (
                    <div className="table-wrap">
                      <table className="data">
                        <thead><tr><th>Mã phiếu</th><th>Loại phiếu</th><th className="num">PCS</th><th>Người lập</th><th>Nghiệp vụ</th></tr></thead>
                        <tbody>
                          {p.items.map((r) => (
                            <tr key={r.id} className="clickable" onClick={() => nav(`/receipts/${r.id}`)}>
                              <td><Link to={`/receipts/${r.id}`} className="strong">{receiptNumber(r)}</Link></td>
                              <td>{receiptTypeLabel[r.type]}</td>
                              <td className="num strong">{num(r.totalPcs)}</td>
                              <td>{r.creatorName}</td>
                              <td><ReceiptStatusBadge r={r} /></td>
                            </tr>
                          ))}
                        </tbody>
                      </table>
                    </div>
                  )}
                </DataView>
              </Card>
              <Card title="Mức sử dụng kệ" subtitle="Tính theo chỗ chứa box, tách biệt với PCS"
                actions={<Link to="/shelves" className="link-btn">Kho và kệ</Link>}>
                {o.shelves.length === 0 ? <Empty title="Kho chưa có kệ đang dùng" /> : o.shelves.slice(0, 6).map((s) => (
                  <Link key={s.shelfId} to={`/shelves/${s.shelfId}`} className="usage-row" style={{ color: "inherit", textDecoration: "none" }}>
                    <div className="top"><b>{s.code}</b><span>{num(s.occupiedSlots)} / {num(s.capacitySlots)} chỗ</span></div>
                    <UsageBar used={s.occupiedSlots} total={s.capacitySlots} />
                  </Link>
                ))}
                <div style={{ marginTop: 10, fontSize: 12.5, color: "var(--muted)" }}>
                  Toàn kho: {num(o.totals.occupiedSlots)} / {num(o.totals.capacitySlots)} chỗ ({pct(o.totals.occupiedSlots, o.totals.capacitySlots)}).
                  Cập nhật lúc {dateTime(o.asOf, o.timeZone)} <Badge tone="muted">mốc #{o.cursor}</Badge>
                </div>
              </Card>
            </div>
          </>
        );
      }}
    </DataView>
  );
}
