import { useEffect, useRef, useState, type ReactNode } from "react";
import { Link, NavLink, Outlet, useLocation, useNavigate } from "react-router-dom";
import {
  BarChart3, Bell, Boxes, ChevronDown, ClipboardCheck, FileText, History, LayoutGrid, Layers, LogOut, Menu, Package, RefreshCw, Search,
  ShieldCheck, Users, Warehouse,
} from "lucide-react";
import { get } from "../api/client";
import type { Overview } from "../api/types";
import { useAuth } from "../auth";
import { browserTimeZone, initials, roleLabel, utcOffset } from "../lib/format";
import { useApi } from "../lib/useApi";

export function ShelfGlyph({ size = 20 }: { size?: number }) {
  return (
    <svg width={size} height={size} viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden>
      <path d="M4 3v18M20 3v18M4 8h16M4 14h16M4 20h16" />
      <path d="M7 5.5h3v2.5H7zM12 11h4v3h-4zM7 17h4v3H7z" />
    </svg>
  );
}

interface Item { to: string; label: string; icon: ReactNode; admin?: boolean; count?: number }

const TITLES: [RegExp, string][] = [
  [/^\/$/, "Tổng quan kho"], [/^\/stock/, "Tồn kho"], [/^\/receipts\/.+/, "Chi tiết phiếu"], [/^\/receipts/, "Phiếu kho"],
  [/^\/reconciliation/, "Đối soát"], [/^\/reports/, "Báo cáo"], [/^\/products/, "Sản phẩm"], [/^\/boxes\/.+/, "Chi tiết box"],
  [/^\/boxes/, "Lô hàng và box"], [/^\/shelves\/.+/, "Chi tiết kệ"], [/^\/shelves/, "Kho và kệ"], [/^\/intake/, "Tiếp nhận thiết bị"],
  [/^\/users/, "Tài khoản và quyền"], [/^\/audit/, "Nhật ký hệ thống"],
];

