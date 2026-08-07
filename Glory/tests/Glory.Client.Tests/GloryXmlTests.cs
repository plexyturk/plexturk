using System.Xml.Linq;
using Glory.Client;
using Xunit;

namespace Glory.Client.Tests;

public class GloryXmlTests
{
    [Fact]
    public void BuildRequest_produces_header_with_padded_seqno()
    {
        var request = GloryXml.BuildRequest("ChangeRequest", "TestPos", 42, null,
            new XElement("Amount", 1250));
        var xml = GloryXml.Serialize(request);

        Assert.StartsWith("<ChangeRequest>", xml);
        Assert.EndsWith("\0", xml);
        Assert.Contains("<Id>TestPos</Id>", xml);
        Assert.Contains("<SeqNo>00000000042</SeqNo>", xml);
        Assert.Contains("<Amount>1250</Amount>", xml);
        Assert.DoesNotContain("SessionID", xml);
    }

    [Fact]
    public void BuildRequest_includes_session_id_when_present()
    {
        var request = GloryXml.BuildRequest("StatusRequest", "TestPos", 1, "SES-9");
        Assert.Equal("SES-9", request.Element("SessionID")?.Value);
    }

    [Fact]
    public void ParseElements_strips_control_chars_and_handles_multiple_roots()
    {
        var payload = "<StatusChangeEvent><Status>4</Status></StatusChangeEvent>\r" +
                      "<InventoryResponse result=\"0\"/>\0";
        var elements = GloryXml.ParseElements(payload);

        Assert.Equal(2, elements.Count);
        Assert.Equal("StatusChangeEvent", elements[0].Name.LocalName);
        Assert.Equal("InventoryResponse", elements[1].Name.LocalName);
    }

    [Theory]
    [InlineData("0", "SUCCESS")]
    [InlineData("1", "CANCEL")]
    [InlineData("10", "CHANGE_SHORTAGE")]
    [InlineData("22", "SESSION_TIMEOUT")]
    [InlineData("77", "UNKNOWN_STATUS_77")]
    public void ParseResult_maps_result_attribute(string code, string expected)
    {
        var response = new XElement("ChangeResponse", new XAttribute("result", code));
        Assert.Equal(expected, GloryXml.ParseResult(response));
    }

    [Fact]
    public void ParseCashElement_reads_denominations_and_totals()
    {
        var cash = XElement.Parse("""
            <Cash type="2">
              <Denomination fv="1000"><Piece>2</Piece><Status>2</Status></Denomination>
              <Denomination fv="500"><Piece>1</Piece><Status>1</Status></Denomination>
            </Cash>
            """);

        var denominations = GloryXml.ParseCashElement(cash);
        Assert.Equal(2, denominations.Count);
        Assert.Equal("EXIST", denominations[0].Status);
        Assert.Equal("NEAR_EMPTY", denominations[1].Status);
        Assert.Equal(2500, GloryXml.TotalOfCashElement(cash));
    }

    [Theory]
    // banknot (devid=1) + bozuk (devid=2) → 1; sadece banknot → 2; sadece bozuk → 3; hiçbiri → 0
    [InlineData(true, true, 1)]
    [InlineData(true, false, 2)]
    [InlineData(false, true, 3)]
    [InlineData(false, false, 0)]
    public void ParseVerificationInfo_maps_devices_to_collect_type(bool notes, bool coins, int expected)
    {
        var response = new XElement("StatusResponse",
            new XElement("RequireVerifyDenomination",
                new XAttribute("devid", "1"), new XAttribute("val", notes ? "1" : "0")),
            new XElement("RequireVerifyMixStacker",
                new XAttribute("devid", "2"), new XAttribute("val", coins ? "1" : "0")));

        Assert.Equal(expected, GloryXml.ParseVerificationInfo(response));
    }

    [Theory]
    [InlineData(12.50, 1250)]
    [InlineData(0.01, 1)]
    [InlineData(1.15, 115)]
    [InlineData(100, 10000)]
    public void ToDeviceAmount_converts_currency_to_integer_cents(decimal amount, long expected)
        => Assert.Equal(expected, GloryClient.ToDeviceAmount(amount));

    [Theory]
    [InlineData(1, "IDLE")]
    [InlineData(3, "WAITING_PAYMENT")]
    [InlineData(4, "COUNTING")]
    [InlineData(13, "ERROR")]
    [InlineData(999, "UNKNOWN_999")]
    public void StatusName_maps_status_codes(int code, string expected)
        => Assert.Equal(expected, GloryConstants.StatusName(code));
}
