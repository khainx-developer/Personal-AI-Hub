## What and why

<!-- One or two sentences. Link the issue, for example "Closes #123". -->

## Checklist

- [ ] Build, tests and format check pass (commands in CONTRIBUTING.md), or this is a docs-only change
- [ ] A test covers the change (a new tool or endpoint has a test proving it calls the application layer and enforces its policy and confirmation rules)
- [ ] Dependency direction holds (Domain depends on nothing; modules use each other's contracts only)
- [ ] Every model call goes through the AI Gateway, and cloud use is checked against the data classification
- [ ] Every new record carries its source reference and classification; generated output is stored separately from source content
- [ ] No new infrastructure dependency, and no applied EF migration edited, unless agreed in an issue
- [ ] `docs/plan.md` checkboxes and `docs/decisions/` updated where touched
- [ ] No secrets, personal data, real device identifiers or private documents in the diff
- [ ] If AI helped write this, I named the tool above and I have read and run the change
