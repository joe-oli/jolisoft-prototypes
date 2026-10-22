using System.Xml.Schema;
using System.Xml.Serialization;

namespace Jolisoft.Demo.WebAPI.Models;

[XmlRoot("Exchange", Namespace = Namespace)]
[XmlType(Namespace = Namespace)]
public sealed class XmlExchange
{
    public const string Namespace = "urn:acme:exchange:v1";
    public const string AddressNamespace = "urn:acme:address:v1";

    [XmlElement(Form = XmlSchemaForm.Unqualified, Order = 0)]
    public string Reference { get; set; } = "";

    [XmlElement(Form = XmlSchemaForm.Unqualified, Order = 1)]
    public string Customer { get; set; } = "";

    [XmlElement(Namespace = AddressNamespace, IsNullable = true, Order = 2)]
    public XmlExchangeAddress? Address { get; set; }

    [XmlElement(Form = XmlSchemaForm.Unqualified, IsNullable = true, Order = 3)]
    public decimal? Amount { get; set; }

    // Null omits Note; empty string emits an empty Note element.
    [XmlElement(Form = XmlSchemaForm.Unqualified, Order = 4)]
    public string? Note { get; set; }
}

[XmlType(Namespace = XmlExchange.AddressNamespace)]
public sealed class XmlExchangeAddress
{
    [XmlElement(Form = XmlSchemaForm.Unqualified, Order = 0)]
    public string Street { get; set; } = "";

    [XmlElement(Form = XmlSchemaForm.Unqualified, Order = 1)]
    public string City { get; set; } = "";
}
