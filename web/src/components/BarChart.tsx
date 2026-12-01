import { num, shortDay } from "../lib/format";
import type { DailyMovement } from "../api/types";

/** Cột đôi Nhập/Xuất theo ngày (PCS đã ghi nhận). Ngày chưa đủ dữ liệu vẽ vạch xám + nhãn, không vẽ cột 0. */
export function InOutChart({ days }: { days: DailyMovement[] }) {
  const W = 760, H = 250, padL = 48, padB = 28, padT = 12;
  const max = Math.max(20, ...days.flatMap((d) => [d.inboundPcs ?? 0, d.issuedPcs ?? 0]));
  const step = niceStep(max);
  const top = Math.ceil(max / step) * step;
  const plotH = H - padB - padT;
  const slot = (W - padL) / Math.max(1, days.length);
  const bw = Math.min(28, slot / 3.2);
  const y = (v: number) => padT + plotH - (v / top) * plotH;
  const ticks = Array.from({ length: Math.round(top / step) + 1 }, (_, i) => i * step);

  return (
    <svg className="chart" viewBox={`0 0 ${W} ${H}`} role="img" aria-label="Biểu đồ PCS nhập và xuất theo ngày">
      {ticks.map((t) => (
        <g key={t}>
          <line x1={padL} x2={W} y1={y(t)} y2={y(t)} stroke="var(--line)" strokeWidth={1} />
          <text x={padL - 8} y={y(t) + 4} textAnchor="end">{num(t)}</text>
        </g>
      ))}
      {days.map((d, i) => {
        const cx = padL + slot * i + slot / 2;
        if (!d.complete) {
          return (
            <g key={d.date}>
              <line x1={cx - bw} x2={cx + bw} y1={y(0) - 1} y2={y(0) - 1} stroke="var(--muted)" strokeDasharray="3 3" />
              <text x={cx} y={y(0) - 8} textAnchor="middle">chưa đủ dữ liệu</text>
              <text x={cx} y={H - 8} textAnchor="middle">{shortDay(d.date)}</text>
            </g>
          );
        }
        const a = d.inboundPcs ?? 0, b = d.issuedPcs ?? 0;
        return (
          <g key={d.date}>
            <rect x={cx - bw - 2} y={y(a)} width={bw} height={Math.max(0, y(0) - y(a))} rx={3} fill="var(--chart-a)">
              <title>{`${shortDay(d.date)} · Nhập ${num(a)} PCS`}</title>
            </rect>
            <rect x={cx + 2} y={y(b)} width={bw} height={Math.max(0, y(0) - y(b))} rx={3} fill="var(--chart-b)">
              <title>{`${shortDay(d.date)} · Xuất ${num(b)} PCS`}</title>
            </rect>
            <text x={cx} y={H - 8} textAnchor="middle">{shortDay(d.date)}</text>
          </g>
        );
      })}
    </svg>
  );
}

function niceStep(max: number): number {
  const raw = max / 4;
  const mag = Math.pow(10, Math.floor(Math.log10(raw)));
  const n = raw / mag;
  return (n <= 1 ? 1 : n <= 2 ? 2 : n <= 2.5 ? 2.5 : n <= 5 ? 5 : 10) * mag;
}
