using System.Security.Claims;
using System.Text.Json;
using Jolisoft.Demo.WebAPI.Services;

internal static class ClaimProfileChecks
{
    public static void Run(Action<bool, string> check)
    {
        var normalizer = new ClaimProfileNormalizer();
        var directory = new FixtureOrganisationDirectory();
        var resolver = new ClaimProfileResolver(normalizer, directory);
        string Business(string registration = "ACME-LOCAL-001", string email = "riley@example.test") => JsonSerializer.Serialize(new
        {
            subjectId = registration, email,
            attributes = new[] { new { name = "unrelated", value = "first item" }, new { name = "person_id", value = "ACME-PERSON-001" } }
        });
        Claim[] Claims(string? business = null, string? given = " Riley ") =>
            given == null
                ? [new("family_name", " Example "), new(ClaimProfileNormalizer.BusinessClaim, business ?? Business())]
                : [new("given_name", given), new("family_name", " Example "), new(ClaimProfileNormalizer.BusinessClaim, business ?? Business())];

        void Reject(Action action, string code, string description)
        {
            try { action(); throw new Exception($"Expected {code}"); }
            catch (ClaimProfileException error)
            {
                check(error.Code == code && !error.Message.Contains("riley@example.test") && !error.Message.Contains("ACME-PERSON-001"), description);
            }
        }

        var resolved = resolver.Resolve(Claims());
        check(resolved.Profile.PersonId == "ACME-PERSON-001" && resolved.Profile.DisplayName == "Riley Example" &&
            resolved.Profile.Email == "riley@example.test" && resolved.Organisation.Active,
            "Claims normalize whitespace and resolve a fictional active organisation");
        check(resolved.Profile.PersonId != "first item", "Person identifier is selected by attribute name, not array position");
        check(normalizer.Normalize(Claims(given: null)).GivenName == null && normalizer.Normalize(Claims(given: null)).DisplayName == "Example",
            "Missing optional given name preserves a family-name display");
        check(normalizer.Normalize(Claims(given: "   ")).GivenName == null, "Blank optional given name normalizes to null");
        check(normalizer.Normalize(Claims().Reverse()).PersonId == resolved.Profile.PersonId, "Claim order does not change the profile");
        check(normalizer.Normalize(Claims().Append(new Claim("role", "Administrator"))).PersonId == resolved.Profile.PersonId,
            "Unrelated role claim grants no profile capability");
        Reject(() => normalizer.Normalize([]), "missing_family_name", "Missing required family name rejected");
        Reject(() => normalizer.Normalize([new("family_name", "Example")]), "missing_business_claim", "Missing business claim rejected");
        Reject(() => normalizer.Normalize(Claims().Append(new Claim("family_name", "Different"))), "duplicate_claim", "Duplicate relevant claims rejected instead of selecting one");
        Reject(() => normalizer.Normalize(Claims().Append(new Claim(ClaimProfileNormalizer.BusinessClaim, Business()))), "duplicate_claim", "Duplicate business claim rejected");
        Reject(() => normalizer.Normalize(Claims(given: "Ri\nley")), "invalid_given_name", "Control characters in names rejected");
        Reject(() => normalizer.Normalize(Claims(given: new string('x', 101))), "invalid_given_name", "Name length bounded");
        Reject(() => normalizer.Normalize(Claims("{")), "invalid_business_json", "Malformed nested business JSON rejected");
        Reject(() => normalizer.Normalize(Claims("[]")), "invalid_business_shape", "Non-object business JSON rejected");
        Reject(() => normalizer.Normalize(Claims("{\"subjectId\":123}")), "invalid_business_shape", "Non-string required business field rejected");
        Reject(() => normalizer.Normalize(Claims(Business().Replace("\"attributes\":[", "\"attributes\":\"unsupported\",\"unused\":["))), "invalid_attributes", "Unsupported attributes shape rejected");
        Reject(() => normalizer.Normalize(Claims(Business().Replace("person_id", "other_id"))), "missing_person_id", "Missing named person identifier rejected");
        Reject(() => normalizer.Normalize(Claims(Business().Replace("unrelated", "person_id"))), "duplicate_person_id", "Ambiguous person identifiers rejected");
        Reject(() => normalizer.Normalize(Claims(Business().Replace("\"subjectId\":", "\"subjectId\":\"ACME-LOCAL-999\",\"subjectId\":"))), "duplicate_json_property", "Duplicate JSON field rejected");
        Reject(() => normalizer.Normalize(Claims(Business("REAL-123"))), "invalid_registration", "Registration constrained to fictional ACME format");
        Reject(() => normalizer.Normalize(Claims(Business(email: "Riley <riley@example.test>"))), "invalid_email", "Display-name email syntax rejected");
        Reject(() => normalizer.Normalize(Claims(Business(email: "not-an-email"))), "invalid_email", "Invalid email rejected");
        Reject(() => resolver.Resolve(Claims(Business("ACME-LOCAL-999"))), "organisation_not_found", "Missing organisation fails explicitly without creating one");
        Reject(() => resolver.Resolve(Claims(Business("ACME-LOCAL-002"))), "organisation_inactive", "Inactive organisation rejected after parsing");
        Reject(() => normalizer.Normalize(Claims(new string('x', 8193))), "claims_limit", "Nested claim size bounded");
        Reject(() => normalizer.Normalize(Enumerable.Range(0, 33).Select(i => new Claim("unrelated", i.ToString()))), "claims_limit", "Total claim count bounded");
        check(directory.FindByRegistration("ACME-LOCAL-001")!.Name == "ACME Example Organisation" && directory.FindByRegistration("acme-local-001") == null,
            "Fixture lookup is exact and deterministic");
        check(!new ClaimsIdentity(Claims()).IsAuthenticated && !new ClaimsIdentity().IsAuthenticated,
            "Supplied fixture claims are not treated as authenticated identities");
    }
}
