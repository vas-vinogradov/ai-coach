# Architecture

Current source of truth for AI-assisted capture:

- `reasoning-engine-v1.md` - Accepted / Frozen on 2026-07-01. This is the current architecture direction for Roadmap80 AI-assisted capture.
- `current-context-v1.md` - Proposed companion design for selecting and packaging context for AI calls within the reasoning engine.
- `agent-session-v1.md` - Proposed persistent orchestration-state design for multi-turn reasoning across reloads, restarts, and delayed answers.
- `internal-tool-runtime-v1.md` - Proposed internal MCP-like tool runtime model for observable and reliable tool execution before MCP exposure.

Historical context:

- `capture-pipeline-v2.md` - Superseded by `reasoning-engine-v1.md`. Retained to show the earlier fixed pipeline model before the architecture shifted to an iterative `WorkingMemory` / `DraftProposal` reasoning engine.
