# Compatibility

This document distinguishes configurations that have actually been exercised from
future support goals. Version numbers are not support claims unless a recorded build or
test covers the combination.

## Verified compatibility baseline

| Component | Verified version | Evidence/meaning |
| --- | --- | --- |
| Engine | commit `95c9f6a` | Revision used by both live sites when the baseline was captured |
| .NET SDK | 10.0.401 | Compiled all 30 source, example, and test projects in Release; the final offline audit-feed check emitted only `NU1900` and no compiler warning or error |
| Target framework | .NET 10 (`net10.0`) | All current projects target this framework |
| Operating system | Linux | Development verification and production platform |
| Node.js | 24.18.0 | Ran the root frontend freshness check |
| npm | 11.16.0 | Lockfile install/build tool version recorded by `packageManager` |
| MongoDB.Driver | 3.4.3 | Current package version in every MongoDB implementation |
| MongoDB Server 8.0 | 8.0.32 | Authenticated repository contracts pass against the pinned image |
| MongoDB Server 9.0 | 9.0.8 | Same contracts pass on the version verified in production on 1 December 2026 |
| EF Core / Relational / SQL Server provider | 10.0.14 | Release build and inherited relational contracts |
| Npgsql EF provider / Npgsql | 10.0.3 | PostgreSQL contracts against `postgres:18.1-alpine` |
| SQL Server | 2022 CU22 GDR1 | SQL Server contracts against the exact Microsoft container tag |
| Container runtime | Podman 5.8.9 | Testcontainers exercised through the rootless Docker-compatible API socket |

The complete captured fingerprints are in
[`docs/baselines/production-2026-11-06.md`](baselines/production-2026-11-06.md).

The relational targets are verified by the v1.1 release tests.
PostgreSQL and SQL Server run the same CMS, Common, Ecommerce,
Media, and migrate-before-seed assertions. The SQL Server adapter directly pins the
patched `System.Security.Cryptography.Pkcs` 9.0.22 servicing release because the
current SQL client dependency floor otherwise resolves the vulnerable 9.0.11 release.

## Toolchain policy

`global.json` requests .NET SDK 10.0.100 and allows the latest compatible feature band;
10.0.401 is the version verified during Phase 0. `package.json` requires Node.js 22 or
newer and pins npm 11.16.0 as the package manager. All npm build dependencies are exact
versions and the root lockfile is authoritative. Automation must use `npm ci`. npm
install scripts are governed by a fail-closed allowlist; unreviewed scripts fail the
install, and the one current scripted dependency is explicitly denied.

Generated runtime assets are committed. Building the .NET projects therefore does not
require Node.js; Node/npm are required when modifying frontend source and in freshness
verification.

## MongoDB compatibility rule

On `main`, HypnoTech supports MongoDB 8.0.32 and 9.0.8. CI runs the same authenticated
repository and BSON contracts on `mongo:8.0.32-noble` and `mongo:9.0.8-resolute`,
including reads of existing documents. These pins describe the test matrix.
Production deployments may run newer patch versions.

Applications may set `Mongo:ConnectionString` (or the environment variable
`Mongo__ConnectionString`) to an authenticated MongoDB URI. When it is absent, the
historic `Mongo:Server` plus `Mongo:Port` configuration remains the connection-string
source for compatibility. The repository implementations and MongoDB Serilog sink use
the same resolution rule.

## CMS forms and browser caching

