# Native AOT 与平台门禁

## Desktop

The desktop client uses AtomUI on Avalonia and a C# composition root. `IoTMateAot=true` enables the Native AOT publish path. Normal builds and AOT publishes are separate evidence gates.

Windows, Linux and macOS must each be published from a supported build environment. A Windows AOT publish does not prove Linux or macOS readiness.

## Portal

The portal uses ASP.NET Core Minimal API and static files. ASP.NET Core's Native AOT guidance supports Minimal APIs and static files, while MVC is outside the supported Native AOT path. JSON endpoints must use source-generated contracts or fixed text responses.

## Required evidence

- normal Release build
- unit tests
- win-x64 Native AOT publish
- linux-x64 or linux-arm64 Native AOT publish
- macOS publish when the build host is available
- trim/AOT warnings reviewed
- startup smoke
- native window input and DPI smoke
- clean machine launch
- rollback and uninstallation evidence
