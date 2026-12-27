# Security policy

## Supported versions

The project is pre-release and built in milestones ([docs/plan.md](docs/plan.md)). Fixes are made on `main` only.

## Reporting a vulnerability

Do not open a public issue for a vulnerability.

Use GitHub's private reporting: on the repository page, open the **Security** tab and choose **Report a vulnerability**. If that option is not shown, open a public issue that says only that you have a security report and asks for a private way to send it. Put no details in it. The maintainer will reply there.

Please include what you found, how to reproduce it, the commit, and your OS and runtime versions. Do not include real secrets, personal data or other people's documents.

This is a one-person project, so there is no guaranteed response time. Reports are read and answered as soon as the maintainer can.

## What is in scope

The platform holds private notes and documents and can act on a home, so the areas that matter most are:

- **Access control:** any way to reach the API or UI without signing in, or to exceed a user's rights.
- **Exposure:** any internal service reachable from outside the home network that the design says must stay private.
- **Cloud routing:** private or sensitive content sent to a cloud model when policy forbids it, or without redaction.
- **Secrets:** credentials, keys or tokens being logged, stored in source control, or sent to a model.
- **Tools and automation:** a model or ingested content causing a tool call, a home action or an external message without the required confirmation.
- **Prompt injection through content:** documents, web pages or notes that change tool use or policy.

Problems in the AI models, the vendors' services, Home Assistant, n8n or Paperless-ngx belong with their projects, although reports about how this platform uses them are welcome.
