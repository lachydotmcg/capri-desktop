# Security and privacy

## No telemetry unless you opt in

The app has no analytics and no usage pings. Crash reports are off until you pick Help > Send crash reports (Windows only). Then, a minute and a half after she starts, she sends any new crash, freeze or unexpected-close lines from her log (up to 30), her version, your Windows version and whether she's the Store copy to `capri-reactions.lachydotmcg.workers.dev/crash`, with saved keys, your user folder, your user name and your PC's name taken out first.

Three exceptions:

- **Points and rewards** is on by default. While it's on, she tells our worker each time you earn points (time with her, chats, head pats, board games, follows), and when you buy a reward or a Max pass, under an id for your PC. It never sends what you said. Turn it off in Mainframe > Settings > HABITS or PRIVACY. See **Points and Max passes** below.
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
- **Points and Max passes.** Each PC that uses points gets a random id and a key pair; the worker keeps the id, the public key, when it was made and a salted hash of your IP address range. Against that id it keeps your balance, lifetime points, today's missions, what you own, follows, milestones, coin flips, treats and Max pass purchases. A Max pass is a Capri code (see below) tied to that id, kept with a salted daily hash of your IP address and network, to limit passes a day.

The project's own stats page and code admin need keys only the project has.

Your browser also remembers that you pressed the star, in its own local storage.

In the website's **help chat**, what you type, your last few messages and any picture you add go through the worker to Claude or Cloudflare Workers AI, on the project's accounts, to get you an answer. The worker doesn't save them. Your browser keeps that chat in session storage for that tab.

Cloudflare logging is on for the worker. If no model can answer, the worker logs the errors they gave back. Those errors aren't scrubbed, so one could repeat part of what you asked. For Capri codes it logs only the names of request fields it dropped and which of its keys was refused.

GitHub hosts the website and the downloads, and Microsoft hosts the Store copy. Cloudflare runs the counters, help chat and Remote relay. They keep their own logs under their own privacy policies, and so does Anthropic for help chat and Capri code requests. The site's fonts, scripts and pictures come from the site itself, with no third-party analytics. When you visit, your browser asks GitHub for the latest release and the changelog.

## What the app connects to

