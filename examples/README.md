# Lantern House public example

Lantern House is a fictional independent arts venue built to demonstrate the reusable
HypnoTech CMS, Media, Ecommerce, Frontend, and swappable persistence modules. Its names, writing,
models, seed documents, vector artwork, audio, video, and styling were created for this
repository. Nothing was copied or adapted from a production client site.

## What it demonstrates

- Runtime-generated CMS controllers, routes, lists, forms, roles, search, ordering,
  duplication, and file cloning.
- Text, textarea, rich-text, date, checkbox, money, hidden, generated, read-only,
  static-select, repository-select, nested-select, list, file, image, and gallery
  mappings.
- Articles, events, ordered artist profiles, the platform audio player, uploaded
  images/files, local MP4 video, CMS-managed YouTube video with a lightbox, photo
  galleries, merchandise categories, product options, postage profiles, and the
  platform basket and checkout with optional sandbox payments.
- Database-backed navigation that the admin Features screen can enable, rename, and
  reorder, plus editable site, email, PayPal and Stripe settings.
- A responsive original website exercised by focused Playwright desktop and mobile
  journeys.
- Progressive partial-page navigation with full-document fallback, persistent audio
  player and basket drawers, page-level track launch events, and a deliberately
  separate checkout flow.
- A deliberate Admin/Website boundary: shared domain models remain separate from edit
  mappings, fluent CMS mappings and migrations remain in Admin, and the public site uses focused read
  repositories without referencing CMS web or admin assemblies.
- One readable `Demo:Provider` switch in each Startup selects MongoDB, PostgreSQL, or
  SQL Server. Admin automatically migrates relational databases before idempotent seed.

## Developer guides

- [Build a CMS-managed model](../docs/cms-models.md) explains the model, fluent admin
  mapping, MongoDB mapping, generated controller, relationships, ordering and uploads.
- [Integrate frontend features](../docs/frontend-integration.md) explains the compiled
  engine bundles, partial navigation contract, persistent player, event bus, basket,
  page scripts and full-document boundaries.

## Prerequisites

- .NET SDK 10.0
- Podman

No Node.js build is required to run the example. Its generated development and
minified browser assets are committed and self-hosted. Embedded Checkout loads
Stripe.js directly from Stripe when the buyer chooses Stripe. Contributors changing files in
`HypnoTech.Demo.Website.Frontend` regenerate them with `npm run build:frontend` and
verify them with `npm run check:frontend` from the repository root.

## One-command launch

From the repository root, the launcher starts the selected database, migrates when
needed, seeds the demo, and runs both applications. MongoDB is the default:

```bash
./examples/run-demo.sh
./examples/run-demo.sh --provider postgres
./examples/run-demo.sh --provider sqlserver
```

It prints the URLs and development login when both applications are ready. It also
pins the admin and website to the same absolute `.demo/uploads` path, so files uploaded
through the CMS are visible from either host. Press Ctrl+C to stop the admin and
website. The named database container and volume remain in place for the next run; use
the reset commands below when you want fresh data.

The showcase projects intentionally reference all three adapters so one configuration
value can demonstrate each option. A real application references only its selected
thin provider project, so choosing SQL Server does not bring in Npgsql and choosing
PostgreSQL does not bring in the SQL Server driver.

## Automated browser journeys

From the repository root, this command starts an isolated MongoDB container and both
example hosts, then runs the focused Chromium suite:

```bash
./tests/run-end-to-end.sh
```

Run the same journeys across Chromium, Firefox, and WebKit with:

```bash
./tests/run-end-to-end.sh --all-browsers
```

The complete three-engine command is intended for a Playwright-supported
Ubuntu/Debian host and the future GitHub Actions matrix. On Fedora, use the Chromium
or Firefox selector for local checks; WebKit is covered by the supported Ubuntu run.

The browser suite uses a unique disposable database and upload directory. It does not
use the persistent manual-demo database and deliberately stops before any payment or
order submission.

Run all journeys against either relational provider with:

```bash
./tests/run-end-to-end.sh --provider postgres
./tests/run-end-to-end.sh --provider sqlserver
```

## Start a database manually

The example uses the same pinned supported MongoDB release as the engine integration
suite. Start it with Podman:

```bash
podman run -d --replace --name hypnotech-demo-mongo \
  -p 127.0.0.1:27017:27017 \
  -v hypnotech-demo-mongo:/data/db \
  docker.io/library/mongo:8.0.32
```

If a Compose provider is configured for Podman, the equivalent command is:

```bash
podman compose -f examples/compose.yaml --profile mongodb up -d mongo
podman compose -f examples/compose.yaml --profile postgresql up -d postgres
podman compose -f examples/compose.yaml --profile sqlserver up -d sqlserver
```

Neither command requires the Docker daemon or a Docker-command compatibility package.

