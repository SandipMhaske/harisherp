using FluentAssertions;
using HarishERP.Domain.Common;

namespace HarishERP.Tests;

public class UtilitiesTests
{
    [Fact]
    public void NumberToWords_zero() => Utilities.NumberToWords(0).Should().Be("Zero Rupees Only");

    [Theory]
    [InlineData(1, "One Rupees Only")]
    [InlineData(100, "One Hundred Rupees Only")]
    [InlineData(1000, "One Thousand Rupees Only")]
    [InlineData(100000, "One Lakh Rupees Only")]
    [InlineData(10000000, "One Crore Rupees Only")]
    [InlineData(123456, "One Lakh Twenty Three Thousand Four Hundred and Fifty Six Rupees Only")]
    public void NumberToWords_indian_format(decimal n, string expected) => Utilities.NumberToWords(n).Should().Be(expected);

    [Fact]
    public void NumberToWords_paise() => Utilities.NumberToWords(1.50m).Should().Be("One Rupees and Fifty Paise Only");

    [Fact]
    public void NumberToWords_rounding() => Utilities.NumberToWords(2.005m).Should().Be("Two Rupees Only");

    [Theory]
    [InlineData("12345678", "••••5678")]
    [InlineData("1234", "1234")]
    [InlineData("", "")]
    public void MaskAccountNumber_cases(string input, string expected) => Utilities.MaskAccountNumber(input).Should().Be(expected);

    [Theory]
    [InlineData("+91 98765-4321", "91987654321")]
    [InlineData("98765(4321)", "987654321")]
    [InlineData("", "")]
    public void SanitizeWhatsAppPhone_cases(string input, string expected) => Utilities.SanitizeWhatsAppPhone(input).Should().Be(expected);

    [Fact]
    public void WhatsAppShareUrl_with_phone()
        => Utilities.WhatsAppShareUrl("+91 98765 4321", "Hi *there*").Should()
            .Be("https://api.whatsapp.com/send?phone=91987654321&text=" + Uri.EscapeDataString("Hi *there*"));

    [Fact]
    public void WhatsAppShareUrl_no_phone()
        => Utilities.WhatsAppShareUrl(null, "hi").Should().Be("https://api.whatsapp.com/send?text=hi");

    [Theory]
    [InlineData("user@oksbi", true)]
    [InlineData("a.b-c_d@x.y", true)]
    [InlineData("user@", false)]
    [InlineData("@x", false)]
    [InlineData("a@b@c", false)]
    [InlineData("user", false)]
    public void IsValidUpiId_cases(string s, bool expected) => Utilities.IsValidUpiId(s).Should().Be(expected);

    [Fact]
    public void ClientGroups_legacy()
        => Utilities.ClientGroups.Should().Equal("Retailer", "Wholesaler", "Dealer", "Distributor", "Direct Customer", "Other");

    [Fact]
    public void FormatCurrency_inr_uses_indian_grouping()
        => Utilities.FormatCurrency(1234567.5m).Should().Be("₹12,34,567.50");

    [Fact]
    public void FormatCurrency_usd_uses_western_grouping()
        => Utilities.FormatCurrency(1234567.5m, "USD").Should().Be("$1,234,567.50");

    [Fact]
    public void FormatCurrency_empty_currency_defaults_to_inr()
        => Utilities.FormatCurrency(100m, "").Should().Be("₹100.00");

    [Theory]
    [InlineData("USD", 83.15, "1 USD = 83.1500 INR")]
    [InlineData("INR", 1, "")]
    [InlineData("USD", 0, "")]
    public void FormatExchangeRateLine_cases(string currency, decimal rate, string expected)
        => Utilities.FormatExchangeRateLine(currency, rate).Should().Be(expected);

    [Fact]
    public void BuildUpiUri_escapes_and_orders_fields()
        => Utilities.BuildUpiUri("shop@okaxis", "Example Traders", 1180.5m, "Payment for INV/1")
            .Should().Be("upi://pay?pa=shop%40okaxis&pn=Example%20Traders&am=1180.50&cu=INR&tn=Payment%20for%20INV%2F1");

    [Fact]
    public void BuildUpiUri_omits_empty_optional_fields()
        => Utilities.BuildUpiUri("shop@okaxis", null, 10m)
            .Should().Be("upi://pay?pa=shop%40okaxis&am=10.00&cu=INR");
}
