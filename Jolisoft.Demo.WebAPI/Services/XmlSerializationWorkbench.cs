using System.Text;
using System.Xml;
using System.Xml.Linq;
using System.Xml.Serialization;
using Jolisoft.Demo.WebAPI.Models;

namespace Jolisoft.Demo.WebAPI.Services;

public sealed record XmlRoundTripResult(string Xml, XmlExchange Payload);

public sealed class XmlSerializationWorkbench
{
    public const int MaxXmlCharacters = 65536;
    private static readonly XmlSerializer Serializer = new(typeof(XmlExchange));

    public static XmlExchange Sample() => new()
    {
        Reference = "ACME-LOCAL-001", Customer = "ACME Example Customer",
        Address = new() { Street = "12 Example Street", City = "Exampleville" },
        Amount = 125.50m, Note = "Fictional local serialization example."
    };

    public XmlRoundTripResult RoundTrip(XmlExchange payload)
    {
        var xml = Serialize(payload);
        return new(xml, Deserialize(xml));
    }

    public string Serialize(XmlExchange payload)
    {
        Validate(payload);
        var namespaces = new XmlSerializerNamespaces();
        namespaces.Add("acme", XmlExchange.Namespace);
        namespaces.Add("addr", XmlExchange.AddressNamespace);
        namespaces.Add("xsi", "http://www.w3.org/2001/XMLSchema-instance");
        var text = new StringBuilder();
        using (var writer = XmlWriter.Create(text, new XmlWriterSettings { Indent = true, OmitXmlDeclaration = true }))
            Serializer.Serialize(writer, payload, namespaces);
        return text.ToString();
    }

    public XmlExchange Deserialize(string xml)
    {
        if (string.IsNullOrWhiteSpace(xml) || xml.Length > MaxXmlCharacters)
            throw new ArgumentException("Supply XML containing at most 65,536 characters.");
        try
        {
            using var input = new StringReader(xml);
            using var reader = XmlReader.Create(input, new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null,
                MaxCharactersInDocument = MaxXmlCharacters
            });
            var document = XDocument.Load(reader);
            // XmlSerializer can silently ignore attributes on scalar elements.
            // Check the bounded document explicitly before materialization.
            XNamespace xsi = "http://www.w3.org/2001/XMLSchema-instance";
            foreach (var element in document.Descendants())
                foreach (var attribute in element.Attributes())
                    if (!attribute.IsNamespaceDeclaration && !(attribute.Name == xsi + "nil" &&
                        (element.Name == XName.Get("Address", XmlExchange.AddressNamespace) || element.Name == XName.Get("Amount"))))
                        throw new ArgumentException("Unexpected XML attribute.");
            var events = new XmlDeserializationEvents
            {
                OnUnknownElement = (_, _) => throw new InvalidOperationException("Unexpected XML element or element order."),
                OnUnknownAttribute = (_, _) => throw new InvalidOperationException("Unexpected XML attribute.")
            };
            using var documentReader = document.CreateReader();
            var payload = (XmlExchange?)Serializer.Deserialize(documentReader, events)
                ?? throw new ArgumentException("An Exchange document is required.");
            Validate(payload);
            return payload;
        }
        catch (Exception error) when (error is XmlException or InvalidOperationException)
        {
            throw new ArgumentException("XML does not match the ACME exchange format. Check namespaces, element order and values; DTDs are prohibited.");
        }
    }

    private static void Validate(XmlExchange payload)
    {
        var address = payload.Address;
        if (string.IsNullOrWhiteSpace(payload.Reference) || payload.Reference.Length > 100 ||
            string.IsNullOrWhiteSpace(payload.Customer) || payload.Customer.Length > 200 ||
            payload.Note?.Length > 2000 || (address != null &&
            (address.Street == null || address.City == null || address.Street.Length > 200 || address.City.Length > 100)))
            throw new ArgumentException("Reference and Customer are required (100/200 characters). Address Street/City allow 200/100 characters; Note allows 2,000.");
        foreach (var value in new[] { payload.Reference, payload.Customer, payload.Note, payload.Address?.Street, payload.Address?.City })
        {
            if (value == null) continue;
            try { XmlConvert.VerifyXmlChars(value); }
            catch (XmlException) { throw new ArgumentException("Text contains characters that XML cannot represent."); }
        }
    }
}