## Seed the demo database

From the repository root, run:

```bash
Demo__Provider=PostgreSql dotnet run --project examples/HypnoTech.Demo.Admin -- --seed-only
```

Seeding is additive and idempotent per collection: it populates only empty demo
tables or collections. Relational startup first applies pending Admin-owned migrations.
Seeding also copies the synthetic media fixtures into the configured shared
upload store. The seed command refuses to run outside the Development environment.

The development administrator is:

- Username: `admin`
- Password: `HypnoTechDemo!2026`

The plaintext password is deliberately documented for local automation. It is hashed
with the engine's bcrypt helper at seed time and is never stored in MongoDB as
plaintext. The known credential is seeded only in Development.

## Run the applications

Start the admin application in one terminal:

```bash
dotnet run --project examples/HypnoTech.Demo.Admin
```

Start the public website in another:

```bash
dotnet run --project examples/HypnoTech.Demo.Website
```

Then open:

- Admin: <http://localhost:5101>
- Website: <http://localhost:5100>

The admin also seeds empty collections during Development startup, so a separate seed
command is optional for ordinary local use.

The initial Phase 4 preview used the database name `hypnotech_demo`. The corrected
example uses `hypnotech_demo_lantern`, so an existing named volume receives the revised
seed without deleting the earlier preview database. The full reset below removes both.

## Postage profiles

