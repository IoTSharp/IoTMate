# IoTMate

IoTMate is a local-first AI engineering client for devices, protocols, HMI, code, data and field work.

```text
Code, devices, protocols, HMI and data in one engineering workspace.
```

The desktop client is the primary product. The [online workbench](https://iotmate.net/workbench) uses the existing Tibo account service for chat and image generation. Sign in again on the new domain. [Downloads](https://iotmate.net/download/) point to IoTMate Client and the updated browser extension. Local projects, device credentials, local models and execution remain on the client unless the user explicitly enables synchronization.

The initial architecture uses C# and .NET 10, AtomUI for the native cross-platform desktop UI, Tomur for optional local AI, Couplet for local code intelligence, SonnetDB.Core for local engineering state, and GitCandy for versioned project synchronization.

M0 project initialization is complete. The M1 native client foundation now includes the main window, navigation, tool panel, status bar, file and folder pickers, workspace authorization, local preferences, in-window notifications, a Windows tray adapter and a Windows Native AOT publish. M2 is now implementing the workspace engineering slice with bounded browsing, hash-protected text editing, .NET/NuGet recognition, Git diff and commit preview, and bounded build, test and diagnostic task receipts.

Tomur, Couplet, SonnetDB knowledge ingestion, remote synchronization, production deployment and real Linux/macOS window acceptance remain separate roadmap gates. Model quality, remote writes and field device capability are not inferred from a local client build.

## License

IoTMate is licensed under the [GNU Lesser General Public License v3.0 only (LGPL-3.0-only)](LICENSE). Third-party dependencies and subprojects remain under their respective licenses. See [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) for release obligations.
