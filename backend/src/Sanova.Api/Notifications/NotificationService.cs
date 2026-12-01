using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Sanova.Api.Catalog;
using Sanova.Api.Common;
using Sanova.Api.Data;
using Sanova.Api.Identity;
using Sanova.Api.Receipts;
using Sanova.Core;

namespace Sanova.Api.Notifications;

public sealed record NotificationPage(IReadOnlyList<EventDto> Items, string? NextCursor, long Watermark, int UnreadCount);
public sealed record MarkReadRequest(List<Guid> EventIds);
public sealed record MarkAllReadRequest(long UpToSeq);

/// <summary>
/// UC-014: NV xem sự kiện phiếu của mình; TL xem mọi sự kiện máy chủ biết trong kho được cấp.
/// Trạng thái đọc theo từng người xem (eventId + viewerId). "Đọc tất cả" chỉ đến watermark rõ ràng.
/// </summary>
public sealed class NotificationService(SanovaDbContext db, ChangeFeedService feed, TimeProvider clock, IOptions<SanovaOptions> options)
{
    private IQueryable<ReceiptEvent> Visible(UserContext user, Guid wid) =>
        user.IsTeamLeader(wid)
            ? db.ReceiptEvents.AsNoTracking().Where(e => e.WarehouseId == wid)
            : db.ReceiptEvents.AsNoTracking().Where(e => e.WarehouseId == wid && e.CreatorId == user.UserId);

    /// <param name="outcomesOnly">
    /// Chỉ sự kiện kết quả (đã ghi nhận / bị từ chối / đã hủy), bỏ mốc "Lưu trên điện thoại" luôn đi kèm mỗi phiếu.
    /// Áp dụng cho cả danh sách và <see cref="NotificationPage.UnreadCount"/> (web quản trị dùng). Watermark không đổi vì hai sự kiện cùng ChangeSeq.
    /// </param>
    public async Task<NotificationPage> ListAsync(UserContext user, Guid wid, bool unreadOnly, DateOnly? from, DateOnly? to, string? type,
        string? eventType, Guid? creatorId, string? cursor, int? limit, CancellationToken ct, bool outcomesOnly = false)
    {
        if (!user.HasAccess(wid)) throw ApiException.Forbidden();
        var tz = await db.Warehouses.Where(w => w.Id == wid).Select(w => w.BusinessTimeZone).FirstAsync(ct);
        var q = Visible(user, wid);
        var watermark = await q.MaxAsync(e => (long?)e.ChangeSeq, ct) ?? 0;
        if (outcomesOnly) q = q.Where(e => e.EventType != EventTypes.SavedOnDevice);
        var userId = user.UserId;
        var unread = await q.CountAsync(e => !db.NotificationReads.Any(r => r.EventId == e.Id && r.ViewerId == userId), ct);
        if (unreadOnly) q = q.Where(e => !db.NotificationReads.Any(r => r.EventId == e.Id && r.ViewerId == userId));
        if (from is { } f) { var start = StartOfDay(f, tz); q = q.Where(e => e.ServerAt >= start); }
        if (to is { } t) { var end = StartOfDay(t.AddDays(1), tz); q = q.Where(e => e.ServerAt < end); }
        if (!string.IsNullOrWhiteSpace(type)) q = q.Where(e => e.ReceiptType == type);
        if (!string.IsNullOrWhiteSpace(eventType)) q = q.Where(e => e.EventType == eventType);
        if (creatorId is { } cid) q = q.Where(e => e.CreatorId == cid);
        if (SeqCursor.Decode(cursor) is { } cur)
        {
            var (seq, minor) = (cur.Seq, cur.Minor);
            q = q.Where(e => e.ChangeSeq < seq || (e.ChangeSeq == seq && e.StatusVersion < minor));
        }
        var take = Math.Clamp(limit ?? 50, 1, options.Value.MaxPageSize);
        var page = q.OrderByDescending(e => e.ChangeSeq).ThenByDescending(e => e.StatusVersion).Take(take + 1);
        var rows = await feed.ToEventDtosAsync(page, user.UserId, ct);
        rows = rows.OrderByDescending(e => e.ChangeSeq).ThenByDescending(e => e.StatusVersion).ToList();
        var items = rows.Take(take).ToList();
        var next = rows.Count > take ? new SeqCursor(items[^1].ChangeSeq, items[^1].StatusVersion, "").Encode() : null;
        return new NotificationPage(items, next, watermark, unread);
    }

    public async Task MarkReadAsync(UserContext user, MarkReadRequest req, CancellationToken ct)
    {
        var ids = (req.EventIds ?? []).Distinct().Take(500).ToList();
        if (ids.Count == 0) return;
        var events = await db.ReceiptEvents.AsNoTracking().Where(e => ids.Contains(e.Id)).Select(e => new { e.Id, e.WarehouseId, e.CreatorId }).ToListAsync(ct);
        var allowed = events.Where(e => user.IsTeamLeader(e.WarehouseId) || (user.HasAccess(e.WarehouseId) && e.CreatorId == user.UserId))
            .Select(e => e.Id).ToArray();
        if (allowed.Length == 0) return;
        var now = clock.GetUtcNow();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO notification_reads (event_id, viewer_id, read_at)
            SELECT unnest({allowed}), {user.UserId}, {now}
            ON CONFLICT (event_id, viewer_id) DO NOTHING
            """, ct);
    }

    public async Task<int> MarkAllReadAsync(UserContext user, Guid wid, MarkAllReadRequest req, CancellationToken ct)
    {
        if (!user.HasAccess(wid)) throw ApiException.Forbidden();
        var now = clock.GetUtcNow();
        var isTl = user.IsTeamLeader(wid);
        return await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO notification_reads (event_id, viewer_id, read_at)
            SELECT e.id, {user.UserId}, {now} FROM receipt_events e
            WHERE e.warehouse_id = {wid} AND e.change_seq <= {req.UpToSeq} AND ({isTl} OR e.creator_id = {user.UserId})
            ON CONFLICT (event_id, viewer_id) DO NOTHING
            """, ct);
    }

    public async Task<List<EventDto>> TimelineAsync(UserContext user, Guid receiptId, CancellationToken ct)
    {
        var receipt = await db.Receipts.AsNoTracking().FirstOrDefaultAsync(r => r.Id == receiptId, ct) ?? throw ApiException.NotFound("Không tìm thấy phiếu.");
        ReceiptQueries.EnsureVisible(user, receipt);
        var rows = await feed.ToEventDtosAsync(db.ReceiptEvents.AsNoTracking().Where(e => e.ReceiptId == receiptId), user.UserId, ct);
        return rows.OrderBy(e => e.StatusVersion).ToList();
    }

    private static DateTimeOffset StartOfDay(DateOnly date, string tz)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(tz);
        var local = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        return new DateTimeOffset(local, zone.GetUtcOffset(local)).ToUniversalTime();
    }
}
