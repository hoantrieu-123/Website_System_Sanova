import type { ReactNode } from "react";
import { BrowserRouter, Navigate, Route, Routes, useLocation } from "react-router-dom";
import { Lock } from "lucide-react";
import { AuthProvider, useAuth } from "./auth";
import { Layout } from "./components/Layout";
import { Empty, Loading, ToastProvider } from "./components/ui";
import { LoginPage } from "./pages/LoginPage";
import { OverviewPage } from "./pages/OverviewPage";
import { StockPage } from "./pages/StockPage";
import { ProductsPage } from "./pages/ProductsPage";
import { ShelvesPage } from "./pages/ShelvesPage";
import { ShelfDetailPage } from "./pages/ShelfDetailPage";
import { BoxesPage } from "./pages/BoxesPage";
import { BoxDetailPage } from "./pages/BoxDetailPage";
import { ReceiptsPage } from "./pages/ReceiptsPage";
import { ReceiptDetailPage } from "./pages/ReceiptDetailPage";
import { ReconciliationPage } from "./pages/ReconciliationPage";
import { IntakePage } from "./pages/IntakePage";
import { UsersPage } from "./pages/UsersPage";
import { AuditPage } from "./pages/AuditPage";
import { ReportsPage } from "./pages/ReportsPage";

function RequireSession({ children }: { children: ReactNode }) {
  const { status } = useAuth();
  const loc = useLocation();
  if (status === "loading") return <Loading label="Đang khôi phục phiên làm việc…" />;
  if (status === "anonymous") return <Navigate to="/login" replace state={{ from: loc.pathname + loc.search }} />;
  return <>{children}</>;
}

function AdminOnly({ children }: { children: ReactNode }) {
  const { isAdmin } = useAuth();
  if (!isAdmin) return <Empty icon={<Lock size={30} aria-hidden />} title="Chức năng dành cho quản trị hệ thống" hint="Tài khoản Team Leader không quản lý mục này." />;
  return <>{children}</>;
}

export function App() {
  return (
    <BrowserRouter>
      <AuthProvider>
        <ToastProvider>
          <Routes>
            <Route path="/login" element={<LoginPage />} />
            <Route element={<RequireSession><Layout /></RequireSession>}>
              <Route index element={<OverviewPage />} />
              <Route path="stock" element={<StockPage />} />
              <Route path="receipts" element={<ReceiptsPage />} />
              <Route path="receipts/:id" element={<ReceiptDetailPage />} />
              <Route path="reconciliation" element={<ReconciliationPage />} />
              <Route path="reconciliation/:id" element={<ReconciliationPage />} />
              <Route path="reports" element={<ReportsPage />} />
              <Route path="products" element={<AdminOnly><ProductsPage /></AdminOnly>} />
              <Route path="boxes" element={<BoxesPage />} />
              <Route path="boxes/:id" element={<BoxDetailPage />} />
              <Route path="shelves" element={<ShelvesPage />} />
              <Route path="shelves/:id" element={<ShelfDetailPage />} />
              <Route path="intake" element={<IntakePage />} />
              <Route path="users" element={<AdminOnly><UsersPage /></AdminOnly>} />
              <Route path="audit" element={<AdminOnly><AuditPage /></AdminOnly>} />
              <Route path="*" element={<Empty title="Không tìm thấy trang" hint="Đường dẫn không tồn tại trong web quản trị." />} />
            </Route>
          </Routes>
        </ToastProvider>
      </AuthProvider>
    </BrowserRouter>
  );
}
