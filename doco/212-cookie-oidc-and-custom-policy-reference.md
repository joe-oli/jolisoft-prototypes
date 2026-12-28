# Cookie, OIDC, and custom-policy reference

Reviewed: 2026-12-28. This is a standalone summary of a previous review of authentication examples, not a runnable sign-in setup. The source files used for that review are not required to read this document and are not assumed to remain available. No provider was contacted and no policy was deployed.

## Cookie and OpenID Connect event flow

The reviewed MVC startup registers both cookie and OpenID Connect handlers, runs authentication middleware, and protects API controllers. Its event callbacks illustrate several distinct stages:

1. `OnTokenValidated` maps identity information after the OIDC handler validates a token.
2. `OnTicketReceived` adjusts the principal before the authentication ticket is issued.
3. `OnAuthenticationFailed` handles a failed remote authentication response.
4. Cookie events can validate an existing principal and choose whether an unauthenticated browser request redirects or an API request receives an HTTP status.

The historical startup sets cookie authentication as the default challenge scheme while registering a named OIDC handler. That is not a reliable way to initiate an OIDC challenge: configure the intended challenge scheme explicitly. The source also performs hand-written raw-token parsing, nested business-claim indexing, external CRM calls, profile/contact creation, and personal-data logging in `OnTokenValidated`. These are observations, not patterns to copy.

Use the event boundaries deliberately:

| Event or stage | Suitable bounded responsibility | Avoid |
| --- | --- | --- |
| OIDC token validation | Normalize claims from the handler's validated principal into a typed application profile. | Re-reading the raw JWT as a substitute for validation; unchecked claim indexing; external writes or directory calls in the callback. |
| Ticket received | Final, local principal checks or small claim adjustments before ticket issuance. | Replacing framework subject claims without a documented stable-ID mapping. |
| Authentication failure | Log a correlation ID and safe error category; send the user to a fixed, local error route when appropriate. | Logging raw tokens, claim payloads, PII, or returning exception details to the browser. |
| Cookie validation | Revalidate or reject a principal when a bounded policy requires it. | Expensive remote work on every request or silently accepting validation failures. |
| Login redirect | Challenge the configured OIDC scheme for browser navigation; return 401 for API requests that must not become HTML redirects. | Treating authentication failure (401) as an authorization denial (403), or redirecting API clients to an interactive login page. |

Keep authentication, profile normalization, and authorization as separate steps. The local profile and fixture policy example in [211](./211-local-claims-and-authorization.md) demonstrates parsing and 401/403 policy outcomes without authenticating a real caller; it does not configure OIDC.

For a real integration, rely on the OIDC handler for state, nonce, signature, issuer, and audience validation. Read claims from its validated principal, then apply explicit shape/size checks before profile mapping. Prefer deterministic local work in callbacks; put external profile resolution behind a service with explicit timeouts and failure behavior, outside token-validation event code. Do not log tokens or personal claims. Persist tokens only when the application has a concrete need and a defined protection/retention policy; keep any client secret in a secret provider, never in source or checked-in settings. Set challenge scheme, callback paths, cookie flags, lifetimes, and API-versus-browser behavior intentionally for the actual deployment.

## What the historical sign-in policy set described

The historical material described a layered set of Azure AD B2C custom policies. These XML settings define sign-in steps and how identity information is passed between them; they are not five separate applications. This summary stands on its own and does not rely on the original XML files being present.

| Layer role | Observed purpose |
| --- | --- |
| Base 1 | Shared claim definitions and a large set of transformations, including comparisons/assertions, formatting/copying, collection operations, phone normalization, and JSON extraction. |
| Base 2 | Shared technical profiles and protocol definitions, with preconditions. |
| Base 3 | User journeys composed from orchestration steps such as provider selection, combined sign-in/sign-up, claim exchanges, subjourneys, and sending claims. |
| Extension | Application-specific technical profiles and provider integrations layered on the base policies. |
| Signing-key variant | A small variant that supplies signing-related profiles and exchanges; its presence alone does not prove a complete or deployable chain. |

The useful design idea is to separate reusable identity-data rules, sign-in connection settings, the ordered sign-in steps, and application-specific settings. A reviewer can follow each sign-in step to the connection settings and identity data it uses, while checking how the shared policy layers fit together.

Before treating a policy like this as deployable, check that all layers and references fit together, the sign-in connections and return addresses are correct, and signing keys are supplied securely. Test successful and rejected sign-ins in an isolated provider account. A structural review of XML alone does not prove that sign-in works or is safe for production.

No tenant identifiers, policy IDs, endpoints, application IDs, key names, credentials, or business claim values from the archive are reproduced here. Any future example should use fictional ACME identities and non-routable `.invalid` endpoints, and should not include deployable key material.


## Scope and status

This document preserves the selected concepts in fictional terms; it adds no authentication package, controller, route, provider configuration, or policy XML. The local claims/policy demo remains unchanged and must not be presented as real authentication. The online training course and CRM flow is documented separately in [213](./213-online-training-course-integration.md). No further authentication or policy work is planned for this repository.

Review evidence and limits are recorded in [210](./210-remaining-archive-review.md), section 1. This summary records an earlier read-only review and does not require the original source files to be available.
