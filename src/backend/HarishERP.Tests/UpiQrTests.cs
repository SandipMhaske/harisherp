using FluentAssertions;
using HarishERP.Api.Services;

namespace HarishERP.Tests;

public class UpiQrTests
{
    [Fact]
    public void Png_returns_png_signature()
    {
        var png = UpiQr.Png(UpiQr.BuildUri("shop@okaxis", "Example Traders", 1180.50m, "Payment for INV/1"));
        png.Should().HaveCountGreaterThan(100);
        png.Take(8).Should().Equal(137, 80, 78, 71, 13, 10, 26, 10);
    }
}
