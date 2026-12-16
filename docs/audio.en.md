# Audio library and replacement

[简体中文](audio.zh-CN.md) · [Documentation](index.en.md)

## Browse, listen and replace

1. Choose an unpacked directory or a UTOC / Paks container and scan the audio library. Discovery needs no replacement WAVs.
2. Search names, filter folders or status, and listen to originals in the list. Previous/next and continuous original playback are available.
3. Assign a WAV to each desired entry or drop it onto the row. A WAV folder can batch-match original names and subfolders. Check which assigned replacements to include.
4. Inspect selected replacements and build a standard audio mod. Use **Send to packaging / encryption** for centralized output encryption.

## Source containers and input keys

Unpacked folders link their original container from unpacking metadata when available. Otherwise choose it once under source settings to retain IoStore identity and dependencies. The source AES key reads existing resources; output encryption is configured on the packaging page.

## Formats and processing scope

The library distinguishes playable, replaceable and unsupported entries. Bink decoding is embedded, while standalone WAV, OGG / Opus, MP3 and FLAC use browser playback. Unsupported codecs remain listed with a reason. Long Bink previews play the first two minutes. Wwise banks and unknown SoundWave layouts may need an additional adapter.

Replacement currently supports Bink v1 SoundWave with one streamed UBULK payload, 48 kHz mono/stereo. WAV inputs support PCM 8/16/24/32-bit and float32, with rate/channel conversion. Limits are 256 MiB and 10 minutes per WAV, and 5000 replacements per build. Layout compatibility is checked before generation.

## Output and installation

Audio decoding, encoding and container handling are embedded in the single EXE. Sources and WAVs remain read-only. Output contains matching PAK / UTOC / UCAS files; install all three. Distribute only `mod`; other folders are working material.

[Native encryption and client loading requirements](protection.en.md)
