import { useEffect, useState } from "react";
import { Link, useNavigate, useParams } from "react-router-dom";
import { ArrowLeft, Download, Plus } from "lucide-react";
import { get, post } from "../api/client";
import type { ProductDto, ReconItem, ReconRun, ShelfOverview } from "../api/types";
import { useWarehouse } from "../auth";
import { Badge, Callout, Card, DataView, Empty, Field, Modal, PageHeader, StatCard, saveErrorText, useToast, type Tone } from "../components/ui";
import { downloadCsv } from "../lib/csv";
import { addDays, dateTime, day, num, todayIn } from "../lib/format";
import { useApi } from "../lib/useApi";

const RESULT: Record<ReconItem["result"], [Tone, string]> = {
  MATCHED: ["ok", "Khớp"], MISMATCH: ["error", "Chênh lệch"], INSUFFICIENT_DATA: ["warn", "Chưa đủ dữ liệu"],
};
const KIND: Record<string, string> = {
  BOX_BALANCE: "Số dư box", RECEIPT_MOVEMENTS: "Chuyển động theo phiếu", LOCATION_OCCUPANCY: "Chỗ chứa vị trí", SCOPE: "Phạm vi đối soát",
};

export function ReconciliationPage() {
  const { id } = useParams();
  return id ? <RunDetail id={id} /> : <RunList />;
}

