# Known limitations

These limits apply to [HypnoTech 1.2.0](releases/v1.2.0.md).

## Persistence

- MongoDB remains the production-proven provider. Version 1.1 adds PostgreSQL and SQL
  Server through the shared EF Core layer, including provider selection and host-owned
  migrations in the public example.
- MongoDB support covers the two server versions in the
  [compatibility matrix](compatibility.md#mongodb-compatibility-rule).
- EF Core PostgreSQL and SQL Server pass the common provider contract suite against
  real containers. MySQL and NHibernate are explicitly deferred.

## Ecommerce

- Lantern House calculates totals by default. Enabling
  [sandbox checkout](../examples/README.md#try-stripe-in-the-sandbox) can create
  orders, redeem promotions, assign download codes and generate emails. Use
  test data and keep email delivery disabled to save messages locally. The
  example storefront blocks live payments.
- Embedded Stripe Checkout and direct PayPal v1 share the delivery form
  and GBP pricing. The Stripe integration rejects other currencies.
  Stripe decides which wallets and payment methods to offer. A direct PayPal v2
  adapter and the proposed mock provider remain deferred.
- Stripe can resume an unchanged checkout in the same browser. A pending order
  can hold a limited promotion until confirmed expiry or cancellation. An
  abandoned PayPal order can retain its reservation without a cancellation
  callback. See [total use limits](compatibility.md#total-use-limits).
- Fulfilment runs after payment confirmation. If it stops partway through,
  check code assignments and emails manually. A duplicate Stripe notification
  will not restart fulfilment.

## Platform and deployment

- Linux is the supported production and required CI platform.
- Windows and Intel macOS receive informative build/unit-test smoke coverage, but are
  not production support claims.
- The engine bundles are committed and self-hosted. Embedded Checkout loads
  Stripe.js from Stripe when the buyer selects it. Node/npm are required only
  to regenerate or verify authored frontend changes.
- The GitHub Packages NuGet feed requires package read access. The engine can also
  be built from any published source tag.

## API and compatibility

- Public `main` is async-only for repository and I/O-bound service contracts. The
  preserved `support/legacy-production` branch retains the historic synchronous API.
- Version 1.2 changes the [`ConfigController` constructor](compatibility.md#payment-provider-configuration)
  for direct callers. The standard CMS supplies both arguments through
  dependency injection. The legacy branch has separate synchronous APIs.
- The public Website remains intentionally independent of Admin/CMS mappings. A host
  may use separate read models or a different DAL for its public rendering needs.
