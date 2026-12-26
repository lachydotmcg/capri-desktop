# Cloud voice provider lifetimes

Verified on 19 December 2026. These provider announcements apply to the cloud
voice choices on Windows, macOS and Linux. They do not affect a local voice
server or a voice model run on the user's computer.

| Provider | Current Capri model | Announced lifetime | Follow-up |
|---|---|---|---|
| Fish Audio | `s3-pro-free` | Free under Fish Audio's fair-use limits, with **no end date given**. It replaced `s2.1-pro-free`, whose free window was advertised through 30 November 2026 | Recheck the model page before promising continued free service. |
| OpenAI | `gpt-4o-mini-tts` at `/v1/audio/speech` | Shuts down **6 January 2027**, alongside `tts-1` and `tts-1-hd` | Plan a separate Realtime integration. The announced replacement `gpt-realtime-2.1-mini` requires Realtime and cannot be substituted at the Speech endpoint. |
| Fish Audio | `s1` (optional user-entered model) | Retires **31 December 2026** (verified 21 December 2026) | Requests sent with `model: s1` are automatically served and billed as `s3-pro` ($15.00 per million UTF-8 bytes), which does not interpret S1-style parenthetical emotion tags such as `(happy)`. Audit `Rounded` in `app/Voice.cs` for `s1` handling before or after retirement; do not switch a user's saved model silently. |

Sources: [Fish Audio S3 Pro](https://docs.fish.audio/developer-guide/models-pricing/models/s3-pro),
[Fish Audio pricing](https://docs.fish.audio/developer-guide/models-pricing/pricing-and-rate-limits),
[Fish Audio free API announcement](https://fish.audio/blog/s2-1-pro-free-api/)
and [OpenAI text-to-speech guide](https://developers.openai.com/api/docs/guides/text-to-speech).

Fish Audio `s1` retirement sources (verified 21 December 2026):
[Fish Audio model deprecations](https://docs.fish.audio/developer-guide/models-pricing/deprecations)
and [Migrate from S1](https://docs.fish.audio/developer-guide/models-pricing/migrate-from-s1).

Capri keeps the user's selected provider and model, with one exception: on
Windows, a saved `s2.1-pro-free` on Fish Audio's cloud address moves to
`s3-pro-free`, the free model that replaced it, and she says so once. macOS and
Linux save no Fish Audio model and always use the current free one. Capri never
switches to a paid Fish model, adds a date cutoff, or silently chooses another
provider. Fish Audio serves an unrecognized model as its paid `s3-pro`, so a
retired free name must not stay saved.

When cloud synthesis fails on macOS or Linux, her existing reply path shows and
types the original text; the voice menu records the problem. A slow voice
request also has the existing text timeout fallback.

The macOS and Linux voice menus and key setup disclose these terms. Windows'
existing Fish Audio and OpenAI setup descriptions disclose them too. Windows'
provider and failure behavior is unchanged by these descriptions.

Before the OpenAI deadline, or if Fish Audio ends its free model, review the
official announcement and decide explicitly whether to update support or keep
the warning with graceful failure. Any paid
replacement needs an explicit product decision and user choice. OpenAI Realtime
migration is separate implementation work, including transport, audio handling
and failure tests; a model-name change is insufficient.

Loopback fake-server and menu checks establish request shapes, warnings and
failure handling. They do not establish current provider availability or live
provider acceptance, and no live paid request is required for these checks.
