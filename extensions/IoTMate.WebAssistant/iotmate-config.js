// Shared runtime configuration for the Tibo browser extension.
// The extension never reads or stores the HttpOnly tibo.session cookie.
globalThis.TiboExtensionConfig = Object.freeze({
  origin: "https://iotmate.net",
  loginPath: "/workbench?from=iotmate-web-assistant",
  defaultModel: "gpt-6.1-sol",
});