export function Layout() {
  const { user, warehouse, warehouses, selectWarehouse, signOut, isAdmin } = useAuth();
  const [open, setOpen] = useState(false);
  const [menu, setMenu] = useState(false);
  const [q, setQ] = useState("");
  const loc = useLocation();
  const nav = useNavigate();
  const menuRef = useRef<HTMLDivElement>(null);
  const wid = warehouse?.id;
  const overview = useApi(wid ? () => get<Overview>(`/warehouses/${wid}/insights/overview`, { days: 1 }) : null, [wid, loc.pathname === "/intake"]);
  const attention = overview.data ? overview.data.rejectedOpen : 0;

  useEffect(() => setOpen(false), [loc.pathname]);
  useEffect(() => {
    const t = setInterval(overview.reload, 120_000);
    return () => clearInterval(t);
  }, [overview.reload]);
  useEffect(() => {
    if (!menu) return;
    const close = (e: MouseEvent) => { if (!menuRef.current?.contains(e.target as Node)) setMenu(false); };
    document.addEventListener("mousedown", close);
    return () => document.removeEventListener("mousedown", close);
  }, [menu]);

  const groups: { title: string; items: Item[] }[] = [
    { title: "Vận hành", items: [
      { to: "/", label: "Tổng quan", icon: <LayoutGrid size={19} /> },
      { to: "/stock", label: "Tồn kho", icon: <Layers size={19} /> },
      { to: "/receipts", label: "Phiếu kho", icon: <FileText size={19} /> },
      { to: "/reconciliation", label: "Đối soát", icon: <ClipboardCheck size={19} /> },
      { to: "/reports", label: "Báo cáo", icon: <BarChart3 size={19} /> },
    ] },
    { title: "Dữ liệu nền", items: [
      { to: "/products", label: "Sản phẩm", icon: <Package size={19} />, admin: true },
      { to: "/boxes", label: "Lô hàng và box", icon: <Boxes size={19} /> },
      { to: "/shelves", label: "Kho và kệ", icon: <ShelfGlyph size={19} /> },
    ] },
    { title: "Quản trị", items: [
      { to: "/intake", label: "Tiếp nhận thiết bị", icon: <RefreshCw size={19} />, count: attention },
      { to: "/users", label: "Tài khoản và quyền", icon: <Users size={19} />, admin: true },
      { to: "/audit", label: "Nhật ký hệ thống", icon: <History size={19} />, admin: true },
    ] },
  ];

  const title = TITLES.find(([re]) => re.test(loc.pathname))?.[1] ?? "SANOVA";
  const tz = warehouse?.businessTimeZone ?? "Asia/Manila";
  const tzDiff = browserTimeZone() !== tz;
  const roleText = isAdmin ? roleLabel.ADMIN : roleLabel[warehouse?.role ?? "TEAM_LEADER"];

  return (
    <div className="shell">
      <aside className={`sidebar ${open ? "open" : ""}`} aria-label="Điều hướng chính">
        <Link to="/" className="brand" style={{ color: "inherit", textDecoration: "none" }}>
          <span className="brand-mark"><Package size={20} /></span>
          <span className="brand-name">SANOVA</span>
        </Link>
        <div className="brand-sub">Warehouse management</div>
        <div className="console">
          <Warehouse size={22} color="var(--brand)" aria-hidden />
          <div>
            <b>{isAdmin ? "Admin Console" : "Quản lý kho"}</b>
            <span>{isAdmin ? "Quản trị toàn hệ thống" : `Kho ${warehouse?.code ?? ""}`}</span>
          </div>
        </div>
        {groups.map((g) => {
          const items = g.items.filter((i) => !i.admin || isAdmin);
          if (items.length === 0) return null;
          return (
            <nav key={g.title} aria-label={g.title}>
              <div className="nav-group">{g.title}</div>
              {items.map((i) => (
                <NavLink key={i.to} to={i.to} end={i.to === "/"} className={({ isActive }) => `nav-link ${isActive ? "active" : ""}`}>
                  {i.icon}<span>{i.label}</span>
                  {!!i.count && <span className="count" aria-label={`${i.count} phiếu cần xử lý`}>{i.count}</span>}
                </NavLink>
              ))}
            </nav>
          );
        })}
        <div className="sidebar-foot">
          <span>{isAdmin ? "Phiên quản trị" : "Phiên quản lý kho"}</span>
          <span style={{ display: "flex", gap: 6, alignItems: "center" }}><ShieldCheck size={14} aria-hidden /> Dữ liệu theo quyền truy cập</span>
        </div>
      </aside>
      {open && <div className="modal-backdrop" style={{ zIndex: 25 }} onClick={() => setOpen(false)} aria-hidden />}

      <div className="main">
        <header className="topbar">
          <button className="icon-btn menu-toggle" onClick={() => setOpen(true)} aria-label="Mở menu"><Menu size={20} /></button>
          <div className="crumbs">{isAdmin ? "Hệ thống" : "Kho"} / {title}</div>
          <form className="search" role="search" onSubmit={(e) => {
            e.preventDefault();
            if (q.trim()) nav(`/boxes?q=${encodeURIComponent(q.trim())}`);
          }}>
            <Search size={16} aria-hidden />
            <input value={q} onChange={(e) => setQ(e.target.value)} placeholder="Tìm mã box hoặc sản phẩm…" aria-label="Tìm kiếm box" />
          </form>
          <label className="wh-select">
            <Warehouse size={17} aria-hidden color="var(--text-2)" />
            <span className="sr-only">Phạm vi kho đang xem</span>
            <select value={warehouse?.id ?? ""} onChange={(e) => selectWarehouse(e.target.value)}>
              {warehouses.map((w) => <option key={w.id} value={w.id}>Kho {w.code}</option>)}
            </select>
          </label>
          <Link to="/intake" className="icon-btn" aria-label={attention ? `${attention} phiếu cần xử lý` : "Không có phiếu cần xử lý"} title="Phiếu cần xử lý">
            <Bell size={19} />
            {attention > 0 && <span className="dot">{attention}</span>}
          </Link>
          <div style={{ position: "relative" }} ref={menuRef}>
            <button className="user-chip" onClick={() => setMenu((m) => !m)} aria-haspopup="menu" aria-expanded={menu}>
              <span className="avatar" aria-hidden>{initials(user?.displayName ?? "?")}</span>
              <span className="who"><b>{user?.displayName}</b><span>{roleText}</span></span>
              <ChevronDown size={16} aria-hidden />
            </button>
            {menu && (
              <div className="menu" role="menu">
                <div style={{ padding: "8px 10px", fontSize: 12.5, color: "var(--muted)" }}>
                  {user?.username} · {user?.employeeCode}
                </div>
                <button role="menuitem" onClick={() => { setMenu(false); void signOut(); }}><LogOut size={16} /> Đăng xuất</button>
              </div>
            )}
          </div>
        </header>
        <main className="content" id="main">
          <Outlet />
        </main>
        <footer className="footer">
          <span>SANOVA WMS · Web quản trị · dùng chung dữ liệu máy chủ với app Android</span>
          <span>
            Ngày giờ theo kho {warehouse?.code}: {tz} ({utcOffset(tz)})
            {tzDiff && <> · máy bạn đang ở {browserTimeZone()} ({utcOffset(browserTimeZone())})</>}
          </span>
        </footer>
      </div>
    </div>
  );
}
