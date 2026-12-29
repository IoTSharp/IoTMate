# IoTMate browser extension

This directory contains the IoTMate-maintained browser extension based on
`ai-page-summarizer` at upstream commit `0c52c2d`. The upstream MIT license and
copyright notice remain in [LICENSE](./LICENSE).

## Account and model behavior

Release 1.0.1 uses `/api/online/chat/completions` for the signed-in user. The `/v1` URL is reserved for external API keys.

- The default provider is `IoTMate`.
- The service worker checks `https://iotmate.net/api/sonnet/user/profile` before an
  IoTMate request. A successful response is the source of truth for the current
  login state.
- IoTMate requests use the browser's `iotmate.session` HttpOnly cookie with
  `credentials: include`. The extension never reads, copies, or stores that
  cookie or the upstream access and refresh tokens.
- When no IoTMate session exists, the side panel offers a link to register or log
  in at `https://iotmate.net`. After the account page is completed, use the
  re-check button in the side panel.
- The existing online providers and local providers remain available from the
  advanced provider selector as fallback choices. Their API keys and local
  endpoints continue to use the upstream storage and settings page.

## Extension entry points

- `background.js` owns page access, IoTMate session checks, authenticated online
  requests, local-model requests, and the side-panel action setup.
- `sidepanel.html` and `sidepanel.js` summarize the active page and provide
  follow-up chat.
- `popup.html` and `popup.js` select a provider and prepare the side panel.
- `options.html` and `options.js` configure fallback online and local models.

The upstream `sidepanel.js` content-script declaration was removed from the
manifest. Page extraction uses `chrome.scripting.executeScript` only when the
user starts a summary, so the extension does not initialize side-panel DOM in
ordinary pages.

## Development

Load `extensions/IoTMate.WebAssistant` as an unpacked MV3 extension from Edge or Chrome.
The checked-in default origin is `https://iotmate.net`. For a local online API, change
the `origin` value in `iotmate-config.js` for the local test copy and restore it
before packaging a release.

The repository has no npm build step for this upstream extension. Validation is
performed with JSON parsing, JavaScript syntax checks, manifest path checks and
the browser's unpacked-extension loader.
