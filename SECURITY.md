# Security and privacy

## No telemetry unless you opt in

The app has no analytics and no usage pings. Crash reports are off until you pick Help > Send crash reports (Windows only). Then, a minute and a half after she starts, she sends any new crash, freeze or unexpected-close lines from her log (up to 30), her version, your Windows version and whether she's the Store copy to `capri-reactions.lachydotmcg.workers.dev/crash`, with saved keys, your user folder, your user name and your PC's name taken out first.

Two exceptions:

- **Capri Remote on a phone** sends one anonymous count a day, with no key, chat or id. See **Phone only with a key** below.
- **The Quest build** carries a Meta telemetry ID from Meta's SDK.

We never receive your chat logs, transcriptions, screenshots, files, keys or notes, except encrypted Remote traffic we can't read, and chats you send through a Capri code or the free phone brain, which our worker passes on without saving.

Your settings, chats, transcripts, notes and error logs are stored on your PC, in `%LOCALAPPDATA%\Capri` on Windows. Keys you save are encrypted for your Windows account. On Mac and Linux they sit unencrypted in local files that only your account can read. If you pick an Obsidian vault for her notes, they live in that vault instead, and go wherever your vault syncs.

The [code is public](https://github.com/lachydotmcg/capri-desktop), so you can check all of this yourself.

## What the website counts

The website is separate from the app. Its Cloudflare worker, `capri-reactions`, runs the counters and help chat, and also a few app features. It keeps only these:

- **Download and star totals.** Two running totals. Each IP address counts once a day. To tell, the worker stores a SHA-256 hash of your IP, the day, the counter's name and a salt, never the IP itself. Old hashes are deleted the next time someone presses one of those buttons on a later day.
- **Help chat counts.** How many questions and pictures each visitor sent that day, under the same kind of hash, plus a total for each day. Old visitor counts are deleted by later help requests. The daily totals stay. The help bot in the Capri Discord asks through the same worker, counted under a salted daily hash of the Discord user id.
- **Mod installs and ratings.** Each mod's install count, where one IP address counts once a day per mod, under the same kind of hash. Each rating is kept with a salted hash of the rater's IP and no day, so it stays and can be changed later.
- **Crash reports.** Only sent if you turned them on. Each keeps the day, version, platform, Windows version, Store flag and the cleaned lines, for 90 days. One address can send 5 a day, counted under a salted daily hash that later reports delete.
- **Capri codes.** Each code's salted hash, name, kind, budget, spend, request count and last use. Never the chats sent with it.
- **Phone counts.** The daily phone count and free phone brain counts. See **Capri Remote** below.

The project's own stats page and code admin need keys only the project has.

Your browser also remembers that you pressed the star, in its own local storage.

In the website's **help chat**, what you type, your last few messages and any picture you add go through the worker to Claude or Cloudflare Workers AI, on the project's accounts, to get you an answer. The worker doesn't save them. Your browser keeps that chat in session storage for that tab.

Cloudflare logging is on for the worker. If no model can answer, the worker logs the errors they gave back. Those errors aren't scrubbed, so one could repeat part of what you asked. For Capri codes it logs only the names of request fields it dropped and which of its keys was refused.

GitHub hosts the website and the downloads, and Microsoft hosts the Store copy. Cloudflare runs the counters, help chat and Remote relay. They keep their own logs under their own privacy policies, and so does Anthropic for help chat and Capri code requests. The site's fonts, scripts and pictures come from the site itself, with no third-party analytics. When you visit, your browser asks GitHub for the latest release and the changelog.

## What the app connects to

| What | Where it goes | When |
| --- | --- | --- |
| Update checks | `api.github.com` | After she starts, then every three hours on Windows and every six on Mac and Linux, or when you check |
| Updates | `github.com` | On Windows, and in the Linux AppImage or Capri.app on a Mac, a new release downloads by itself. Other Mac and Linux copies send you to the release page |
| Crash reports | `capri-reactions.lachydotmcg.workers.dev/crash` | Only if you turn on Help > Send crash reports (Windows only). A minute and a half after she starts, if there are new crash lines. See the top of this page |
| Free voice and ears packs | GitHub releases | The installer gets the free voice. The app gets any missing free voice or ears pack when she starts |
| Brain, vision, HD voice and wake word packs | GitHub releases and `huggingface.co` | When you set one up or turn it on. If one goes missing while it's still on, she gets it again. Ollama downloads its own models |
| Local brains and HD voice | Addresses on your own PC | When she finds, loads and uses them |
| Cloud brains and voices | Your provider, or the server address you entered | After you connect one: model lists, tests, chats, speech and jobs. Greetings, screen watching and memory summaries can send requests by themselves, depending on your settings |
| Capri codes | `capri-reactions.lachydotmcg.workers.dev/brain` | When you use a Capri code as your Claude key. Her Claude requests go through our worker. See **Capri codes** below |
| Windows online speech | Microsoft, through Windows | During voice chat, when her own ears aren't ready or don't cover your language, if online speech is on in Windows |
| Searches, music and web links | DuckDuckGo, YouTube and the sites you ask for | When you ask for a search, a song or a site, or press a link. Your search words go to that site. Her computer, off by default, opens Bing in its own browser |
| Weather | `geocoding-api.open-meteo.com` and `api.open-meteo.com` | Only if you turn Weather on: when you ask, and about every 30 minutes from 6am to 9pm if you set a home city. Sends the place name, then its map position |
| Email | Your email provider's mail servers, such as `imap.gmail.com` | Only after you connect an email with an app password. She reads, moves and sends mail for her mail tools, and stays connected while Watch for new mail is on |
| Plug-ins | The service each plug-in names, such as `mcp.notion.com` | Only after you turn one on: its sign-in, its tool list, and the tool calls she makes with what she puts in them |
| Mods directory | `api.github.com`, `raw.githubusercontent.com` and `capri-reactions.lachydotmcg.workers.dev/mods` | When you open Mods: the list, previews, READMEs, install counts and ratings. Installing a mod adds one to its count, and rating one sends your stars |
| Mods you add | The hosts they use | A web tool reads only the hosts it lists, once you turn it on. A code mod runs on your PC and can connect anywhere. Mods tells you when one uses the network |
| Discord status | The Discord app on your PC, and `capriai.app` | On by default. She passes her activity text, version, start time and links, and Discord shares your status. She checks her website for the status pictures |
| Discord bot | Discord, and npm on the first connection | Only after you set up your own bot in Mainframe. Its first connection installs pinned voice packages from npm. In a call it hears people and speaks her replies. See [its privacy notes](discord-companion/README.md#privacy) |
| Capri Remote | `capri-remote.lachydotmcg.workers.dev` on Cloudflare | While Remote is on (Windows only, off by default) |
| Phone notifications | The push service of your phone's browser, such as `fcm.googleapis.com` or `web.push.apple.com` | Only if a paired phone turns them on. Each one is end-to-end encrypted |
| Room window | `capriai.app` | When you open it, she loads its page from her website |
| The Quest build | Your brain, hearing and voice providers | With your keys: NVIDIA, OpenAI, Claude or DeepSeek to chat, Groq, OpenAI or Fish Audio to hear you, and Fish Audio to speak |

Anything online sees ordinary connection details, such as your IP address and the address asked for.

## Capri Remote

Your PC and phone's browser connect out to a Cloudflare Worker, with one Durable Object per room. Remote is Windows only and off by default.

- **Pairing.** Scan the QR, check the code matches on both devices, then press Allow on your PC. A QR works once, for up to 10 minutes. A paired phone can also request a one-time link for another browser, which pairs without a new Allow. A phone a link added can't make links itself, and each phone can ask for one a minute.
- **Private traffic.** Messages, her replies, screen frames, call audio, her voice and keys sent to the PC are end-to-end encrypted. We can't read them. The pairing key follows `#` in the link, so it never reaches GitHub Pages or the relay. The relay never gets device or session keys either.
- **What the relay sees.** Room and device ids, timestamps, online phones, and encrypted frame sizes and timing. It also receives PC and device tokens at sign-in and the one-time code at pairing. Cloudflare sees ordinary connection details such as IP addresses.
- **What the relay keeps.** SHA-256 hashes of the PC token, device tokens and current one-time code, device ids and timestamps. A phone's token hash is deleted when the PC revokes it. A room is deleted 30 days after its PC was last seen. Messages aren't stored there.
- **Relay logs.** Cloudflare logging is on for errors only: the relay records an error's stack or text. It never logs frames, and Cloudflare's per-request logs are off.
- **Abuse limits.** The relay counts new connections and pairing changes per IP address over a minute, with Cloudflare's rate limiter, so one address can't run up costs. It doesn't save addresses.
- **On your PC.** The room id, PC token and each phone's device id, key, name and date are saved with DPAPI encryption for your Windows user. The PC doesn't keep phone tokens.
- **In your phone's browser.** IndexedDB keeps the room id, device id, device token and device key. localStorage keeps the PC's name and pairing date, and separately up to 40 chats with no timed expiry. Reopening loads the last 200 messages per chat. Unpairing or removal leaves saved chats. Clear capriai.app site data to erase them.
- **Removing a phone.** Revoke on the PC removes its saved pairing. The relay deletes its token hash and closes its connection when the PC reaches it, or at the PC's next sign-in if offline. The phone clears its pairing when it receives the removal notice, or when the relay rejects the removed phone. Unpair while connected to your PC tells it too; otherwise it only clears this browser's pairing. Revoking a phone also revokes the phones its links added. Remove all phones revokes every phone and starts a fresh room and PC token, so a phone the relay didn't hear about is cut off too.
- **Keys sent to the PC.** They travel end-to-end encrypted and are saved with DPAPI, just like a key typed in her Mainframe. They are never sent back to the phone.
- **Screen view.** Frames go only while a phone watches, end-to-end encrypted. A badge stays on the PC while a phone watches or calls.
- **Phone notifications.** If a paired phone turns them on, your PC sends each one straight to that browser's push service (Google, Mozilla, Apple or Microsoft), not through the relay. The text is end-to-end encrypted. The push service sees when it was sent, its size, how urgent it is and, for a job, a short job id.
- **Phone only with a key.** Your own key is saved in localStorage in that browser on capriai.app. It goes straight to your chosen provider with your chat: Anthropic (`api.anthropic.com`), OpenAI (`api.openai.com`), Google AI (`generativelanguage.googleapis.com`), OpenRouter (`openrouter.ai`) or DeepSeek (`api.deepseek.com`). Saved chat stays in that browser. Those requests use no relay and pass through nothing of ours. Once a UTC day, after her first reply that worked with either phone brain, the page also sends `capri-reactions.lachydotmcg.workers.dev/phone-day` two yes/no flags (this browser's first count, and whether it's also paired with a PC). That request carries no key, chat or id, and the worker adds it to the day's totals without storing anything about the sender.
- **Free phone brain.** The page sends the newest chat turns to `capri-reactions.lachydotmcg.workers.dev/free`, which passes at most 12 turns and 6,000 characters to Workers AI (Gemma) with the worker's own prompt. A client system turn, model, limits and every other field are dropped, and chat-template markers are stripped. The worker stores and logs no chat. It counts 15 messages a UTC day per salted daily hash of the connection address (an IPv6 address by its /64), and before each call it holds that call's upper-bound cost against a shared 10,000-Neuron daily ceiling, so the route itself never spends more than that in a day. Counts older than yesterday are deleted on the next free message. Many addresses can still use up the day's pool; that closes the free brain until midnight UTC and costs nothing more.
- **Shared site storage.** Capri Remote shares browser storage with the rest of capriai.app. A script on any capriai.app page could read a phone-only key, saved chats and the phone's relay sign-in, but not its encryption key. Those pages run only the site's own scripts, plus YouTube's player script on the home page after you press Play on her song. Remote's own page allows only its own scripts.

## Your brain and voice providers

What you send to OpenAI, Claude, DeepSeek, NVIDIA, Google AI (Gemini), OpenRouter, xAI (`api.x.ai`), OpenCode Go, Fish Audio or ElevenLabs goes straight from your PC to them with your own key, including NVIDIA's free key. A custom OpenAI-compatible provider or server gets what you send it at the address you entered. Your own Claude or ChatGPT plan goes through Claude Code or Codex on your PC, which talk to Anthropic or OpenAI themselves. On Mac and Linux, ChatGPT plan signs in at `auth.openai.com`. Those provider requests do not pass through anything of ours, except Capri codes.

**Capri codes.** A Capri code goes in as your Claude key. Her Claude requests then go to `capri-reactions.lachydotmcg.workers.dev/brain`, which checks the code and passes the request to Claude Haiku 5.5 on the project's Anthropic account. The worker passes the request on without saving it, and counts the cost Claude reports. It keeps only the code's usage, listed under **What the website counts**.

Google AI requests go to `generativelanguage.googleapis.com/v1beta/openai/`; OpenRouter requests go to `openrouter.ai/api/v1`; OpenCode Go requests go to `opencode.ai/inference/go`. A brain key goes only to its provider, and authenticated brain requests do not follow redirects. A custom provider key goes only to the address you entered, and authenticated requests there do not follow redirects. OpenRouter gets `X-Title: Capri`, with no `HTTP-Referer` or user identifier added by Capri. OpenRouter routes the request to the provider serving the selected model, whose privacy policy also applies. OpenCode Go gets a random `x-opencode-session` ID scoped to the conversation and credential so it can route requests and reuse its prompt cache. Capri sends that ID only to OpenCode.

What a provider logs or keeps is up to them, under their own privacy policy.

- **A brain** can receive your chat history, transcriptions, notes, memories, screenshots, files and tool results, whatever the job needs.
- **A voice service** receives the words to speak and your voice settings.
- **ElevenLabs voice chat** also receives your mic audio, remembered context and tool results, and its hosted agent runs on Gemini.
- **Fish Audio's voice creation** uploads the clip you pick.

A local brain, her own ears and her local voices stay on your PC. A custom brain or voice server gets what you send it, wherever you pointed it.

## Omarchy integration (Linux)

On Linux, when Capri is started with `--companion-bridge`, she starts a small listener on a random loopback port. It writes `companion-listener.json` in her data folder with mode 0600 and a random token. An Omarchy shell plugin can then ask her to speak a line, play a fixed gesture, change her quiet state, receive a coarse ambient event, report state, or show her pet or Mainframe. Guards she accepts expire about thirty seconds after her last companion request, and every companion request keeps them alive, so a plugin holds a guard only while it keeps talking to her. The listener is loopback only, rejects browser origins, caps request size and time, and has no way to run commands, open apps or bypass her safety rules. It is off unless she is started with that flag. The plugin and its event list live in their own repository.

## Windows or your antivirus warned me

Her Windows builds on GitHub and the website aren't code signed, and each new release starts with no reputation, so you may see **Windows protected your PC**. An unrecognized-app or unknown-publisher warning is a reputation warning, distinct from a named malware detection. Verify the source and checksum below before deciding whether to run the file.

If Defender, another antivirus or VirusTotal reports malware, including a named Trojan detection, do not run, restore or allow the file. Keep it quarantined and send the antivirus product, exact detection text, file path, download source and Capri version to the maintainers in your support ticket or the Discord. Being unsigned or downloaded from an official source does not establish a false alarm.

1. Only download her from the [official release page](https://github.com/lachydotmcg/capri-desktop/releases/latest) or the [official website](https://capriai.app/).
2. In PowerShell, from your download folder, run:

   ```powershell
   Get-FileHash -LiteralPath .\Capri-Setup.exe -Algorithm SHA256
   ```

3. Compare the `Hash` with the `Capri-Setup.exe` line in [`SHA256SUMS.txt`](https://github.com/lachydotmcg/capri-desktop/releases/latest/download/SHA256SUMS.txt) on the same release. A match means you have the file we published; it does not prove the file is safe or resolve a malware detection.

On a Mac, run `shasum -a 256 Capri-mac-apple-silicon.zip` (or `Capri-mac-intel.zip`). On Linux, put `SHA256SUMS.txt` next to your download and run `sha256sum -c --ignore-missing SHA256SUMS.txt`. Every file on a release, Windows, Mac, Linux and Quest, has its line there.

Real releases are only at [github.com/lachydotmcg/capri-desktop/releases](https://github.com/lachydotmcg/capri-desktop/releases). A repo under any other GitHub account that copies this README isn't ours, even if it looks the same.

Keep your antivirus on. A matching hash is not a reason to restore a quarantined file before the detection has been reviewed.

You can also build her yourself from the public code. [CONTRIBUTING.md](CONTRIBUTING.md) has what you need.

## Reporting a problem

Tell us in the [Discord](https://discord.gg/capridesktop) or open a [GitHub issue](https://github.com/lachydotmcg/capri-desktop/issues). If it's a security hole, open a ticket in the Discord instead, so the details stay private until it's fixed.
