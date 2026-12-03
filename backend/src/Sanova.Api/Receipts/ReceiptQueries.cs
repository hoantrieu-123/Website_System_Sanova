using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Sanova.Api.Common;
using Sanova.Api.Data;
using Sanova.Api.Identity;
using Sanova.Core;

namespace Sanova.Api.Receipts;

public sealed record ReceiptFilter(
    DateOnly? From,
    DateOnly? To,
    string? Type,
    string? Status,
    Guid? ProductId,
    Guid? CreatorId,
    string? Cursor,
    int? Limit,
    /// <summary>Tên máy đã gửi phiếu (theo phiên đăng nhập lúc gửi), ví dụ "SM-A105G".</summary>
    string? Device = null);

/// <summary>Đọc phiếu theo quyền: NV chỉ phiếu của mình; TL tất cả phiếu máy chủ đã nhận trong kho được cấp (D07).</summary>
public sealed class ReceiptQueries(SanovaDbContext db, IOptions<SanovaOptions> options)
{
    public IQueryable<Receipt> Visible(UserContext user, Guid warehouseId) =>
        user.IsTeamLeader(warehouseId)
            ? db.Receipts.AsNoTracking().Where(r => r.WarehouseId == warehouseId)
            : db.Receipts.AsNoTracking().Where(r => r.WarehouseId == warehouseId && r.CreatorId == user.UserId);

    public async Task<Page<ReceiptDto>> ListAsync(UserContext user, Guid warehouseId, ReceiptFilter f, CancellationToken ct)
    {
        var q = Visible(user, warehouseId);
        if (f.From is { } from) q = q.Where(r => r.BusinessDate >= from);
        if (f.To is { } to) q = q.Where(r => r.BusinessDate <= to);
        if (!string.IsNullOrWhiteSpace(f.Type)) q = q.Where(r => r.Type == f.Type);
        if (!string.IsNullOrWhiteSpace(f.Status)) q = q.Where(r => r.Status == f.Status);
        // NV không thể đổi người lập để xem phiếu người khác: Visible đã giới hạn; filter chỉ thu hẹp thêm.
        if (f.CreatorId is { } creator) q = q.Where(r => r.CreatorId == creator);
        if (f.ProductId is { } pid)
            q = q.Where(r => db.ReceiptLines.Any(l => l.ReceiptId == r.Id && l.ProductId == pid));
        if (!string.IsNullOrWhiteSpace(f.Device))
        {
            var device = f.Device.Trim();
            q = q.Where(r => r.SessionId != null && db.UserSessions.Any(s => s.Id == r.SessionId && s.DeviceName == device));
        }
        if (SeqCursor.Decode(f.Cursor) is { } cur)
        {
            var seq = cur.Seq;
            q = q.Where(r => r.ChangeSeq < seq);
        }
        var limit = Math.Clamp(f.Limit ?? 50, 1, options.Value.MaxPageSize);
        // Mỗi phiếu máy chủ nhận có một ChangeSeq riêng, tăng theo thứ tự nhận trong kho.
        var rows = await q.OrderByDescending(r => r.ChangeSeq).Take(limit + 1).ToListAsync(ct);
        var page = rows.Take(limit).ToList();
        var next = rows.Count > limit ? new SeqCursor(page[^1].ChangeSeq, 0, "").Encode() : null;
        return new Page<ReceiptDto>(await ToDtosAsync(page, includeLines: false, ct), next);
    }

    public async Task<ReceiptDto> GetAsync(UserContext user, Guid receiptId, CancellationToken ct)
    {
        var r = await db.Receipts.AsNoTracking().FirstOrDefaultAsync(x => x.Id == receiptId, ct) ?? throw ApiException.NotFound("Không tìm thấy phiếu.");
        EnsureVisible(user, r);
        return (await ToDtosAsync([r], includeLines: true, ct))[0];
    }

    public static void EnsureVisible(UserContext user, Receipt r)
    {
        if (!user.HasAccess(r.WarehouseId)) throw ApiException.Forbidden();
        if (!user.IsTeamLeader(r.WarehouseId) && r.CreatorId != user.UserId)
            throw ApiException.Forbidden("Bạn chỉ xem được phiếu của mình.");
    }

