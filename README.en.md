# IoTMate

IoTMate is a local-first AI engineering client for devices, protocols, HMI, code, data and field work.

```text
Code, devices, protocols, HMI and data in one engineering workspace.
```

The desktop client is the primary product. `https://iotmate.net/` is the lightweight portal for product information, downloads, documentation, selected synchronization and backup controls. Local projects, device credentials, local models and execution remain on the client unless the user explicitly enables synchronization.

The initial architecture uses C# and .NET 10, AtomUI for the native cross-platform desktop UI, Tomur for optional local AI, Couplet for local code intelligence, SonnetDB.Core for local engineering state, and GitCandy for versioned project synchronization.

The current repository is an initialization slice. Device protocols, Couplet and Tomur integration, GitCandy synchronization, production deployment and Native AOT release acceptance are tracked separately in the roadmap.
