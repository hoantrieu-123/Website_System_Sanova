using QRCoder;

namespace Sanova.Web.Infrastructure;

/// <summary>Ảnh QR (PNG, data URI) cho nhãn vị trí. Nội dung QR là đúng payload máy chủ cấp, web không tự tạo payload.</summary>
public static class QrImages
{
    public static string DataUri(string payload)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(payload, QRCodeGenerator.ECCLevel.M);
        var png = new PngByteQRCode(data).GetGraphic(8);
        return "data:image/png;base64," + Convert.ToBase64String(png);
    }
}
