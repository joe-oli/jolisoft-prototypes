using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Xml.Linq;
using Jolisoft.Demo.WebAPI.Controllers;
using Jolisoft.Demo.WebAPI.Models;
using Jolisoft.Demo.WebAPI.Services;
using Microsoft.AspNetCore.Mvc;

internal static class XmlSerializationChecks
{
    public static void Run(Action<bool, string> check)
    {
        var workbench = new XmlSerializationWorkbench();
        var sample = XmlSerializationWorkbench.Sample();
        sample.Customer = "ACME <Example> & café";
        var result = workbench.RoundTrip(sample);
        var xml = XDocument.Parse(result.Xml);
        var root = xml.Root!;
        check(root.Name == XName.Get("Exchange", XmlExchange.Namespace), "XML root has the explicit ACME namespace");
        check(root.Elements().Select(element => element.Name.LocalName).SequenceEqual(new[] { "Reference", "Customer", "Address", "Amount", "Note" }),
            "XML elements follow annotation order");
        check(root.Element("Reference") != null && root.Element(XName.Get("Address", XmlExchange.AddressNamespace))?.Element("Street") != null,
            "Qualified Address and unqualified children retain distinct namespaces");
        check(result.Payload.Customer == sample.Customer && result.Payload.Address?.City == sample.Address?.City && result.Payload.Amount == 125.50m,
            "XML round trip preserves escaped Unicode text, nested data and decimal value");
        check(result.Xml.Contains("&lt;Example&gt; &amp; café") && !result.Xml.StartsWith("<?xml"),
            "XML escapes text and omits a misleading string encoding declaration");
        var culture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            check(XDocument.Parse(workbench.Serialize(sample)).Root!.Element("Amount")!.Value == "125.50",
                "XML decimal format is invariant across cultures");
        }
        finally { CultureInfo.CurrentCulture = culture; }

        sample.Address = null; sample.Amount = null; sample.Note = null;
        var nullable = workbench.RoundTrip(sample);
        var nullRoot = XDocument.Parse(nullable.Xml).Root!;
        XNamespace xsi = "http://www.w3.org/2001/XMLSchema-instance";
        check(nullRoot.Elements().Where(element => element.Name.LocalName is "Address" or "Amount").All(element => (string?)element.Attribute(xsi + "nil") == "true") &&
            nullable.Payload.Address == null && nullable.Payload.Amount == null, "Nullable address and amount emit xsi:nil and return null");
        check(nullRoot.Element("Note") == null && nullable.Payload.Note == null, "Null optional note is omitted");
        sample.Note = "";
        var empty = workbench.RoundTrip(sample);
        check(XDocument.Parse(empty.Xml).Root!.Element("Note") != null && empty.Payload.Note == "", "Empty note differs from omitted null note");
        var alternatePrefix = result.Xml.Replace("<acme:", "<other:").Replace("</acme:", "</other:").Replace("xmlns:acme=", "xmlns:other=");
        check(workbench.Deserialize(alternatePrefix).Reference == sample.Reference, "Namespace URI matters; prefix spelling does not");

        void Reject(string text, string description)
        {
            try { workbench.Deserialize(text); throw new Exception("Expected XML rejection"); }
            catch (ArgumentException) { check(true, description); }
        }
        Reject("<broken", "Malformed XML rejected");
        Reject(result.Xml.Replace(XmlExchange.Namespace, "urn:acme:wrong"), "Wrong root namespace rejected");
        var reordered = XDocument.Parse(result.Xml);
        var reference = reordered.Root!.Element("Reference")!; reference.Remove(); reordered.Root.Add(reference);
        Reject(reordered.ToString(), "Out-of-order XML rejected instead of silently dropping fields");
        Reject(result.Xml.Replace("</acme:Exchange>", "<Unexpected>value</Unexpected></acme:Exchange>"), "Unknown element rejected");
        Reject(result.Xml.Replace("<Reference>", "<Reference unexpected=\"yes\">"), "Unknown attribute rejected");
        Reject(result.Xml.Replace("125.50", "not-a-decimal"), "Invalid typed XML value rejected");
        Reject("<!DOCTYPE Exchange [<!ENTITY example 'value'>]>" + result.Xml, "DTD declarations rejected");
        Reject(result.Xml + "<extra/>", "Trailing second root rejected");
        Reject(new string('x', XmlSerializationWorkbench.MaxXmlCharacters + 1), "XML character limit enforced");
        sample.Customer = "Invalid\u0001text";
        try { workbench.Serialize(sample); throw new Exception("Expected invalid character rejection"); }
        catch (ArgumentException) { check(true, "Text illegal in XML rejected before serialization"); }
        var controller = new XmlSerializationController(workbench);
        check(controller.RoundTrip(new XmlExchange()).Result is BadRequestObjectResult &&
            controller.Deserialize(new("<broken")).Result is BadRequestObjectResult, "Controller reports invalid payload/XML as 400");
    }

    public static async Task RunHttpAsync(HttpClient client, Action<bool, string> check)
    {
        var sample = await client.GetFromJsonAsync<XmlExchange>("api/serialization/xml/sample");
        check(sample?.Reference == "ACME-LOCAL-001", "HTTP XML sample is fictional and usable");
        using var response = await client.PostAsJsonAsync("api/serialization/xml/roundtrip", sample);
        var result = await response.Content.ReadFromJsonAsync<XmlRoundTripResult>();
        check(response.IsSuccessStatusCode && result?.Payload.Address?.City == sample?.Address?.City && result?.Xml.Contains("addr:Address") == true,
            "HTTP XML round trip returns XML and restored JSON");
        using var deserialize = await client.PostAsJsonAsync("api/serialization/xml/deserialize", new { xml = result!.Xml });
        check(deserialize.IsSuccessStatusCode, "HTTP XML deserialize accepts generated XML");
        using var invalid = await client.PostAsJsonAsync("api/serialization/xml/deserialize", new { xml = "<!DOCTYPE x><x/>" });
        check(invalid.StatusCode == HttpStatusCode.BadRequest, "HTTP invalid XML returns 400");
        using var invalidPayload = await client.PostAsJsonAsync("api/serialization/xml/roundtrip", new { reference = "", customer = "" });
        check(invalidPayload.StatusCode == HttpStatusCode.BadRequest, "HTTP empty required values return 400");
    }
}