function RunList() {
  const w = useWarehouse();
  const nav = useNavigate();
  const runs = useApi(() => get<ReconRun[]>(`/warehouses/${w.id}/reconciliations`), [w.id]);
  const [creating, setCreating] = useState(false);
  return (
    <>
      <PageHeader title="Đối soát" subtitle="Đối chiếu số dư box, chuyển động theo phiếu và chỗ chứa với sổ kho. Ghi chú đối soát không làm thay đổi tồn."
        actions={<button className="btn primary" onClick={() => setCreating(true)}><Plus size={17} /> Tạo đối soát</button>} />
      <Card flush title="Các lần đối soát" subtitle={`Kho ${w.code}`}>
        <DataView state={runs} empty={(r) => r.length === 0} emptyTitle="Chưa có lần đối soát nào" emptyHint="Chọn nút Tạo đối soát để đối chiếu một kỳ.">
          {(list) => (
            <div className="table-wrap">
              <table className="data">
                <thead><tr><th>Kỳ</th><th>Người tạo</th><th className="num">Khớp</th><th className="num">Chênh lệch</th><th className="num">Chưa đủ dữ liệu</th><th>Trạng thái</th></tr></thead>
                <tbody>
                  {list.map((r) => (
                    <tr key={r.id} className="clickable" onClick={() => nav(`/reconciliation/${r.id}`)}>
                      <td><Link to={`/reconciliation/${r.id}`} className="strong">{day(r.from)} – {day(r.to)}</Link><span className="sub">Mốc dữ liệu #{r.watermark}</span></td>
                      <td>{r.createdByName}<span className="sub">{dateTime(r.createdAt, w.businessTimeZone)}</span></td>
                      <td className="num">{num(r.matchedCount)}</td>
                      <td className="num strong" style={{ color: r.mismatchCount ? "var(--err)" : undefined }}>{num(r.mismatchCount)}</td>
                      <td className="num">{num(r.insufficientCount)}</td>
                      <td>{r.status === "SAVED" ? <Badge tone="ok">Đã lưu ghi chú</Badge> : <Badge tone="muted">Nháp</Badge>}{!r.scopeComplete && <span className="sub">Thiếu tồn đầu kỳ</span>}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </DataView>
      </Card>
      <Callout tone="info">Thiếu tồn đầu kỳ thì kết quả là "Chưa đủ dữ liệu", không thay bằng 0. Chênh lệch được xử lý bằng phiếu thật trên app Android, không sửa tồn ở đây.</Callout>
      {creating && <CreateRun onClose={() => setCreating(false)} onCreated={(id) => nav(`/reconciliation/${id}`)} />}
    </>
  );
}

function CreateRun({ onClose, onCreated }: { onClose: () => void; onCreated: (id: string) => void }) {
  const w = useWarehouse();
  const today = todayIn(w.businessTimeZone);
  const [from, setFrom] = useState(addDays(today, -6));
  const [to, setTo] = useState(today);
  const [productId, setProductId] = useState("");
  const [locationId, setLocationId] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const products = useApi(() => get<ProductDto[]>("/products"), []);
  const shelves = useApi(() => get<ShelfOverview[]>(`/warehouses/${w.id}/insights/shelves`), [w.id]);
  async function create() {
    if (to < from) { setError("Ngày kết thúc phải sau ngày bắt đầu."); return; }
    setBusy(true);
    setError(null);
    try {
      const r = await post<ReconRun>(`/warehouses/${w.id}/reconciliations`, { from, to, productId: productId || null, locationId: locationId || null, batchId: null });
      onCreated(r.id);
    } catch (e) {
      setError(saveErrorText(e));
      setBusy(false);
    }
  }
  return (
    <Modal title="Tạo đối soát" onClose={onClose} footer={<>
      <button className="btn" onClick={onClose} disabled={busy}>Hủy</button>
      <button className="btn primary" onClick={create} disabled={busy}>{busy ? "Đang tính…" : "Tạo"}</button>
    </>}>
      {error && <Callout tone="error">{error}</Callout>}
      <div className="form-grid">
        <Field label="Từ ngày" htmlFor="cf"><input id="cf" type="date" value={from} onChange={(e) => setFrom(e.target.value)} /></Field>
        <Field label="Đến ngày" htmlFor="ct"><input id="ct" type="date" value={to} onChange={(e) => setTo(e.target.value)} /></Field>
        <Field label="Sản phẩm" htmlFor="cp">
          <select id="cp" value={productId} onChange={(e) => setProductId(e.target.value)}>
            <option value="">Tất cả</option>
            {(products.data ?? []).map((p) => <option key={p.id} value={p.id}>{p.canonicalCode}</option>)}
          </select>
        </Field>
        <Field label="Vị trí" htmlFor="cl">
          <select id="cl" value={locationId} onChange={(e) => setLocationId(e.target.value)}>
            <option value="">Toàn kho</option>
            {(shelves.data ?? []).flatMap((s) => s.tiers).map((t) => <option key={t.id} value={t.id}>{t.code}</option>)}
          </select>
        </Field>
      </div>
      <p className="sub" style={{ margin: 0 }}>Máy chủ chốt mốc dữ liệu lúc tạo; phiếu đến sau mốc không làm đổi kết quả của lần đối soát này.</p>
    </Modal>
  );
}

function RunDetail({ id }: { id: string }) {
  const w = useWarehouse();
  const toast = useToast();
  const run = useApi(() => get<ReconRun>(`/reconciliations/${id}`), [id]);
  const [notes, setNotes] = useState<Record<string, { cause: string; note: string; resolution: string }>>({});
  const [filter, setFilter] = useState<"" | ReconItem["result"]>("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  useEffect(() => {
    if (run.data) setNotes(Object.fromEntries(run.data.items.map((i) => [i.id, { cause: i.cause ?? "", note: i.note ?? "", resolution: i.resolution ?? "" }])));
  }, [run.data]);

  async function save(r: ReconRun) {
    setBusy(true);
    setError(null);
    try {
      await post(`/reconciliations/${r.id}/save`, {
        version: r.version,
        items: r.items.filter((i) => i.result !== "MATCHED").map((i) => ({ itemId: i.id, cause: notes[i.id]?.cause || null, note: notes[i.id]?.note || null, resolution: notes[i.id]?.resolution || null })),
      });
      toast("Đã lưu ghi chú đối soát. Tồn không thay đổi.");
      run.reload();
    } catch (e) {
      setError(saveErrorText(e));
    } finally {
      setBusy(false);
    }
  }

  return (
    <>
      <div><Link to="/reconciliation" style={{ display: "inline-flex", gap: 6, alignItems: "center" }}><ArrowLeft size={16} /> Đối soát</Link></div>
      <DataView state={run}>
        {(r) => {
          const rows = r.items.filter((i) => !filter || i.result === filter);
          return (
            <>
              <PageHeader title={`Đối soát ${day(r.from)} – ${day(r.to)}`}
                subtitle={<>Tạo bởi {r.createdByName} lúc {dateTime(r.createdAt, w.businessTimeZone)} · mốc dữ liệu #{r.watermark}{r.savedAt && <> · lưu ghi chú {dateTime(r.savedAt, w.businessTimeZone)} ({r.savedByName})</>}</>}
                actions={<>
                  <button className="btn" onClick={() => downloadCsv(`doi-soat-${r.from}-${r.to}.csv`,
                    ["Loại", "Box", "Vị trí", "Phiếu", "Số sổ", "Số tính", "Chênh lệch", "Kết quả", "Chi tiết", "Nguyên nhân", "Ghi chú", "Hướng xử lý"],
                    r.items.map((i) => [KIND[i.kind] ?? i.kind, i.boxCode, i.locationCode, i.receiptNumber, i.referencePcs, i.computedPcs, i.deltaPcs, RESULT[i.result][1], i.detail, i.cause, i.note, i.resolution]),
                    [`Đối soát kho ${w.code} · ${day(r.from)}–${day(r.to)} · mốc #${r.watermark}`])}><Download size={17} /> Xuất file</button>
                  <button className="btn primary" disabled={busy} onClick={() => save(r)}>{busy ? "Đang lưu…" : "Lưu ghi chú"}</button>
                </>} />
              {error && <Callout tone="error">{error}</Callout>}
              {!r.scopeComplete && <Callout tone="warn">Phạm vi chưa đủ dữ liệu (thiếu tồn đầu kỳ hoặc trước mốc sổ). Các số không có căn cứ được để trống, không phải 0.</Callout>}
              <div className="stats">
                <StatCard label="Khớp" value={num(r.matchedCount)} hint="Số sổ bằng số tính" />
                <StatCard label="Chênh lệch" value={num(r.mismatchCount)} hint="Cần tìm nguyên nhân" />
                <StatCard label="Chưa đủ dữ liệu" value={num(r.insufficientCount)} hint="Không kết luận được" />
                <StatCard label="Trạng thái" value={r.status === "SAVED" ? "Đã lưu" : "Nháp"} hint={`Phiên bản ${r.version}`} />
              </div>
              <Card flush title="Kết quả" actions={
                <select className="input" style={{ width: 190 }} value={filter} onChange={(e) => setFilter(e.target.value as typeof filter)} aria-label="Lọc kết quả">
                  <option value="">Tất cả kết quả</option><option value="MISMATCH">Chênh lệch</option><option value="INSUFFICIENT_DATA">Chưa đủ dữ liệu</option><option value="MATCHED">Khớp</option>
                </select>}>
                {rows.length === 0 ? <Empty title="Không có dòng phù hợp" /> : (
                  <div className="table-wrap">
                    <table className="data">
                      <thead><tr><th>Đối tượng</th><th className="num">Số sổ</th><th className="num">Số tính</th><th className="num">Chênh lệch</th><th>Kết quả</th><th style={{ minWidth: 260 }}>Ghi chú đối soát</th></tr></thead>
                      <tbody>
                        {rows.map((i) => (
                          <tr key={i.id}>
                            <td><b>{KIND[i.kind] ?? i.kind}</b>
                              <span className="sub">
                                {i.boxId ? <Link to={`/boxes/${i.boxId}`}>{i.boxCode}</Link> : i.boxCode}
                                {i.locationCode && ` · ${i.locationCode}`}
                                {i.receiptId ? <> · <Link to={`/receipts/${i.receiptId}`}>{i.receiptNumber}</Link></> : ""}
                              </span>
                              <span className="sub">{i.detail}</span></td>
                            <td className="num">{num(i.referencePcs, "—")}</td>
                            <td className="num">{num(i.computedPcs, "—")}</td>
                            <td className="num strong">{i.deltaPcs === null ? "—" : num(i.deltaPcs)}</td>
                            <td><Badge tone={RESULT[i.result][0]}>{RESULT[i.result][1]}</Badge></td>
                            <td>{i.result === "MATCHED" ? <span className="sub">—</span> : (
                              <div style={{ display: "grid", gap: 6 }}>
                                <input className="input" placeholder="Nguyên nhân" aria-label="Nguyên nhân" value={notes[i.id]?.cause ?? ""}
                                  onChange={(e) => setNotes({ ...notes, [i.id]: { ...notes[i.id], cause: e.target.value } })} />
                                <input className="input" placeholder="Ghi chú" aria-label="Ghi chú" value={notes[i.id]?.note ?? ""}
                                  onChange={(e) => setNotes({ ...notes, [i.id]: { ...notes[i.id], note: e.target.value } })} />
                                <input className="input" placeholder="Hướng xử lý (bằng phiếu trên app)" aria-label="Hướng xử lý" value={notes[i.id]?.resolution ?? ""}
                                  onChange={(e) => setNotes({ ...notes, [i.id]: { ...notes[i.id], resolution: e.target.value } })} />
                              </div>
                            )}</td>
                          </tr>
                        ))}
                      </tbody>
                    </table>
                  </div>
                )}
              </Card>
            </>
          );
        }}
      </DataView>
    </>
  );
}
