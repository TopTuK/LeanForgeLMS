# Lean Forge LMS

[![Backend Tests](https://github.com/TopTuK/LeanForgeLMS/actions/workflows/tests.yml/badge.svg)](https://github.com/TopTuK/LeanForgeLMS/actions/workflows/tests.yml)
[![Webapp Tests](https://github.com/TopTuK/LeanForgeLMS/actions/workflows/webapp-tests.yml/badge.svg)](https://github.com/TopTuK/LeanForgeLMS/actions/workflows/webapp-tests.yml)

## What it is

Lean Forge LMS is a **full-fledged Learning Management System for small and medium schools**.
It covers the day-to-day work of running a school online: instructors author courses, students
learn and track progress, and staff organise groups, lectures, and payments. Schools can
**customize it to fit how they teach** — course structure, enrollment rules, branding, and
deployment are all under your control, and contributions that extend it further are welcome.

Instructors author courses as chapters and lessons built from ordered rich-text, image, video,
audio, quiz and file blocks, with cover art and a publish workflow. Course authors can also
edit those courses from Claude, Cursor or VS Code: the client signs in with the author's
school account (OAuth) and receives the `courses:read` and `courses:write` scopes. Setup is
in [`mcp.md`](./mcp.md). Students browse a catalog,
enroll (free or paid), work through lessons, pass quizzes, and track their progress. Enrolled
students can also **download a course as a PDF** for offline reading: a cover page, a clickable
table of contents, and every lesson's text and images. An admin
area manages users, courses, categories, promo codes, and payment reporting, while a runtime
**feature flag** turns student self-enrollment on or off without a redeploy. Courses can also
be marked **private**, in which case only an admin enrolls students.

For live, cohort-style teaching, a course's creator and its assigned instructors can organise
enrolled students into **student groups** (a student may belong to several groups of one
course) and schedule **online lectures** for them. Each lecture has a date and time, a duration
and a link to an external meeting (Zoom, Telemost, etc.), and can be edited or cancelled.
Students get a **Schedule** page with a one-click *Join* button that opens 15 minutes before the
start, plus a **Groups** page. Every group has a **real-time chat** (SignalR) shared by its
students and the course's teaching staff, with unread badges and moderation by staff. Access
follows the enrollment: a student whose enrollment ends loses access to the group, its schedule
and its chat automatically.

It is built on **.NET 10** and a **Vue 3** SPA. The backend runs
as four independently deployable processes — one public API/BFF plus three internal gRPC
services (identity, courses, payments) — plus `LF.McpServer`, the public MCP endpoint for
course authoring. They share one PostgreSQL database and one MinIO object
store. `LF.McpServer` itself has no database or file storage; it calls the course service. Paid enrollment goes through **Robokassa** hosted checkout, and runtime feature flags
come from **Unleash**. Course PDFs are generated server-side with **QuestPDF** (Community
license — free for organisations under $1M annual revenue). Usage statistics go to
**Google Analytics 4**, only with the visitor's consent. Local development is orchestrated
with **.NET Aspire**; production is plain **Docker Compose**.

## Author & deployment

Built by **[Sergey Sidorov](https://s-sidorov.ru)**.

Production: **<https://lms.s-sidorov.ru>**

## Architecture

Four ASP.NET Core processes (`LF.WebApi` public + `LF.IdentityService` / `LF.CourseService` /
`LF.PaymentService` internal-only gRPC), plus `LF.McpServer` (public MCP at `/mcp`, tokens
issued by OpenIddict in `LF.WebApi`), a Vue 3 SPA served by `LF.WebApi`, one PostgreSQL
database, and MinIO for blobs. Each service is the single owner of its slice of the domain
and is reached only through its gRPC contract; inside each, code follows Clean Architecture
with dependencies pointing inward. Connecting a client and deploying the MCP host:
[`mcp.md`](./mcp.md).

**Full architecture — service topology, auth flow, domain model, payments, deployment:
[`Architecture.md`](./Architecture.md).**

## Quick start

### Prerequisites

- .NET 10 SDK
- Aspire CLI 17 (`dotnet tool install -g Aspire.Cli`) — the AppHost takes the dashboard and DCP
  from the CLI bundle, so the CLI is needed to build the AppHost, not only to run it
- Node.js 22.22+ (or 24.15+)
- Docker (for the Aspire-managed Postgres/MinIO containers, or for `docker-compose.yml`)

Feature flags are optional locally: with no Unleash key every flag reads as **off**, which
means self-enrollment is blocked. To exercise it, set the client API token once —
`dotnet user-secrets set UNLEASH_API_KEY "<token>" --project LeanForgeLMS.AppHost` (Aspire) or
`dotnet user-secrets set "Unleash:ApiKey" "<token>" --project LF.WebApi` (standalone).

### Run everything via Aspire

```bash
dotnet run --project LeanForgeLMS.AppHost
```

This starts Postgres, MinIO, the Vite dev server, and all four .NET hosts, wires connection
strings and service discovery between them, and opens the Aspire dashboard.

> A known health-probe interaction can make `lf-webapi` hang on startup. Workarounds (the
> `payment-check` launch profile, or running services standalone) are in
> [`Architecture.md`](./Architecture.md#local-development).

### Build & test

```bash
dotnet build LeanForgeLMS.slnx
dotnet test
cd lf.webapp && npm run lint && npm test
```

## Usage analytics

The SPA reports usage to Google Analytics 4 (`G-KZGF9HH7RL`) via `vue-gtag`, wrapped in
[`lf.webapp/src/lib/analytics.js`](./lf.webapp/src/lib/analytics.js):

- **Opt-in only.** Nothing loads until the visitor accepts the cookie banner; the choice can be
  changed on `/cookies`. Declining never loads gtag.js.
- **Production builds only.** `npm run dev` and tests never send hits.
- **Privacy.** Page views keep only the path plus `utm_*`/`gclid` (payment and redirect query
  params are stripped). No user id, email or name is sent — only a `role` user property.
- **Tracked events.** `login_start` / `login`, `logout`, `enroll_course`, `begin_checkout`,
  `purchase`, `payment_failed`, `lesson_complete`, `course_complete`, `quiz_submit`,
  `question_ask`, `course_pdf_download`, plus a `page_view` per route change.
- **CSP.** The production Content-Security-Policy in `LF.WebApi/Program.cs` allows
  `www.googletagmanager.com` scripts and the Google Analytics collection hosts.

In the GA4 property, turn off *Enhanced measurement → Page views → page changes based on
browser history events* (the SPA already sends route page views), and mark `purchase`,
`enroll_course` and `lesson_complete` as key events.

## Production deployment

**Step-by-step instructions — server prep, secrets, feature flags, verification, rollback and
troubleshooting: [`DeploymentGuide.md`](./DeploymentGuide.md).** The summary below is the
short version.

Production deploys via the **Manual deploy production** GitHub Actions workflow
([`.github/workflows/deploy-production.yml`](./.github/workflows/deploy-production.yml)):
Actions tab → *Manual deploy production* → *Run workflow*. It runs the test suites, builds
and pushes the service images to GHCR (`ghcr.io/toptuk/leanforgelms/{webapi,identityservice,courseservice,paymentservice,notificationservice,mcpserver}`),
then SSHs to the PROD server, copies `docker-compose.production.yml`, and runs
`docker compose pull && up -d`.

Required repo secrets: `TOKEN` (GHCR PAT with `write:packages`), `PRODUCTION_SSH_HOST`,
`PRODUCTION_SSH_USERNAME`, `PRODUCTION_SSH_KEY`. One-time server prep: create
`/home/toptuk/leanforgelms/` and place a filled `.env` there (from `.env.example`). TLS and
routing are handled by the shared `nginx-proxy` on the external `pmi_network` — `lf-webapi`
joins that network and advertises itself via `VIRTUAL_HOST` (default `lms.s-sidorov.ru`,
override with `WEBAPI_VIRTUAL_HOST` in `.env`). The only host binding is a loopback debug
port (`127.0.0.1:8085` → 8080, override with `WEBAPI_HOST_PORT`).

First-time server setup or manual fallback (builds images on the server):

```bash
cp .env.example .env   # fill in POSTGRES_PASSWORD, MINIO_ROOT_USER/PASSWORD, DefaultAuth__JwtKey,
                       # PmiAuth__*, GoogleAuth__*, YandexAuth__*, VkIdAuth__*, Robokassa__*, Unleash__ApiKey
                       # — SENTRY_DSN is optional
docker compose up --build
```

The compose topology (six services, two networks, why only `lf-webapi` is exposed) is in
[`Architecture.md`](./Architecture.md#deployment-topology-docker-compose); the full
environment-variable reference is in [`DeploymentGuide.md`](./DeploymentGuide.md#3-environment-variables).

## Contributing

**Contributions are welcome.** Bug reports, documentation, translations, and pull requests
that make the LMS more useful for schools are all appreciated.

Architecture rules, anti-patterns, and detailed conventions (Clean Architecture layering,
Minimal API endpoint groups, gRPC contract-change discipline, auth-wiring cautions) live in
[`CLAUDE.md`](./CLAUDE.md).
