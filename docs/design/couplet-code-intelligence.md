# Couplet 代码知识集成

## Role

Couplet is the local-first code knowledge and context engine for IoTMate Code. It owns workspace discovery, language adapters, incremental indexing, code graph queries, hybrid retrieval and context-pack generation.

Couplet uses SonnetDB.Core as its only data engine. IoTMate must not add a second graph store, vector store, SQLite index or relationship edge table around Couplet.

## IoTMate integration

The first integration can use Couplet's typed MCP or local daemon contract. A direct in-process reference should wait for Couplet's AOT, recovery and capacity gates to close.

Expected read-only capabilities include:

- workspace status
- code search
- symbol lookup
- symbol relationships
- dependency paths
- impact analysis
- change context
- context pack

IoTMate sends the context pack to the Agent Framework. Couplet never receives device credentials, model API keys or excluded files.

## Revision boundary

Every context result must carry workspace revision, index revision, parser version, source span and provenance. A stale index is shown as stale and is not silently presented as current project truth.

Couplet's current C1 documentation records unfinished correctness/recovery, performance/capacity, cross-process and long-stability gates. IoTMate will not mark Couplet-backed code intelligence as production-ready until those gates have independent evidence.
