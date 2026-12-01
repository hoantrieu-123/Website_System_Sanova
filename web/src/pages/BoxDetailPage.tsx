import { Link, useParams } from "react-router-dom";
import { ArrowLeft } from "lucide-react";
import { get } from "../api/client";
import type { BoxDetail } from "../api/types";
import { useWarehouse } from "../auth";
import { Callout, Card, DataView, PageHeader, ProductCell, StatCard } from "../components/ui";
import { dateTime, day, movementKindLabel, num } from "../lib/format";
import { useApi } from "../lib/useApi";
import { boxStateBadge } from "./BoxesPage";

export function BoxDetailPage() {
  const { id } = useParams();
  const w = useWarehouse();
  const box = useApi(() => get<BoxDetail>(`/boxes/${id}`), [id]);
  return (
    <>
      <div><Link to="/boxes" style={{ display: "inline-flex", gap: 6, alignItems: "center" }}><ArrowLeft size={16} /> Lô hàng và box</Link></div>
      <DataView state={box}>
        {(d) => (
          <>
            <PageHeader title={`Box ${d.box.boxCode}`} subtitle={<>{d.box.productCode} · lô nhập {day(d.box.receivedDate)} {boxStateBadge(d.box)}</>} />
            <div className="stats">
              <StatCard label="PCS còn lại" value={num(d.box.onShelfPcs)} unit="pcs" hint={`Quy cách lúc nhập: ${d.box.packSize} PCS / box`} />
              <StatCard label="Vị trí hiện tại" value={d.locationCode ?? "—"} hint={d.box.state === "ISSUED" ? "Đã giao cho bộ phận" : "Theo phiếu ghi nhận gần nhất"} />
              <StatCard label="Ngày lên kệ" value={day(d.box.shelvedDate)} hint={`Cập nhật ${dateTime(d.box.updatedAt, w.businessTimeZone)}`} />
              <StatCard label="Phiên bản box" value={`#${d.box.version}`} hint="Tăng mỗi lần box thay đổi; phiếu dựa trên bản cũ sẽ bị từ chối" />
            </div>
            <div className="grid-2">
              <Card flush title="Lịch sử theo phiếu" subtitle="Vị trí và PCS tại thời điểm từng giao dịch (khác vị trí hiện tại).">
                <div className="table-wrap">
                  <table className="data">
                    <thead><tr><th>Ngày</th><th>Nghiệp vụ</th><th>Phiếu</th><th>Vị trí lúc đó</th><th className="num">PCS</th><th>Người lập</th></tr></thead>
                    <tbody>
                      {d.history.map((h) => (
                        <tr key={h.movementId}>
                          <td>{day(h.businessDate)}<span className="sub">{dateTime(h.committedAt, w.businessTimeZone)}</span></td>
                          <td>{movementKindLabel[h.kind] ?? h.kind}</td>
                          <td>{h.restricted ? <span className="sub">Phiếu của người khác</span> : h.receiptId ? <Link to={`/receipts/${h.receiptId}`}>{h.receiptNumber}</Link> : "—"}</td>
                          <td>{h.locationCode ? <span className="chip">{h.locationCode}</span> : "—"}</td>
                          <td className={`num strong`} style={{ color: h.deltaPcs < 0 ? "var(--err)" : "var(--ok)" }}>{h.deltaPcs > 0 ? "+" : ""}{num(h.deltaPcs)}</td>
                          <td>{h.creatorName ?? "—"}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              </Card>
              <Card title="Thông tin box">
                <dl className="kv">
                  <dt>Sản phẩm</dt><dd><ProductCell code={d.box.productCode} /></dd>
                  <dt>Lô</dt><dd>Nhập {day(d.box.receivedDate)}{d.box.externalBatchCode ? ` · mã ${d.box.externalBatchCode}` : ""}{d.box.expiryDate ? ` · HSD ${day(d.box.expiryDate)}` : ""}</dd>
                  <dt>Box nguồn</dt><dd>{d.sourceBoxCode ?? "—"}</dd>
                  <dt>Phiếu gần nhất</dt><dd className="mono">{d.box.lastOperationId ?? "—"}</dd>
                </dl>
                {d.issueLines.length > 0 && (
                  <>
                    <h3 style={{ fontSize: 15, margin: "18px 0 8px" }}>Dòng xuất còn được hoàn</h3>
                    {d.issueLines.map((i) => (
                      <div key={i.issueLineId} style={{ padding: "8px 0", borderTop: "1px solid var(--line-2)", fontSize: 13.5 }}>
                        <Link to={`/receipts/${i.receiptId}`}>{i.receiptNumber}</Link> · {day(i.issueDate)}
                        <span className="sub">Xuất {num(i.issuedPcs)} · đã hoàn {num(i.returnedPcs)} · còn hoàn được {num(i.remainingPcs)} PCS</span>
                      </div>
                    ))}
                  </>
                )}
              </Card>
            </div>
            <Callout tone="info">Box chỉ thay đổi qua phiếu nhập/xuất/điều chuyển/hoàn đã ghi nhận từ app Android. Web không sửa trực tiếp PCS hay vị trí.</Callout>
          </>
        )}
      </DataView>
    </>
  );
}
