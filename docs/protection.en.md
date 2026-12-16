# Native MOD encryption

[简体中文](protection.zh-CN.md) · [Documentation](index.en.md)

The packaging page configures native AES-256 for PAK data/index and IoStore data/directory indexes. All operations are embedded in the single executable.

## Recommended: detect the client profile

1. Select UE native AES-256 and keep automatic client detection.
2. Choose the game launcher EXE or Shipping program. The application locates Shipping and original containers, scans AES candidates and validates encrypted originals.
3. Only one fully validated result is filled automatically. The GUID is read from the matching original PAK / UTOC with the correct byte order.
4. The actual program and validation reference remain visible. Select a profile when multiple valid key/GUID combinations exist.
5. Inspection and generation recheck executable/reference fingerprints, key and GUID. Changed files require detection again.

Automatic reference discovery excludes common `_P` patches so newly generated mods are not used as evidence of client key support. Missing independent references, unverified candidates or limited scans do not generate replacement keys. An original PAK / UTOC can be selected explicitly.

Random key generation has been removed. Advanced manual mode is for known client settings and does not imply independent verification.

Keys are hidden by default, remain in the current session and reach the embedded core through stdin. They are excluded from application settings, output manifests and logs. Distribute only `mod`; `files`, `assets` and `originals` are local working material.

## Loading requirements and protection scope

Normal loading from Paks requires mod support and an already registered matching key and GUID. Detection reads existing configuration; it does not modify the game executable or register a new key.

Native encryption deters direct unpacking. A client holds keys at runtime, and tools with matching keys can still read the content. Audio output can be handed to Existing MOD packaging for encryption.

## CLI

Use `modDetectKey` for profile discovery. `modBuild` / `modInspect` accept `keyMode: "auto"`, `keyExe` and optional `keyReference`; missing profile information triggers detection. Advanced manual settings use `keyMode: "manual"`, `encryptionKey` and `keyGuid`. Supply manual keys with `--encryption-key-stdin` to keep them out of configuration files.
