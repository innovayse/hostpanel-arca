# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Changed

- Wrapped two long lines in the icon test.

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