| What | Where it goes | What it sends | When | Turn it off |
| --- | --- | --- | --- | --- |
| Update checks and downloads | `api.github.com`, `github.com` and GitHub's download hosts | Her version, then the download request | After she starts, then every three hours on Windows and every six on Mac and Linux, or when you check. On Windows, and in the Linux AppImage or Capri.app on a Mac, a new release downloads by itself | PRIVACY > Update checks and downloads |
| Brain, voice, ears and wake word packs | GitHub releases and `huggingface.co` | The download request | The installer gets the free voice. She gets missing packs when she starts, and others when you set one up. Ollama downloads its own models | PRIVACY > Brain and voice packs |
| Crash reports | `capri-reactions.lachydotmcg.workers.dev/crash` | Up to 30 new crash lines, her version, your Windows version and Store flag, with keys, user folder, user name and PC name taken out | Only if you turn on Help > Send crash reports (Windows only), a minute and a half after she starts | Off by default. Help > Send crash reports, or PRIVACY > Crash reports |
| Capri codes and Max passes | `capri-reactions.lachydotmcg.workers.dev/brain` | Your chats and pictures, passed on to Anthropic, or to the Meta Ember model for an Ember pass, and not saved | When your brain is a Capri code or a Max pass | Use another brain, or PRIVACY > Capri codes |
| Points and rewards | `capri-reactions.lachydotmcg.workers.dev/points` and `/max` | Your PC's id, a signed proof, and which points you earned, bought or flipped | On by default, while you use her | HABITS or PRIVACY > Points and rewards. Off also hides points, passes, titles and designs, and stops a running pass |
| Mods directory | `api.github.com`, `raw.githubusercontent.com`, `github.com` and `capri-reactions.lachydotmcg.workers.dev/mods` | The list request; installing adds one to a mod's count, rating sends your stars | When you open Mods | PRIVACY > Mods directory |
| Mods you add | The hosts they use | Whatever the mod sends | A web tool reads only the hosts it lists, once you turn it on. Mods tells you when one uses the network | PRIVACY > Mods' own hosts. A code mod runs on your PC and can connect on its own, so remove a code mod you don't trust |
| Cloud brains and voices | Your provider, or the server address you entered | Your chats, tool results, pictures and the words she speaks | After you connect one. Greetings, screen watching and memory summaries can send requests by themselves, depending on your settings | PRIVACY > Your brain or Your voice, or use a brain on your PC |
| Local brains and HD voice | Addresses on your own PC | Your chats | When she finds, loads and uses them | Never blocked: they don't leave your PC |
| Windows online speech | Microsoft, through Windows | Your voice | During voice chat, when her own ears aren't ready or don't cover your language, if online speech is on in Windows | Windows Settings > Privacy > Speech |
| Searches and music | DuckDuckGo and YouTube | Your search words | When you ask for a search or a song | PRIVACY > Searches and music |
| Links you open | The sites you ask for, in your browser | What your browser sends | When you ask for a site or press a link. Her computer, off by default, opens Bing in its own browser | Your browser's own settings |
| Weather | `geocoding-api.open-meteo.com` and `api.open-meteo.com` | The place name, then its map position | Only if you turn Weather on: when you ask, and about every 30 minutes from 6am to 9pm if you set a home city | Weather off, or PRIVACY > Weather |
| Connection checks | `www.google.com`, `1.1.1.1`, `8.8.8.8` | A ping or address lookup | Only when you ask her about your connection | PRIVACY > Connection checks |
| Email | Your email provider's mail servers, such as `imap.gmail.com` | Your sign-in and the mail she reads, moves or sends | Only after you connect an email with an app password, and while Watch for new mail is on | PRIVACY > Email |
| Plug-ins | The service each plug-in names, such as `mcp.notion.com` | Its sign-in, and the tool calls she makes with what she puts in them | Only after you turn one on | PRIVACY > Plug-ins. A plug-in that runs as a program on your PC connects on its own |
| Discord status | The Discord app on your PC, and `capriai.app` | Her activity text, version, start time and links; Discord shares your status | On by default. She checks her website for the status pictures | HABITS > Show on Discord, or PRIVACY > Her website |
| Discord bot | Discord, and npm on the first connection | What people say in a call, and her replies | Only after you set up your own bot in Mainframe. See [its privacy notes](discord-companion/README.md#privacy) | Turn the bot off in Mainframe. It runs as its own program, so PRIVACY doesn't cover it |
| Capri Remote | `capri-remote.lachydotmcg.workers.dev` on Cloudflare | End-to-end encrypted chats, photos and jobs (calls and screen frames are Windows only) | While Remote is on (off by default on Windows, Mac and Linux) | Remote off, or PRIVACY > Capri Remote |
| Phone notifications | Your phone browser's push service, such as `fcm.googleapis.com` or `web.push.apple.com` | End-to-end encrypted notifications | Only if a paired phone turns them on | PRIVACY > Phone notifications |
| Room window | `capriai.app` | The page request | When you open it | PRIVACY > Her website |
| The Quest build | Your brain, hearing and voice providers | Your chats and voice | With your keys: NVIDIA, OpenAI, Claude or DeepSeek to chat, Groq, OpenAI or Fish Audio to hear you, and Fish Audio to speak | Not covered by PRIVACY yet |

Anything online sees ordinary connection details, such as your IP address and the address asked for.

## Turn connections off

Open Mainframe > Settings > PRIVACY (on Mac and Linux, Mainframe > Privacy). Every place she connects to is listed there with its addresses and its own switch:

- **Offline** stops every outside connection at once. Brains and voices on your PC keep working.
- **Built-in places**, one switch each: the rows in the table above.
- **Your own choices**, one switch each group: your brain, your voice, email, plug-ins and mods' own hosts.
- **Other**: any address she reaches that isn't one of those shows up here the first time, by host only, with its own switch.

A switched-off place is refused before anything is sent, and she says which switch to change. Every connection in the app goes through one gate (`NetGate` in `app/Network.cs`), and CI fails if code connects without it, so a new address always shows up in the menu.

What PRIVACY can't stop: programs she starts that make their own connections (plug-ins that run as programs, the Discord bot, Ollama's downloads), code mods once they're running, and pages in your browser. Turn those off where they're set up.

## Points and Max passes

Points and rewards is on by default. You earn points for time with her, chats, head pats, board games and follows, and spend them on titles, designs, treats and Max passes. A Max pass switches her brain to Claude Haiku 5.5 through our worker for an hour or a day. The Ember promo pass uses Meta Ember 1.1 the same way.

