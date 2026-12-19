using HarishERP.Domain.Services;

namespace HarishERP.Tests;

public sealed class GstinValidatorTests
{
    [Theory]
    [InlineData("27AAPFU0939F1ZV")]
    [InlineData("29AAGCB7383J1Z4")]
    [InlineData(" 27aapfu0939f1zv ")]
    public void AcceptsKnownValidGstins(string gstin) => Assert.True(GstinValidator.IsValid(gstin));

    [Theory]
    [InlineData("")]
    [InlineData("27AAPFU0939F1Z")]      // 14 characters
    [InlineData("27AAPFU0939F1ZX")]     // wrong check digit
    [InlineData("27AAPFU0939F2ZV")]     // entity code changed, checksum not
    [InlineData("27AAPFUO939F1ZV")]     // letter O instead of zero
    public void RejectsInvalidGstins(string gstin) => Assert.False(GstinValidator.IsValid(gstin));

    [Fact]
    public void NormalizesCaseAndWhitespace() =>
        Assert.Equal("27AAPFU0939F1ZV", GstinValidator.Normalize(" 27aapfu0939f1zv "));
}
