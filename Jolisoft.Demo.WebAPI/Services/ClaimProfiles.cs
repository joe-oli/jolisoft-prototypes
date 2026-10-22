using System.Net.Mail;
using System.Security.Claims;
using System.Text.Json;

namespace Jolisoft.Demo.WebAPI.Services;

public sealed record AcmeProfile(string PersonId, string FamilyName, string? GivenName, string Email, string OrganisationRegistration)
{
    public string DisplayName => GivenName == null ? FamilyName : $"{GivenName} {FamilyName}";
}

public sealed class ClaimProfileException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}

// Accepts supplied claims only. This does not authenticate a caller or validate a token.
public sealed class ClaimProfileNormalizer
{
    public const string BusinessClaim = "acme_business_authorisations";

    public AcmeProfile Normalize(IEnumerable<Claim> claims)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        var count = 0;
        foreach (var claim in claims)
        {
            if (++count > 32 || claim.Type.Length > 128 || claim.Value.Length > 8192)
                throw Error("claims_limit", "Claims exceed the local demonstration limits.");
            if (claim.Type is not ("family_name" or "given_name" or BusinessClaim)) continue;
            if (!values.TryAdd(claim.Type, claim.Value))
                throw Error("duplicate_claim", "A supported claim occurs more than once.");
        }
        if (!values.TryGetValue("family_name", out var family))
            throw Error("missing_family_name", "Family name is required.");
        family = Text(family, 100, "invalid_family_name");
        string? given = null;
        if (values.TryGetValue("given_name", out var suppliedGiven) && !string.IsNullOrWhiteSpace(suppliedGiven))
            given = Text(suppliedGiven, 100, "invalid_given_name");
        if (!values.TryGetValue(BusinessClaim, out var business))
            throw Error("missing_business_claim", "The fictional business-authorisation claim is required.");

        try
        {
            using var document = JsonDocument.Parse(business, new JsonDocumentOptions { MaxDepth = 8 });
            var root = document.RootElement;
            UniqueObject(root);
            var registration = ReadText(root, "subjectId", 64);
            if (!registration.StartsWith("ACME-LOCAL-", StringComparison.Ordinal) ||
                registration.Any(character => !char.IsAsciiLetterOrDigit(character) && character != '-'))
                throw Error("invalid_registration", "Use a fictional ACME-LOCAL organisation registration.");
            var email = ReadText(root, "email", 254);
            if (!MailAddress.TryCreate(email, out var address) || address.Address != email)
                throw Error("invalid_email", "A plain email address is required.");
            if (!root.TryGetProperty("attributes", out var attributes) || attributes.ValueKind != JsonValueKind.Array || attributes.GetArrayLength() > 16)
                throw Error("invalid_attributes", "Business attributes must be an array of at most 16 named values.");
            string? personId = null;
            foreach (var attribute in attributes.EnumerateArray())
            {
                UniqueObject(attribute);
                var name = ReadText(attribute, "name", 64);
                var value = ReadText(attribute, "value", 128);
                if (name != "person_id") continue;
                if (personId != null) throw Error("duplicate_person_id", "Person identifier occurs more than once.");
                personId = value;
            }
            if (personId == null) throw Error("missing_person_id", "A named person_id attribute is required.");
            return new(personId, family, given, email, registration);
        }
        catch (JsonException)
        {
            throw Error("invalid_business_json", "Business authorisation must contain valid, bounded JSON.");
        }
    }

    private static string ReadText(JsonElement owner, string name, int limit)
    {
        if (!owner.TryGetProperty(name, out var property) || property.ValueKind != JsonValueKind.String)
            throw Error("invalid_business_shape", "Required business fields must be strings.");
        return Text(property.GetString()!, limit, "invalid_business_value");
    }

    private static string Text(string value, int limit, string code)
    {
        var trimmed = value.Trim();
        if (trimmed.Length == 0 || trimmed.Length > limit || value.Any(char.IsControl))
            throw Error(code, "A required text value is empty, too long or contains control characters.");
        return trimmed;
    }

    private static void UniqueObject(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Object)
            throw Error("invalid_business_shape", "Business data and attribute entries must be JSON objects.");
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in value.EnumerateObject())
            if (!names.Add(property.Name)) throw Error("duplicate_json_property", "Business data contains a duplicate JSON property.");
    }

    private static ClaimProfileException Error(string code, string message) => new(code, message);
}

public sealed record AcmeOrganisation(string Registration, string Name, bool Active);
public interface IOrganisationDirectory
{
    AcmeOrganisation? FindByRegistration(string registration);
}

public sealed class FixtureOrganisationDirectory : IOrganisationDirectory
{
    public AcmeOrganisation? FindByRegistration(string registration) => registration switch
    {
        "ACME-LOCAL-001" => new(registration, "ACME Example Organisation", true),
        "ACME-LOCAL-002" => new(registration, "ACME Inactive Organisation", false),
        _ => null
    };
}

public sealed record ResolvedAcmeProfile(AcmeProfile Profile, AcmeOrganisation Organisation);

// Resolves a profile against local data. It deliberately creates no ClaimsIdentity,
// cookie, JWT, contact, organisation or authentication ticket.
public sealed class ClaimProfileResolver(ClaimProfileNormalizer normalizer, IOrganisationDirectory organisations)
{
    public ResolvedAcmeProfile Resolve(IEnumerable<Claim> claims)
    {
        var profile = normalizer.Normalize(claims);
        var organisation = organisations.FindByRegistration(profile.OrganisationRegistration)
            ?? throw new ClaimProfileException("organisation_not_found", "No local organisation matches the supplied registration.");
        if (!organisation.Active)
            throw new ClaimProfileException("organisation_inactive", "The local organisation is inactive.");
        return new(profile, organisation);
    }
}