Nested list fields support [custom labels](cms-models.md#relationships-ordering-and-nested-data)
in the add and edit dialogs. Existing mappings keep their member names. Field IDs,
form bindings and stored data are unchanged.

The login and admin layouts append a content hash to each local script and
stylesheet URL using `asp-append-version`. The `_content/HypnoTech.Cms/` paths
stay the same. An ordinary visit after an upgrade loads changed files, including
the script that binds the SMTP controls.

## SMTP settings

From 1.1.3, each site can set **SMTP Port** and **Use STARTTLS** under
**Settings → Configuration → Email**. The port must be between 1 and 65535.
Existing configurations keep port 25 with STARTTLS off. When enabled, the
client requires STARTTLS before authentication and fails if the relay cannot
upgrade the connection. Port 587 is common for this mode. Implicit TLS
(typically port 465) is unsupported.

Upgrade all hosts sharing a configuration before changing the settings.

- MongoDB keeps the original `config.email` fields and omits `smtpPort` and
  `useStartTls` at their defaults. No migration is needed. Before rolling back,
  disable sending and reset both fields to their defaults using the new CMS
  so older readers can read the document.
- EF Core hosts need a migration for the optional owned email settings.
  Add `Email_SmtpPort` and `Email_UseStartTls`, then set them to 25 and false
  where `Email_EnableEmails` is non-null. Rows without an email configuration
  stay unchanged. The demo Admin includes migrations for both providers.
  Disable delivery before reverting a host that requires STARTTLS. The down
  migrations remove the two columns.

## Payment provider configuration

From 1.2, `Ecommerce:Providers` controls the tabs under **Settings →
Configuration** when `Ecommerce:Enabled` is true. Use `["Paypal"]`, `["Stripe"]`,
`["Paypal", "Stripe"]` or `[]`. Names are case-insensitive. Omitting the list
keeps the original PayPal tab. Disabled ecommerce hides both tabs. Editing
other settings preserves the credentials of hidden providers.

The CMS resolves `ConfigController` through dependency injection. Code that
constructs the controller directly or calls its base constructor must now
pass `IConfiguration` after `IConfigAdminRepository`.

Stripe starts disabled in Sandbox mode. Like PayPal, it stores one set of
credentials. Switching modes leaves the saved values unchanged. Enter the
publishable key, secret or restricted API key and webhook signing secret for
the selected mode. [Lantern House](../examples/README.md#payment-settings)
uses dummy values to test both modes. The return URL can
include `{CHECKOUT_SESSION_ID}`. Use `GBP` to match the basket currency.
Checkout rejects other currencies. Enter shipping destinations as comma-separated
two-letter country codes. Saving settings does not contact Stripe.
The [sandbox walkthrough](../examples/README.md#try-stripe-in-the-sandbox)
covers the local webhook listener and the shared delivery form.

The checkout keeps the PayPal routes and adds `PayWithStripe`, `StripeWebhook`
and `StripeReturn` under `/Checkout`. The Checkout Session ID occupies
`PaymentId` and the PaymentIntent
ID occupies `SaleId`. The admin identifies Stripe by its `cs_` session prefix.
Both built-in repositories allow cancellation only from `CREATED`. For
PayPal orders with a limited promotion, execution first claims the order
by moving it to `EXECUTING`. This prevents a cancellation from releasing a
use while PayPal processes payment. Custom repositories must return null when another
caller already completed or cancelled the order to prevent duplicate fulfilment.

The built-in checkout uses a protected, HTTP-only session cookie named
`stripe_checkout` to recognise a pending order in the same browser. It contains
the session ID, a digest of the priced checkout and the IDs of reserved
promotions. Keep ASP.NET Core Data Protection keys available across restarts
and instances. Existing orders without a cookie still use the webhook flow.
No migration is needed for session reuse. Custom `IStripeService` implementations
can implement `ResumePaymentAsync` to resume an unchanged payment or confirm
expiry before replacement. The default method declines the restart.

When a customer cancels an external approval, `StripeReturn` redirects back
to checkout if the browser cookie matches and Stripe confirms the payment
can be retried. The checkout tag helper restores the address and delivery
choice. With Strict cookies, include the [example return view’s same-site
check](../examples/HypnoTech.Demo.Website/Views/Checkout/StripeReturn.cshtml)
so the browser sends the cookie after an external redirect. Custom
`IStripeService` implementations can implement `CanRetryPaymentAsync` to
enable this redirect. The default keeps the waiting page.

The Stripe return view still receives the status string. For a completed or
shipped order, the built-in service also supplies the saved order in
`ViewData[nameof(Order)]` when the protected checkout cookie matches. Show
personal details only from this optional value. Opening the return URL in
another browser shows the status alone. The same browser can refresh the
receipt until it starts another checkout or loses the session cookie.
As with retries, check once on a same-site request if an external payment
redirect omitted the Strict cookie. Only the webhook fulfils orders.

Payment secrets remain in the configuration database. The initial page and
CMS JSON downloads omit their values. An administrator with the `config` role
can use **Reveal** to fetch one stored secret at a time. Keep a separate secure
copy of credentials needed when restoring a CMS JSON export.

- MongoDB stores an optional `config.stripe` subdocument. Existing documents
  require no migration. Upgrade hosts that share the collection together.
  Before reverting to a version without Stripe support, back up the settings
  and remove the `stripe` field.
- EF Core hosts need a migration for the optional owned `Stripe` settings.
  The example Admin includes migrations for PostgreSQL and SQL Server. The
  down migrations remove only the new nullable `Stripe_*` columns.

## Tracked delivery

In 1.2, [postage profiles](../examples/README.md#postage-profiles) have an
optional tracking surcharge per region. Enable it on each applicable profile
after upgrading. Standard postage still uses the first item rate per merchandise
subcategory and the additional rate for subsequent items. Orders keep their
combined `Postage` and `Tracked` flag. New tracked orders also record the
surcharge separately. Historical orders have no recorded breakdown and retain
their original totals.

The editor accepts zero for first and additional item prices and tracking
surcharges. A zero surcharge offers tracking at the standard price. A missing
surcharge disables tracking. A mixed basket offers tracking when every item
supports it in the selected region and charges the highest surcharge once.

- MongoDB omits `trackingSurcharge` when absent. No data migration is needed.
  Upgrade both hosts together. Before rolling back, back up and remove that
  field from the regions in `postageprofiles` and from `orders`.
- EF Core hosts need nullable decimal columns on the five owned regions and
  on orders. The example Admin includes PostgreSQL and SQL Server migrations.
  Reverting them drops only these new columns.

## Promotion settings

The [promotion editor](../examples/README.md#promotions) uses the `promotions`
role. Add a `Promotions` entry with that role to `Cms:SettingsPages` and grant
the role to the appropriate users. Both ecommerce persistence registrations
provide `IPromotionRepository`. No offers are seeded.

The [preview basket](../examples/README.md#preview-a-basket) posts the editor
form and product and variant IDs to `/Settings/Promotions/Preview` with the same
role and antiforgery checks as Save. It uses the existing catalogue and
promotion repositories. Previewing requires no additional storage or migration.

Website hosts opt in to promotions with `Ecommerce:PromotionsEnabled`.
The default is false. With the option enabled, register the promotion
repository and apply the relational migrations before serving requests.
`AddEcommerce` registers [IPromotionService](../src/Ecommerce/HypnoTech.Ecommerce.Frontend/Services/Interfaces/IPromotionService.cs).
Use `GetProductPricesAsync` for the price of a single copy of each option.
The shared basket and checkout services use active `Sale`, `MoneyOff`,
`BuyXGetY` and `FreeDelivery` offers. Check existing offers with a total use limit before upgrading.
Enabled offers with remaining uses now participate in pricing.
The [example code field](../examples/HypnoTech.Demo.Website/Views/Shared/_DiscountCode.cshtml)
uses the existing cart and checkout view models. They keep one submitted code
in a session cookie named after the cart cookie with a `-promotion` suffix.
The cart cookie format is unchanged. Custom clients can pass `PromotionCode`
on basket, checkout and payment summaries. The quote returns
`AppliedPromotionCode` and `PromotionCodeMessage` for feedback.

The basket response adds `RewardChoices` with up to three eligible
[choices](../src/Ecommerce/HypnoTech.Ecommerce.Models/Basket/BasketReward.cs).
`Summary` contains the product and option IDs to add. `UnitPrice` is the price
on the selected line and `SubTotalChange` is the change to the entire
merchandise subtotal, including displaced discounts. The
[example basket](../examples/HypnoTech.Demo.Website/Views/Shared/_BasketRewards.cshtml)
uses the existing cart event to add a choice. Both payment methods reprice
the submitted items independently. Enabling Buy X get Y requires no further
database changes after the order discount migrations below.

The bundled checkout posts the most recent quote as `ExpectedTotal`. The
server compares it to the recalculated total before creating a payment.
A mismatch prompts the buyer to review the new quote. Older clients may
omit this field and continue to pay the server-calculated amount.

- MongoDB stores each offer and its two product selections in a new
  `promotions` collection. Earlier versions ignore it.
- EF Core hosts need a migration for `promotions`, `promotions_QualifyingProducts`
  and `promotions_RewardProducts`. The example includes both PostgreSQL and
  SQL Server migrations. Back up promotions before reverting these migrations,
  which drop the three tables.

Order lines retain the paid unit price in `RowPrice` and add nullable
`UnitDiscount`, `PromotionId`, `PromotionName` and `PromotionCode`. Older orders
have no recorded discount. Apply the example `OrderDiscounts` migrations
for PostgreSQL and SQL Server before upgrading either host, including when
promotions are disabled. For MongoDB, upgrade both hosts together. Older
readers may reject the new fields. Back up discounted orders before reverting
the SQL columns or removing `unitDiscount`, `promotionId`, `promotionName` and
`promotionCode` from MongoDB order items.

### Free UK delivery

[`FreeDelivery`](../examples/README.md#try-free-uk-delivery) uses the existing
`MinimumSpend` and checks the discounted merchandise subtotal. It applies to
countries in the `UK` postage region. The basket reports eligibility in
`DeliveryMessage` or `PromotionCodeMessage`. Checkout returns the net standard
`Postage` and retains the tracked surcharge. Order postage includes any
tracking paid. `DeliveryDiscount` records the amount saved, promotion ID,
name and optional code separately from item discounts.

- Apply the `DeliveryDiscount` migration for PostgreSQL or SQL Server before
  upgrading either host, even if promotions are disabled. It adds four nullable
  `DeliveryDiscount_*` columns to `orders`.
- MongoDB omits `deliveryDiscount` on orders without a delivery saving.
  Existing documents need no backfill. Upgrade both hosts together.
- Before reverting, back up the delivery savings and offers. Remove
  `FreeDelivery` promotions and revert the migration or remove the
  `deliveryDiscount` subdocument from MongoDB orders.

### Total use limits

Both built-in order repositories implement
[IPromotionOrderRepository](../src/Ecommerce/HypnoTech.Ecommerce.Dal/Repositories/IPromotionOrderRepository.cs).
A custom `IOrderRepository` can still process orders without a limited
promotion. Implement the additional interface to accept limited orders.
Checkout reserves one use per distinct discounted promotion with a total
limit before contacting the payment provider. Quotes never reserve uses.
Editing an offer preserves counters. Orders placed while the offer is
unlimited do not count towards a later limit.

- Apply the new `PromotionRedemptions` migration for PostgreSQL or SQL Server
  before starting either host, even if promotions are disabled. It adds
  `ReservedUses` and `RedeemedUses` to promotions, the
  `promotions_Reservations` table and nullable `orders.PromotionReservationId`.
- Existing MongoDB documents need no backfill. Upgrade both hosts together.
  Offers can contain `reservedUses`, `redeemedUses` and `reservationIds`.
  Orders with a reservation also carry `promotionReservationId`.
- Before rollback, stop new checkouts, resolve pending payments and back up
  counts and reservations. Revert the SQL migration or remove the new BSON
  fields before running older readers. Disable limited offers during rollback.

See [reservation concurrency](persistence-contracts.md#concurrency-and-transactions)
for provider differences. An abandoned PayPal checkout without a cancellation
callback can retain a use. There is no automatic timer for unknown outcomes.

## Platform policy

Linux is the required development/CI and supported production platform. The CI
workflow also builds and runs the container-free suites on standard
Windows and Intel macOS runners as informative, non-blocking portability checks. Those
jobs are visibility, not support claims; only the required Linux jobs gate releases.

MongoDB-backed CI jobs run on the standard Ubuntu 22.04 runner. The required Release
build and container-free suites run on Ubuntu 24.04. See [CI](ci.md) for the runner
configuration.

## Async API boundary

The Phase 6 CMS, Common-backed admin, Ecommerce, Media, Frontend, and public-example
request paths use native async MongoDB, file, stream, SMTP, response, and HTTP APIs and
propagate the request cancellation token. Public repository and I/O-bound service
contracts on `main` are async-only; their duplicate synchronous members and concrete
implementations were removed before the first public release. The
`support/legacy-production` branch preserves the earlier synchronous API.
Kestrel and IIS synchronous I/O are not enabled.

PayPal v1 is the narrow documented exception. Its 2018 SDK exposes only a task-returning
HTTP transport and no cancellation-token overload. Engine request paths await that SDK
directly. Once a side-effecting PayPal call starts, the async path awaits it to completion
rather than abandoning a remote payment operation that the SDK cannot actually cancel.
No live or sandbox payment is made by the automated tests.

Serilog's `ILogEventSink.Emit` contract is synchronous. The MongoDB sink therefore keeps
its native synchronous driver implementation, but `Serilog.Sinks.Async` 2.1.0 invokes it
on a bounded background worker rather than on request threads. The warning-only queue is
capped at 1,000 events and drops new events instead of blocking when full; Serilog SelfLog
reports those drops. Normal host disposal flushes the queue during shutdown.

## Example application verification

The Lantern House public example has been exercised on Linux against MongoDB 8.0.32,
PostgreSQL 18.1, and SQL Server 2022 CU22 GDR1. The full Playwright browser matrix uses
MongoDB, while the dynamic CMS create/upload/edit/public-read/delete journey also runs
against both relational providers. The Playwright for .NET suite runs the real admin
and public hosts with a unique database and upload store, fresh browser contexts, and
headless Chromium, Firefox, and WebKit. Both hosts use test-only ephemeral HTTPS so
their secure authentication and antiforgery cookies are exercised consistently rather
than relaxed for automation. The journeys cover authentication and authorization,
SMTP settings, dynamic CMS validation/CRUD/search/ordering/duplication, a real image upload reaching
the public website, representative Media, server-calculated basket and postage totals,
the fail-closed checkout boundary, and a 390 px mobile navigation smoke test. Failures
retain a trace, screenshot, browser errors, and both application logs. Ubuntu is the
authoritative three-engine host; Fedora's native WebKit library ABIs are not supported
by Playwright.
