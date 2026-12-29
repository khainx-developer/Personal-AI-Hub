# Personal AI Hub

[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

A private, home-hosted platform that gives one person shared AI capabilities for their own knowledge, documents, smart home and automations, instead of a set of disconnected apps.

> **Status: design phase.** The architecture is written down; no runnable code exists yet. The build starts with [Milestone 1](docs/plan.md#milestone-1-core-infrastructure). Nothing here can be installed or run yet.

## What it is for

1. **Personal knowledge.** Capture, organise, connect and retrieve notes, bookmarks and learning records. Ask questions and get answers that cite the source.
2. **Document intelligence.** Ingest PDFs, scans and office files; OCR, classify, extract key dates and amounts, and ask questions with page references.
3. **Smart home.** Read and explain the state of Home Assistant devices, and run only approved, confirmed actions.
4. **AI automation.** Daily digests, document-triggered workflows and approval steps for anything consequential.

## Principles

- **Local-first.** Personal data and routine processing stay on the home host. Cloud models are used only when an explicit policy allows the content.
- **Hybrid AI.** Local models handle routine work; stronger cloud models are chosen per task, and routes are measured before they become defaults.
- **Source-grounded.** Answers point to the original note, document page or event. Generated summaries never replace the source.
- **Human approval.** Locks, doors, alarms, payments, external messages and access changes need explicit confirmation.
- **Modular monolith.** One ASP.NET Core application with clear module boundaries. Services are split only for a demonstrated reason.
- **Provider independence.** Models and vendors sit behind adapters and can be swapped without rewriting features.
- **Recoverable.** Databases, files, configuration and workflow definitions are backed up, and restores are tested.

## Planned architecture

```
Phone / laptop on the home network (or over VPN)
        |
  React web app  ->  ASP.NET Core API  ->  Knowledge / Documents / Automation modules
                              |
                    AI Gateway (policy, routing, usage)
                    |                     |
            Local models (Ollama)   Cloud models (only when allowed)
                              |
        PostgreSQL (source of truth) · Qdrant (vectors) · file storage
                              |
        Worker (ingestion, OCR, embedding, scheduled jobs)

Integrations behind adapters: Paperless-ngx (documents), n8n (workflows), Home Assistant (smart home)
```

Deployment is Docker Compose on one home host. No internal service is exposed to the public Internet; remote access goes through a VPN.

The full design, the roadmap and the decisions behind them are in [personal-ai-hub-technical-design.md](personal-ai-hub-technical-design.md).

## Documentation

- [Technical design](personal-ai-hub-technical-design.md): vision, architecture, data model, AI routing, security, roadmap.
- [Implementation plan](docs/plan.md): milestones, current focus, and task checkboxes.
- [Decisions log](docs/decisions/): one ADR per file.
- [Backup and restore](docs/backup-restore.md): what is backed up, retention, restore steps and the restore check.
- [AGENTS.md](AGENTS.md): guidance for AI coding agents working in this repository.
- [CONTRIBUTING.md](CONTRIBUTING.md): how to set up, test and send a pull request.
- [SECURITY.md](SECURITY.md) and [CODE_OF_CONDUCT.md](CODE_OF_CONDUCT.md).

## Getting started

There is nothing to run yet. When Milestone 1 lands, this section will list the prerequisites and the commands to start the Docker Compose stack and the API.

## Contributing

Bug reports and feature requests go in GitHub issues (templates are provided). Pull requests are welcome, but read [CONTRIBUTING.md](CONTRIBUTING.md) first: the project is small and early, so open an issue before a large change. Report security problems as described in [SECURITY.md](SECURITY.md). Participation follows the [Code of Conduct](CODE_OF_CONDUCT.md).

## License

[MIT](LICENSE).
