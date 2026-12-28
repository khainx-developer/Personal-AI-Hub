# 0016. Logout and protected routes

Status: Accepted

## Context

[ADR 0015](0015-single-admin-login-in-memory-session.md) gave the web shell a single admin login with an in-memory session. It left out logout and any route that requires a session. This ADR adds both. It does not change ADR 0015.

## Decision

- `POST /api/auth/logout` removes the caller's session from the store and clears the `pah_session` cookie. It returns 204 whether or not a session was present, so it never reveals session state. It is not rate limited, and it logs "Admin logout" with no token.
- A `pah-session` authentication handler reads the `pah_session` cookie and succeeds when the store reports the token valid. `IsValid` renews the 8-hour sliding expiry, so a protected request counts as use. The challenge returns the same 401 problem body as `GET /api/auth/session`.
- A route opts in with `.RequireAuthorization()`. The default authorization policy requires the `pah-session` scheme. There is no fallback policy, so `/health/live`, `/health/ready` and the `/api/auth/*` routes stay open without any extra metadata.
- `UseAdminAuth` registers the rate limiter, authentication and authorization in that order, and `Program.cs` calls it.
- Sessions stay in memory, as in ADR 0015. A restart signs the admin out. The lifetime, session cap and rate-limit values are unchanged, and no setting is added.
- The web shell has one sign-out button. It returns to the login view only on a 204. On any other result it stays signed in and shows an error.

## Consequences

- No production route is protected yet, because no business route exists. Tests use a test-only protected route on a separate branch of the pipeline, and it does not ship.
- Logout needs no CSRF token because the cookie is `SameSite=Strict`.
- Multiple accounts, roles and lockout are still not covered.
