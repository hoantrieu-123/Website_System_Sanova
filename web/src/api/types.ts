// Kiểu dữ liệu khớp với API máy chủ (JSON camelCase). Ngày nghiệp vụ dạng "yyyy-MM-dd"; thời điểm dạng ISO UTC.

export type Role = "EMPLOYEE" | "TEAM_LEADER";
export type ReceiptType = "INBOUND" | "ISSUE" | "TRANSFER" | "RETURN";

export interface UserDto { id: string; username: string; employeeCode: string; displayName: string; isAdmin: boolean }
export interface WarehouseAccess { id: string; code: string; name: string; role: Role; businessTimeZone: string; ledgerStartDate: string | null }
export interface SessionResponse {
  accessToken: string; accessTokenExpiresAt: string; refreshToken: string; refreshTokenExpiresAt: string; sessionId: string;
  user: UserDto; warehouses: WarehouseAccess[]; serverTime: string;
}
export interface MeResponse { user: UserDto; warehouses: WarehouseAccess[]; serverTime: string }

export interface Page<T> { items: T[]; nextCursor: string | null }

export interface ProductDto { id: string; canonicalCode: string; name: string; boxPrefix: string; shortCode: string; defaultPackSize: number; active: boolean; sortOrder: number }
export interface AdminProduct extends ProductDto { version: number; updatedAt: string | null; boxesInStock: number; pcsInStock: number }

export interface WarehouseRoleDto { warehouseId: string; warehouseCode: string; warehouseName: string; role: Role }
export interface AdminUser {
  id: string; username: string; displayName: string; employeeCode: string; isAdmin: boolean; active: boolean; locked: boolean;
  lockoutUntil: string | null; version: number; createdAt: string; lastSeenAt: string | null; openSessions: number; roles: WarehouseRoleDto[];
}

export interface AuditEntry {
  id: string; source: "ADMIN" | "CATALOG"; at: string; actorId: string | null; actorName: string; action: string; entityType: string;
  entityId: string | null; entityLabel: string | null; warehouseId: string | null; warehouseCode: string | null; result: string; detailJson: string;
}

export interface StockTotals {
  pcs: number; boxes: number; productsInStock: number; activeProducts: number; capacitySlots: number; occupiedSlots: number;
  locationsWithStock: number; shelvesWithStock: number; activeShelves: number;
}
export interface DailyMovement { date: string; complete: boolean; inboundPcs: number | null; issuedPcs: number | null; returnPcs: number | null; transferPcs: number | null; receipts: number }
export interface ShelfUsage { shelfId: string; code: string; occupiedSlots: number; capacitySlots: number }
export interface Overview {
  warehouseId: string; warehouseCode: string; timeZone: string; businessDate: string; asOf: string; cursor: number; totals: StockTotals;
  rejectedOpen: number; processing: number; daily: DailyMovement[]; shelves: ShelfUsage[];
}
export interface StockRow {
  key: string; productId: string | null; productCode: string | null; productName: string | null; defaultPackSize: number | null;
  locationId: string | null; locationCode: string | null; shelfCode: string | null; tierName: string | null; capacitySlots: number | null;
  occupiedSlots: number | null; batchId: string | null; receivedDate: string | null; externalBatchCode: string | null; boxes: number; pcs: number;
  looseBoxes: number; places: string[]; products: string[];
}
export interface StockResponse { warehouseId: string; groupBy: string; asOf: string; cursor: number; totals: StockTotals; rows: StockRow[] }

export interface ShelfTier {
  id: string; code: string; tierCode: string; tierName: string; capacitySlots: number; occupiedSlots: number; active: boolean; version: number;
  sortOrder: number; allowedProductIds: string[]; boxes: number; pcs: number; productCodes: string[];
}
export interface ShelfOverview {
  id: string; code: string; name: string; active: boolean; version: number; updatedAt: string; capacitySlots: number; occupiedSlots: number;
  boxes: number; pcs: number; productCodes: string[]; tiers: ShelfTier[];
}
export interface LocationLabel { locationId: string; warehouseCode: string; shelfCode: string; tierName: string; code: string; qrPayload: string }

export interface MovementReport {
  warehouseId: string; from: string; to: string; productId: string | null; ledgerStartDate: string | null; completeness: "COMPLETE" | "PARTIAL" | "INSUFFICIENT";
  missingReason: string | null; asOf: string; days: DailyMovement[]; totals: DailyMovement;
}

