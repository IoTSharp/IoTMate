# 数据边界

## Client-local authority

The client is authoritative for local project files, device credentials, local model weights, device network settings, serial captures, approval state and unselected field data.

## Cloud-controlled data

The portal can store account data, public documentation, download metadata, selected encrypted backups, sync manifests and user-selected GitCandy repository links.

## Model routing

`iotmate.net/v1` is a model gateway route. It does not become a second IoTMate database or agent execution service. The production edge maps it to the existing `sonnet.vip` upstream and preserves authorization, streaming, usage and error semantics.

## Secret handling

Secrets are kept in platform credential storage or a separately protected local store. They are never written into GitCandy repositories, Couplet indexes, SonnetDB context packs, public logs or Agent prompts.
