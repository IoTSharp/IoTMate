# Tomur 本地 AI 集成

## Role

Tomur is an optional local AI runtime for IoTMate. It owns local model assets, provider selection, native runtime bundles, local inference APIs, runtime diagnostics and local model download operations.

IoTMate owns the IoT engineering domain, tool policy, approvals, device profiles, protocol profiles and engineering workflows.

## Integration boundary

The first integration uses Tomur's loopback HTTP API. IoTMate should not copy Tomur source or fork its local runtime into the client.

Expected endpoints include the documented local compatibility surface.

```text
GET  /health
GET  /api/version
GET  /v1/models
POST /v1/chat/completions
POST /api/chat
GET  /api/runtime/status
GET  /api/models/installed
```

The exact availability of each endpoint must be read from the running Tomur version. IoTMate must show an explicit unavailable state when a local model, runtime bundle or provider is missing.

## Model policy

```text
Local Tomur model
    sensitive or offline work

iotmate.net/v1
    user-selected remote model

Custom OpenAI-compatible provider
    enterprise or private model endpoint
```

The client must display the selected provider and the data boundary before a task starts.

## Agent ownership

Microsoft Agent Framework in IoTMate remains the primary task and approval orchestrator. Tomur's local agent loop can be supported as a compatibility path, but IoTMate must avoid two independent approval and audit systems for the same side effect.