    public async Task<List<ReceiptDto>> ToDtosAsync(List<Receipt> receipts, bool includeLines, CancellationToken ct)
    {
        if (receipts.Count == 0) return [];
        var ids = receipts.Select(r => r.Id).ToList();
        var creatorIds = receipts.Select(r => r.CreatorId).Distinct().ToList();
        var deptIds = receipts.Where(r => r.DepartmentId != null).Select(r => r.DepartmentId!.Value).Distinct().ToList();
        var creators = await db.Users.AsNoTracking().Where(u => creatorIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => (u.DisplayName, u.EmployeeCode), ct);
        var depts = await db.Departments.AsNoTracking().Where(d => deptIds.Contains(d.Id)).ToDictionaryAsync(d => d.Id, d => d.Name, ct);
        Dictionary<Guid, List<ReceiptLineDto>> lines = [];
        if (includeLines)
        {
            var dbLines = await db.ReceiptLines.AsNoTracking().Where(l => ids.Contains(l.ReceiptId)).OrderBy(l => l.LineNo).ToListAsync(ct);
            lines = dbLines.GroupBy(l => l.ReceiptId).ToDictionary(g => g.Key, g => g.Select(ToDto).ToList());
            var rejected = receipts.Where(r => r.RejectedLinesJson != null).ToList();
            if (rejected.Count > 0)
            {
                var products = await db.Products.AsNoTracking().ToDictionaryAsync(p => p.Id, p => p.CanonicalCode, ct);
                foreach (var r in rejected) lines[r.Id] = RejectedLines(r, products);
            }
        }
        return receipts.Select(r =>
        {
            var (name, code) = creators.GetValueOrDefault(r.CreatorId, ("", ""));
            var errors = r.ErrorJson is null ? [] : Json.Deserialize<List<OperationError>>(r.ErrorJson) ?? [];
            return new ReceiptDto(r.Id, r.OperationId, r.ClientReceiptId, r.LocalDisplayNumber, r.ServerDisplayNumber, r.WarehouseId,
                r.Type, r.Status, r.CreatorId, name, code, r.BusinessDate, r.ClientCreatedAt, r.ServerReceivedAt, r.CommittedAt,
                r.DepartmentId, r.DepartmentId is { } d ? depts.GetValueOrDefault(d) : null, r.Reason, r.Note, r.TotalPcs, r.LineCount,
                r.ReplacesOperationId, errors, r.ChangeSeq, includeLines ? lines.GetValueOrDefault(r.Id) ?? [] : null);
        }).ToList();
    }

    public static ReceiptLineDto ToDto(ReceiptLine l) => new(l.Id, l.ClientLineId, l.GroupId, l.LineNo, l.ProductId, l.ProductCode, l.BoxId,
        l.BoxCode, l.BatchId, l.ReceivedDate, l.ShelvedDate, l.SourceLocationId, l.SourceLocationCode, l.DestinationLocationId,
        l.DestinationLocationCode, l.PackSizeSnapshot, l.ActualPcs, l.ReturnMode, l.OriginalIssueLineId, l.SourceBoxId, l.ContainerKind, l.Note);

    private static List<ReceiptLineDto> RejectedLines(Receipt r, Dictionary<Guid, string> products)
    {
        var req = Json.Deserialize<List<ReceiptLineRequest>>(r.RejectedLinesJson!) ?? [];
        return req.Select((l, i) => new ReceiptLineDto(Guid.Empty, l.LineId, l.GroupId, i + 1, l.ProductId, products.GetValueOrDefault(l.ProductId, "?"),
            l.BoxId, r.Type == ReceiptTypes.Return && l.Container?.NewBoxCode is { } nb ? nb : l.BoxCode, l.Batch?.BatchId, l.Batch?.ReceivedDate,
            l.ShelvedDate, l.SourceLocationId, null, l.DestinationLocationId, null, l.PackSize, l.ActualPcs, l.ReturnMode, l.OriginalIssueLineId,
            null, l.Container?.Kind, l.Note)).ToList();
    }
}
