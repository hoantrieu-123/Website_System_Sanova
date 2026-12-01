import { Link, useParams } from "react-router-dom";
import { ArrowLeft } from "lucide-react";
import { get } from "../api/client";
import type { IntakePage, Receipt, ReceiptEvent } from "../api/types";
import { useWarehouse } from "../auth";
import { Badge, Callout, Card, DataView, PageHeader, ProductThumb } from "../components/ui";
import { dateTime, day, num, receiptNumber, receiptTypeLabel } from "../lib/format";
import { useApi } from "../lib/useApi";
import { ReceiptStatusBadge } from "./ReceiptsPage";

const EVENT_LABEL: Record<string, string> = {
  SAVED_ON_DEVICE: "Lưu trên điện thoại", SYNCED: "Máy chủ ghi nhận", REJECTED: "Máy chủ từ chối", CANCELLED: "Người lập hủy",
};

export function ReceiptDetailPage() {
  const { id } = useParams();
  const w = useWarehouse();
  const receipt = useApi(() => get<Receipt>(`/receipts/${id}`), [id]);
  const events = useApi(() => get<ReceiptEvent[]>(`/receipts/${id}/events`), [id]);
  const op = receipt.data?.operationId;
  const intake = useApi(op ? () => get<IntakePage>(`/warehouses/${receipt.data!.warehouseId}/insights/intake`, { operationId: op }) : null, [op]);
  const replaced = intake.data?.items[0]?.replaced ?? false;
  const tz = w.businessTimeZone;

  return (
    <>
      <div><Link to="/receipts" style={{ display: "inline-flex", gap: 6, alignItems: "center" }}><ArrowLeft size={16} /> Phiếu kho</Link></div>
      <DataView state={receipt}>
        {(r) => {
          const lineByClient = new Map((r.lines ?? []).map((l) => [l.clientLineId, l]));
          return (
            <>
              <PageHeader title={`${receiptTypeLabel[r.type]} ${receiptNumber(r)}`}
                subtitle={<>Ngày nghiệp vụ {day(r.businessDate)} · {r.creatorName} ({r.creatorCode}) <ReceiptStatusBadge r={r} />
                  {r.status === "REJECTED" && replaced && <> <Badge tone="info">Đã có phiếu thay thế</Badge></>}</>} />
              {r.status === "REJECTED" && (
                <Callout tone="warn">
                  Máy chủ đã nhận phiếu nhưng trả về lỗi nghiệp vụ nên <b>tồn không thay đổi</b>. Người lập sửa và gửi phiếu thay thế trên điện thoại.
                  Web không ép ghi nhận bỏ qua kiểm tra và không sửa đè phiếu. Nếu nghi phiếu bị gửi lặp, đối chiếu theo mã operation bên dưới ở màn Tiếp nhận thiết bị.
                </Callout>
              )}
              <div className="grid-2">
                <Card title="Thông tin phiếu">
                  <dl className="kv">
                    <dt>Loại / nghiệp vụ</dt><dd>{receiptTypeLabel[r.type]} · {r.reason || "—"}</dd>
                    {r.departmentName && <><dt>Bộ phận nhận</dt><dd>{r.departmentName}</dd></>}
                    <dt>Người lập</dt><dd>{r.creatorName} · {r.creatorCode}</dd>
                    <dt>Tạo trên điện thoại</dt><dd>{dateTime(r.clientCreatedAt, tz)} <span className="sub">Giờ do thiết bị báo</span></dd>
                    <dt>Máy chủ nhận</dt><dd>{dateTime(r.serverReceivedAt, tz)}</dd>
                    <dt>Ghi nhận tồn</dt><dd>{r.committedAt ? dateTime(r.committedAt, tz) : "Chưa ghi nhận (không cộng/trừ tồn)"}</dd>
                    <dt>Tổng</dt><dd><b>{num(r.lineCount)} dòng · {num(r.totalPcs)} PCS</b></dd>
                    <dt>Mã operation</dt><dd className="mono">{r.operationId}</dd>
                    {r.replacesOperationId && <><dt>Thay thế operation</dt><dd className="mono">{r.replacesOperationId}</dd></>}
                    {r.note && <><dt>Ghi chú</dt><dd>{r.note}</dd></>}
                  </dl>
                </Card>
                <Card title="Dòng thời gian" subtitle="Sự kiện máy chủ đã biết">
                  <DataView state={events} empty={(e) => e.length === 0}>
                    {(ev) => (
                      <ul className="timeline">
                        {ev.map((e) => (
                          <li key={e.id}>
                            <span className={`dot ${e.eventType === "REJECTED" ? "err" : e.eventType === "CANCELLED" ? "warn" : ""}`} aria-hidden />
                            <div><b>{EVENT_LABEL[e.eventType] ?? e.eventType}</b><span>{dateTime(e.serverAt, tz)} · {e.summary}</span></div>
                          </li>
                        ))}
                      </ul>
                    )}
                  </DataView>
                </Card>
              </div>
              {r.errors.length > 0 && (
                <Card flush title="Lỗi nghiệp vụ" subtitle="Ví dụ: số lượng hoặc phiên bản box đã thay đổi trước khi phiếu tới máy chủ.">
                  <div className="table-wrap">
                    <table className="data">
                      <thead><tr><th>Mã lỗi</th><th>Nội dung</th><th>Dòng / box liên quan</th></tr></thead>
                      <tbody>
                        {r.errors.map((e, i) => {
                          const l = e.lineId ? lineByClient.get(e.lineId) : undefined;
                          return (
                            <tr key={i}>
                              <td className="mono">{e.code}</td>
                              <td>{e.message}</td>
                              <td>{l ? (l.boxId ? <Link to={`/boxes/${l.boxId}`}>Dòng {l.lineNo} · box {l.boxCode}</Link> : <>Dòng {l.lineNo} · {l.boxCode}</>) : "Toàn phiếu"}</td>
                            </tr>
                          );
                        })}
                      </tbody>
                    </table>
                  </div>
                </Card>
              )}
              <Card flush title="Các dòng box" subtitle="PCS thực tế từng box; vị trí tại thời điểm phiếu.">
                <div className="table-wrap">
                  <table className="data">
                    <thead><tr><th>#</th><th>Box</th><th>Sản phẩm</th><th>Từ</th><th>Đến</th><th className="num">Quy cách</th><th className="num">PCS</th><th>Ghi chú</th></tr></thead>
                    <tbody>
                      {(r.lines ?? []).map((l) => (
                        <tr key={l.id}>
                          <td>{l.lineNo}</td>
                          <td>{l.boxId ? <Link to={`/boxes/${l.boxId}`} className="mono strong">{l.boxCode}</Link> : <span className="mono">{l.boxCode}</span>}
                            {l.containerKind && <span className="sub">Nhận vào: {l.containerKind === "ORIGINAL" ? "thùng gốc" : l.containerKind === "EXISTING" ? "thùng có sẵn" : "thùng mới"}</span>}</td>
                          <td><div className="prod"><ProductThumb code={l.productCode} size={28} />{l.productCode}</div></td>
                          <td>{l.sourceLocationCode ?? "—"}</td>
                          <td>{l.destinationLocationCode ?? (r.type === "ISSUE" ? r.departmentName ?? "Bộ phận" : "—")}</td>
                          <td className="num">{l.packSize}</td>
                          <td className="num strong">{num(l.actualPcs)}{l.returnMode && <span className="sub">{l.returnMode === "LOOSE" ? "Hoàn lẻ" : "Hoàn nguyên box"}</span>}</td>
                          <td>{l.note ?? ""}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              </Card>
            </>
          );
        }}
      </DataView>
    </>
  );
}
