# DEC-02 — Parse Diagnostics and Bounded Reader

**Status:** Initial shared contract implemented; integration into existing format readers is incremental.

## Delivered

- `ParseResult<T>` distinguishes Success, Partial and Failure without changing legacy reader signatures.
- Diagnostics carry severity, stable code, absolute byte offset and optional block/context label.
- Opaque ranges record absolute offset, length and reason without pretending the bytes were decoded.
- `BoundedBinaryReader` reads little-endian primitives inside a fixed memory region.
- `ReadSlice` advances the parent and creates a child reader that cannot cross the declared child boundary.
- Bounds violations throw `BinaryParseException`, which can be converted to a structured diagnostic.

## Compatibility

The existing `BinCursor`, `WorldFile`, `NodeFile`, `SecDat` and other readers are intentionally unchanged in this first increment. This avoids silently changing established import/save behavior. The new contract is additive and can be adopted one parser at a time.

## Current limitations

- No existing format reader has been migrated yet.
- The repository currently has no dedicated regression test project.
- No local .NET build was run from this GitHub-only session. The user must not treat this commit as build-verified.
- Opaque ranges are metadata only; callers remain responsible for retaining the corresponding original source buffer.

## Adoption order

1. Add contract-level tests when a test project is introduced or available.
2. Integrate first with a low-risk reader and compare outputs against the legacy reader.
3. Add malformed/truncated-input tests and preserve existing behavior for valid samples.
4. Migrate world/template readers only after parity is demonstrated.
