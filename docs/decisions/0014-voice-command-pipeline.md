# 0014. Voice command pipeline

Status: Proposed

## Context

Household members should be able to give simple commands by voice, such as turning a light on or off, scheduling something, or asking for a notification. Commands are spoken in Vietnamese in rooms with a microphone and speaker. Local speech recognition for Vietnamese is not yet measured on real rooms, and a cloud speech provider may be more accurate.

Voice audio is personal data. It can contain other people and background conversation, and a wake word can trigger by mistake. The [data policy](../../personal-ai-hub-technical-design.md) and [AGENTS.md](../../AGENTS.md) require a classification check and a recorded policy decision before any content leaves the home host.

## Decision

Proposed pipeline:

1. A wake word runs on the home network, so idle audio never leaves the house.
2. After the wake word, audio goes to a cloud speech-to-text provider, and only after a policy decision allows it for voice audio. Only the transcript is kept by the hub.
3. The hub matches the transcript against typed commands with deterministic rules. A match calls an allowlisted Home Assistant entity or service. No LLM is involved.
4. Free-form requests that do not match a rule go to the local model through the AI Gateway, with the transcript minimized and redacted first.
5. Sensitive actions (locks, doors, alarms, ovens, external messages, purchases) require confirmation on a phone or screen, never a spoken yes alone.
6. The reply is returned as text and spoken through text-to-speech on the room speaker.

## Consequences

- Vietnamese speech-to-text provider and microphone are chosen by measuring accuracy on recorded household commands, not by a single benchmark.
- Enabling the cloud speech route needs an explicit policy entry for voice audio and a classification decision. Both are open questions in [section 17](../../personal-ai-hub-technical-design.md#17-key-architecture-decisions).
- Light and other simple commands keep working when the cloud and local model are stopped, because they use rules and Home Assistant only.
- Voice is not an authentication method.
- The Model Router needs speech task types for speech-to-text and text-to-speech.
