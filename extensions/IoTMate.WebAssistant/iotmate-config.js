// Shared runtime configuration for the IoTMate browser extension.
// The extension never reads or stores the HttpOnly iotmate.session cookie.
globalThis.IoTMateExtensionConfig = Object.freeze({
  origin: "https://iotmate.net",
  loginPath: "/workbench?from=iotmate-web-assistant",
  defaultModel: "gpt-6.1-sol",
});
