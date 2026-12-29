# IoTMate Online API

`IoTMate.OnlineApi` is the server-side boundary for IoTMate accounts and the online workbench.

- ASP.NET Core Identity stores personal users, roles and claims through the SonnetDB EF Core provider.
- Login accepts the same email and password as sub2api. Every login calls sub2api; the returned access and refresh tokens are protected with ASP.NET Data Protection and stored in SonnetDB.
- `POST /api/sonnet/auth/embedded` accepts the sub2api embedded launch access token once, validates it with `user/profile`, maps the remote user by `Sub2ApiUserId` and email, and signs in a IoTMate HttpOnly cookie. Embedded sessions relay the current browser IP and User-Agent to sub2api so its session binding remains valid. The access token is never returned to the browser or stored in browser storage; the iframe launch URL is responsible for clearing it after the exchange.
- `/api/iotmate/conversations/*` stores messages and generated image bytes. Chat requests advertise a standard OpenAI `generate_image` function tool; the model decides whether to call it, IoTMate executes the call, stores the result, and sends the tool result back to the model. `/api/iotmate/images/{id}` serves an image only to its owner.
- `/api/iotmate/prompt-library` serves authenticated, database-backed `writing` and `image` prompt records with search, category filters, pagination, source links and original preview-image URLs. The checked-in seed contains eight curated writing prompts from `PlexPt/awesome-chatgpt-prompts-zh` and twelve image prompts parsed directly from `ZeroLu/awesome-gpt-image`'s original `README.zh-CN.md`; both source repositories are MIT licensed. The IoTMate seed does not consume SonnetArt's derived prompt JSON.
- `/api/iotmate/pose-library` combines four original Chinese pose references with imported SonnetDB pose records. Web and desktop clients browse categories, search Chinese action labels and select a camera angle without replacing the user's draft. Imported previews load directly from the source site, with an original-source link and no referrer; imported PNG bytes are private model inputs and are not exposed by `/poses/{id}/reference`. Image generation accepts `poseId`, `includePoseReference` and `size`; reference requests read and verify the selected PNG from SonnetDB before sending it through `/v1/images/edits`. Text-only requests use `/v1/images/generations` with the same selected model. The gateway enforces model availability and permissions; uncertain results are never automatically retried. See [the bounded import workflow](../../tools/pose-gallery/README.md). Uploads and identity/garment slots remain outside this version.
- Successful email, registration, two-factor and embedded logins immediately ensure a server-managed OpenAI-compatible Key when the account has an active OpenAI group. The Key remains encrypted in SonnetDB; a failed provisioning attempt does not reject login, and the first model, chat or image request retries through the same server-side path. Concurrent first-use requests share one bounded in-process provisioning lock.
- `/v1/*` and the account routes are server-side proxies. IoTMate obtains a personal gateway Key on the backend, separately from the upstream account token. The browser uses the IoTMate HttpOnly cookie and never sends the upstream session token or managed gateway Key. Caddy preserves `/v1/*` access for external clients presenting their own API Key.

Local build:

```powershell
dotnet restore IoTMate.OnlineApi.csproj
dotnet build IoTMate.OnlineApi.csproj -c Release
dotnet run --project IoTMate.OnlineApi.csproj --urls http://127.0.0.1:8090
```

Required settings are `ConnectionStrings:SonnetDB` and `Sub2Api:BaseUrl`. Production also needs a persistent `DataProtection:KeyPath` volume. The deployment compose file supplies `sonnetdb`, `iotmate-online-api`, and `SONNETDB_TOKEN`.

Production connections use `Protocol=frame-http2` on port 5081. Cookie-authenticated mutations require `X-IoTMate-Request: 1`. Image requests prefer `b64_json`; the storage adapter also accepts image Data URLs and HTTP(S) image URLs. The independent SonnetDB service stores the bytes, rather than an expiring upstream URL.

The 2026-10-24 production deployment passed real email login, model tool execution, image download, relogin history/image byte verification, and upstream token refresh. The Sonnet deployment repository holds the release receipt, image identities and rollback backup location. Local regression is `node tests/release-integration.mjs` with `IOTMATE_TEST_TOKEN_FILE` pointing to a token for the isolated SonnetDB test container on ports 25080/25081; the fixture enforces the account-token/gateway-Key boundary and tests Data URL persistence, ownership and an API restart.
