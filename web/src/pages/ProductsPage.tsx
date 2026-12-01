import { useState } from "react";
import { Plus } from "lucide-react";
import { ApiError, get, post, put } from "../api/client";
import type { AdminProduct } from "../api/types";
import { Badge, Callout, Card, ConfirmDialog, DataView, Field, Modal, PageHeader, ProductCell, saveErrorText, useToast } from "../components/ui";
import { dateTime, num } from "../lib/format";
import { useApi } from "../lib/useApi";

export function ProductsPage() {
  const list = useApi(() => get<AdminProduct[]>("/admin/products"), []);
  const [editing, setEditing] = useState<AdminProduct | "new" | null>(null);
  const [status, setStatus] = useState<"all" | "active" | "inactive">("all");

  return (
    <>
      <PageHeader title="Danh mục sản phẩm" subtitle="Danh mục dùng chung cho mọi kho và app Android. Số tồn xem ở màn Tồn kho, không sửa tại đây."
        actions={<button className="btn primary" onClick={() => setEditing("new")}><Plus size={17} /> Thêm sản phẩm</button>} />
      <Card flush title="Sản phẩm" subtitle="Mã sản phẩm, tiền tố box và mã ngắn cố định sau khi tạo vì đã in trên QR/box."
        actions={
          <select className="input" style={{ width: 190 }} value={status} onChange={(e) => setStatus(e.target.value as typeof status)} aria-label="Lọc trạng thái">
            <option value="all">Tất cả trạng thái</option>
            <option value="active">Đang sử dụng</option>
            <option value="inactive">Ngưng sử dụng</option>
          </select>
        }>
        <DataView state={list} empty={(l) => l.length === 0} emptyTitle="Chưa có sản phẩm nào" emptyHint="Thêm sản phẩm để app Android nhập kho được.">
          {(l) => (
            <div className="table-wrap">
              <table className="data">
                <thead><tr><th>Sản phẩm</th><th>Tiền tố box</th><th>Mã ngắn</th><th className="num">Quy cách mặc định</th><th className="num">Box trên kệ (mọi kho)</th><th>Trạng thái</th><th>Cập nhật</th><th /></tr></thead>
                <tbody>
                  {l.filter((p) => status === "all" || (status === "active") === p.active).map((p) => (
                    <tr key={p.id}>
                      <td><ProductCell code={p.canonicalCode} name={p.name} /></td>
                      <td className="mono">{p.boxPrefix}</td>
                      <td className="mono">{p.shortCode}</td>
                      <td className="num">{num(p.defaultPackSize)} PCS / box</td>
                      <td className="num">{num(p.boxesInStock)}<span className="sub">{num(p.pcsInStock)} PCS</span></td>
                      <td>{p.active ? <Badge tone="ok">Đang sử dụng</Badge> : <Badge tone="muted">Ngưng sử dụng</Badge>}</td>
                      <td>{p.updatedAt ? dateTime(p.updatedAt) : <span className="sub">Từ dữ liệu gốc</span>}<span className="sub">Phiên bản {p.version}</span></td>
                      <td><button className="btn sm" onClick={() => setEditing(p)}>Sửa</button></td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </DataView>
      </Card>
      <Callout tone="info">
        Sửa quy cách mặc định chỉ áp dụng cho box nhập sau đó; box và phiếu cũ giữ quy cách đã ghi lúc nhập. Ngưng sử dụng chặn nhập mới, box đang tồn vẫn xuất, điều chuyển và hoàn bình thường.
        Điện thoại nhận danh mục mới ở lần đồng bộ kế tiếp.
      </Callout>
      {editing && <ProductForm product={editing === "new" ? null : editing} onClose={() => setEditing(null)} onSaved={() => { setEditing(null); list.reload(); }} />}
    </>
  );
}

function ProductForm({ product, onClose, onSaved }: { product: AdminProduct | null; onClose: () => void; onSaved: () => void }) {
  const toast = useToast();
  const [f, setF] = useState({
    canonicalCode: product?.canonicalCode ?? "", name: product?.name ?? "", boxPrefix: product?.boxPrefix ?? "", shortCode: product?.shortCode ?? "",
    defaultPackSize: String(product?.defaultPackSize ?? 48), sortOrder: String(product?.sortOrder ?? ""), active: product?.active ?? true,
  });
  const [errors, setErrors] = useState<Record<string, string>>({});
  const [formError, setFormError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [confirmClose, setConfirmClose] = useState(false);
  const [confirmDeactivate, setConfirmDeactivate] = useState(false);
  const initial = JSON.stringify(f);
  const [snapshot] = useState(initial);
  const dirty = JSON.stringify(f) !== snapshot;
  const set = (k: keyof typeof f, v: string | boolean) => setF((x) => ({ ...x, [k]: v }));

  function validate(): Record<string, string> {
    const e: Record<string, string> = {};
    if (!product) {
      if (!/^[A-Z][A-Z0-9_]{1,31}$/.test(f.canonicalCode.trim().toUpperCase())) e.canonicalCode = "2–32 ký tự: chữ in hoa, số, dấu gạch dưới; bắt đầu bằng chữ.";
      if (!/^[A-Z]{1,4}$/.test(f.boxPrefix.trim().toUpperCase())) e.boxPrefix = "1–4 chữ cái (ví dụ PE). Mã box sẽ có dạng PE001.";
      if (!/^[A-Z0-9]{1,4}$/.test(f.shortCode.trim().toUpperCase())) e.shortCode = "1–4 chữ hoặc số.";
    }
    if (!f.name.trim() || f.name.trim().length > 128) e.name = "Nhập tên sản phẩm (tối đa 128 ký tự).";
    const pack = Number(f.defaultPackSize);
    if (!Number.isInteger(pack) || pack <= 0 || pack > 10000) e.defaultPackSize = "Quy cách là số nguyên dương (1–10.000).";
    if (f.sortOrder !== "" && (!Number.isInteger(Number(f.sortOrder)) || Number(f.sortOrder) < 0)) e.sortOrder = "Số nguyên không âm.";
    return e;
  }

  async function save() {
    const e = validate();
    setErrors(e);
    setFormError(null);
    if (Object.keys(e).length) return;
    if (product && product.active && !f.active && !confirmDeactivate) {
      setConfirmDeactivate(true);
      return;
    }
    setBusy(true);
    try {
      if (product) {
        await put(`/admin/products/${product.id}`, {
          name: f.name.trim(), defaultPackSize: Number(f.defaultPackSize), active: f.active,
          sortOrder: f.sortOrder === "" ? product.sortOrder : Number(f.sortOrder), version: product.version,
        });
        toast(`Đã lưu ${product.canonicalCode}.`);
      } else {
        await post("/admin/products", {
          canonicalCode: f.canonicalCode.trim().toUpperCase(), name: f.name.trim(), boxPrefix: f.boxPrefix.trim().toUpperCase(),
          shortCode: f.shortCode.trim().toUpperCase(), defaultPackSize: Number(f.defaultPackSize), sortOrder: f.sortOrder === "" ? null : Number(f.sortOrder),
        });
        toast(`Đã thêm ${f.canonicalCode.trim().toUpperCase()}.`);
      }
      onSaved();
    } catch (err) {
      setConfirmDeactivate(false);
      if (err instanceof ApiError && err.fields.length) {
        setErrors(Object.fromEntries(err.fields.map((k) => [k, err.message])));
      }
      setFormError(saveErrorText(err));
    } finally {
      setBusy(false);
    }
  }

  const close = () => (dirty ? setConfirmClose(true) : onClose());
  const packChanged = product && Number(f.defaultPackSize) !== product.defaultPackSize;

  return (
    <>
      <Modal title={product ? `Sửa sản phẩm ${product.canonicalCode}` : "Thêm sản phẩm"} onClose={close} footer={<>
        <button className="btn" onClick={close} disabled={busy}>Hủy</button>
        <button className="btn primary" onClick={save} disabled={busy}>{busy ? "Đang lưu…" : "Lưu"}</button>
      </>}>
        {formError && <Callout tone="error">{formError}</Callout>}
        <div className="form-grid">
          <Field label="Mã sản phẩm" error={errors.canonicalCode} hint={product ? "Không sửa sau khi tạo." : "Ví dụ ROSE"} htmlFor="pc">
            <input id="pc" value={f.canonicalCode} disabled={!!product} onChange={(e) => set("canonicalCode", e.target.value.toUpperCase())} />
          </Field>
          <Field label="Tên sản phẩm" error={errors.name} htmlFor="pn">
            <input id="pn" value={f.name} onChange={(e) => set("name", e.target.value)} />
          </Field>
          <Field label="Tiền tố box" error={errors.boxPrefix} hint={product ? "Đã in trên QR/box; không sửa." : "1–4 chữ cái, không trùng sản phẩm khác."} htmlFor="pb">
            <input id="pb" value={f.boxPrefix} disabled={!!product} maxLength={4} onChange={(e) => set("boxPrefix", e.target.value.toUpperCase())} />
          </Field>
          <Field label="Mã ngắn" error={errors.shortCode} hint={product ? "Không sửa sau khi tạo." : "1–4 ký tự"} htmlFor="ps">
            <input id="ps" value={f.shortCode} disabled={!!product} maxLength={4} onChange={(e) => set("shortCode", e.target.value.toUpperCase())} />
          </Field>
          <Field label="Quy cách mặc định (PCS / box)" error={errors.defaultPackSize} htmlFor="pk">
            <input id="pk" inputMode="numeric" value={f.defaultPackSize} onChange={(e) => set("defaultPackSize", e.target.value.replace(/[^\d]/g, ""))} />
          </Field>
          <Field label="Thứ tự hiển thị" error={errors.sortOrder} hint="Để trống: xếp cuối danh sách." htmlFor="po">
            <input id="po" inputMode="numeric" value={f.sortOrder} onChange={(e) => set("sortOrder", e.target.value.replace(/[^\d]/g, ""))} />
          </Field>
          {product && (
            <label className="check full">
              <input type="checkbox" checked={f.active} onChange={(e) => set("active", e.target.checked)} />
              <span>Đang sử dụng<span className="sub">Bỏ chọn để ngưng nhập mới sản phẩm này.</span></span>
            </label>
          )}
        </div>
        {packChanged && <Callout tone="warn">Quy cách mới chỉ áp dụng cho box nhập sau khi lưu. {num(product!.boxesInStock)} box đang tồn và các phiếu cũ giữ nguyên quy cách đã ghi.</Callout>}
        {!product && <Callout tone="info">Ảnh box hiển thị theo bộ ảnh SANOVA đã duyệt; sản phẩm mới dùng ký hiệu chung cho tới khi có ảnh được bổ sung vào bản web/app.</Callout>}
      </Modal>
      {confirmClose && (
        <ConfirmDialog title="Bỏ thay đổi chưa lưu?" confirmLabel="Bỏ thay đổi" danger onCancel={() => setConfirmClose(false)} onConfirm={onClose}>
          Các thay đổi trong biểu mẫu sẽ mất.
        </ConfirmDialog>
      )}
      {confirmDeactivate && product && (
        <ConfirmDialog title={`Ngưng sử dụng ${product.canonicalCode}?`} confirmLabel="Ngưng sử dụng" danger busy={busy}
          onCancel={() => setConfirmDeactivate(false)} onConfirm={save}>
          <p style={{ margin: 0 }}>Sau khi ngưng: app Android không nhập mới được sản phẩm này. {num(product.boxesInStock)} box ({num(product.pcsInStock)} PCS) đang tồn vẫn xuất, điều chuyển, hoàn bình thường; lịch sử giữ nguyên. Có thể dùng lại bất cứ lúc nào.</p>
        </ConfirmDialog>
      )}
    </>
  );
}
