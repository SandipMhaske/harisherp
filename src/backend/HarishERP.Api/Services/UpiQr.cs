using HarishERP.Domain.Common;
using QRCoder;

namespace HarishERP.Api.Services;

/// <summary>UPI URI + PNG QR (same payload as legacy InvoicePreview; QRCoder does the encoding).</summary>
public static class UpiQr
{
    public static string BuildUri(string upiId, string? payeeName, decimal amount, string? note = null)
        => Utilities.BuildUpiUri(upiId, payeeName, amount, note);

    public static byte[] Png(string uri, int pixelsPerModule = 6)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(uri, QRCodeGenerator.ECCLevel.M);
        return new PngByteQRCode(data).GetGraphic(Math.Clamp(pixelsPerModule, 2, 20));
    }
}
