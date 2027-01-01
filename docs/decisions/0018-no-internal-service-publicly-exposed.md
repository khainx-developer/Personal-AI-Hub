# 0018. No internal service is publicly exposed

Status: Accepted

## Context

Milestone 1 acceptance says no internal service is publicly exposed. The design puts remote access behind a VPN, and [ADR 0013](0013-docker-compose-deployment.md) runs everything in Docker Compose. [ADR 0017](0017-ai-gateway-and-local-chat-route.md) added an opt-in override that publishes Ollama on the host loopback. The criterion needs a definition and a check that fails when it is broken.

## Decision

- "Publicly exposed" means either of these for a service in the rendered Compose stack: any host-published port, or membership in any network that is not `internal: true`. `network_mode: host` is also a violation.
- Exactly two exceptions exist, both for `ollama`, and both only while `deploy/compose/dev.ollama-port.compose.yml` is used with `core.compose.yml`:
  1. The loopback port `127.0.0.1:11434` to `11434/tcp`.
  2. Outbound internet through the non-internal `access` network, with `OLLAMA_NO_CLOUD=1` set so Ollama does not request cloud model details.
- `access` is needed because the published port does not work from a container attached only to the internal `backend` network (see ADR 0017 for the tests). The exception therefore gives Ollama outbound internet while the override is on. It is not a "no outbound access" or "fully internal" setup.
- `core.compose.yml` alone publishes no ports and puts every service on `backend`, which is internal.
- The allowlist lives in `ComposeExposureRules.Default`. `api` and `web` get no entry. A new entry needs a human edit of the allowlist and a change to this ADR.
- The test `ComposeExposureTests` (`tests/PersonalAIHub.Infrastructure.Tests/Deploy/`) renders both file sets with `docker compose config --format json` and fails on any violation. If Docker or the Compose plugin cannot run, the real-file tests fail with a "could not run" message. They do not skip.

## Consequences

- `dotnet test` catches a new published port or a new non-internal network before it ships.
- Adding the API or web container to Compose needs an internal network or an ADR change.
- The check covers the two Compose files only. Host firewall and VPN setup are outside it.
