# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.2.0] - 2026-11-21

A minor release; `minHostVersion` is unchanged and the SDK moves from 3.7.0 to 3.11.0.

### Changed

- The plugin is built on `Hostpanel.Sdk` 3.11.0.
- Nothing else changes. The plugin sends and reads amounts in minor units as the gateway does, so it has no conversion of its own to replace. The currency list stays, because the gateway takes the numeric ISO code and the list is the one offered in the manifest. `RefundAsync(string, long, CancellationToken)` stays, because the plugin really refunds through it.

## [1.1.0] - 2026-11-20

### Added

- Saved cards for renewals. The plugin implements the stored credential capability and declares `storedCredentials`. A payment that asks to save the card registers its order under the client reference as `clientId`, and the paid status reports the saved card with its binding id, the last four digits and the expiry. A later invoice is charged by registering an order under a number derived from the host's idempotency key, paying it with `paymentOrderBinding.do` and reading it back. The order number is the record of the charge, so a repeated key answers the earlier order and never charges twice. A refused payment is declined, and a 3-D Secure step answers the action required outcome with the order's payment page. `getBindings.do` lists a client's cards and `unBindCard.do` removes one. Removing, charging or choosing a card first checks it belongs to the client, because the gateway takes the binding id alone. A card cannot be saved on its own, only within a payment, so starting a standalone save is refused.
- The order status can be read by the merchant's order number.

### Changed

- The bank setting is read with `Enum.TryParse`. Only a bank's own name selects it: a number, a number that names no bank or a comma separated list is refused.
- A stored charge looks up an earlier charge with the same key before it checks the card, so a retry answers the earlier charge even if the card was removed in between.
- A stored charge with no return address is declined and logged before the gateway is called, because registering an order needs one. The host sends none when it has no public origin configured, and before this change every such automatic charge failed with an unknown outcome.
- The refund check adds the amounts already refunded and requested with overflow checking.
- The gateway builds its client as the `IArcaApi` port, not the concrete client.
- Reading an order status refuses every error code except success and an unknown order inside the client, so the gateway no longer repeats that check.

### Not done

- Pre authorization needs a capture contract in the SDK. The payment notification callback needs the gateway's signature format, which cannot be checked without a live account. An order expiry needs an expiry on the payment instruction in the SDK. The shared helpers, the new payment states and the merge of the ArCa and Inecobank gateways into one protocol implementation are decisions outside this change.

## [1.0.3]

### Changed

- Built against `Hostpanel.Sdk` 3.7.0.
- Every call to the gateway goes through the SDK's `PluginHttp`: it runs under a 30 second deadline, reads the answer bounded to 1 MiB, and checks that the answer came from the host the request was sent to. A refused or dropped connection, a timeout, an oversized answer and an answer from another host are all reported as a transport failure, mapped in one place. The hand written connection fault wrapping, deadline handling and final address check are removed, and the redirect answer is still refused.
- The gateway no longer clamps the timeout of the factory's HTTP client, because the deadline of the call replaces it.
- Wrapped two long lines in the icon test.

### Tests

- `PluginHttpContract.AssertRedirectIsNotFollowedAsync` runs against the client the host gives a plugin. A test for an oversized answer is added and the dropped connection test checks the new fault.

## [1.0.2]

### Changed

- The plugin icon is now the official square ArCa symbol, the app icon published at https://www.arca.am/logo512.png, unaltered, instead of the logo on a drawn white rounded square.

## [1.0.1]

### Changed

- The plugin icon, the cover and the screenshots now show the official ArCa logo from https://www.arca.am/ instead of a drawn placeholder, unaltered. The icon sits on a white rounded square so the lime "a" keeps its contrast on a dark theme, and in the images the logo sits on a white panel.

## [1.0.0]

### Added

- First release: card payments through the hosted payment page of an ArCa vPOS gateway, one plugin for every member bank. The bank preset, the test and live gateway addresses (for a custom bank only), the merchant user name and password, the currency and the default page language are settings.
- `register.do` registers a one-stage order and sends the payer to the payment page, which must be on the configured gateway.
- `getOrderStatusExtended.do` decides whether an invoice is paid. The return address is never trusted. A deposited order is paid only when the gateway reports a captured amount above zero and a known currency, and those are handed to the host for its own check. A status answer with no order status and no error code is a failure, never an unpaid order.
- `refund.do` refunds fully or partially. The gateway has no idempotency key, so the order is read first and a refund the gateway already holds is not sent again.
- `reverse.do` cancels an order that is not settled. A repeated cancel answers already cancelled instead of failing.
- Currencies by ISO 4217 numeric code: AMD 051, USD 840, EUR 978 and RUB 643. Payment page languages Armenian, Russian and English.
- Settings labels in English, Russian and Armenian, the plugin icon, and the marketplace cover and screenshots (`screenshots/`, with their SVG sources in `design/`). `PluginListingTests` pins the tags and the images.
- Built on `Hostpanel.Sdk` 3.5.0.
