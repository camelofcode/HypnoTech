# HypnoTech

[![CI](https://github.com/camelofdoom/HypnoTech/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/camelofdoom/HypnoTech/actions/workflows/ci.yml)

HypnoTech is a modular ASP.NET Core engine for content-managed websites. It combines
a convention-driven CMS with reusable Common, Ecommerce, Media, Frontend, and swappable
persistence components. It is aimed at developers building bespoke, content-heavy sites that need
an editable admin application without surrendering control of the public website's
models, rendering, or data-access design.

## Features

- Dynamic CMS controllers, forms, tables, validation, uploads and model registration
- Account, authentication, email, configuration, navigation and logging components
- Ecommerce administration, promotions, tracked delivery, embedded Stripe Checkout
  and legacy PayPal
- Media models, administration and frontend player support
- Swappable repository contracts with MongoDB and driver-free EF Core implementations
- Thin PostgreSQL and SQL Server adapters that install only the selected driver
- Self-hosted frontend assets with reproducible npm-based bundle generation

## Status

[1.2.0-rc.3](docs/releases/v1.2.0-rc.3.md) is a release candidate for testing.
Stripe return pages can show the buyer's saved order. Checkout requests one
initial delivery quote, including when the shop preselects a country.
Try the [Stripe sandbox checkout](examples/README.md#try-stripe-in-the-sandbox)
and [promotion editor](examples/README.md#promotions) in Lantern House. Review
the [database changes](docs/compatibility.md#payment-provider-configuration)
before upgrading Admin and Website, even if you keep Stripe and promotions disabled.

[1.1.3](docs/releases/v1.1.3.md) remains the stable release. It fixes email
delivery for SMTP providers that require STARTTLS or a custom port. See the
[upgrade notes](docs/compatibility.md#smtp-settings) before updating a relational host.

Version 1.1 adds shared EF Core 10 implementations plus thin PostgreSQL and SQL Server
adapters. Both real databases pass the inherited CMS, Common, Ecommerce, Media, and
startup lifecycle contracts. The public example can run against any of the three
providers while keeping its Admin write model independent from its Website read model.

See [docs/architecture.md](docs/architecture.md) for the design,
[docs/compatibility.md](docs/compatibility.md) for tested versions,
[docs/persistence-contracts.md](docs/persistence-contracts.md) for interchangeable
database-provider behaviour,
[docs/entity-framework-core.md](docs/entity-framework-core.md) for relational setup,
migrations, and provider packaging, and
[docs/limitations.md](docs/limitations.md) for intentionally unsupported or deferred
areas. The automated gates are described in [docs/ci.md](docs/ci.md) and
[docs/code-quality.md](docs/code-quality.md).
The completed public-readiness programme is retained in the
[documentation archive](docs/archive/public-readiness-plan.md).

## Lantern House example

The repository includes an entirely fictional arts-venue site demonstrating the
generated CMS, partial-page navigation, persistent audio player, Media, Ecommerce,
uploads, responsive rendering, and the deliberate Admin/Website boundary.

![Lantern House public website](docs/images/lantern-house-website.png)

![Lantern House generated Articles CMS](docs/images/lantern-house-admin.png)

See the [example guide](examples/README.md) for the one-command Podman launcher,
development login, feature inventory, and browser journeys.

## Build from a fresh clone

Prerequisites:

- a .NET 10 SDK compatible with `global.json`;
- Node.js 22 or newer and npm 11.16.0 for rebuilding frontend assets.
- Docker or Podman with its Docker-compatible API socket for database integration tests.

```bash
dotnet restore HypnoTech.slnx -m:1
dotnet build HypnoTech.slnx -c Release --no-restore -m:1
dotnet format HypnoTech.slnx --no-restore --verify-no-changes --verbosity minimal
npm ci
npm run check:frontend
./tests/run-end-to-end.sh
./tests/run-solution-tests.sh --no-build
```

Generated frontend assets are committed, so normal .NET consumers do not need npm.
Use npm when changing frontend source or verifying that committed bundles are current:

```bash
npm run build:frontend
npm run check:frontend
```

The unit, architecture, MongoDB, PostgreSQL, and SQL Server suites are under `tests/`. The
MongoDB suite runs the same repository contracts against the two supported versions,
8.0.32 and 9.0.8. Podman setup, focused commands, and coverage
instructions are in [`tests/README.md`](tests/README.md). The runnable original
[`Lantern House example`](examples/README.md) demonstrates the CMS, Media, Ecommerce,
Frontend, and MongoDB modules. Its focused Playwright suite runs with
`./tests/run-end-to-end.sh`.

Repository-wide instructions for coding agents are in [AGENTS.md](AGENTS.md). The
workflow-backed authoring and verification skills under [`.agents/skills/`](.agents/skills/)
capture the compatibility, async, testing, external-HTTP, and validation conventions
used while preparing the engine for release.

Publishing a GitHub Release builds all runtime packages at the version in the tag.
The 1.2 packages use the `camelofdoom` GitHub Packages feed. Existing 1.1 packages
remain under `camelofcode`. See the [NuGet feed and release instructions](docs/nuget-packaging-plan.md).

## Repository layout

Source projects are grouped physically by functional area:

- `src/Cms/` — dynamic CMS, contracts, MongoDB/EF implementations, and frontend source;
- `src/Common/` — shared services, models, security, email, and DAL contracts;
- `src/Ecommerce/` — ecommerce domain, admin/frontend support, DAL, and frontend source;
- `src/Media/` — media domain, frontend support, DAL, and frontend source;
- `src/Frontend/` — general website helpers and shared frontend source;
- `src/Persistence/` — shared MongoDB/EF infrastructure and thin database adapters;
- `tests/` — xUnit v3 unit, architecture, Testcontainers integration, and Playwright tests;
- `examples/` — the fictional Lantern House admin, public website, and safe seed data;
- `tools/` — deterministic frontend build tooling.

`*.Frontend` runtime projects contain committed `wwwroot` output. Similarly named
frontend-asset directories contain authored JavaScript/SCSS and remaining historical
browser snapshots; exact root npm dependencies supply jQuery and Knockout. Do not edit
generated `wwwroot` bundles directly.

## Scope boundaries

This repository contains only the reusable engine. Private client websites and their
content, branding, seed data, and imagery are deliberately excluded.
The direct PayPal v2 adapter and mock provider in the original
[payments plan](ecommerce-payments-plan.md) remain deferred.

## Security, contributions, and licensing

Report vulnerabilities using [SECURITY.md](SECURITY.md). Contribution expectations are
in [CONTRIBUTING.md](CONTRIBUTING.md), and dependency attributions are in
[THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).

HypnoTech is **source-available for noncommercial use** under the
[PolyForm Noncommercial License 1.0.0](LICENSE.md). It is not OSI-approved open-source
software because commercial use is restricted. Christopher Clayton retains the right
to use and license his own work commercially. Other commercial use requires a separate
written agreement; see [COMMERCIAL-LICENSE.md](COMMERCIAL-LICENSE.md).
