import { useEffect, useState } from "react";
import { Link, useNavigate, useParams } from "react-router-dom";
import QRCode from "qrcode";
import { ArrowLeft, Pencil, Plus, Printer, QrCode, Trash2 } from "lucide-react";
import { ApiError, del, get, post, put } from "../api/client";
import type { LocationLabel, ProductDto, ShelfOverview, ShelfTier } from "../api/types";
import { useWarehouse } from "../auth";
import { Badge, Callout, Card, ConfirmDialog, DataView, Empty, Field, Loading, Modal, PageHeader, StatCard, UsageBar, saveErrorText, useToast } from "../components/ui";
import { dateTime, num, pct } from "../lib/format";
import { useApi } from "../lib/useApi";

export function ShelfDetailPage() {
  const { id } = useParams();
  const w = useWarehouse();
  const nav = useNavigate();
  const toast = useToast();
  const shelves = useApi(() => get<ShelfOverview[]>(`/warehouses/${w.id}/insights/shelves`), [w.id]);
  const products = useApi(() => get<ProductDto[]>("/products"), []);
  const [tier, setTier] = useState<ShelfTier | "new" | null>(null);
  const [editShelf, setEditShelf] = useState(false);
  const [labels, setLabels] = useState<ShelfTier[] | null>(null);
  const [deleting, setDeleting] = useState(false);
  const [busy, setBusy] = useState(false);
  const [actionError, setActionError] = useState<string | null>(null);

  return (
    <DataView state={shelves}>
      {(list) => {
        const s = list.find((x) => x.id === id);
        if (!s) return <Empty title="Không tìm thấy kệ trong kho đang chọn" hint={<Link to="/shelves">Quay lại danh sách kệ</Link>} />;
        const codes = new Map((products.data ?? []).map((p) => [p.id, p.canonicalCode]));
        async function remove() {
          setBusy(true);
          setActionError(null);
          try {
            await del(`/shelves/${s!.id}`, { version: s!.version });
            toast(`Đã xóa kệ ${s!.code}.`);
            nav("/shelves");
          } catch (e) {
            setActionError(saveErrorText(e));
          } finally {
            setBusy(false);
          }
        }
        return (
          <>
            <div className="no-print"><Link to="/shelves" style={{ display: "inline-flex", gap: 6, alignItems: "center" }}><ArrowLeft size={16} /> Kho và kệ</Link></div>
            <PageHeader title={`Kệ ${s.code}`} subtitle={<>{s.name} · Kho {w.code} · cập nhật {dateTime(s.updatedAt, w.businessTimeZone)} {s.active ? <Badge tone="ok">Đang sử dụng</Badge> : <Badge tone="muted">Ngưng sử dụng</Badge>}</>}
              actions={<>
                <button className="btn" onClick={() => setLabels(s.tiers.filter((t) => t.active))} disabled={!s.tiers.some((t) => t.active)}><Printer size={17} /> In nhãn QR</button>
                <button className="btn" onClick={() => setEditShelf(true)}><Pencil size={17} /> Sửa kệ</button>
                <button className="btn danger" onClick={() => setDeleting(true)}><Trash2 size={17} /> Xóa kệ</button>
                <button className="btn primary" onClick={() => setTier("new")}><Plus size={17} /> Thêm tầng</button>
              </>} />
            <div className="stats">
              <StatCard label="Tầng đang dùng" value={num(s.tiers.filter((t) => t.active).length)} unit="tầng" hint={`${s.tiers.length} tầng đã tạo`} />
              <StatCard label="Chỗ đã dùng" value={`${num(s.occupiedSlots)} / ${num(s.capacitySlots)}`} hint={`${pct(s.occupiedSlots, s.capacitySlots)} sức chứa box`} />
              <StatCard label="Box trên kệ" value={num(s.boxes)} unit="box" hint="Box nguyên và box lẻ" />
              <StatCard label="PCS thực tế" value={num(s.pcs)} unit="pcs" hint="Theo phiếu đã ghi nhận" />
            </div>
            <Card flush title="Các tầng" subtitle="Sức chứa không được giảm dưới số chỗ đang dùng. Mã vị trí cố định sau khi tạo (QR cũ không trỏ nhầm).">
              {s.tiers.length === 0 ? <Empty title="Kệ chưa có tầng" hint="Thêm tầng để app Android chọn được vị trí khi nhập kho." /> : (
                <div className="table-wrap">
                  <table className="data">
                    <thead><tr><th>Vị trí</th><th>Tầng</th><th style={{ minWidth: 180 }}>Chỗ dùng / sức chứa</th><th className="num">Box</th><th className="num">PCS</th><th>Sản phẩm cho phép</th><th>Đang lưu</th><th>Trạng thái</th><th /></tr></thead>
                    <tbody>
                      {s.tiers.map((t) => (
                        <tr key={t.id}>
                          <td className="strong mono">{t.code}</td>
                          <td>{t.tierName}<span className="sub">Mã tầng {t.tierCode}</span></td>
                          <td><div style={{ fontSize: 13, marginBottom: 5 }}>{num(t.occupiedSlots)} / {num(t.capacitySlots)} chỗ</div><UsageBar used={t.occupiedSlots} total={t.capacitySlots} /></td>
                          <td className="num">{num(t.boxes)}</td>
                          <td className="num">{num(t.pcs)}</td>
                          <td>{t.allowedProductIds.length === 0 ? <span className="sub">Mọi sản phẩm</span> : t.allowedProductIds.map((p) => <span key={p} className="chip">{codes.get(p) ?? "?"}</span>)}</td>
                          <td>{t.productCodes.map((p) => <span key={p} className="chip">{p}</span>)}{t.productCodes.length === 0 && <span className="sub">Trống</span>}</td>
                          <td>{t.active ? <Badge tone="ok">Đang dùng</Badge> : <Badge tone="muted">Ngưng</Badge>}</td>
                          <td style={{ whiteSpace: "nowrap" }}>
                            <button className="btn sm" onClick={() => setTier(t)}>Sửa</button>{" "}
                            <button className="btn sm" onClick={() => setLabels([t])} aria-label={`QR ${t.code}`}><QrCode size={14} /></button>
                          </td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              )}
            </Card>
            {tier && <TierForm shelf={s} tier={tier === "new" ? null : tier} products={products.data ?? []} onClose={() => setTier(null)} onSaved={() => { setTier(null); shelves.reload(); }} />}
            {editShelf && <ShelfForm shelf={s} onClose={() => setEditShelf(false)} onSaved={() => { setEditShelf(false); shelves.reload(); }} />}
            {labels && <Labels tiers={labels} onClose={() => setLabels(null)} />}
            {deleting && (
              <ConfirmDialog title={`Xóa kệ ${s.code}?`} confirmLabel="Xóa kệ" danger busy={busy} error={actionError}
                onCancel={() => { setDeleting(false); setActionError(null); }} onConfirm={remove}>
                <p style={{ margin: 0 }}>Chỉ xóa được kệ chưa từng có hàng hay phiếu. Kệ đã phát sinh dữ liệu: máy chủ sẽ từ chối để giữ lịch sử — khi đó hãy chọn "Sửa kệ" → ngưng sử dụng.</p>
              </ConfirmDialog>
            )}
          </>
        );
      }}
    </DataView>
  );
}

function ShelfForm({ shelf, onClose, onSaved }: { shelf: ShelfOverview; onClose: () => void; onSaved: () => void }) {
  const toast = useToast();
  const [name, setName] = useState(shelf.name);
  const [active, setActive] = useState(shelf.active);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  async function save() {
    if (!name.trim()) { setError("Nhập tên kệ."); return; }
    setBusy(true);
    setError(null);
    try {
      await put(`/shelves/${shelf.id}`, { name: name.trim(), active, version: shelf.version });
      toast(`Đã lưu kệ ${shelf.code}.`);
      onSaved();
    } catch (e) {
      setError(saveErrorText(e));
    } finally {
      setBusy(false);
    }
  }
  return (
    <Modal title={`Sửa kệ ${shelf.code}`} onClose={onClose} footer={<>
      <button className="btn" onClick={onClose} disabled={busy}>Hủy</button>
      <button className="btn primary" onClick={save} disabled={busy}>{busy ? "Đang lưu…" : "Lưu"}</button>
    </>}>
      {error && <Callout tone="error">{error}</Callout>}
      <Field label="Mã kệ" hint="Cố định sau khi tạo."><input value={shelf.code} disabled /></Field>
      <Field label="Tên kệ" htmlFor="shn"><input id="shn" value={name} onChange={(e) => setName(e.target.value)} /></Field>
      <label className="check"><input type="checkbox" checked={active} onChange={(e) => setActive(e.target.checked)} />
        <span>Đang sử dụng<span className="sub">Ngưng sử dụng chỉ được khi mọi tầng không còn hàng. Lịch sử phiếu giữ nguyên.</span></span></label>
      {shelf.active && !active && shelf.occupiedSlots > 0 && <Callout tone="warn">Kệ còn {num(shelf.occupiedSlots)} chỗ đang chứa box; máy chủ sẽ từ chối cho tới khi chuyển hết hàng.</Callout>}
    </Modal>
  );
}

function TierForm({ shelf, tier, products, onClose, onSaved }: { shelf: ShelfOverview; tier: ShelfTier | null; products: ProductDto[]; onClose: () => void; onSaved: () => void }) {
  const toast = useToast();
  const nextCode = String(Math.max(0, ...shelf.tiers.map((t) => Number(t.tierCode) || 0)) + 1);
  const [f, setF] = useState({
    tierCode: tier?.tierCode ?? nextCode, tierName: tier?.tierName ?? `Tầng ${nextCode}`, capacity: String(tier?.capacitySlots ?? 24),
    active: tier?.active ?? true, allowed: tier?.allowedProductIds ?? [] as string[],
  });
  const [errors, setErrors] = useState<Record<string, string>>({});
  const [formError, setFormError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  async function save() {
    const e: Record<string, string> = {};
    const cap = Number(f.capacity);
    if (!tier && !/^[A-Z0-9]{1,16}$/.test(f.tierCode.trim().toUpperCase())) e.tierCode = "1–16 chữ in hoa hoặc số.";
    if (!f.tierName.trim()) e.tierName = "Nhập tên tầng.";
    if (!Number.isInteger(cap) || cap < 0 || cap > 10000) e.capacitySlots = "Số nguyên 0–10.000.";
    else if (tier && cap < tier.occupiedSlots) e.capacitySlots = `Không thấp hơn ${tier.occupiedSlots} chỗ đang dùng.`;
    if (tier && tier.active && !f.active && tier.occupiedSlots > 0) e.active = "Tầng còn hàng; chuyển hết hàng trước khi ngưng.";
    setErrors(e);
    if (Object.keys(e).length) return;
    setBusy(true);
    setFormError(null);
    try {
      if (tier) await put(`/locations/${tier.id}`, { tierName: f.tierName.trim(), capacitySlots: cap, active: f.active, allowedProductIds: f.allowed, version: tier.version });
      else await post(`/shelves/${shelf.id}/locations`, { tierCode: f.tierCode.trim().toUpperCase(), tierName: f.tierName.trim(), capacitySlots: cap, allowedProductIds: f.allowed, sortOrder: null });
      toast(tier ? `Đã lưu ${tier.code}.` : `Đã thêm tầng ${f.tierName.trim()}.`);
      onSaved();
    } catch (x) {
      if (x instanceof ApiError && x.fields.length) setErrors(Object.fromEntries(x.fields.map((k) => [k, x.message])));
      setFormError(saveErrorText(x));
    } finally {
      setBusy(false);
    }
  }

  return (
    <Modal title={tier ? `Sửa ${tier.code}` : `Thêm tầng cho kệ ${shelf.code}`} onClose={onClose} wide footer={<>
      <button className="btn" onClick={onClose} disabled={busy}>Hủy</button>
      <button className="btn primary" onClick={save} disabled={busy}>{busy ? "Đang lưu…" : "Lưu"}</button>
    </>}>
      {formError && <Callout tone="error">{formError}</Callout>}
      <div className="form-grid">
        <Field label="Mã tầng" error={errors.tierCode} hint={tier ? `Vị trí ${tier.code} — cố định.` : `Mã vị trí sẽ là ${shelf.code}-L${f.tierCode || "?"}.`} htmlFor="tc">
          <input id="tc" value={f.tierCode} disabled={!!tier} onChange={(e) => setF({ ...f, tierCode: e.target.value.toUpperCase() })} />
        </Field>
        <Field label="Tên tầng" error={errors.tierName} htmlFor="tn"><input id="tn" value={f.tierName} onChange={(e) => setF({ ...f, tierName: e.target.value })} /></Field>
        <Field label="Sức chứa (chỗ box)" error={errors.capacitySlots} hint={tier ? `Đang dùng ${tier.occupiedSlots} chỗ.` : undefined} htmlFor="tcap">
          <input id="tcap" inputMode="numeric" value={f.capacity} onChange={(e) => setF({ ...f, capacity: e.target.value.replace(/[^\d]/g, "") })} />
        </Field>
        {tier && (
          <Field label="Trạng thái" error={errors.active}>
            <label className="check"><input type="checkbox" checked={f.active} onChange={(e) => setF({ ...f, active: e.target.checked })} /> Đang sử dụng</label>
          </Field>
        )}
        <div className="field full">
          <label>Sản phẩm được phép</label>
          <span className="hint">Không chọn sản phẩm nào = tầng nhận mọi sản phẩm.</span>
          <div style={{ display: "flex", flexWrap: "wrap", gap: "6px 16px", marginTop: 4 }}>
            {products.filter((p) => p.active || f.allowed.includes(p.id)).map((p) => (
              <label key={p.id} className="check">
                <input type="checkbox" checked={f.allowed.includes(p.id)}
                  onChange={(e) => setF({ ...f, allowed: e.target.checked ? [...f.allowed, p.id] : f.allowed.filter((x) => x !== p.id) })} />
                {p.canonicalCode}
              </label>
            ))}
          </div>
        </div>
      </div>
    </Modal>
  );
}

/** Nhãn QR theo đúng payload do máy chủ cấp cho vị trí (không tự tạo payload). */
function Labels({ tiers, onClose }: { tiers: ShelfTier[]; onClose: () => void }) {
  const [items, setItems] = useState<(LocationLabel & { img: string })[] | null>(null);
  const [error, setError] = useState<string | null>(null);
  useEffect(() => {
    let alive = true;
    Promise.all(tiers.map(async (t) => {
      const l = await get<LocationLabel>(`/locations/${t.id}/label`);
      return { ...l, img: await QRCode.toDataURL(l.qrPayload, { margin: 1, width: 320, errorCorrectionLevel: "M" }) };
    })).then((x) => alive && setItems(x), (e) => alive && setError(saveErrorText(e)));
    return () => { alive = false; };
  }, [tiers]);
  return (
    <Modal title="Nhãn QR vị trí" onClose={onClose} wide footer={<>
      <button className="btn" onClick={onClose}>Đóng</button>
      <button className="btn primary" onClick={() => window.print()} disabled={!items}><Printer size={16} /> In</button>
    </>}>
      {error && <Callout tone="error">{error}</Callout>}
      {!items && !error && <Loading label="Đang tạo nhãn…" />}
      {items && (
        <div className="label-sheet">
          {items.map((l) => (
            <div key={l.locationId} className="qr-label">
              <img src={l.img} alt={`QR ${l.code}`} />
              <b>{l.code}</b>
              <span>Kho {l.warehouseCode} · Kệ {l.shelfCode} · {l.tierName}</span>
              <span className="mono sub">{l.qrPayload}</span>
            </div>
          ))}
        </div>
      )}
    </Modal>
  );
}
