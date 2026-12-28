# 0015. Single admin login with an in-memory session

Status: Accepted

## Context

The web shell needs a login before it shows any navigation. This phase has one home user, and no user store, registration or password reset. The login is the only identity feature for now. The plan item "Authentication for the home user" stays open.

## Decision

- One admin account. The username and a password hash come from the environment variables `ADMIN_USERNAME` and `ADMIN_PASSWORD_HASH`. `.env.example` holds placeholders only.
- The hash format is `pbkdf2-sha256$iterations$salt$hash` with at least 600000 iterations, using built-in .NET types, so there is no new package. See [admin-password-hash.md](../admin-password-hash.md).
- `POST /api/auth/login` checks the credentials and returns 204 with an opaque random token in an `HttpOnly`, `SameSite=Strict` cookie named `pah_session` (`Secure` on HTTPS). Any failure returns 401 and takes the same verification work.
- Sessions live in memory on the API host, with an 8-hour sliding expiry and a cap on the number of sessions. A restart signs the admin out.
- The API host fails at startup, with a message naming the setting, when either variable is missing or the hash is malformed.
- `POST /api/auth/login` uses the built-in fixed-window rate limiter, keyed by client IP. The default is 5 attempts per minute (`AdminLoginRateLimit:PermitLimit` and `AdminLoginRateLimit:Window`). Requests over the limit get 429 with a problem body, and correct credentials are rejected too while the limit is active.
- `GET /api/auth/session` returns 204 when the `pah_session` cookie maps to a live session and 401 otherwise. It is the only route that checks the session so far.

## Consequences

- No database table, so there is nothing to back up for sessions.
- The rate limiter keys on the socket address and does not trust forwarded headers. Behind a reverse proxy, all clients share one bucket until a trusted-proxy setting is added.
- Lockout, logout and protected endpoints are not covered yet. They belong to the "Authentication for the home user" item.
- The web app sends the single login request with a hand-written type. This is a known exception to the generated-types rule until an API client exists.
