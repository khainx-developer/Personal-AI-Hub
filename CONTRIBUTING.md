# Contributing

Thanks for looking. The project is in its design phase and is built in milestones, so please open an issue before starting a large change. That saves you from work that does not fit the plan.

## Report a bug or ask for a feature

Open a GitHub issue and pick a template. For a bug, give your OS, .NET and Node versions (once they apply), the command you ran and the output. Remove secrets and anything personal first: real names, addresses, device identifiers, account names and document contents. Security problems do not go in issues: see [SECURITY.md](SECURITY.md).

## Set up a development copy

Once Milestone 1 is in place you will need the .NET 10 SDK, Node.js 22 or newer, Docker and Git. The steps will be added to this section with the first runnable build; until then there is nothing to set up.

## Project structure

| Path | What it holds |
|---|---|
| `src/` | Production code: API, Application, Domain, Infrastructure, Worker and the feature modules |
| `web/` | React and TypeScript web app |
| `tests/` | Unit and integration tests |
| `docs/` | The implementation plan and `decisions/` (one ADR per file) |

The architecture rules are in [AGENTS.md](AGENTS.md), and the full design is in [the technical design](personal-ai-hub-technical-design.md).

## Send a pull request

1. Branch from `main`. Keep the change small and on one topic; do not refactor unrelated code.
2. Check [docs/plan.md](docs/plan.md) for the current milestone. Later-milestone features are not built early.
3. Write or extend a test, then the code. A bug fix starts with a failing test when practical.
4. Run the build, the tests and the format check, and fix every failure. Do not skip or delete a test to get green.
5. Update the `docs/plan.md` checkboxes, and add an ADR in `docs/decisions/` (`NNNN-title.md`) when you settle a design question.
6. Search your diff for real names, keys, URLs, device identifiers and personal data. Examples and tests use placeholders only.
7. Open the pull request and fill in the template. CI runs the build, tests and format check once it exists.

Commit messages are short imperative sentences.

## Conventions

The full rules are in [AGENTS.md](AGENTS.md). The ones people trip on:

- Dependency direction: Domain depends on nothing, Application depends on Domain, everything else inward. Modules reach each other only through their contracts.
- Every model call goes through the AI Gateway. Nothing calls a model runtime or vendor directly.
- Cloud use is checked against the data classification first. Personal data defaults to `private`.
- Background jobs are durable and idempotent: deterministic keys and upserts.
- Tools and automations that act on the world need an allowlist and explicit confirmation.
- No new infrastructure dependency, and no applied EF migration edited, unless it was agreed in an issue.

## AI-assisted contributions

Using an AI tool to write code or text is fine. You remain responsible for every line you submit.

- Say in the pull request description that AI helped, and which tool, in one line.
- Read, run and understand the change before you open the pull request. Do not submit output you could not explain in review.
- The rules in [AGENTS.md](AGENTS.md) apply to AI agents and to people alike.
- Do not paste secrets, personal data or private documents into an AI tool or into the pull request.

## Code of conduct

Participation is governed by the [Code of Conduct](CODE_OF_CONDUCT.md).

## License

By contributing you agree that your work is released under the [MIT License](LICENSE).