- **While a pass is on**, the Mainframe title shows **MAX** and the minutes left, a MAX tag sits by her, and her brain reads "Max pass: Claude Haiku 5.5, 42 min left".
- **Your own brain stays saved.** When the pass ends, when the server says it expired, or when you turn points off, she switches back to the brain you had.
- **Turning it off** (HABITS or PRIVACY > Points and rewards) stops every request to `/points` and `/max`, stops a running pass, and hides points, passes, titles and designs. What you bought stays saved on your PC for when you turn it back on. What the worker already has stays there; see **What the website counts** above.

## Capri Remote

Your PC and phone's browser connect out to a Cloudflare Worker, with one Durable Object per room. Remote works on Windows, Mac and Linux (off by default); calls and screen view are Windows only.

- **Pairing.** Scan the QR, check the code matches on both devices, then press Allow on your PC. A QR works once, for up to 10 minutes. A paired phone can also request a one-time link for another browser, which pairs without a new Allow. A phone a link added can't make links itself, and each phone can ask for one a minute.
- **Private traffic.** Messages, her replies, screen frames, call audio, her voice and keys sent to the PC are end-to-end encrypted. We can't read them. The pairing key follows `#` in the link, so it never reaches GitHub Pages or the relay. The relay never gets device or session keys either.
- **What the relay sees.** Room and device ids, timestamps, online phones, and encrypted frame sizes and timing. It also receives PC and device tokens at sign-in and the one-time code at pairing. Cloudflare sees ordinary connection details such as IP addresses.
- **What the relay keeps.** SHA-256 hashes of the PC token, device tokens and current one-time code, device ids and timestamps. A phone's token hash is deleted when the PC revokes it. A room is deleted 30 days after its PC was last seen. Messages aren't stored there.
- **Relay logs.** Cloudflare logging is on for errors only: the relay records an error's stack or text. It never logs frames, and Cloudflare's per-request logs are off.
- **Abuse limits.** The relay counts new connections and pairing changes per IP address over a minute, with Cloudflare's rate limiter, so one address can't run up costs. It doesn't save addresses.
- **On your PC.** The room id, PC token and each phone's device id, key, name and date are saved with DPAPI encryption for your Windows user (or in a user-only local file on Mac and Linux). The PC doesn't keep phone tokens.
- **In your phone's browser.** IndexedDB keeps the room id, device id, device token and device key. localStorage keeps the PC's name and pairing date, and separately up to 40 chats with no timed expiry. Reopening loads the last 200 messages per chat. Unpairing or removal leaves saved chats. Clear capriai.app site data to erase them.
- **Removing a phone.** Revoke on the PC removes its saved pairing. The relay deletes its token hash and closes its connection when the PC reaches it, or at the PC's next sign-in if offline. The phone clears its pairing when it receives the removal notice, or when the relay rejects the removed phone. Unpair while connected to your PC tells it too; otherwise it only clears this browser's pairing. Revoking a phone also revokes the phones its links added. Remove all phones revokes every phone and starts a fresh room and PC token, so a phone the relay didn't hear about is cut off too.
- **Keys sent to the PC.** They travel end-to-end encrypted and are saved with DPAPI on Windows (or in a user-only local file on Mac and Linux), just like a key typed in her Mainframe. They are never sent back to the phone.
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

On Linux, when you turn on **Mainframe > Settings > HABITS > Omarchy integration**, or start Capri with `--companion-bridge`, she starts a small listener on a random loopback port. It writes `companion-listener.json` in her data folder with mode 0600 and a random token. An Omarchy shell plugin can then ask her to speak a line, play a fixed gesture, change her quiet state, receive a coarse ambient event, report state, or show her pet or Mainframe. Guards she accepts expire about thirty seconds after her last companion request, and every companion request keeps them alive, so a plugin holds a guard only while it keeps talking to her. The listener is loopback only, rejects browser origins, caps request size and time, and has no way to run commands, open apps or bypass her safety rules. It is off until you turn the switch on or start her with that flag. Turning the switch off stops the listener and removes `companion-listener.json` right away, with no restart. The flag runs the bridge for that session only and never changes the saved choice. The plugin and its event list live in their own repository.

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
