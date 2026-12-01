import { useState } from "react";
import { Link, useNavigate } from "react-router-dom";
import { Plus } from "lucide-react";
import { ApiError, get, post } from "../api/client";
import type { ShelfOverview } from "../api/types";
import { useAuth, useWarehouse } from "../auth";
import { Badge, Callout, Card, DataView, Field, Modal, PageHeader, StatCard, UsageBar, saveErrorText, useToast } from "../components/ui";
import { num, pct } from "../lib/format";
import { useApi } from "../lib/useApi";
import { ShelfGlyph } from "../components/Layout";

export function ShelvesPage() {
  const w = useWarehouse();
  const { warehouses } = useAuth();
  const nav = useNavigate();
  const shelves = useApi(() => get<ShelfOverview[]>(`/warehouses/${w.id}/insights/shelves`), [w.id]);
  const [adding, setAdding] = useState(false);
  const [filter, setFilter] = useState<"all" | "active" | "inactive">("active");

  return (
    <>
      <PageHeader title="Kho và kệ" subtitle={`Kệ, tầng và sức chứa của kho ${w.code} (${w.name}). Mỗi kho có dữ liệu và quyền riêng.`}
        actions={<button className="btn primary" onClick={() => setAdding(true)}><Plus size={17} /> Thêm kệ</button>} />
      {warehouses.length > 1 && (
        <div className="stats" style={{ gridTemplateColumns: `repeat(${Math.min(4, warehouses.length)}, minmax(0,1fr))` }}>
          {warehouses.map((x) => (
            <div key={x.id} className="card stat" style={{ borderColor: x.id === w.id ? "var(--brand)" : undefined }}>
              <span className="label">Kho {x.code}</span>
              <span className="value" style={{ fontSize: 20 }}>{x.name}</span>
              <span className="hint">{x.id === w.id ? "Đang xem" : "Đổi kho ở thanh trên cùng"} · múi giờ {x.businessTimeZone}</span>
            </div>
          ))}
        </div>
      )}
      <DataView state={shelves}>
        {(list) => {
          const active = list.filter((s) => s.active);
          const cap = active.reduce((a, s) => a + s.capacitySlots, 0), used = active.reduce((a, s) => a + s.occupiedSlots, 0);
          const rows = list.filter((s) => filter === "all" || (filter === "active") === s.active);
          return (
            <>
              <div className="stats">
                <StatCard label="Kệ đang dùng" value={num(active.length)} unit="kệ" hint={`${list.length - active.length} kệ ngưng sử dụng`} icon={<ShelfGlyph />} />
                <StatCard label="Tầng / vị trí" value={num(active.reduce((a, s) => a + s.tiers.filter((t) => t.active).length, 0))} unit="tầng" hint="Đang dùng" />
                <StatCard label="Chỗ đã dùng" value={`${num(used)} / ${num(cap)}`} hint={`${pct(used, cap)} sức chứa box`} />
                <StatCard label="Box trên kệ" value={num(active.reduce((a, s) => a + s.boxes, 0))} unit="box"
                  hint={`${num(active.reduce((a, s) => a + s.pcs, 0))} PCS thực tế`} />
              </div>
              <Card flush title="Danh sách kệ" subtitle="Chỗ chứa tính theo box, tách biệt với PCS."
                actions={
                  <select className="input" style={{ width: 180 }} value={filter} onChange={(e) => setFilter(e.target.value as typeof filter)} aria-label="Lọc trạng thái kệ">
                    <option value="active">Đang sử dụng</option><option value="inactive">Ngưng sử dụng</option><option value="all">Tất cả</option>
                  </select>
                }>
                <div className="table-wrap">
                  <table className="data">
                    <thead><tr><th>Kệ</th><th className="num">Số tầng</th><th style={{ minWidth: 200 }}>Chỗ đã dùng / tối đa</th><th className="num">Box</th><th className="num">PCS</th><th>Sản phẩm đang lưu</th><th>Trạng thái</th></tr></thead>
                    <tbody>
                      {rows.map((s) => (
                        <tr key={s.id} className="clickable" onClick={() => nav(`/shelves/${s.id}`)}>
                          <td><Link to={`/shelves/${s.id}`} className="strong">{s.code}</Link><span className="sub">{s.name}</span></td>
                          <td className="num">{s.tiers.filter((t) => t.active).length}{s.tiers.some((t) => !t.active) && <span className="sub">+{s.tiers.filter((t) => !t.active).length} ngưng</span>}</td>
                          <td><div style={{ display: "flex", justifyContent: "space-between", fontSize: 13, marginBottom: 5 }}><span>{num(s.occupiedSlots)} / {num(s.capacitySlots)} chỗ</span><span className="sub">{pct(s.occupiedSlots, s.capacitySlots)}</span></div>
                            <UsageBar used={s.occupiedSlots} total={s.capacitySlots} /></td>
                          <td className="num strong">{num(s.boxes)}</td>
                          <td className="num">{num(s.pcs)}</td>
                          <td>{s.productCodes.length ? s.productCodes.slice(0, 4).map((p) => <span key={p} className="chip">{p}</span>) : <span className="sub">Trống</span>}
                            {s.productCodes.length > 4 && <span className="sub">+{s.productCodes.length - 4}</span>}</td>
                          <td>{s.active ? <Badge tone="ok">Đang sử dụng</Badge> : <Badge tone="muted">Ngưng sử dụng</Badge>}</td>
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
      <Callout tone="info">Kệ còn hàng không ngưng sử dụng được; kệ đã có phiếu không xóa được để giữ lịch sử. Điện thoại nhận thay đổi kệ ở lần đồng bộ kế tiếp.</Callout>
      {adding && <AddShelf wid={w.id} onClose={() => setAdding(false)} onSaved={(id) => { setAdding(false); shelves.reload(); nav(`/shelves/${id}`); }} />}
    </>
  );
}

function AddShelf({ wid, onClose, onSaved }: { wid: string; onClose: () => void; onSaved: (id: string) => void }) {
  const toast = useToast();
  const [code, setCode] = useState("");
  const [name, setName] = useState("");
  const [err, setErr] = useState<Record<string, string>>({});
  const [formError, setFormError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  async function save() {
    const e: Record<string, string> = {};
    if (!/^[A-Z0-9][A-Z0-9-]{0,31}$/.test(code.trim().toUpperCase())) e.code = "Chữ in hoa, số, dấu gạch; tối đa 32 ký tự (ví dụ T034).";
    if (!name.trim()) e.name = "Nhập tên kệ.";
    setErr(e);
    if (Object.keys(e).length) return;
    setBusy(true);
    setFormError(null);
    try {
      const s = await post<{ id: string; code: string }>(`/warehouses/${wid}/shelves`, { code: code.trim().toUpperCase(), name: name.trim() });
      toast(`Đã thêm kệ ${s.code}. Thêm tầng cho kệ ở màn chi tiết.`);
      onSaved(s.id);
    } catch (x) {
      if (x instanceof ApiError && x.fields.length) setErr(Object.fromEntries(x.fields.map((f) => [f, x.message])));
      setFormError(saveErrorText(x));
    } finally {
      setBusy(false);
    }
  }

  return (
    <Modal title="Thêm kệ" onClose={onClose} footer={<>
      <button className="btn" onClick={onClose} disabled={busy}>Hủy</button>
      <button className="btn primary" onClick={save} disabled={busy}>{busy ? "Đang lưu…" : "Thêm kệ"}</button>
    </>}>
      {formError && <Callout tone="error">{formError}</Callout>}
      <Field label="Mã kệ" error={err.code} hint="Mã cố định sau khi tạo (in trên nhãn QR vị trí)." htmlFor="sc">
        <input id="sc" value={code} onChange={(e) => setCode(e.target.value.toUpperCase())} />
      </Field>
      <Field label="Tên kệ" error={err.name} htmlFor="sn">
        <input id="sn" value={name} onChange={(e) => setName(e.target.value)} placeholder="Kệ T034" />
      </Field>
    </Modal>
  );
}