export interface OperationError { code: string; message: string; lineId?: string | null; field?: string | null; params?: Record<string, string> | null }
export interface IntakeItem {
  operationId: string; receiptType: ReceiptType | null; result: "COMMITTED" | "REJECTED" | "PROCESSING"; receivedAt: string; completedAt: string | null;
  ownerId: string; ownerName: string; ownerCode: string; receiptId: string | null; receiptNumber: string | null; receiptStatus: string | null;
  totalPcs: number | null; replaced: boolean; errors: OperationError[];
}
export interface IntakePage { items: IntakeItem[]; nextCursor: string | null; summary: { committed: number; rejected: number; processing: number; rejectedOpen: number } }
export interface DeviceSession { sessionId: string; deviceName: string | null; deviceIdHint: string; createdAt: string; lastSeenAt: string; refreshExpiresAt: string; revokedAt: string | null; open: boolean }
export interface DeviceUser {
  userId: string; username: string; displayName: string; employeeCode: string; role: Role; locked: boolean; lastOperationAt: string | null;
  lastOperationResult: string | null; processingCount: number; rejectedOpenCount: number; sessions: DeviceSession[];
}

export interface ReceiptLine {
  id: string; clientLineId: string; groupId: string | null; lineNo: number; productId: string; productCode: string; boxId: string | null; boxCode: string;
  batchId: string | null; receivedDate: string | null; shelvedDate: string | null; sourceLocationId: string | null; sourceLocationCode: string | null;
  destinationLocationId: string | null; destinationLocationCode: string | null; packSize: number; actualPcs: number; returnMode: string | null;
  originalIssueLineId: string | null; sourceBoxId: string | null; containerKind: string | null; note: string | null;
}
export interface Receipt {
  id: string; operationId: string; clientReceiptId: string; localDisplayNumber: string; serverDisplayNumber: string | null; warehouseId: string;
  type: ReceiptType; status: "SYNCED" | "REJECTED"; creatorId: string; creatorName: string; creatorCode: string; businessDate: string;
  clientCreatedAt: string; serverReceivedAt: string; committedAt: string | null; departmentId: string | null; departmentName: string | null;
  reason: string; note: string | null; totalPcs: number; lineCount: number; replacesOperationId: string | null; errors: OperationError[];
  changeSeq: number; lines: ReceiptLine[] | null;
}
export interface ReceiptEvent {
  id: string; receiptId: string; operationId: string; eventType: string; statusVersion: number; receiptType: ReceiptType; receiptNumber: string;
  creatorId: string; creatorName: string; summaryCode: string; summary: string; totalPcs: number; serverAt: string; clientReportedAt: string | null;
}

export interface BoxDto {
  id: string; boxCode: string; productId: string; productCode: string; batchId: string; receivedDate: string; externalBatchCode: string | null;
  expiryDate: string | null; shelvedDate: string | null; packSize: number; state: "ON_SHELF" | "ISSUED"; locationId: string | null; onShelfPcs: number;
  version: number; lastOperationId: string | null; sourceBoxId: string | null; updatedAt: string;
}
export interface BoxHistoryItem {
  movementId: number; kind: string; businessDate: string; committedAt: string; locationId: string | null; locationCode: string | null; deltaPcs: number;
  receiptId: string | null; receiptNumber: string | null; receiptType: ReceiptType | null; creatorName: string | null; restricted: boolean;
}
export interface IssueLineDto { issueLineId: string; receiptId: string; receiptNumber: string; issueDate: string; boxCode: string; packSize: number; issuedPcs: number; returnedPcs: number; remainingPcs: number }
export interface BoxDetail { box: BoxDto; locationCode: string | null; sourceBoxCode: string | null; history: BoxHistoryItem[]; issueLines: IssueLineDto[] }

export interface ReportLine {
  productId: string | null; productCode: string; openingPcs: number | null; cutoverOpeningPcs: number; inboundPcs: number; returnPcs: number;
  issuedPcs: number; transferredPcs: number; closingPcs: number | null; closingBoxes: number | null; hasMovements: boolean;
}
export interface ShelfStockReport {
  warehouseId: string; scope: string; from: string; to: string; productId: string | null; asOf: string; cursor: number; completeness: string;
  ledgerStartDate: string | null; missingReason: string | null; totals: ReportLine; products: ReportLine[]; sourceReceiptCount: number;
}

export interface ReconItem {
  id: string; kind: string; boxId: string | null; boxCode: string | null; locationId: string | null; locationCode: string | null; productId: string | null;
  receiptId: string | null; receiptNumber: string | null; referencePcs: number | null; computedPcs: number | null; deltaPcs: number | null;
  result: "MATCHED" | "MISMATCH" | "INSUFFICIENT_DATA"; detail: string; cause: string | null; note: string | null; resolution: string | null;
}
export interface ReconRun {
  id: string; warehouseId: string; from: string; to: string; locationId: string | null; productId: string | null; batchId: string | null;
  watermark: number; status: string; version: number; createdAt: string; createdByName: string; savedAt: string | null; savedByName: string | null;
  matchedCount: number; mismatchCount: number; insufficientCount: number; scopeComplete: boolean; items: ReconItem[];
}

export interface ProblemBody { code: string; message: string; status: number; correlationId?: string; details?: unknown }
