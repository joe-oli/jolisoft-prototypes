# Cookie, OIDC, and custom-policy reference

Reviewed: 2026-12-28. This is a technique reference derived from selected local archive material, not a runnable authentication setup. The archive remains read-only; no provider was contacted and no policy was deployed.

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

## Reading the custom-policy layers

The reviewed XML set is a layered policy family, not five independent sign-in applications:

| Layer role | Observed purpose |
| --- | --- |
| Base 1 | Shared claim definitions and a large set of transformations, including comparisons/assertions, formatting/copying, collection operations, phone normalization, and JSON extraction. |
| Base 2 | Shared technical profiles and protocol definitions, with preconditions. |
| Base 3 | User journeys composed from orchestration steps such as provider selection, combined sign-in/sign-up, claim exchanges, subjourneys, and sending claims. |
| Extension | Application-specific technical profiles and provider integrations layered on the base policies. |
| Signing-key variant | A small variant that supplies signing-related profiles and exchanges; its presence alone does not prove a complete or deployable chain. |

The useful design technique is to separate reusable claims/transforms, protocol technical profiles, orchestration journeys, and application-specific extensions. A policy author can then follow a journey from its step, to its claims exchange, to the referenced technical profile and its input/output claims, while checking the inherited base chain.

Before treating any such policy as deployable, validate that the complete inheritance chain is compatible, every referenced policy/profile/transform/claim exists, protocol metadata and callbacks are correct, and key material is available through the intended secure deployment mechanism. Exercise the actual provider flow in an isolated test tenant and verify both successful and rejected journeys. XML well-formedness, node counts, and references in a source tree are not evidence of a successful sign-in or a safe production policy.

No tenant identifiers, policy IDs, endpoints, application IDs, key names, credentials, or business claim values from the archive are reproduced here. Any future example should use fictional ACME identities and non-routable `.invalid` endpoints, and should not include deployable key material.

## What the one-page OIDC PDF contributes

The PDF is a generic configuration overview. Its useful checklist is the purpose of authority, client ID, response type, requested scopes, callback and sign-out callback paths, token persistence, and claim-type mapping. It does not document a verified provider or successful sign-in.

Treat its code and values as illustrative only. In particular, its default challenge is set to the cookie handler even though an OIDC handler is registered by name; its token-persistence choice should not be enabled without a specific need. Do not reuse any sample authority, client ID, or client-secret value. Configure an explicit OIDC challenge scheme and source environment-specific settings securely.

## Boundaries and next work

This document preserves the selected concepts in fictional terms; it adds no authentication package, controller, route, provider configuration, or policy XML. The local claims/policy demo remains unchanged and must not be presented as real authentication. The next distinct archive-preservation slice is the authored-content adapter (player initialization, completion versus close, and print preparation), without copying training media or duplicating the existing DynamicQuestions handshake.

Review evidence and limits are recorded in [210](./210-remaining-archive-review.md), section 2. The selected source archive was inspected read-only and remains required; its remaining contents are not declared salvaged.
