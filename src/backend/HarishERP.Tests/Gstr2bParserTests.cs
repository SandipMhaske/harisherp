using System.Text.Json;
using FluentAssertions;
using HarishERP.Domain.Services;

namespace HarishERP.Tests;

public class Gstr2bParserTests
{
    private const string Sample = """
    {
      "docdata": {
        "b2b": [
          {
            "ctin": "27ABCDE1234F1Z5",
            "trdnm": "ACME SUPPLIES",
            "inv": [
              {
                "inum": "A-100",
                "dt": "01-06-2026",
                "val": 1180,
                "itms": [
                  { "itm_det": { "txval": 1000, "camt": 90, "samt": 90, "iamt": 0, "csamt": 0 } }
                ]
              }
            ]
          }
        ]
      }
    }
    """;

    [Fact]
    public void Parse_reads_tax_and_itc()
    {
        using var doc = JsonDocument.Parse(Sample);
        var rows = Gstr2bParser.Parse(doc.RootElement);
        rows.Should().ContainSingle();
        var row = rows[0];
        row.SupplierGstin.Should().Be("27ABCDE1234F1Z5");
        row.SupplierName.Should().Be("ACME SUPPLIES");
        row.InvoiceNumber.Should().Be("A-100");
        row.TaxableValue.Should().Be(1000m);
        row.Cgst.Should().Be(90m);
        row.Sgst.Should().Be(90m);
        row.ItcEligible.Should().BeTrue();
    }

    [Fact]
    public void Parse_accepts_bare_b2b_and_itc_unavailable()
    {
        const string bare = """
        { "b2b": [ { "ctin": "G1", "inv": [ { "inum": "X1", "val": 100,
          "itms": [ { "itm_det": { "txval": 100, "iamt": 18, "itcavl": "N" } } ] } ] } ] }
        """;
        using var doc = JsonDocument.Parse(bare);
        var row = Gstr2bParser.Parse(doc.RootElement).Single();
        row.Igst.Should().Be(18m);
        row.ItcEligible.Should().BeFalse();
    }

    [Fact]
    public void Parse_returns_empty_for_unknown_shape()
    {
        using var doc = JsonDocument.Parse("""{ "foo": [] }""");
        Gstr2bParser.Parse(doc.RootElement).Should().BeEmpty();
    }
}