Open [Settings → Postage profiles](http://localhost:5101/Settings/PostageProfiles)
and expand a profile to edit its regional rates. Tick **Offer tracked delivery**
for a region, enter the surcharge and save. Checkout offers tracking when every
item has a surcharge for that destination. It adds the highest surcharge once.
Enter `0.00` to include tracking at no extra cost, or untick the box to
disable it. First and additional item rates can also be zero.

With a fresh example database, add one risograph and two copies of Listening room
field notes. UK standard delivery is £6.00 (£3.50 + £2.00 + £0.50). Tracked
delivery is £10.00, including the higher £4.00 surcharge. Switch to France to
see standard delivery only. Enable tracking for **Large letter → European Union**
and reselect France to see the new choice.

The seed runs on empty collections. Existing demo profiles keep their prices
and start with tracking off. The shared country list controls the destinations
offered by both payment methods. A UK-only store lists just United Kingdom
with code `GB` and region `UK`. Stripe's **Shipping Countries** can further
restrict Stripe payments without changing the checkout dropdown.

## Promotions

Open [Settings → Promotions](http://localhost:5101/Settings/Promotions).
New demo admins have the `promotions` role. For an older demo database, open
**Settings → Users**, edit the admin user, enable **promotions** and sign in
again. The seed leaves existing accounts unchanged.

Choose **Add Promotion** or expand an existing offer. Leave the code blank for
automatic application. Times are in UTC. Blank dates leave that end of the
schedule open. **Enabled** controls whether an offer is available during its
scheduled period. New offers start disabled.

- For a weekend sale, choose **Sale**, enter start and end times, select
  **Shop · Prints** under **Qualifying items** and set a 20% discount.
- For a code, choose **Money off**, enter `THANKYOU5`, set a £25 minimum spend
  and a £5 fixed discount. Spend excludes postage.
- For a discovery offer, choose **Buy X get Y**. Select the Amber risograph
  as the qualifying item and Listening room field notes as the reward. Set
  the discount to 50% and the maximum uses per order to one.
- For [free UK delivery](#try-free-uk-delivery), set the minimum spend after
  item discounts. Tracking still costs extra.

Lantern House enables all four offer types with
`Ecommerce:PromotionsEnabled` in Website. Tick **Enabled** to activate an
offer. The start time is inclusive and the end time is exclusive. Leave
**Maximum total uses** blank for an unlimited number of orders.

To try a variant sale, choose **Lantern House risograph · Indigo** under
**Qualifying items**, set a 20% discount and limit the sale to one use per order.
The [shop](http://localhost:5100/Shop) shows **From £11.20**. Switch between
Amber (£14) and Indigo (£11.20) on the product page. Add two Indigo prints to
see separate full-price and discounted lines. Standard UK delivery is £4.50
for the pair and the total is £29.70.

Product pages show automatic sale prices for a single copy. The basket
checks quantity and spend thresholds. If the total changes after the
delivery quote, checkout refreshes the prices and asks the buyer to
review them before starting either payment method.

### Preview a basket

In the promotion editor, choose **Preview basket** before saving. The preview
treats the offer as active now, even if disabled or scheduled. It enters the
offer’s code if supplied and replaces the saved version of the same offer.
Other current offers still compete for the best price. The preview uses the
shop catalogue and existing usage counts. It leaves the promotion, customer
basket and remaining uses unchanged.

Try the discovery offer above with no other discounts running.

1. Add an Amber risograph (£14). A second print brings the subtotal to £28.
   Use **−** to return to one print.
2. Add **Listening room field notes**. The pair costs £17.25 before delivery.
3. Use **+** on the notes. One copy stays at £3.25 and the second costs £6.50,
   bringing the subtotal to £23.75.
4. Remove the print with **−**. Both copies return to full price (£13 total).

The subtotal updates as you edit the offer. **Clear basket** removes the
preview items and keeps your edits.

### Try a discount code

Enable the `THANKYOU5` promotion above. Add an Amber print, type `thankyou5`
in the basket drawer and select **Apply**. The message shows that £11 more
in eligible merchandise is needed. Select **Review demo checkout**, choose
the UK and increase the quantity to two. The £5 discount brings the
merchandise subtotal to £23. Standard delivery brings the total to £27.50.

Enter one code at a time in the drawer, basket page or checkout. Codes
ignore case and surrounding spaces. **Remove code** or emptying the basket
clears the entry. At each change, the basket chooses the best combination
of offers. A copy can only participate in one offer. If automatic savings
match or beat the code, the shopper sees why the code was skipped.

**Sale** discounts each qualifying copy, subject to the per-order limit.
A **Money off** fixed discount applies once and cannot exceed the qualifying
subtotal. A percentage applies to each eligible copy. The saved order and
both confirmation emails show the applied savings even if the offer changes.

### Try a Buy X get Y offer

Enable the discovery offer above and add an Amber print (£14). The basket
offers **Listening room field notes** for £3.25. Choose **Add for £3.25** or
continue with the print alone. The pair costs £17.25 before delivery or
£22.75 with standard UK delivery. A second copy of the notes costs £6.50
because the offer is limited to one use. Remove the print and both copies
return to full price.

For buy one get one free, select **Shop · Prints** in both groups, leave both
quantities at one and set a 100% discount. Enter `PAIR` to require a code.
Add one print and apply the code, then choose a second print. Both ship and
the cheaper one is free. Two £14 prints cost £18.50 with standard UK delivery.
Leave maximum uses per order blank for two free copies in a basket of four,
or enter one to cap it at a single free copy.

The basket drawer and basket page suggest up to three options when adding
one item would complete an offer. The button shows the change in merchandise
subtotal, including any other savings replaced by the offer. Customers can
also add qualifying and reward items directly from the shop in either order.

### Try free UK delivery

Choose **Free UK delivery**, set **Minimum spend (£)** to 28 and enable the
offer. Leave the code blank for automatic delivery or enter a code such as
`POSTAGE`. Use **Preview basket** to check how much more a customer needs
to spend. The basket and preview describe UK eligibility before the customer
selects a destination.

With no other offers active, add two £14 risographs. Enter the code if you
set one. Select **United Kingdom**. At exactly £28, the £4.50 standard charge
disappears. Tracked delivery adds just £4, bringing the total to £32.
Switch to France to see the normal £9 standard rate. Remove a print to fall
below the threshold.

The minimum uses the price of the goods after item discounts, excluding
postage and tracking. Automatic free delivery can combine with an item code.
Only one offer can use the entered code. When a code competes with free
delivery, checkout compares the totals including postage. A limited delivery
offer uses one reservation only when it saves money.

### Limit the number of orders

Set **Maximum total uses** on `PAIR` to one. Leave **Maximum uses per order**
blank. Four Amber prints now earn two free copies in one order. The buyer
saves £28 and pays £34.50 including standard UK delivery. Opening the basket
and reviewing delivery leaves the one use available.

Starting payment reserves one use of each limited promotion that actually
saves money. Refresh **Settings → Promotions** to see redeemed, reserved and
remaining counts. If another buyer takes the last use, checkout updates the
price and asks the buyer to review it before paying. Payment confirmation
turns a reservation into a redemption. Failed payment creation, PayPal
cancellation and verified Stripe expiry or asynchronous failure release it.

With Stripe enabled, choose **Back to delivery** and pay again in the same
browser. Keeping the basket, price, promotion and address unchanged reopens
the same Stripe session. Reloading checkout and re-entering the same details
also works. The admin count stays at one reservation. A second browser
cannot use the reserved discount.

Change the address or delivery method and choose **Pay with Stripe** again.
Checkout confirms expiry of the old session before cancelling the pending
order and starting its replacement. Editing the form alone leaves the
session open. If Stripe cannot confirm expiry or payment is processing,
checkout keeps the reservation and stops.

The calculation-only preview stops before payment. The local integration
tests exercise reservations using synthetic payment responses. Closing a
browser leaves an open payment pending. PayPal orders abandoned without a
return or cancellation stay reserved until their outcome is resolved.

## Payment settings

Open **Settings → Configuration** in Admin. Lantern House shows PayPal and
Stripe with the following settings in `appsettings.json`.

```json
{
  "Ecommerce": {
    "Enabled": true,
    "Providers": [ "Paypal", "Stripe" ]
  }
}
```

Stripe starts disabled with Sandbox selected. Use dummy values to test the
Stripe tab.

| Field | Sandbox | Live |
| --- | --- | --- |
| Publishable key | `pk_test_example` | `pk_live_synthetic` |
| Secret key | `sk_test_example` | `sk_live_synthetic` |
| Webhook signing secret | `whsec_example` | `whsec_synthetic_live` |

Save the Sandbox values, switch to Live and reload. Like PayPal, Stripe has
one set of credentials. Switching mode leaves those values unchanged. Click
**Reveal** to check a stored secret and **Hide** to mask it again. Replace the
values with the Live examples, then switch back to Sandbox and reload to
verify that the replacements persist. Dummy keys test the settings UI only.
Leave Stripe disabled until you have matching sandbox credentials.

See [payment provider configuration](../docs/compatibility.md#payment-provider-configuration)
for provider selection and database upgrades.

## Try Stripe in the sandbox

The storefront calculates totals by default. It accepts sandbox payments only.
The admin mode switches still work in both directions. Keep **Enable Emails**
off to save rendered HTML under each host’s local `TestEmails/` folder.

1. Start Lantern House and sign in to the [local admin](http://localhost:5101/Settings/Config).
   Use a separate local database. The demo has a publicly documented admin password.
2. In **Settings → Configuration → Stripe**, select Sandbox. Enter the publishable
   and secret keys for the same sandbox. A restricted key needs permission to create
   Checkout Sessions. Use GBP to match the shop prices. Leave **Return URL** empty
   for the default `http://localhost:5100/Checkout/StripeReturn?session_id={CHECKOUT_SESSION_ID}`.
   Leave **Shipping Countries** empty to allow the demo countries or enter codes such as `GB, FR`.
3. For local notifications, [install the Stripe CLI](https://docs.stripe.com/stripe-cli/install)
   and connect it to the same sandbox. Keep the listener running.

   ```bash
   stripe login
   stripe listen --events checkout.session.completed,checkout.session.async_payment_succeeded,checkout.session.async_payment_failed,checkout.session.expired --forward-to http://localhost:5100/Checkout/StripeWebhook
   ```

4. Save the [listener’s signing secret](https://docs.stripe.com/cli/listen)
   in **Webhook Signing Secret** and enable Stripe. The CLI supplies its own
   `whsec_…` value. A Dashboard endpoint has a different signing secret.
5. In the [shop](http://localhost:5100/Shop), add a product, review delivery,
   enter a fictional address and choose **Pay with Stripe**. Use
   [Stripe test details](https://docs.stripe.com/testing) in the embedded form.
6. Check **Settings → Orders** after the signed payment notification arrives.
   The return page reports the current order status. If it is still waiting,
   check the CLI response and refresh. The return page cannot confirm a payment.

To test cancellation when Stripe offers PayPal, choose **Pay with Stripe**,
select **PayPal** inside Stripe Checkout and cancel the approval. Check that
the basket, address and delivery choice are still on the checkout form.
Retry with unchanged details to reuse the open session and its promotion
reservations. Payments still processing stay on the confirmation page.

Direct PayPal checkout uses the same delivery form. To show both buttons, configure the PayPal
sandbox client ID and secret, completion URL `http://localhost:5100/Checkout/Complete`,
cancellation URL `http://localhost:5100/Checkout/Cancelled` and sandbox sales URL.
The existing PayPal routes return HTTP 410 until sandbox checkout is configured.

## Payment safety

The checkout sends product IDs, options and delivery details to the server. The
engine recalculates the total and passes the address to Stripe as payment shipping
information. It saves a normal `CREATED` order with the Stripe Checkout Session ID
before the browser mounts the form. Card details go directly to Stripe.
The [embedded Checkout script](https://docs.stripe.com/checkout/embedded/quickstart)
is the exception to the self-hosted asset convention. See the example website’s
`ContentSecurityPolicy` entries for the Stripe origins.

Only a signed, paid session with the expected amount, currency and mode can
complete an order. Delayed payments stay pending. Expiry or final failure cancels
a pending order. Duplicate callbacks cannot assign additional download codes or
send a second set of emails. As in PayPal, fulfilment runs after the status update.
An interruption during fulfilment needs manual review. Automated tests use
synthetic credentials and local responses for both providers.

## Reset local demo data

Stop the applications before resetting. The following removes only the named demo
container and its named volume:

```bash
podman rm -f hypnotech-demo-mongo
podman volume rm hypnotech-demo-mongo
podman rm -f hypnotech-demo-postgres hypnotech-demo-sqlserver
podman volume rm hypnotech-demo-postgres hypnotech-demo-sqlserver
```

Run the start and seed commands again to recreate the example.
