# POSE-DB-01 reference import

The 2026-10-29 source snapshot contains **288 poses and 1,439 angle images**. The four series contain 80, 73, 80 and 55 poses respectively. One source pose has only four angles; the importer preserves the source inventory instead of inventing the missing image.

`collect.py` reads the public HTML catalogue without executing its JavaScript, preserves the usage notice, downloads original PNGs and records SHA-256, dimensions and byte counts. `titles.zh-CN.json` contains Chinese action labels for all 288 poses. Original Japanese names remain in the catalogue and database.

Original PNGs are stored under ignored `output/` and in `PoseReferenceImages` for model input. They are not repository assets, static web files or a Tibo image-download API. The browser loads source thumbnails directly, sends no referrer and links to the original image. Source availability therefore affects previews. The source permits creative reference use and prohibits redistribution of image data; preserving a link does not grant additional licensing rights.

Collect on Windows with the existing Python installation and `requests`:

```powershell
python tools/pose-gallery/collect.py --output D:\source\tibo\output\pose-import\20261029 --seconds 1200 --workers 4
```

Each invocation is limited to 2,000 source items, four workers, 8 MiB per response and a declared wall-clock deadline. Requests use persistent connections with at most one fallback through `http://127.0.0.1:7890`. Rerunning verifies existing files and resumes missing files. Do not alter an existing batch's source snapshot. A changed catalogue needs a new dated output directory and reviewed Chinese labels.

After building the API, import with the intended SonnetDB connection supplied through the process environment/configuration. The command exits without starting the web server:

```powershell
dotnet apps/IoTMate.OnlineApi/bin/Release/net10.0/IoTMate.OnlineApi.dll --PoseImport:Directory D:\source\IoTMate\output\pose-import\20261029
dotnet apps/IoTMate.OnlineApi/bin/Release/net10.0/IoTMate.OnlineApi.dll --PoseImport:Directory D:\source\IoTMate\output\pose-import\20261029 --PoseImport:VerifyOnly true
```

The importer validates the entire manifest and every file before writing. It creates only the additive `PoseLibraryItems` and `PoseReferenceImages` tables, inserts stable IDs, skips identical records and refuses conflicting or partially present records. Existing users, sessions, conversations and generated images are untouched. A 20-minute cancellation deadline bounds each invocation. Verification mode reads every database image and compares its bytes and SHA-256 with the frozen manifest. A timed-out import is not automatically retried: inspect the original database state first. `--PoseImport:InspectOnly true` reads only the two imported tables and reports matching row IDs. The one bounded retry exception is SonnetDB's explicit rejection *before WAL append* for a current checkpoint budget: after confirming both row IDs remain absent, the importer backs off 1, 2, 4 and 8 seconds, for at most five attempts. Other failures and uncertain commits are never retried.

For the isolated integration check, build the API and web application, then run:

```powershell
node tools/pose-gallery/verify.mjs D:\source\tibo\output\pose-import\20261029
```

This uses five real downloaded angles, a disposable local SonnetDB container and a mock model gateway. It checks corruption rejection before writes, idempotency, private original-image routes, byte-exact model input, restart persistence, Chinese search, grouped camera angles, draft preservation and mobile layout. It uses the installed Playwright CLI and removes the task container, test token, keys and browser session. It does not call a paid model or deploy production services.
