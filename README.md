# Hostpanel ArCa plugin

Published and owned by Innovayse. Card payments through the hosted payment page of an ArCa vPOS gateway, as an external
payment plugin for [Hostpanel](https://github.com/innovayse/hostpanel). One plugin serves every bank that runs the ArCa
gateway: the bank preset, the test and live gateway addresses, the merchant user name and the password are settings. The
payer is sent to the bank's page, pays there and returns to the invoice; the plugin never sees a card number.

It is built only against the published [`Hostpanel.Sdk`](https://www.nuget.org/packages/Hostpanel.Sdk) package (pinned to
3.19.0) and installed into Hostpanel as a signed package. The manifest's `sdkVersion` of `1.0` is the contract level the host
checks, not the version of the package.

## Settings

| Key | Kind | Required | Meaning |
|---|---|---|---|
| `bank` | select | yes, default `arca` | `arca` for the ArCa processing center, `custom` for a bank that gave you its own gateway address. |
| `testMode` | boolean | no, default on | On calls the test gateway, off the live one. An unset switch means test, so a half-configured plugin moves no real money. |
| `testBaseUrl` | url | for `custom` | The test gateway origin, for example `https://test-gateway.example.am`: scheme, host and optional port, no path. Used only for `custom`; a listed bank uses its preset and ignores it. |
| `liveBaseUrl` | url | for `custom` | The live gateway origin, same rules. |
| `username` | text | yes | The merchant API login the bank issued. |
| `password` | secret | yes | The merchant API password. Stored encrypted, never shown again. |
| `currency` | select | no, default `051` | `051` AMD, `840` USD, `978` EUR, `643` RUB. The plugin charges in this one currency only. |
| `language` | select | no, default `hy` | The page language when the payer's language is not Armenian, Russian or English. |

Every gateway address must be an https origin with a public DNS name (no IP literal, `localhost` or single label host) and no user name, password, path, query or fragment. The merchant password
is posted to it, so anything else is refused before a request exists.

### Banks

A preset exists only for a gateway whose test and live addresses are confirmed, because the merchant password is posted to
whatever address a preset names. Today that is the ArCa processing center (`https://ipaytest.arca.am:8445` and
`https://ipay.arca.am`). A bank that runs its own gateway of the same protocol is configured with `custom` and the addresses the bank gives you.
Adding a preset is one value in `ArcaBank` and one pair of addresses in `ArcaBankPresets`, with a test.

## How it maps to the gateway

| Host contract | Gateway operation | Notes |
|---|---|---|
| `CreatePaymentAsync` | `register.do` | One-stage order. The amount is in minor units, the currency an ISO numeric code. The payment page address must be on the configured gateway host and port, or the payer is not sent to it. The return address must be absolute https. |
| `GetStatusAsync` | `getOrderStatusExtended.do` | The only thing that decides an invoice is paid. Order status 2 (deposited) is paid only when the answer carries a deposited amount above zero and a known currency, which the host checks against the invoice. 3 (reversed), 4 (refunded) and 6 (declined) are declined. 0, 1, 5 and any unknown number are pending. An unknown order id (error code 6) is declined. An answer with no order status and no error code throws. Any other error code throws, so a reconciler retries instead of reading a refusal as unpaid. |
| `RefundAsync(RefundInstruction)` | `refund.do` | The gateway has no idempotency key, so the order is read first and the refund is skipped, answering the order id, when the refunded total is at least `AlreadyRefundedMinor + AmountMinor`. Otherwise it is sent, so a smaller second partial refund goes through and only a retry is skipped. A status that cannot be read throws and nothing is refunded. |
| `CancelPaymentAsync` | `reverse.do` | The order is read first. Registered, held or in 3-D Secure is reversed. Already reversed answers `AlreadyCancelled`. Deposited, refunded, declined or unknown answers `NotCancellable`. A refused reversal is followed by one more status read: reversed answers `AlreadyCancelled`, deposited, refunded, declined or unknown answers `NotCancellable`, and an order that is still open rethrows the refusal. |

### Saved cards (`IStoredCredentialPlugin`, capability `storedCredentials`)

The gateway files saved cards under a merchant chosen `clientId`. The plugin uses the host's client reference as that id, so
creating a customer needs no call. The customer reference is the `clientId` and the method reference is the gateway's
`bindingId`. Because `unBindCard.do` and `paymentOrderBinding.do` take the binding id alone, every remove, default and charge
first lists the client's cards and refuses an id that is not one of them.

| Host contract | Gateway operation | Notes |
|---|---|---|
| `CreatePaymentAsync` with `SavePaymentMethod` | `register.do` with `clientId` | The gateway keeps the card on that payment. A save request with no usable customer reference is refused before the gateway is called. |
| `GetStatusAsync` | `getOrderStatusExtended.do` | A paid order whose answer carries `bindingInfo.bindingId` reports `SavedMethod`: the binding id as the reference, the last four digits of `cardAuthInfo.maskedPan` and the expiry from `cardAuthInfo.expiration`. |
| `BeginSaveMethodAsync` | none | Refused (`NotSupportedException`): a card is saved only within a payment. `CompleteSaveMethodAsync` answers "not saved". |
| `ListMethodsAsync` | `getBindings.do` | The client's saved cards. The gateway keeps no default, so the first one it lists is flagged as the default and `SetDefaultMethodAsync` only confirms the card is the client's. |
| `RemoveMethodAsync` | `unBindCard.do` | |
| `ChargeAsync` | `getOrderStatusExtended.do` by `orderNumber`, `register.do` with `clientId`, `paymentOrderBinding.do`, `getOrderStatusExtended.do` | The order number is derived from the idempotency key (`k` and 24 hex digits of its SHA-256), so it is the record of the charge: a key whose order exists answers that order and nothing is registered or paid again. The order is read with the same mapping as a hosted payment, so only a deposited order with an amount and a known currency succeeds. A refused payment is declined. A payment that asks for a 3-D Secure step (`acsUrl`) answers the action required outcome with the order's hosted payment page (`formUrl`, already checked against the configured gateway), and the host resolves the settled outcome through `FindChargeAsync`. A call that fails leaves the outcome unknown and throws. An earlier charge with the same key is looked up first, before the card is checked, so a retry still answers it after the card was removed. Registering an order needs a return address: when the host sends none (it sends none when it has no public origin configured) the charge is declined and logged before the gateway is called, and a return address that is not absolute https is refused with an argument error. |
| `FindChargeAsync` | `getOrderStatusExtended.do` by `orderNumber` | Not found only when the gateway answers error code 6 for the key's order number. |

Failures surface as one internal exception type that carries the kind (gateway, transport, unauthorized); the gateway error code, when there is one, is in the message text.
The gateway's own message text and the credentials are never logged or put in a message. A redirect, or an answer that came
from another address than the one posted to, is refused, because every call carries the credentials in its body.

## Assumptions to verify in the sandbox

The flow follows the common ArCa REST protocol and has been tested only against canned answers. Confirm with the bank's test
credentials before going live:

1. The test and live addresses of the ArCa preset, and, for a `custom` bank, that the REST path `/payment/rest/` is the one
   the bank serves.
2. `register.do` answers `orderId` and `formUrl`, with no `errorCode` on success, and the payment page is on the same host and
   port as the gateway. A payment page on another host is refused.
3. `getOrderStatusExtended.do` answers `orderStatus`, `currency`, `authRefNum`, and the `paymentAmountInfo` block with
   `depositedAmount` and `refundedAmount`, all in minor units. A deposited order is paid only when `depositedAmount` is
   above zero and the currency is one the plugin offers; the order `amount` is never used as the paid amount.
4. `refund.do` and `reverse.do` answer `errorCode` `0` on success. An answer with no error code is treated as a refusal.
5. `reverse.do` is accepted for an order that is registered, held or in 3-D Secure, and refused for one that is already paid.
6. Error code 6 means an unregistered order id. An answer with no `orderStatus` and no error code, or an HTTP failure with no
   error code, is a transport failure, never an unpaid order.
7. Pre authorization (`registerPreAuth.do`, `deposit.do`) needs a capture contract in the SDK and is out of scope. An order expiry needs an expiry on the payment instruction in the SDK, and the payment notification callback needs a signature format that is not published.
7a. `getOrderStatusExtended.do` answers an `actionCode` for a declined payment; the plugin maps it to the SDK's failure reasons (`ArcaDeclineReasons`) and treats a code outside the gateway's action code table as a plain decline.
8. Saved cards, never run against the gateway: `register.do` with `clientId` makes the payment page offer to keep the card and `bindingInfo` and `cardAuthInfo` name it afterwards; `getBindings.do` answers `bindings` with `bindingId`, `maskedPan` and `expiryDate` (`YYYYMM`); `unBindCard.do` and `paymentOrderBinding.do` answer `errorCode` `0` on success; `paymentOrderBinding.do` takes the order as `mdOrder` and pays without the payer only when the bank enabled it for the merchant; `getOrderStatusExtended.do` accepts `orderNumber` instead of `orderId` and answers error code 6 for an unknown one; an order number of 25 characters is accepted. Each is in one place: `ArcaFields`, `ArcaCards`, `ArcaOrderNumbers`, `ArcaClientIds`.

## Install

1. Download the signed zip and its `.sha256` file from the release, and check it: `sha256sum -c hostpanel-arca-<version>.zip.sha256`.
2. Add the public key of the release to the host: `PluginSigning__OperatorKeys__0__KeyId` and
   `PluginSigning__OperatorKeys__0__PublicKey`. A package signed with an unknown key is refused with `PLUGIN_SIGNATURE_KEY_UNKNOWN`.
3. In Hostpanel open Settings, Plugin Manager, Install Plugin and upload the zip. Restart from the banner.
4. Open Integrations, the ArCa vPOS card, fill in the settings, keep test mode on first, save and enable.

## Development

```bash
dotnet restore Innovayse.Hostpanel.Plugins.Arca.sln
dotnet build Innovayse.Hostpanel.Plugins.Arca.sln -c Release
dotnet test Innovayse.Hostpanel.Plugins.Arca.sln -c Release
```

The tests run against a fake HTTP handler that answers canned gateway JSON, so they need no network and no credentials.
They cover the request fields, the status mapping, refunds and their retries, cancellation, the settings, what a failure
reveals, the layer rules, and that `plugin.json` names the entry point and declares exactly the settings the code reads, with
texts in English, Russian and Armenian.

```
src/Innovayse.Hostpanel.Plugins.Arca/
  Domain/            currencies, languages, bank presets, address rules, client ids, cards, order numbers, order value types, enums
  Application/       ArcaPaymentGateway (the entry point), ArcaStatusMapper, ArcaStoredCredentialService, Interfaces/IArcaApi (the port)
  Infrastructure/    ArcaApiClient, endpoints, Configuration/, Exceptions/, Json/
  plugin.json        the manifest shipped in the package
  assets/icon.png    the plugin icon named by "icon" in plugin.json
screenshots/arca-cover.webp   the cover image the marketplace shows (WebP, at most 2 MiB), shipped in the package with the other screenshots
design/                       the editable SVG source of every image in screenshots/ (not packaged)
tests/Innovayse.Hostpanel.Plugins.Arca.Tests/   mirrors src/, plus Architecture/ and Support/
rules/                                          the house rules for this repository (start with rules/README.md)
```

See `CONTRIBUTING.md` and `rules/`.

## Signing and release

The package is signed with an Ed25519 key that belongs to Innovayse; the private key exists only as a secret of the protected
`release` environment of this repository. A release is made by a maintainer as described in `rules/plugin.md`: raise
`<Version>` in the project file and `version` in `plugin.json` to the same number, add a `## [X.Y.Z]` section to
`CHANGELOG.md`, merge to `main` once `ci.yml` is green, then push the tag `vX.Y.Z`. `release.yml` builds, tests, waits for a
reviewer to approve the `release` environment, signs the package folder, attaches the zip and its SHA-256 to a GitHub release
and uploads the same zip to the plugin marketplace. The environment secrets and variables it needs are listed at the top of
`.github/workflows/release.yml`; the plugin id `arca` must exist under the official publisher first.

## Brand assets

The ArCa name and logo belong to their owner and are used here only to identify the integration, unaltered. The plugin icon is the official square ArCa symbol, the 512 by 512 PNG the vendor publishes as the app icon of https://www.arca.am/ at https://www.arca.am/logo512.png (listed in https://www.arca.am/manifest.json). The cover and the screenshots show the logo from the header of https://www.arca.am/ on a white panel.

## License

Proprietary. Copyright (c) 2026 Innovayse. All rights reserved. See `LICENSE`.
