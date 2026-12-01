/** Xuất CSV (UTF-8 có BOM để Excel đọc đúng tiếng Việt). Ô trống = chưa đủ dữ liệu, không ghi 0 thay. */
export type CsvValue = string | number | boolean | null | undefined;

export function escapeCsv(v: CsvValue): string {
  if (v === null || v === undefined) return "";
  let s = typeof v === "number" ? String(v) : typeof v === "boolean" ? (v ? "Có" : "Không") : v;
  // Chặn công thức khi mở bằng Excel (CSV injection).
  if (/^[=+\-@\t\r]/.test(s) && typeof v === "string") s = "'" + s;
  return /[",\r\n;]/.test(s) ? `"${s.replace(/"/g, '""')}"` : s;
}

export function toCsv(header: string[], rows: CsvValue[][], meta: string[] = []): string {
  const lines = [...meta.map((m) => escapeCsv(m)), header.map(escapeCsv).join(","), ...rows.map((r) => r.map(escapeCsv).join(","))];
  return "﻿" + lines.join("\r\n") + "\r\n";
}

export function downloadCsv(fileName: string, header: string[], rows: CsvValue[][], meta: string[] = []) {
  const blob = new Blob([toCsv(header, rows, meta)], { type: "text/csv;charset=utf-8" });
  const url = URL.createObjectURL(blob);
  const a = document.createElement("a");
  a.href = url;
  a.download = fileName;
  document.body.appendChild(a);
  a.click();
  a.remove();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}
