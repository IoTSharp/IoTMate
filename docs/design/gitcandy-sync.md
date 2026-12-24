# GitCandy 工程同步与备份

## Role

GitCandy is the remote Git repository and versioned engineering backup backend for IoTMate. IoTMate uses GitCandy instead of inventing a second file synchronization protocol.

## Repository model

One IoTMate workspace can map to one GitCandy repository.

```text
workspace
    ├── src/
    ├── tests/
    ├── devices/
    ├── protocols/
    ├── hmi/
    ├── docs/
    └── iotmate/
```

Git tracks source, profiles, HMI definitions, documentation, test fixtures and confirmed engineering changes. Git LFS is reserved for large HMI resources, fonts, images, firmware packages and approved capture files.

## Default exclusions

- API keys and tokens
- device passwords
- SSH private keys
- production credentials
- Tomur model weights
- Tomur runtime bundles
- `bin/` and `obj/`
- local logs and caches
- unreviewed Agent output
- private field captures unless explicitly selected

Before the first push, IoTMate shows an upload preview with paths, sizes, excluded paths and the target repository.

## Sync contract

Every sync records local revision, remote revision, branch, changed files, conflict count, status and remote commit SHA in local SonnetDB.

Push and pull operations must be cancellable, bounded and resumable. An unknown network result is reconciled by reading the remote ref before another write is attempted.

GitCandy's remote mirror feature is not treated as the complete backup path because its current documentation excludes LFS objects, Issues, PRs, Releases and Packages from the mirror scope. The canonical IoTMate project repository is a GitCandy repository, with GitCandy server-level backup handled separately.
