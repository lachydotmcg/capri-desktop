# Capri help: knowledge base

Plain answers for setting up and using Capri. The Help page (site/help/index.html) is made from this file, and the support chat on the website answers from it.

Written for Capri 0.9.7 on Windows (with select sections updated through 1.0.4), and separate sections for the Mac and Linux preview. If you're on 0.6.2 or older, some labels differ: see "Older versions" near the end.

Menu paths are written like this: right-click her > Open Mainframe. Button and menu names are in the same words the app uses.

---

## 1. Quick facts

### What is Capri?
A desktop companion. She sits on your windows and taskbar, chats with you, talks out loud with her free voice (or ElevenLabs if you add a key), opens apps and plays music for you, does jobs on your PC with her own pointer, and can comment on your screen. Capri is a free fan project and the code is open on GitHub: https://github.com/lachydotmcg/capri-desktop

### What does it run on?
- Windows 10 or 11, 64-bit. This is the full app.
- Mac with macOS 15 or newer (Apple Silicon or Intel). Early preview.
- Linux x64. Early preview.

### What does it cost?
- Capri: free.
- Her built-in brain: free, runs on your PC.
- Her free voice: free, runs on your PC.
- Free tier (Change her brain): free with NVIDIA, Google AI Studio (Gemini Free tier) or OpenRouter (Free tier) keys. Free keys can be rate limited and slow.
- ElevenLabs (her best voice): has a free plan with monthly credits. Paid plans give more credits and voice cloning.
- OpenAI, Claude or DeepSeek keys: these need paid credits on their sites. OpenCode Go is experimental. OpenCode designed Go for coding agents. Everyday Capri chat has not been verified with Go.

### How can I support Capri?
Capri is free. To support the people who make her, tip them on Ko-fi. The links are also at the bottom of every page of the website.
- Lachy, developer: https://ko-fi.com/lachysdev
- Lance and xoru, managers: https://ko-fi.com/xorulance
- BaldDcMod, Discord helper: https://ko-fi.com/balddcmod

### Do I need anything else installed?
No. On Windows the installer has everything. You don't need Claude Code, Python, Ollama or anything else. Ollama is optional.

### What PC do I need?
| | Local brain on your PC | Cloud brain from a key |
| --- | --- | --- |
| Memory (RAM) | 8 GB, 16 GB is better | 4 GB |
| Graphics card | Optional, 4 GB or more makes her faster | Not needed |
| Space | 3 to 5 GB | Under 100 MB |
| Internet | Only for the download | Always |

A mic is only needed for voice chat.

### Where do I get it?
- Website: https://capriai.app/
- Every download on one page, with the one for your device on top: https://capriai.app/#download
- Windows: Capri-Setup.exe (updates herself, not signed yet): https://github.com/lachydotmcg/capri-desktop/releases/latest/download/Capri-Setup.exe
- Mac (Apple Silicon): Capri-mac-apple-silicon.zip
- Mac (Intel): Capri-mac-intel.zip
- Linux: Capri-linux-x64.AppImage (one file, from 0.8.4) or Capri-linux-x64.tar.gz
- All files: https://github.com/lachydotmcg/capri-desktop/releases/latest
- The Microsoft Store copy (CapriAI) isn't available to download right now.

### How do I install Capri VR? (0.8.3)
Capri Room is her mixed-reality version for Meta Quest 3 and 3S, made by fadievr. She walks around your real room and sits on your furniture. Do Space Setup first (Settings > Physical Space > Space Setup) so she knows where your floor, tables, couches and beds are.

Install (sideload):
1. Turn on Developer Mode: make a free account at developers.meta.com, then in the Meta Horizon phone app go to Devices > your Quest > Developer Mode > On.
2. Download the newest CapriRoom-v….apk from the latest release: https://github.com/fadievr/capri-room/releases/latest
3. Install it with SideQuest or Meta Quest Developer Hub: plug in your Quest, allow USB debugging in the headset, and drag the APK onto the app.
4. In the headset, open Library > Unknown Sources > Capri Room.
5. Allow spatial data (so she can see your room) and the microphone (so she can hear you).

Or the easier way, all in the headset:
1. Open the Meta Quest Browser and sign in to GitHub.
2. Go to https://github.com/fadievr/capri-room/releases, download the newest APK to the headset and open it.
3. If it says the headset isn't allowed to launch apps from Files, press Go to settings and hit Allow.
4. Open the APK again, and it installs by itself.
5. Open Library > Unknown Sources > Capri Room, then allow spatial data and the microphone.

Press Y in the headset to open her settings. Her brain and voice keys stay on the headset.

---

## 2. Install on Windows

### Steps
1. Download Capri-Setup.exe from the website.
2. Open it.
3. If you see "Windows protected your PC", check the GitHub release and checksum using the warning guidance below before deciding whether to run it. If antivirus names malware, stop and report the exact detection.
4. In the "Install Capri" window, press Install Capri.
5. It then says "Installing the local speech model": that's her free voice, about 316 MB. "This may take some time. For a better sounding, faster voice, get an API key." You can press Skip and get it later from the Mainframe.
6. Capri opens when it's done (the "Open Capri when finished" box is ticked by default).

The installer also has "Add a desktop shortcut" (off by default). While it works it says "Making a little room for Capri…".

From 0.7.7 the installer looks like the Mainframe and has no Windows title bar: drag it from anywhere that isn't a button, and use the – and × at its top right to minimize or close it.

If the speech model fails it says "Couldn't install the local speech model" and "Capri is installed. Get it later in the Mainframe, or add an API key." Press Finish. Capri still works; get her free voice later with Get free voice under VOICE.

### Why does Windows warn me?
Capri-Setup.exe is unsigned, so SmartScreen can call it an unrecognized app or show an unknown publisher. This is a reputation warning, not a named malware detection. Start at the GitHub release: https://github.com/lachydotmcg/capri-desktop/releases/latest and compare your file with that release's SHA256SUMS.txt: https://github.com/lachydotmcg/capri-desktop/releases/latest/download/SHA256SUMS.txt . See the checksum steps below before deciding whether to run it. A matching hash confirms the published file; it does not prove it is safe. If antivirus names malware or quarantines the file, do not run, restore or allow it; report the exact detection for human review.

### Is Capri on the Microsoft Store?
Not right now. The Microsoft Store copy (CapriAI) isn't available to download. On Windows, get Capri-Setup.exe from https://capriai.app/#download or from GitHub: https://github.com/lachydotmcg/capri-desktop/releases/latest/download/Capri-Setup.exe . Capri-Setup.exe updates herself as soon as a new version is out. It isn't signed yet, so SmartScreen may show an unrecognized-app warning. Verify the GitHub release and checksum before deciding whether to run it. A named malware detection is different: leave the file quarantined and report the exact detection for human review.

If you already have the Store copy:
- It updates through the Store when a new version is sent there, and says "Update through the Microsoft Store." where the website copy would update itself.
- It can't install VB-CABLE (the virtual cable she uses on calls) for you. Get it from VB-Audio's site yourself.

### Does it need admin rights?
No. It installs for your Windows user only, into %LOCALAPPDATA%\Capri (open the Run box with Win + R and paste that to see it).

### What does the installer add?
- Capri in %LOCALAPPDATA%\Capri
- Her free voice (the local speech model, about 316 MB) in %LOCALAPPDATA%\Capri\voice
- A "Capri" Start menu shortcut
- A desktop shortcut, only if you ticked it
- An entry in Settings > Apps > Installed apps, so you can uninstall it like any app

The installer doesn't make her start with Windows, and from 0.8.7 neither does Capri. That's your choice (see below).

### Does Capri start with Windows?
Only if you turn it on. Open the Mainframe, click Settings, and turn on Start with Windows under HABITS. Turn the same switch off to stop it. Turning her off in Task Manager > Startup apps works too, and the switch in Settings shows it. Before 0.8.7 the installed Capri turned it on by herself the first time she ran. Updating to 0.8.7 or newer keeps it the way you had it, on or off. A Capri.exe you run from somewhere else, like Downloads, only starts with Windows if you turn the switch on in that copy.

### Why does my Discord say "Playing Capri"?
That's her Discord status. While Discord is open on the same PC, your profile shows "Playing Capri" with what she's doing in a few plain words, how long she's been running, and buttons to get Capri and join her Discord. It never shows song names or what her jobs are about. To turn it off, open the Mainframe, click Settings, and turn off Show on Discord under HABITS. On Mac and Linux it's right-click her > Settings > Show on Discord. If friends can't see it, turn on Share your activity in Discord's User Settings > Activity Privacy.

### "Item Not Found" or the installer disappeared
Check the exact reason in browser downloads and antivirus history. For an unrecognized-app or unknown-publisher warning, verify the GitHub release and SHA256SUMS.txt before deciding whether to run the file. If antivirus removed or quarantined it, do not restore or allow it; send the product, exact detection, file path, source and Capri version for human review.

The same distinction applies to "Windows cannot access the specified device, path, or file".

### My antivirus says it's a virus or Trojan
Do not run, restore or allow the file. Keep antivirus on and leave it quarantined while the detection is reviewed. Send the antivirus product, exact detection text, file path, download source and Capri version to the maintainers in your existing support ticket or the Discord.

This includes named detections such as Wacatac, Zusy, Gen:Suspicious, MachineLearning/Anomalous, PDM:Trojan, HEUR:Trojan and UDS:DangerousObject, as well as VirusTotal malware verdicts. A detection can require investigation even when the file is unsigned or came from capriai.app or GitHub. Do not call it a false alarm based on the detection name, engine count or source alone.

Use https://github.com/lachydotmcg/capri-desktop/releases/latest and its SHA256SUMS.txt to check which published file you have. A matching hash establishes provenance, not safety. If the report only says SmartScreen does not recognize the app or publisher, use the reputation-warning checks above; if unclear, ask for the exact words first.

### What do VirusTotal behaviour reports mean? (memory, mscoree.dll, process injection, obfuscated)
VirusTotal's behaviour tab lists what a sandbox saw Capri-Setup.exe or Capri.exe do. The explanations below are possible sources of observations, not a verdict that a file or malware detection is safe:
- "Memory from unbacked memory", mscoree.dll loads, a vectored exception handler, CFG or DEP policy, or "unhooking": most likely the .NET runtime. Capri is a .NET app, so the runtime compiles her code into memory as she runs, and compiles any code mods you add, and sets up its own handlers. Sandboxes read that as these behaviours. Capri has no code that changes CFG or DEP or unhooks anything.
- Starts at logon: most likely her Start with Windows entry, if you turned it on or had it on from an earlier version. The switch is in Mainframe > Settings > HABITS > Start with Windows.
- Process injection: in 0.8.7 and older, most likely her desktop icon prank, which used a small piece of memory inside Explorer, the program that draws your desktop. Since 0.8.8 she reads and moves icons through Windows' own view of the desktop and doesn't touch Explorer's memory.
- Obfuscated: most likely her pictures and sounds, which are packed inside the exe and make it look compressed. In 0.8.7 and older the setup also carried Capri.exe inside it and wrote it out when it installed. Since 0.8.8 the setup is Capri herself under another name, with nothing packed inside.
- Names ending in !ml, or FileRep and Generic: machine-learning and reputation guesses for a new, unsigned file. Signing is the real fix, tracked in https://github.com/lachydotmcg/capri-desktop/issues/101

If you're not sure about your file, check the download's SHA256 (below) and ask in the Discord. Don't turn your antivirus off.

### My browser won't download it
- Opera "Failed - Insufficient permissions" (French: "Échec - Autorisations insuffisantes"): try another browser like Chrome or Edge, or download it from https://github.com/lachydotmcg/capri-desktop/releases/latest.
- On a phone you may see a "dangerous download" warning. Download Capri-Setup.exe on your Windows PC. To use her from a phone, see "Capri Remote".

### Is Capri safe, and how do I check my download?
This Capri is on https://capriai.app/ and her GitHub releases. A Microsoft Store copy you already have, listed as CapriAI, is this Capri too. Whatever site you got a file from, compare it with SHA256SUMS.txt on the GitHub release. The code is open on GitHub.

Each release has a SHA256SUMS.txt file on its GitHub release page.
1. Open PowerShell in your Downloads folder.
2. Run: Get-FileHash Capri-Setup.exe
3. The long code should match the line for Capri-Setup.exe in SHA256SUMS.txt.

### PC acting on its own, or Capri came back after you removed her?
If your mouse moved by itself, your PC did things on its own, Capri came back after removal, or you are worried about a hacked PC or a copy from another site, use these checks. A black screen or missing app entry can also need these checks.

If you pressed Uninstall and she opened again, first check Settings > Apps > Installed apps for Capri or CapriAI. On some PCs Uninstall opens her instead of removing her; see "Clicking Uninstall opens her again". Deleting her shortcut or folder does not uninstall her. After a completed uninstall she has no way to reinstall herself.

This Capri uses your mouse or keys only while she is running: for a job you asked for (typed, spoken or sent from Capri Remote), in a game she plays, when Explore after is set to a time, or when her clones grab your cursor. While she does (0.8.5 and newer), a pink and cyan glow goes round that screen with a badge that says "Capri's using your mouse. Esc stops her." It shows even while she's hidden, so if your mouse moved with no glow, it wasn't her.

Quit Capri closes her completely. Closing Mainframe only minimizes it. If her window freezes for a minute she closes herself and starts again, at most once every ten minutes. Before 0.8.7 the installed Capri turned Start with Windows on by herself, and that old entry can stay on after updates. If she opens when you sign in to Windows, check Mainframe > Settings > HABITS > Start with Windows.

1. Check where you downloaded her. This Capri is on https://capriai.app/ and https://github.com/lachydotmcg/capri-desktop/releases, and a Microsoft Store copy listed as CapriAI is this Capri too. The Windows file is Capri-Setup.exe. See "Is Capri safe, and how do I check my download?" for the file check.
2. Check Settings > Apps > Installed apps for Capri, or CapriAI for the Store copy. To remove her, pick her there and press Uninstall. "What does the installer add?" lists what she adds.
3. Open Windows Security > Virus & threat protection > Scan options, pick the offline scan, then Scan now. Never turn your antivirus off.
4. If the download was from anywhere else, change passwords from another device, email first, and sign out of other sessions.

### "Quit Capri from her tray menu, then install again."
Capri is already running. Right-click her > Quit Capri, then run the installer again.

### "There's a Capri.exe in <folder> that isn't this Capri."
Another file called Capri.exe is in the install folder. Move it out of that folder, then install again.

### "Capri could not finish. Your files are still here."
The install stopped partway. Nothing you saved was lost. Close Capri if it's open and run the installer again. If it keeps happening, ask in the Discord.

### "Unable to save shortcut" or "Windows wouldn't let the installer save her shortcut"
Windows, often an antivirus, stopped the installer saving her Start menu shortcut. Capri.exe is already installed.
1. Press Win + R, type %LOCALAPPDATA%\Capri and press Enter.
2. Right-click Capri.exe and pick Pin to Start. Double-click it to open her.
3. If antivirus blocked the installer, keep it quarantined and report the exact detection before running or restoring it.

Newer installers finish the install without the shortcut, say why, and show you Capri.exe.

---

## 3. Install on Mac (preview)

### Steps
1. Download the Mac zip: Apple Silicon (M1 and newer) or Intel.
2. Unzip it and drag Capri into Applications.
3. Open Terminal (Cmd + Space, type Terminal, press Enter).
4. Run this once:
   xattr -dr com.apple.quarantine /Applications/Capri.app
5. Open Capri from Applications.

The zip has a file called "If Capri won't open.txt" with the same steps.

### Why does macOS say Capri is "damaged" or can't be opened?
Apple hasn't approved (notarized) Capri yet, so macOS blocks apps downloaded from the internet until you clear the flag. The xattr line above only clears the downloaded-from-the-internet flag on Capri. It doesn't change anything else on your Mac.

Another way, when macOS shows the "can't be opened" message (not the "damaged" one): System Settings > Privacy & Security > Open Anyway.

### Which macOS do I need?
macOS 15 or newer. Older versions like macOS 12 aren't supported.

### Where is she? There's no Dock icon.
That's normal. Capri has no Dock icon. Use her menu bar icon or right-click her.

### Her brain on Mac
Set up her brain in the Mainframe downloads her own llama.cpp engine and a model when Ollama isn't running (Apple Silicon and Intel Macs); with Ollama running it pulls gemma4:e4b through Ollama instead. A key, your own provider or the ChatGPT plan work too. See "The built-in brain" and "Ollama" in section 9.

---

## 4. Install on Linux (preview)

### Steps
1. Download Capri-linux-x64.AppImage (from 0.8.4), or Capri-linux-x64.tar.gz.
2. AppImage: tick "Allow executing file as program" in its Properties, or run chmod +x Capri-linux-x64.AppImage. Tarball: unpack it.
3. Open the AppImage, or run Capri/Capri from the tarball.
4. Install Ollama from https://ollama.com and open it.
5. Right-click her > Brain > Download gemma4:e4b, her brain (a few GB). Or run: ollama pull gemma4:e4b

### X11 or Wayland?
- X11: she sits on your windows.
- Wayland: she sits on the bottom of your screen only. She runs through XWayland there, so keep XWayland on.

### Hyprland, Sway and other tiling desktops
They tile new windows, so Capri gets squeezed into a tile.
1. With Capri open, find her window's class: on Hyprland run hyprctl clients. It's usually Capri.
2. Add window rules for that class that make it float and pin it, so she's on every workspace. If a border, shadow or blur shows around her, turn those off for her class too.
3. The rule syntax changes between Hyprland versions, so check the Window Rules page of the Hyprland wiki for yours. On Sway it's a for_window rule with floating enable and sticky enable.

### Her brain on Linux
The Linux preview uses Ollama. If you installed Ollama but she says her brain is offline or disconnected, you haven't downloaded a model yet. Right-click her > Brain > Download gemma4:e4b. She says "Downloading my brain..." and the Brain menu shows how far it's got; when it's in she says "My brain's in. Talk to me, choom." Or run: ollama pull gemma4:e4b, then right-click her > Brain and pick it. No Ollama, or a slow PC? Right-click her > Brain > Get a free NVIDIA key.

---

## 5. First run (Windows)

### What happens the first time?
1. She glitches in near the middle of your screen and drops onto a window or the taskbar.
2. The Mainframe opens by itself (only on the first run).
3. Under BRAIN, press Set up her brain. She downloads a brain that fits your PC.
4. She says hi when it's done.
5. She talks out loud with her free voice. For another voice, click CLOUD VOICE under VOICE: Fish Audio has a free tier, and ElevenLabs uses your credits (section 11). Before 0.7.6 that row was ELEVENLABS.

### She says something when she starts
Unless you've already said something, she greets you in her own recorded voice a couple of seconds after starting:
- "Good morning, choom." (5 am to noon)
- "Isn't it late, choom?" (10 pm to 5 am)
- "Miss me, choom?" (the rest of the day)

This needs no key and uses no credits.

On 31 October (0.7.7 and newer) her hello is a Happy Halloween line instead, like "Happy Halloween, choom. Trick or treat?", said in the voice you picked, since it isn't a recording. If she's already running when the 31st starts, she says one the first time she's free that day while you're at your PC, once. Quiet (Ctrl + Alt + P) and full-screen games hold it until they're over.

### Where did the Mainframe go after the first run?
After the first run, the Mainframe starts minimized. Open it with right-click her > Open Mainframe, or from her tray icon.

### I opened Capri again and nothing new appeared
Only one Capri runs at a time. Opening her again while she's running brings her to your mouse pointer and opens the Mainframe.

### First launch
On a new install (0.9.0 and newer) the installer opens her straight away. She glitches in, says hi, and a small card in the Mainframe's look opens beside her:
1. Pick her brain: ON THIS PC (her own free brain, picked already), FREE KEY (Google AI Studio, NVIDIA or OpenRouter, with Paste and the steps to get one), MY PLAN OR KEY (your Claude or ChatGPT plan, Ollama, or a paid key), or NO AI (no brain at all). The language row under them sets the language she talks in; it starts on her guess from Windows.
2. Her own brain is about 3 GB and starts downloading when you press Next. Its progress shows along the bottom of the card while you carry on.
3. TALK TO ME: MY FREE VOICE (runs on your PC, no key) or TEXT ONLY, and YOUR MIC with a test.
4. The extras: Watch my screen, Comment on my games, Clip my games and Listen for Capri, all off until you pick them.
Every screen has Skip, and Skip all ends the card for good. Closing it with Alt + F4 skips the rest too. Paste reads your clipboard once, only when you press it. If a key doesn't connect, the card says why and offers Try again.
Anyone updating keeps their settings and never sees the card. Before 0.9.0 a new install got only the EXTRAS window over Mainframe.

---

## 6. Talking to her

### How do I type to her?
1. Move your mouse over her. A small pill with two buttons shows under her: TYPE with the pencil and TALK with the wave.
2. Press the pencil (TYPE).
3. Type (up to 240 letters) and press Enter.

Esc or clicking away closes the box. Your message shows as "> you:" and her reply as "CAPRI:".

Ctrl + Alt + T opens the type box too. Change it in Mainframe > Settings > KEYS > Type. The pill doesn't pop up just because she's talking.

### The wave button
The wave (TALK) starts or stops voice chat. ElevenLabs uses its voice chat when selected and connected; the other voice choices use free voice chat. With Mainframe > VOICE > OFF, she hears you and types her answers. See section 12.

Since 0.7.6 the pill looks like the rest of her: a black plate with cut corners and a pink-to-cyan neon edge that glitches in when it shows. During voice chat (Windows) a mic button sits on its right, the wave's bars light up with your mic level, and TALK turns into a red MUTED, with the mic button edged in red, while your mic is muted. It's the same size, in the same place, on Windows, Mac and Linux.

### How long do her bubbles stay up?
Short replies stay up according to their length. Mainframe > Settings > BRAIN > Bubble changes the time: Quick, Normal or Long. A reply with more text than fits on screen stays up so you can read its pages. On Mac and Linux it's right-click her > Settings > Bubble.

Use the mouse wheel over a long reply, or press PREV and NEXT at the bottom. Right-click her reply bubble to copy the whole reply, including pages you aren't looking at. It shows "> sys: copied". Left-click away from the page buttons to dismiss it.

### Does she remember what we talked about?
Yes. She keeps recent chat for up to a week, even after a restart. Mainframe > Settings > BRAIN > Memory chooses Short (8 messages), Medium (16) or Long (32). Changing her language starts a fresh chat; changing her model carries on the same one, on Mac and Linux too. The text window for her local brain is always Auto.

She also keeps in mind what she saw on your screen in the last 3 hours, so "what did you see?" gets a real answer instead of a guess (section 16).

Older chats aren't lost either. She writes every chat into a daily transcript on your PC and folds older chats into memories.md, which she reads every time you talk. She also digs through her transcripts by herself: mention something from an older chat, like the boss you beat last week, and she finds that moment and can bring it up, no "remember when" needed (from 0.7.6). Ask "remember when we beat that boss?" and she pulls up every matching line she can find (section 13).

For things she should never forget, use her notes (section 13).

### Clicking her
- Click: she glitches and reacts.
- Double-click: she rides your cursor (section 14).
- Right-click: her menu.
- Rub your cursor back and forth over her: she likes being petted and says something, about once every 20 seconds at most. She has 14 pat lines and says every one before she repeats any.

### She sounds like ChatGPT, or says she did something she didn't
That was 0.7.0 to 0.7.2: she gushed over everything, sometimes said "On it" or "Call ended" without doing anything, and after a job sometimes said you did it ("nice, you opened Notepad"). 0.7.3 fixes all three. She's a playful, teasing chaos gremlin again who's openly fond of you, when she says she's doing a job she either does it or tells you she hasn't, and she says what she did.

### She keeps asking if you're still there on voice calls
Before 0.7.3, ElevenLabs voice calls made her say something like "you still there?" whenever you went quiet or muted. In 0.7.3 she stays quiet until you talk to her. Update (right-click her > Check for updates). Going back to 0.7.1 doesn't help: it has the same brain as 0.7.2.

### She keeps popping up or asking for attention
That's Check in on me (called Pop in on me before 0.7.3), on by default since 0.7.3. Every 8 to 20 minutes she glitches in to say hi, and if you're using your PC but haven't clicked or talked to her for about 2 hours, she asks for some attention. With Wander off (Mainframe > Settings > MOVES), or when you've put her somewhere with Sit here or Hang here, she says hi and asks from where she is instead of moving (from 0.7.6). To see her less or more, open the Mainframe, click Settings, and set Pop-ins under MOVES to Rarely (every 20 to 40 minutes) or Often (every 3 to 8 minutes). She also cheers when Cyberpunk 2077 starts or a 2077 or Edgerunners song comes on in Spotify or YouTube, at most once every two hours for each, and when your CPU sits near 100% for about a minute she jokes that she might go cyberpsycho (at most every half hour, never over a full-screen game). To stop all of it, open the Mainframe, click Settings, and turn off Check in on me under CAPRI. It stays off after updates. On Mac and Linux it's right-click her > Settings > Check in on me, and Pop-ins sets how often. There she pops in to say hi, even when hidden, asks for attention, cheers for Cyberpunk 2077 and Night City songs, and makes the lag joke, like on Windows.

### She keeps asking me to confirm things
From 0.7.3 anything you ask counts as already allowed: she does every part of it, picks the song or video herself when you leave it to her, and doesn't ask if you're sure. From 0.7.6 what she asks about is yours to pick in the SECURITY window: Mainframe > Settings > HABITS > Security, where Blackwall mode was (section 15, "Security: what she does without asking"). On Trusted, the default, she still asks before buying or paying, or before sending, posting, deleting or installing something you didn't mention. Pick Blackwall to stop even that (before 0.7.6 that was Blackwall mode, and before 0.7.4 Bypass all permissions). If she asks something like "Open Spotify? Say yes and I will." about things she used to just do, one of her toggles is off: turn it back on, or pick Trusted. On Mac and Linux it's right-click her > Settings > Security.

### Can she open a few apps at once?
Yes: "open Discord, Spotify and Steam" opens all three, and so does a list of sixty. There's no ceiling on how many, on any brain. When a list runs past what her brain's reply has room for, she asks it again with double the room, as many times as it takes, so a long list takes a few seconds longer, more on a brain running on your PC. If a brain still can't finish it, every app it wrote out in full opens anyway (from 0.7.6).

### Follow-up messages
Sometimes she adds a second thought a moment after her answer. Typing or talking drops it. Mainframe > Settings > BRAIN has the switch.

---

## 7. The Mainframe

### How do I open it?
Right-click her > Open Mainframe. You can also use her tray icon (bottom right of the taskbar, maybe inside the ^ arrow).

### The top bar
- MAINFRAME and her version number (v0.x.x)
- Settings: opens the Settings page next to the main page, so every setting shows at once. On that page the same button says Back.
- Search settings: on the Settings page, the box beside Advanced Settings finds a setting as you type. See "How do I find a setting?" below.
- Minimize and close. Close (X) only hides the Mainframe. It doesn't quit Capri.

The main page has three sections: BRAIN, VOICE and CAPRI.

From 0.7.7 the Mainframe looks like Cyberpunk 2077's settings screen: each section sits on a dark band under a thin teal line, setting names are red on the left and their values cyan on the right. On and off settings have an OFF button and an ON button: click the one you want (ON lights up cyan, OFF red), or click the setting's name to flip it. Settings with a few choices have ◁ and ▷ arrows with a small red mark under the value showing where it is; ones with many have a bar with a red handle to drag. The arrow keys work on both, and Tab moves through everything.

Her right-click menu, the Type box, the installer and her pop-up notes (like "Capri has been removed") match that look from 0.7.7 too. In one of those notes, Enter or Esc closes it and Ctrl + C copies its text.

### How do I find a setting?
To find a setting, type what you want to change in the search box at the top of Settings, or press Ctrl + F anywhere in the Mainframe. As you type, a short list drops down with each match and its section, like "Comments · GAMES". Everyday words work too: mic finds her mic, key the BRAIN keys, chatty Comments, wake word Listen for Capri, quiet her Volume, startup Start with Windows, lag Lite mode and email Mods > PLUG-INS. Up and Down pick a match. Enter or a click opens its page (her main page, Settings or Mods), scrolls to it, gives it the keyboard and outlines it in cyan for about 2 seconds. A setting only Advanced Settings shows switches Settings to Advanced first. Esc clears the box. When nothing fits, the list says "No settings match" with "Try asking Capri instead." under it: ask her where it is. On Mac and Linux the same box sits at the top of Settings, and on a Mac Cmd + F works too.

### BRAIN section
- The top line shows which brain she's using:
  - "Ollama · <model>" with "Running on this PC"
  - "Built-in · <name>" with "Running on this PC"
  - A cloud key: "<company> · <model>" with "Using your <company> key". NVIDIA instead shows "NVIDIA's free API is often slow, especially at busy times."
  - "No brain yet" or "Setup stopped" when she has none
  - "Looking for a brain..." while she checks
- Model menu: pick a different model for the brain she's using. Your chat carries on with the new model, and with a new tier or key too.
- Refresh: looks for her brain again (for example after you open Ollama).
- Setup steps, when she has no brain yet:
  - ✓ your RAM and graphics card
  - 2 Download <name> (<size>)
  - 3 Wake her up
  - "Best fit for this PC: <name>"
- Set up her brain: starts the download. It changes to Cancel while it runs, and Try again if it fails.
- "Have Ollama? Open it, then press Refresh."
- "Pick one. Only one brain runs at a time." inside **Change her brain**, opened by the **Change** button on the BRAIN card. The BRAIN card itself shows her capability label (Local, Free, Paid, Plan, Your server or No AI), her current brain, status note, Brain model menu, Refresh and (when Local has no brain yet) Set up her brain.
- Providers inside Change her brain (each provider keeps its own saved key and last model):
  - **Local**: free, on your PC: her built-in brain, Ollama, LM Studio, Jan, KoboldCpp or llama.cpp. New installs start here.
  - **NVIDIA**: Free · free key from build.nvidia.com (rate limited and often slow; most models can't see your screen).
  - **Google AI Studio** and **OpenRouter**: each has an inline **Free tier** / **Paid** toggle right on its screen. On OpenRouter **Free tier**, only models ending `:free` are listed; **Paid** lists all models including paid ones.
  - **OpenAI**, **Anthropic** (Claude), **DeepSeek**, **xAI**: paste a key and press Connect directly (with no Move to MAX step).
  - **+ Custom provider**: any OpenAI-compatible server or service with a Name, Address and optional Key.
  - **Plans**: **Claude plan** (Claude Code on Windows, Mac and Linux) and **ChatGPT plan** (Codex on Windows, or your signed-in ChatGPT account on Mac and Linux) run her brain on your own subscription with no API key.
  - **No AI**: "No AI · no brain at all". She stays on your desktop with no brain: nothing is downloaded for it and nothing is sent to any model or service. Your keys and downloaded brain stay saved; pick Local, a cloud provider or a plan in Change her brain to switch a brain back on.
- Key box on any cloud provider: paste a key and press Connect. Once saved it shows "Key saved, ends XXXX".
- Get key on NVIDIA, Google AI Studio and OpenRouter opens its key page in your browser.
- Free key warning: "Free keys can be rate limited and slow."
- Forget removes that provider's saved key.
- Used HIGHER, MEDIUM INTELLIGENCE or MAX INTELLIGENCE? Saved keys and models stay preserved automatically across updates.
- Claude plan / ChatGPT plan:
  - Claude plan runs Claude Code on this PC; ChatGPT plan runs Codex on Windows or uses your signed-in ChatGPT account on Mac and Linux.
  - Install the app and sign in to it with your own account first. For Claude Code, install it from claude.com/claude-code, then run claude and sign in. For Codex, run npm install -g @openai/codex, then codex login.
  - When you pick it, she checks the app is there and signed in. If not, BRAIN says "Install Claude Code and sign in to it first." or "Claude Code isn't signed in. Run claude and sign in."
  - The model menu then lists Haiku (fastest), Sonnet and Opus (smartest, uses your plan fastest) for Claude, or Codex's own model for Codex.
  - She runs the app hidden with none of its own tools, no add-ons and nothing saved, and never touches its sign-in. Her own tools, like opening apps and using your PC, still work.
  - Replies take a few seconds longer than with a key and count toward your plan's limits. When the plan runs out for now she says "Your Claude plan is out of messages for now."
  - Both the Claude plan and the ChatGPT plan work on Windows, Mac and Linux. To stop, pick Local or another provider in Change her brain.
- With Local selected, Refresh also looks for local servers. Start your server with a model loaded, then pick it in the model menu. Its name appears on the BRAIN status line.

### VOICE section
- "Ctrl + Alt + V to talk" at the top right: click it to change the key (it opens Settings with Talk ready to change). Since 0.7.1 it shows for everyone, free voice chat too (in 0.7.0 it only showed once an ElevenLabs key was saved).
- Three rows since 0.7.1 (0.7.0 had only FREE VOICE and ELEVENLABS). Click one to pick it:
  - OFF: "Silent · text only". She never talks out loud: her replies show as text in her bubble. No voice download, no credits. The rows under it fold away. Voice chat still works as free voice chat, and she types back. Test under it says "Her voice is OFF. Pick FREE VOICE or ELEVENLABS to hear her."
  - FREE VOICE: "Free · runs on your PC". Her free voice. No key, no credits.
  - ELEVENLABS: "Sounds amazing · paid". Her best voice, using your ElevenLabs credits. The Setup guide button on this row opens the setup guide's voice steps.
- With FREE VOICE picked: "Free voice: Her own" picks her free voice style (Her own, Bright, Sly or Sharp). Get free voice downloads it if it isn't installed (it changes to Cancel while it downloads).
- With ELEVENLABS picked:
  - The key box: "Paste ElevenLabs API key", then Connect. Once saved: "Key saved, ends XXXX". Forget (red) removes it.
  - Voice ID: paste your Voice ID, or pick from the list of your ElevenLabs voices (the arrow shows when your account has voices). Press Enter or click out of the box to save it.
  - Model: "Default model" or an ElevenLabs model like v4.
- From 0.7.6 there are four rows. FREE VOICE is now PREBUILT LOCAL, and ELEVENLABS moved into CLOUD VOICE:
  - OFF: "Silent · text only", as above. Test under it says "Her voice is off. Pick a voice under VOICE to hear her."
  - PREBUILT LOCAL: "Her voices · free". Her free voice and its styles, HD and Your voice (HD), in the "Free voice" menu. No key, no credits.
  - CUSTOM LOCAL: "Your own model". A voice model on your PC: a voice model file, Fish Speech, Kokoro or any OpenAI-style server. Its Set up button opens the voice model panel with only those choices. Once one is set up, clicking the row brings it straight back, and the "Voice model: <name>" button under it opens its panel again.
  - CLOUD VOICE: "Needs a key". The menu under it picks Fish Audio, ElevenLabs or OpenAI. Fish Audio comes first, since its free tier needs no credits: a new install starts on it, and anyone with an ElevenLabs key saved starts on ElevenLabs. Clicking CLOUD VOICE with nothing set up opens Fish Audio's panel, and the row stays picked with its menu, so ElevenLabs is one click away. ElevenLabs keeps its key box, Voice ID and Model there, as above. Fish Audio and OpenAI open the voice model panel with only those two: "Set up Fish Audio..." at first, then "Voice, key and model..." once it's in use. Setup guide on this row opens ElevenLabs' voice steps, or the panel for Fish Audio and OpenAI.
  - CUSTOM LOCAL and CLOUD VOICE each keep their own setup and key, so switching between them loses neither. CLOUD VOICE's menu keeps the service used there last, so clicking CLOUD VOICE again (even after a restart) brings back that one.
- Mic: "Mic: default" or "Mic: <name>". Click it to pick a mic. "Windows default" follows your Windows setting.
- Test beside Mic: checks the picked mic for up to 10 seconds and shows its level. Stop ends the check early. Picking a voice plays her test line.
- Her speaker (0.8.3): picks where her voice and sounds play. Default follows Windows.
- Still checking (0.8.5 and newer): her Mic, Her speaker and Her voice in your mic menus open at once. While she's still looking up your devices they say "Still checking your mics..." or "Still checking your speakers..." and fill in a moment later, so a slow device, like a Bluetooth headset waking up, never freezes the page.
- "Ctrl + Alt + N mutes mic": click it to change the key (it opens Settings with Mute mic ready to change).
- A line under VOICE shows the voice status, like "Free voice, runs on your PC.", "ElevenLabs · <voice name>", "Needs your Voice ID.", or the last voice error and its fix.
- While her free voice or ears download, a row with a dotted bar shows the download, like "Installing the local speech model · 100 MB of 316 MB".

### CAPRI section
- Hide Capri / Show Capri
- Bring here: brings her to your mouse pointer
- Ride cursor / Hop off
- Check for updates
- Mods (0.8.3): opens her Mods page. Browse mods opens the directory window. See "How do I get mods?" below.
- Remote (0.8.7, Windows): opens Capri Remote to pair a phone. From 0.9.0 it has a small phone mark before its name. See "Capri Remote" below.
- Help: opens the Help page on the website, where you can ask Capri for help in the corner
- Quit Capri (red)

Size, Check in on me, Always on top and Watch my screen are on the Settings page now.

### Settings page (Mainframe > Settings)
Settings opens beside the main page, with Search settings at the top beside Advanced Settings. Left column:

YOU
- I speak: the language you speak. Her ears listen for it, her Mainframe, setup and tips show in it, and she answers in it too unless She answers in says otherwise. 80 to pick from: English, Español, Français, Deutsch, Italiano, Português, Català, Galego, Euskara, Nederlands, Afrikaans, Svenska, Dansk, Norsk, Íslenska, Suomi, Eesti, Latviešu, Lietuvių, Polski, Čeština, Slovenčina, Magyar, Slovenščina, Hrvatski, Bosanski, Srpski, Shqip, Română, Gaeilge, Cymraeg, Malti, Türkçe, Azərbaycanca, ქართული (Georgian), Հայերեն (Armenian), Oʻzbekcha, Русский, Українська, Беларуская, Български, Македонски, Қазақша, Монгол, Ελληνικά, Tiếng Việt, Bahasa Indonesia, Bahasa Melayu, Basa Jawa, Filipino, Kiswahili, Hausa, Yorùbá, Igbo, isiZulu, isiXhosa, Soomaali, አማርኛ (Amharic), ไทย (Thai), ລາວ (Lao), ខ្មែរ (Khmer), မြန်မာ (Burmese), 简体中文 (Simplified Chinese), 繁體中文 (Traditional Chinese), 日本語 (Japanese), 한국어 (Korean), हिन्दी (Hindi), नेपाली (Nepali), বাংলা (Bengali), मराठी (Marathi), ગુજરાતી (Gujarati), ਪੰਜਾਬੀ (Punjabi), தமிழ் (Tamil), తెలుగు (Telugu), ಕನ್ನಡ (Kannada), മലയാളം (Malayalam), العربية (Arabic), اردو (Urdu), فارسی (Persian) and עברית (Hebrew). Her own ears hear 25 of them in free voice chat: English, Español, Français, Deutsch, Italiano, Português, Nederlands, Svenska, Dansk, Suomi, Eesti, Latviešu, Lietuvių, Polski, Čeština, Slovenčina, Magyar, Slovenščina, Hrvatski, Română, Malti, Русский, Українська, Български and Ελληνικά. The rest use Windows speech when Windows has it for that language. Indian scripts, Amharic, Georgian, Armenian, Lao, Khmer and Burmese are measured as they're drawn, so their lines fit her bubble too. Arabic, Urdu, Persian and Hebrew lines sit against the right of her bubble. Her HD voice and ElevenLabs speak Chinese, Japanese and Korean, and ElevenLabs speaks Hindi and Arabic. Her free voice speaks Spanish, French, Italian, Portuguese and Hindi; see "Her free voice in other languages" in section 13. Thai, Lao, Khmer and Burmese have no spaces between words, so her bubble breaks their lines between words (on Mac and Linux, between letters). Her own font has no Burmese, so Burmese draws in Windows' Myanmar Text font.
- She answers in: the language she replies in. Same as I speak, the default, follows I speak. Auto (match what I say) answers each message in the language you wrote or said it in, worked out on your PC, so nothing extra is sent anywhere. Or pick one of her 80 languages, like English replies while you speak Spanish. Changing it starts a fresh chat.
- "What should she call you?": type a nickname, press Save.
- Get to know me: she asks what to call you, your pronouns and what you're into in chat, and keeps the answers in me.md. See "Getting to know you" in section 13.
- Open her notes (at the right of YOU's heading): edits me.md inside Mainframe, or her note in your Obsidian vault. Save writes your changes.

VOICE ("Every voice, ElevenLabs too" on the right of the heading, then the Layers button)
- Layers (0.7.6 and newer): the button at the right of VOICE's heading opens her VOICE LAYERS window. Its word lights up cyan while they're on. See "Voice layers" under Her voice.
- Volume: 10% to 100%, 125%, 150%, with no Mute step: turn VOICE Off to silence her. A saved Mute becomes VOICE Off at 100%. Default 80% (100% before 0.7.7).
- Pitch (from 0.7.5): -6 to +6 semitones. Default +3 (Normal before 0.7.7). Higher or deeper, at the same speed.
- Speed (from 0.7.5): 0.7x to 1.5x. Default 1.2x (Normal before 0.7.7).
- Robot (from 0.7.5): Off, 5%, 10%, 15%, then 20% to 100%. Default Off. Her HD voice keeps its own, shown like "40% · HD" while HD is the voice she's using. A smooth synth under her voice that follows her pitch on the nearest note, like a talk box. Low settings add a light robotic shimmer; 100% is all robot.
- Glitch (from 0.7.5): Off, 5%, 10%, 15%, then 20% to 100%. Default Off, her HD voice too. Stutters, crushed bits and skips in her voice, more as it goes up.
- Sounds: her sound effects. Off, or 10% to 100%. Default 60%.
- Typing sound: "When she types". A soft typing sound while her text replies type out.
- Free voice in games is gone as a switch. Mainframe > Settings > HABITS > Power saver In games (the default) or Always now makes her free voice take over from HD while a game or video is full screen, so the game gets your graphics card back. Power saver Off keeps HD talking.
- Call mode (beta) (0.8.3): hears you and the call app separately. The call app menu on her call panel (click the call app's name) chooses Auto, a named call app, or any app in Windows' volume mixer, like Roblox (0.8.5). See "Call mode (beta)" in section 12.
- Her voice in your mic (0.8.3): off by default. Her voice joins your mic only in call mode. Use Input to choose the mic for the mix and Output to choose the virtual mic. Pick its other end in your call app: CABLE Output or Steam Streaming Microphone, whichever the note names. How to opens the setup steps. With no virtual mic, Get VB-CABLE opens VB-Audio's setup: allow it, click Install Driver, then restart your PC. VB-CABLE is donationware from vb-cable.com. Her voice still plays on her speaker; her sound effects stay out of the mix.
- Her voice in your mic: loudness (0.8.3): 50% to 200%, starting at 100%. It changes her voice in the virtual mic. Her speaker volume and your own mic level stay the same.

Pitch, Speed, Robot and Glitch change every voice she has: her free voice styles, HD, ElevenLabs and ElevenLabs voice chat. See "Pitch, speed, robot and glitch" under Her voice. Her voice layers do too; see "Voice layers".

Her tuned voice (0.7.7 and newer): a new install starts at 80% volume, pitch +3, 1.2x, robot and glitch Off, and voice layers on. Updating from an older version, you get it once if you'd never moved a voice slider; if you'd moved any, your settings stay as they were. Volume, Pitch, Speed and the layers go for every voice, ElevenLabs too.

MOVES
- Mini player: on by default, the first row under MOVES. While music plays, a small player shows what's playing, and she perches on it. See "Her mini player" in section 14.
- Wander: Off, Rarely, Sometimes, Often or Restless.
- Sleep: Never, 1 min, 2 min (default), 5 min, 10 min or 30 min.
- Pop-ins (under Check in on me in CAPRI): how often Check in on me brings her over to say hi. Rarely (every 20 to 40 minutes), Sometimes (every 8 to 20, default) or Often (every 3 to 8).
- Pop-in times (0.8.3): the button under Pop-ins in CAPRI sets an exact shortest and longest wait in minutes. See "Exact pop-in times" below.
- Dance to music: she dances when songs play.
- Glitch in at startup: crimson tendrils and her sound when she starts.

Right column:

CAPRI
- Size slider: Tiny, Small, Small+, Medium, Medium+, Large, Large+, Huge, Huge+, Giant
- Check in on me (called Pop in on me before 0.7.3): on by default. Every 8 to 20 minutes while you're using the PC she glitches in on top of whatever you're doing, even a game or when she's hidden, says hi, then hides again if she was hidden. She also asks for attention now and then: if you're using the PC and haven't clicked or talked to her for about 2 hours, she comes over near your mouse and asks for some. Click her or talk to her and she's pleased. Ignore her for 20 seconds and she sulks, then waits twice as long before trying again, up to 8 hours. She doesn't do it while you're away from the PC or while she's hidden. Turn Check in on me off and she does neither; it stays off after updates.
- Always on top: keeps her above your other windows. Off, other windows can cover her; she still comes to the front to pop in or ask for attention. On Mac and Linux it's right-click her > Settings > Always on top.
- Mainframe size (0.7.7 and newer): Auto, 100%, 125%, 150%, 175% or 200%. Auto makes the Mainframe and its windows bigger when your desktop is bigger than the screen showing it, like AMD Virtual Super Resolution or NVIDIA DSR drawing 3840 x 2160 on a 1920 x 1080 screen, and shows what it picked, like "Auto · 200%". On an ordinary screen Auto is 100%, and Windows' own display scaling still applies on top. Pick a size to set it yourself. It doesn't change Capri's own size; that's Size above.
- Mainframe colours: Night City (red and cyan), Black, White or Grey. Changes the Mainframe and its windows, her right-click menu, the Type box, her bubble, her TYPE | TALK pill, her music player and her notes straight away. On Mac and Linux it changes the Mainframe, her bubble, her Type box, her TYPE | TALK pill and her music player. Her own colours stay as they are; colour sets change those.
- Pat stroke (0.9.0): how long you have to stroke her before a head pat counts, so the cursor brushing past her doesn't count.
- Jealous of other AIs (0.9.0): off by default. When it's on and you open another AI, like ChatGPT in a tab or an app, she gets a little jealous. Apps she may close sets which ones she can offer to close for you; picking apps there is what lets her close them.

WATCH
- Watch my screen: she comments now and then. It's the Every slider: Off (the default), 10 s, 15 s, 30 s, 1 min, 1.5 min, 2 min, 3 min, 5 min or 10 min. Any step but Off turns it on with that gap between glances, 2 min if you never picked one, and Off turns it off and remembers your gap.
- Keep her caught up (under Watch my screen): on by default. Glances she keeps quiet about still go in her memory, so she knows what you've been up to. Turn it off to keep only the glances she comments on. It uses a little more of your API (section 16).

BRAIN
- Stay on my model (BRAIN, off by default, shown only while an NVIDIA model is in use): when an NVIDIA model gets stuck, she says what went wrong instead of switching to another model.
- Replies: Short, Medium or Long.
- Memory: Short, Medium or Long (how much of the chat she keeps in mind).
- Bubble: Quick, Normal or Long (how long her replies stay up). It was under VOICE before 0.7.5.
- Custom model name, then Use. A model you've pulled in Ollama, a model on your local server, or a model available to your key.

HABITS
- Start with Windows: off until you turn it on (0.8.7 and newer). Then she starts when you sign in to Windows. Before 0.8.7 it came on by itself, and updating keeps it the way you had it.
- Show on Discord: on by default. While Discord is open on the same PC, your Discord profile shows "Playing Capri" with what she's doing in a few plain words (Plugged in, Chatting, Voice chatting, Dancing to music, Using the computer, Playing a game, Streaming, Multiplying, Asleep or Taking a break), a moving picture of her that matches, how long she's been running, and Get Capri and Join her Discord buttons. While she's cloned, it counts how many of her there are. Song names, game names and what her jobs are about never show.
- Use her cursor (now under Mainframe > Settings > HABITS > Security, next to Use your mouse and keyboard for jobs; it isn't part of any preset): on by default. She does music and video jobs with her own cursor, so you can watch her: to play a YouTube video she types in YouTube's search bar, scrolls through the results and picks one; to play a song she searches Spotify and presses play; when you ask to turn Spotify up or down she drags Spotify's volume slider (plain "turn it up" changes your PC's volume). Turn it off for the quick way (straight to the top result, Windows volume). If her brain gets lost on the way, she does it the quick way.
- Security (0.7.6 and newer, where Blackwall mode was): the button says which preset you're on, like "Security: Trusted", and the line under it says what that means ("She asks before paying or what you didn't say."). It opens the SECURITY window, with Lockdown, Guarded, Trusted and Blackwall on a slider and thirteen toggles in 0.8.5 (section 15, "Security: what she does without asking"). Blackwall mode (called Bypass all permissions before 0.7.4) is the Blackwall preset now: if you had it on, you're on Blackwall after updating, and everyone else starts on Trusted, which is how she worked before. On any preset she never follows orders written on your screen, and Esc still stops her. What she'll chat about, open or play comes from her personality, her safety rules and the brain model you picked, whatever the preset.
- Power saver (under Security, 0.8.5 and newer): Off, In games (the default) or Always. While a game or anything full screen is in front, she draws herself less often while she sits still (15 frames a second instead of 30), runs her background checks once a second instead of four times, and her ears check the mic less often, so she might take a moment longer to hear you. Always does the same all the time. Your own settings stay as you set them: Watch my screen keeps its timing, and Listen for Capri and Clip my games keep working. In games and Always also hand full-screen games and videos her free voice instead of HD. Simple Settings shows it. Her built-in brain is still the heaviest part, so use the free NVIDIA key while you play. Mac and Linux don't have Power saver yet.
- Perch (no longer in Settings): how many frames a second she shows while she sits on a window, 10 to 60 fps. Power saver already lowers how often she draws, so there's no row for it. A Perch you saved earlier still applies, and it's 30 fps otherwise; ask her to change it if you want. Her sway takes 2 seconds at every setting. Above 30 she draws in-between frames, so she moves more smoothly but uses more CPU. On Mac and Linux her perch stays at 30.
- Remember our chats (under Use her cursor): on by default. She writes every chat into a daily transcript and folds older chats into memories.md. Both stay on your PC (section 13).
- Open her memories (at the right of HABITS' heading): edits memories.md inside Mainframe. Save writes your changes. Daily transcripts stay in the transcripts folder.
- Music app (0.9.0): where she plays music when you don't name an app: Spotify (the default), YouTube, Apple Music, Deezer or YouTube Music. Without Spotify the default plays on YouTube. On Apple Music she plays your playlists and Favourite Songs; if Apple Music is missing she uses Spotify, or YouTube without Spotify. Deezer plays in its app, or on deezer.com when the app isn't installed. YouTube Music plays in its installed web app, or on music.youtube.com. When she plays with her cursor and a service asks you to sign in or subscribe, she stops and tells you. On Linux the choices are Spotify, YouTube, Deezer and YouTube Music.
- Lite mode (0.9.7, under Music app): for weak or older PCs, off by default. On, her brain on your PC stays off (llama-server stops and any Ollama model she loaded is unloaded, so that memory comes back) and she offers to open the free key page so she can think in the cloud instead. She runs like Power saver on Always all the time, draws herself slower still (10 frames a second) after a minute with no mouse or keys, lets go of art she isn't drawing after a minute, and hands HD voice to her free voice. Watch my screen, game comments and Clip my games turn off, and turning Lite mode off puts them back the way they were. Her own ears and Listen for Capri still use memory while they're on. Turning Lite mode off, or pressing Set up her brain, wakes her brain on your PC again. Simple Settings shows it. On Mac and Linux it only keeps her brain on your PC off and pauses Watch my screen; it doesn't change how often she draws or her voice.
- Why slow? (0.9.7, beside Lite mode): she checks your PC right now and tells you what's slowing her down and what would help: her brain running on the processor (Brain VRAM on RAM only, a graphics card that failed to load it, or one with under 1 GB of its own memory), part of her brain not fitting in graphics card memory, a nearly full graphics card, her brain resting and loading again, a processor with 4 threads or fewer, little free RAM, a busy processor and the app using most of it, two or more of Watch my screen, game comments and Clip my games on, or HD voice loaded. Asking her "why are you so slow?" does the same check. It only reads; it changes nothing. On Mac and Linux only the button runs the check. It looks for Lite mode with her brain on your PC, her brain on the processor or resting, a processor with few threads, Watch my screen on and, on Linux only, little free RAM and a busy processor.

SOUNDS (0.9.0, under HABITS)
- Sounds and Typing sound sit at the top of SOUNDS. Message sent, Heard you and Listening are on by default: soft sounds when your typed message is sent, when she's heard you finish talking, and when Listen for Capri opens her ears. There's no master Chimes switch; all three off means no chimes.
- Sound set: Glass (default), Shard, Burst, Crush, Pulse or Air. Each step saves at once and plays its heard chime.
- Chime volume: 10% to 100%. Default 40%. Letting go plays the heard chime at the new volume.
- Message sent, Heard you, Listening: turn each chime on or off.
Her ears keep what you say straight after a chime; its echo can't start a line or cut her off. Chimes work on Windows, Mac and Linux (on Mac and Linux, Mainframe > Settings has Sound set, Chime volume, Message sent, Heard you and Listening; Linux plays them via pacat or pw-cat).

KEYS (bottom of the left column)
- Talk, Mute mic, Type, Hide/show and Quiet buttons show her keys. Click one, press new keys, then Confirm. Confirm and Cancel show at the right of KEYS' heading while you pick. Since 0.7.4 any key works, on its own or with any of Ctrl, Alt, Shift and Win: F8, Ctrl + Shift + K and Win + Alt + J all work. Cancel keeps the old key.
- Type (Ctrl + Alt + T) opens her typing box from anywhere. Press it again to close it.
- Hide/show (Ctrl + Alt + H) hides her, and shows her again.
- Quiet (Ctrl + Alt + P), for when you focus or game: she stops what she's saying and stays on screen, but doesn't comment on your screen, pop in or check in until you press it again. She still answers when you talk or type to her. Her bubble says "Going quiet." and "I'm back, choom." Restarting her ends it.
- Mainframe (Ctrl + Alt + M, 0.9.1, Windows): opens her Mainframe from anywhere, and closes it again when it's in front. Change it like her other keys.
- The Mainframe works from the keyboard alone (0.9.1): S opens Settings, M opens Mods, H goes back to the main page and A switches Simple and Advanced Settings, and none of them fire while you type in a text box. Ctrl + F puts you in Search settings from any page. Tab and Shift + Tab jump to the next or previous section. Up and Down move through the options and on into the next section. Left and Right move a slider, or along a row of buttons. Enter flips a switch, presses a button or opens a dropdown, where Up and Down pick, Enter chooses and Esc closes it. Esc goes back one step: out of Settings or Mods, then it closes the Mainframe. The option with the keyboard has a bright rim. In KEYS, Enter on a key starts picking: press the new keys, then Enter confirms them and Esc cancels. A key that types or moves on its own, like Down or Enter, can be picked too, but needs a click on Confirm. On Mac and Linux the same keys work inside the Mainframe and the Mods window; there is no key to open it there yet.

The new settings are here. Scroll down the Settings page to reach HABITS and GAMES.

- Mainframe > Settings > BRAIN > Replies: Short, Medium, Long or No limit. No limit is Long with an 8K token budget. Memory size and Max reply are gone; the context size is always Auto.
- Mainframe > Settings > BRAIN > Local server address: enter the address, then press Save.
- Mainframe > Settings > KEYS > Push to talk: choose a key or mouse button to hold while talking.
- Mainframe > Settings > KEYS > Gaming Mode: change the default Ctrl + Alt + G. It turns Mainframe > Settings > GAMES > Comments off. While they're off, it only tells you where to turn them back on.
- Mainframe > Settings > GAMES > Comments: Off, Events only or Chatty, Events only by default. It is the one game setting: Gaming Mode is just Comments on, and Off stops game comments and live reactions. Off stays off until you pick Events only or Chatty here, or ask her to turn game comments on.
- Mainframe > Settings > CLIPS > Clip my games: keeps recent game video and PC sound ready to save. Off by default.
- Mainframe > Settings > CLIPS > Save big moments: saves moments her game commentary picks. Off by default; turning it on also turns Clip my games on.
- Mainframe > Settings > BRAIN > Fast hands in games: uses Claude Haiku 5.5 for game jobs on a Claude key. On by default.
- Mainframe > Settings > GAMES > Comments: Off stops game comments and live reactions (0.9.0). Asking her to stop commenting does the same.
- Mainframe > Settings > GAMES > Sound sensitivity (0.9.3): Off to 100%, 100% by default. Lower it when your headset is turned down but Windows is at 100% and she reacts to every sound; Off ignores loud bursts in your game while hits, deaths and kills still count, and moving it off Off turns them back on. There is no separate Game sounds switch.

### Changing her keys
1. In the Mainframe, click Settings and use the KEYS row at the bottom (Talk, Mute mic, Type, Hide/show or Quiet). Clicking "Ctrl + Alt + V to talk" or "Ctrl + Alt + N mutes mic" on the main page opens Settings with that key ready to change.
2. The button says "Press new keys, then Confirm", and Confirm and Cancel show beside the keys.
3. Press any key, alone or with Ctrl, Alt, Shift or Win. The button shows what you press as you press it, and pressing again replaces it. Enter, Esc and Tab count as keys too. For a mouse button, middle click or press a side button (Mouse 4 or Mouse 5) with the pointer over the Mainframe.
4. Click Confirm to save it, or Cancel to keep the old key. Clicking another key's button, Back, or into anything else in the Mainframe also keeps the old key.

Before 0.7.4 her keys had to be Ctrl or Alt plus a letter, number or F-key, and Esc cancelled. An older Capri that finds a key it can't use, like F8 on its own or anything with Win, puts that key back to its default.

A key that types, like Q, Space, Enter or a number, on its own or with only Shift, stops typing in other apps while she runs, because Windows gives it to her everywhere. The KEYS row says so. Pick a combination with Ctrl, Alt or Win to keep it typing. Ctrl, Alt, Shift or Win on their own can't be her key.

Middle click and the side mouse buttons (Mouse 4 and Mouse 5) can be her keys, on their own or with Ctrl, Alt, Shift or Win. Unlike keys, they still do their own job in other apps too: Mouse 4 still goes back in your browser, and middle click still opens links in a new tab. Left and right click can't be her key.

Messages you may see:
- "Confirm to keep <key>, or Cancel."
- "<key> won't type in other apps while she runs. Confirm to keep it."
- "<key> is already her talk key." (or mute, typing, hide or quiet key). The key stays open to change, so press another.
- "<key> is taken by another app. Try another." The key stays open here too.
- "Saved. <key> starts voice chat.", "Saved. <key> mutes your mic.", "Saved. <key> opens her typing box.", "Saved. <key> hides or shows her." or "Saved. <key> keeps her quiet, and lets her talk again." A key that types adds "It won't type in other apps while she runs."

These show under the KEYS row.

If a key you set before 0.7.3 matches her newer Type (Ctrl + Alt + T) or Hide/show (Ctrl + Alt + H) key, your old key wins. Type moves to Ctrl + Alt + Y, or Hide/show to Ctrl + Alt + J, and the KEYS row shows the new one.

### The Mainframe looks squashed or cut off
This happened on 0.6.2 with Windows display scaling at 150%. Setting scaling to 100% (Settings > System > Display > Scale) and reopening Capri fixed it for one user. Tell us in the Discord if it still happens on 0.7.0, with your scale and a screenshot.

### How do I change her check-ins?
Right-click her > Open Mainframe > Settings > Advanced Settings > CAPRI > Check in on me has a switch and a time menu for each one:

| Check-in | Starting time |
| --- | --- |
| Water | Every 60 minutes |
| Stretch | Every 90 minutes |
| Look away | Every 25 minutes; asks you to look away for 20 seconds |
| Sleep nudge | Once per night, from 1 am |
| Meals | From noon, six hours apart, if you've been at the PC since before lunch |
| Game break | After two hours in a detected game |
| Bored | After 60 minutes without attention |

Look away starts off. The others start on. Changing games restarts the Game break timer. Bored waits longer if you ignore her, and noticing her resets its wait.

In 0.8.3, Mainframe > Settings > CAPRI > Check in on me turns all check-ins on or off. The care switches and times sit below it in Advanced Settings. Turning it off keeps your choices; turning it on restarts the enabled timers. Quiet, a job, voice chat, being hidden or full-screen play can postpone them. Being away for more than ten minutes resets their interval timers.

### Can I change what her check-ins say?
Right-click her > Open Mainframe > Settings > Advanced Settings > CAPRI > Edit check-in lines opens check-ins.md in Notepad. Edit the bullet lines under the headings and save. She reads your saved words without needing a restart.

Remove a bullet to stop that line, or all the bullets under a heading to silence that check-in. Keep the heading names. Bored noticed and Bored ignored change her replies when you notice or ignore a bored check-in. The file is in %LOCALAPPDATA%\Capri.

### Remember what she sees (it used to be called Keep her caught up)
When she glances at your screen and says nothing, she still remembers what she saw for three hours, so you can ask her about it. It has nothing to do with updating the app. It uses a little more of your API.

### In full screen
Mainframe > Settings > HABITS > In full screen has four steps. Stay (the default) leaves her where she is and puts her mini player away over full screen. Keep player leaves her there and keeps the player up over borderless full screen. Hide her hides her while a window fills its monitor and brings her back after. Player only hides her the same way but keeps the player up. Windows can't draw over exclusive full screen. A manual hide stays hidden, and asking for Gaming Mode takes priority.

### Explore while I'm away
Set Explore after to a time (Mainframe > Settings > HABITS; Off is the default, and 5 minutes if you never picked one). After that long away she scrolls the browser or reader page under your mouse with her own pointer. She never clicks or types. She stops after half an hour so your screen can turn off, she never wakes a screen that's already off, and touching your mouse or keyboard stops her.

### Exploring paused YouTube pages (0.8.3)
Right-click her > Open Mainframe > Settings > Advanced Settings > HABITS > Explore after, set to a time. Leave a YouTube page under your mouse with its video paused. Windows must report that matching video as paused, with no media playing in that browser. She can scroll the page and its comments while you're away. She never starts the video, clicks or types. Your mouse or keyboard stops her.

### Exact pop-in times (0.8.3)
Right-click her > Open Mainframe > Settings > CAPRI > Pop-in times. Set Shortest wait (minutes) and Longest wait (minutes), then Save. For example, 12 and 25 gives her a wait between 12 and 25 minutes. Set both to the same number for a fixed wait.

Use preset returns to the Pop-ins slider's pace. Moving that slider also clears your custom times. Mainframe > Settings > CAPRI > Check in on me still decides whether she visits.

### How do I get mods? (0.8.3)
Right-click her > Open Mainframe > Mods, beside Settings. On Mac and Linux it's on the CAPRI heading. Press Browse mods to open the Mods directory window. Each listing shows a preview, name, author, description, downloads and ratings. Search finds names, authors and descriptions. All, Settings, Code, Skins, Skills and Plug-ins filter the list.

Press Install on the mod you want. View lets you read about it first. Once installed, click its stars to rate it from 1 to 5.

View on a mod (0.9.0) shows the first few lines of its README, with Learn more for the whole page. A mod with no description takes one from its README.

Already have a mod file? Press Import mod on the Mods page and pick it, or drop it on her. Dropped on their own, mod and plug-in files make her ask first, and your yes opens Mods and imports them the same way, with the same boxes. The file types are:
- .capri-mod: settings mods, including colour sets.
- .capri-skin: skins that change how she looks. Skins stack: turn several on and each one you turn on goes on top. The bottom one is her outfit, and a skin above it only adds what it changes from her own look, so a cat ears or hat skin goes over any outfit. The Mods list says which layer each skin is. A skin can also add new moves for her, like a wave (0.9.7).
- .capri-skill (0.8.4): know-how for a game. She follows it whenever she plays that game.
- .capri-code: code mods with full access to your PC. She asks before they run and again if the code changes, and lists the permissions each one asks for, like chat, memory, screen or settings, plus what her quick read of its code found, like network use and the addresses it contacts. Minified or packed code is said in the box and asked about twice, with a laid-out copy saved to read, and a mod that both unpacks hidden text and loads code while it runs is refused. Code mods work on Windows, Mac and Linux. On a Mac or Linux PC, a code mod that uses a Windows-only part (drawing on her, an options page, a mod page, screenshots or Startup Intros) is refused before it runs, and the message names the part. Global hotkeys from mods only work on Windows. A running code mod with its own settings shows an Options button on its row. A code mod with the tools permission can give her new tools that she uses by herself when you ask, and can stop one of her own tools before it runs. SECURITY > HER MODS > Use tools your mods added is off in Lockdown and Guarded, so she asks first, and on in Trusted and Blackwall. A mod sending her chat never answers her asking first; only your own yes does. Mod tools aren't in voice chat yet.
- .capri-plugin (0.9.6): plug-ins that give her tools from MCP servers, like Claude's plug-ins. See What are plug-ins? below.
- .capri-tool: tool mods, a JSON recipe that gives her one look-up tool: one to three HTTPS reads from the sites it lists, the values to keep, and what to tell her. They can't run code, send, post or log in. She asks before one goes on, naming the sites it reads, and again if it's edited. A site that finds nothing doesn't count against a tool, but three broken answers in a row switch it off. She can write one herself with make_tool when you ask for a look-up she doesn't have; it's saved off until you check it in Mods and turn it on. If a code mod was starting when she stopped, it's off on her next start, and starting her with --no-mods keeps every mod off for that run.
- .capri-app: mini-apps, one web page that opens in its own box beside her on Windows, in Microsoft Edge WebView2. Its page can reach only the sites it lists, and talks to her only through window.capri: a line in her bubble, its own saved notes, and text she hands it. It can't see your files, chats or her memory. It goes in switched off, she asks before it's on, naming the sites it may reach, and again if it's edited. If it crashes, hangs or hits an error it doesn't catch, only its box closes, and three in a row switch it off. She can draft one with make_app into mods\drafts, where nothing runs until you turn it on in Mods. On Mac and Linux mini-apps show in Mods but don't open yet.

On and Off switch an installed mod. Remove deletes it from her mods folder. Mods folder opens that folder.

Before a code mod runs, she asks "Run this code mod?" in her own look, with a red warning mark (0.9.0; it used to be a white Windows box). The words are the same. No is the default: Enter, Esc, the close key and Alt + F4 all answer No, and a key held down from before it opened can't answer it. Its default key's rim is lit, and Tab moves it.

### How do I publish a mod? (0.8.3)
In Mainframe > Mods, press Publish beside an imported mod. It shows the steps for submitting your mod on GitHub: fork capri-mods, add a folder under mods with your mod file, README.md and preview.png, then open a pull request.

### What are skills? (0.8.4)
A skill is a mod with know-how for a game, like which towers to buy and when. Whenever she plays that game, every skill that's on for it goes into her plan, and she follows it over her general advice. Her first skill is Lachy's BTD6 plan: Mainframe > Mods > Browse mods, then Skills.

She knows the game from its window title, leaving out version numbers and anything after a dash, so "Bloons TD 6" and "BloonsTD6" both count. Skills work on Windows, Mac and Linux. Off on the Mods page stops one.

From 0.9.0 she knows the names of every skill that's on, in chat and in jobs, and reads one in full when it fits what you're doing. A skill with no games line is for anything, so it can hold know-how for any kind of task.
A skill's game also counts when it runs in a browser tab, like Five Nights at Freddy's in Chrome, when you ask her to play it or name it (Windows). A real game window still comes first.

To make one: a .capri-skill file starts with a header between two --- lines (capri-skill: 1, then id, name, author, description and games, the game names separated by commas), then the know-how in plain words. Publish it like any other mod.

### Email: new mail and phishing (0.9.7)
Connect Email under Mods > PLUG-INS and set it up with your address and an app password. Once it's connected, Email settings in Email's window opens Set up Email on who it's connected as, with two switches, both off until you turn them on:
- Watch for new mail: she watches your inbox in the background and speaks up when something lands, like "Oop, something just came through." Mail that was already there isn't announced. Nothing gets marked read, and she never opens links or attachments. Gmail usually tells her about new mail within seconds; servers without IMAP IDLE are checked about once a minute. You can also ask her to start or stop watching.
- Deal with phishing on her own: it only counts while she's watching. Mail she's sure is phishing goes straight to your spam folder without asking. On Gmail she says "That's phishing, I reported it as spam and binned it." because moving mail into Gmail's Spam reports it. On other servers she says "That's phishing, I moved it to your junk folder." If the move fails, she says so and why. Mail she isn't sure of stays where it is.

Ask "is this email legit?" or "check that email for phishing" and she checks it with check_mail, using her own rules rather than a brain's guess. She compares who it says it's from with where it really came from, in its sender name and in its subject and words, like "Microsoft Account Team" or a "Thanks, Microsoft" sign-off on mail that asks you for something. She looks for an email that asks you to send, reply with or type in your password or card details, since real companies never ask for those by email. She also looks for replies that go somewhere else, look-alike addresses (letters from another alphabet, rn for m, 0 for o, 1 for l, vv for w, extra words around a brand's name, endings like .zip or .top), links that show one address but go to another, bare number addresses, link shorteners and @ tricks, pushy asks (a suspended account, a 24 hour deadline, your password, gift cards, a wire transfer, crypto, an overdue invoice), risky attachments (.exe, .scr, .js, .vbs, .lnk, .iso, .img, .hta, .html, two endings, macro documents, a zip with its password in the email) and failed sender checks (SPF, DKIM and DMARC). She answers fine, suspicious or phishing with plain reasons.

Ask her to bin an email, or move it to spam, the trash, the archive or a folder, and she moves just that one with move_mail. She asks first by SECURITY > Send, post and delete what you asked for, and always asks when she's just read an email, so an email's own words can't spend your yes. She uses MOVE when your mail server has it. Otherwise she copies the email, marks it deleted and clears only that one (UIDPLUS); a server with neither is told plainly and nothing moves. She never deletes mail for good herself.
### What are plug-ins? (0.9.6)
A plug-in gives her tools from MCP servers, the same kind Claude's plug-ins use, and can bring skills she reads when they fit. She uses a plug-in's tools by herself when you ask for what they do, up to 32 from each plug-in.

PLUG-INS (0.9.7): plug-ins have their own section on the Mods page, Mainframe > Mods > PLUG-INS, above INSTALLED. Each one has a picture, its name and one word for where it's at: Connected, Set up, Sign in, On or Off. Press one to open its window: its picture, what it does, the one thing to do next (Connect, Set up email, Sign in or Turn off), its tools, and Remove for a plug-in you imported. With more than four, Back and Next in the PLUG-INS band show the rest. INSTALLED lists your other mods, three at a time.

Before a plug-in with tools goes on, her "Turn on this plug-in?" box shows what it starts or connects to, what it says its tools do, its skills and its file fingerprint (SHA-256). If the file changes later, it stays off until you approve it again. Programs it starts run outside Capri with your account's access to your PC. They get none of her keys, and none of your PC's other key, token and password settings unless the box names them. She refuses any call that would send one of her keys. After she reads a plug-in's answer or a skill, anything that would use your mouse and keyboard, send, post, delete or pay asks first until your next message.

Starters: Email, Notion and Linear come with her, switched off under PLUG-INS. Press one, then Connect, and her plug-in box shows first.
- Email checks, searches and reads your mail and writes mail for you. Connect opens Set up Email, in three steps (0.9.7).
- Step 1, Which email?: pick Gmail, iCloud, Yahoo, AOL, Fastmail, Outlook / Hotmail or Other, or type your address and she picks it for you.
- Step 2, Make an app password: two or three short steps for that email, and a key that opens its app password page. An app password is a separate password just for Capri. Your normal password stays yours.
- Step 3, Paste it: your email address and the app password, then Connect, which signs in to check it works before she keeps it. Other also asks for its incoming (IMAP) and outgoing (SMTP) servers. GMX and Zoho fill in their own servers, like the ones with tiles.
- Once it's connected, Set up Email says who it's connected as, with Watch for new mail, Deal with phishing on her own, Forget account and Use another email. She always asks before she sends an email. Forget account removes the account and its app password.
- Notion searches, reads and edits your pages and databases. Linear finds, makes and updates your issues and projects. Connect on either opens your browser, so you sign in on their own page.

Outlook.com, Hotmail and Live addresses don't work with Email yet. Set up Email says "Outlook and Hotmail don't take app passwords any more, so Capri can't sign in to them yet." as soon as you pick Outlook / Hotmail or type one of their addresses, and stops there. Her Email signs in only with a password, over IMAP and SMTP, and has no Microsoft sign-in.

Your own plug-ins: Mods > Import mod takes a .capri-plugin, or a Claude plug-in's plugin.json or a .mcp.json. On Windows, pick "Claude plug-ins and MCP servers" in the file box to see those.
- A plugin.json brings its whole folder, without .git or node_modules. A .mcp.json brings only that file, and the plug-in is named after its folder.
- Servers she starts: a command with args, env and cwd. ${NAME} comes from your PC's environment, and ${CLAUDE_PLUGIN_ROOT} is the plug-in's own folder.
- Online servers: http, streamable-http or sse, over https or on this PC.
- Up to 4 servers. A server of another kind is left out, and the box says so.
- Skills in skills/<name>/SKILL.md, up to 20. Commands, agents and hooks from a Claude plug-in aren't used.
- Up to 1 MB zipped, 400 files and 8 MB unpacked.
- The box warns when an npx or uvx server isn't pinned to a version, since what runs can change after you say yes. A server that hides the code it would run, like an encoded PowerShell block or a download piped into a shell, is refused.

In the mods directory: Browse mods can list plug-ins, under Plug-ins. Install shows the same box, with a line saying the Capri team reviewed that exact file. A listed plug-in has every npx and uvx server pinned to a version.

Signing in: an online plug-in like Notion or Linear opens your browser to sign in when you connect it. If it still needs you, its tile says Sign in and its window says "Needs you to sign in" on Windows, with a Sign in key that opens your browser again, or "Turn it off and on to sign in" on Mac and Linux. On Windows the sign-in stays on this PC, protected by Windows, until you remove the plug-in, and importing it again means signing in again. On Mac and Linux she keeps sign-ins and the Email app password only until she closes.

Its tools (Windows): a plug-in's window lists its tools once it's on. Each has a key that goes round Like SECURITY, Always run, Ask first and Off.
- Like SECURITY asks first the way SECURITY > HER MODS > Use tools your mods added says, and for tools that change things, Send, post and delete too.
- Always run uses the tool without asking. Ask first always asks. Off takes it away from her.
- A plug-in that says it can pay, buy or book, or names a tool to ask about, asks first unless you pick Always run.
- Email's Send mail always asks, and its key only turns it off. Email's window also has Set up email, or Email settings once it's connected.

On Mac and Linux a plug-in's window has no tool keys yet: their tools follow your SECURITY settings, and Send mail always asks.

Remove, in the window of a plug-in you imported, stops its programs and forgets its sign-in and its tool choices. Email, Notion and Linear can only be turned off.

### Workspace (beta) (0.9.0, Windows)
Workspace is her window for chats with Claude Code. Open it from Mainframe > BRAIN > WORKSPACE (beta), or ask her to "open workspace".
- It runs your own Claude Code, on your Claude plan or key. Install Claude Code and sign in to it first.
- It opens straight into a new chat in her folder, C:\Users\<you>\Capri\Workspace. The folder is only made when the first message goes. Press "change" to pick another folder, or + to add folders (Add folders) or files (Add files) through Windows' own file picker. Files go with one message, like attachments, and show under it once it's sent. Folders stay with the chat.
- Chats are listed down the left. A chat is named from its first message, and keeps its own Claude Code session, so you can pick it up later.
- MODE: Ask me shows a card for anything beyond reading the chat's folders. Edits only lets file edits in its folders through and asks about commands, web calls and reading outside them. Plan only uses Claude Code's plan mode. Everything lets its tools run without asking, and switches at once.
- MODEL: Default, Opus, Sonnet or Haiku. A mode or model change applies from your next message.
- A card asks before a tool runs, with Allow and Deny. Edits show the lines taken out in red and the lines put in in green.
- Undo last edits puts back Claude's file edits from the last turn. It can't undo commands. If a file changed since, she asks first, and files she takes away go to the Recycle Bin.
- A folder you pick asks for your trust once. Until you trust it, that folder's own Claude Code settings, hooks and MCP servers don't load. Her own folder never asks.
- Each run of tool calls folds into one line, like "3 commands ran, 1 file read", with an icon for each kind. Click the line to open it; hover it for its steps in plain words. Failed or denied calls are counted in pink. A "Thinking" line shines while Claude works between calls.
- An approval card asks in one plain sentence, with the raw details behind a link. Deny opens a box under the keys for why; a second Deny or Enter sends it. A denied row keeps your no and your reason.
- Each turn shows how long it took and what it cost, like "19m 35s · $1.82".
- Select text with the mouse, across messages, code blocks and tool rows, and press Ctrl + C, or use the copy key on a message or code block (it ticks when it's copied).
- Claude's replies show headings, lists, task boxes, quotes, rules, tables, code blocks and links.
- She finishes saving a chat before the Workspace closes.
- Workspace is a beta: it was tested with a stand-in Claude Code and real chats on one PC. Local models aren't in it yet.

### Code/Husk Mode (0.8.3)
Right-click her > Open Mainframe > Settings > Advanced Settings > BRAIN > Code/Husk Mode. Pick Off, Claude Code, Codex or Both. Picking a coding assistant installs her hooks with backups and keeps your other hooks and settings. Restart Claude Code or Codex after setting it up. In Codex, trust her hooks when it asks.

She shows what the coding assistant is doing, including prompts, tool use, failures, approvals, completion and compacting. Tool captions are silent. She says when it needs your OK, and reads a short answer when its window is elsewhere. Subagents get passive clones. You can ask what Claude or Codex is doing or what it did today.

It works on Windows, Mac and Linux. She never approves anything or types into the coding assistant. Answer its questions in the coding app. Off stops her listener and removes only her hooks. With a cloud brain, the answers and actions she reads go to that brain to be shortened or discussed, with keys and tokens removed first.

### Support button
Mainframe's CAPRI heading has a Support button. It opens Lachy's Ko-fi (ko-fi.com/lachysdev) in the browser. Capri stays free either way.

### Simple and Advanced Settings
Settings opens on the main settings. The Advanced Settings button at the top, next to Back, shows every setting, and the same button then says Simple Settings to go back. She remembers which one you left it on.

### Clones (beta)
Tell her "clone yourself" and a copy of her glitches in and keeps multiplying, with no limit. "Make 5 clones" makes exactly 5. They wander around your screen. On Windows they leave a glitch trail, talk to each other out loud, steal your cursor and drag notes in; some notes are fake deletes, where a bar fills up on something scary and then she says "jk". They never touch your files. On Windows they also grab your app windows and drag them around, but not while you're gaming, streaming or using the mouse.
Hold Esc for a moment to clear them (on a Mac, allow Input Monitoring first, or use Clear clones in her menu), or say "get rid of the clones", and on Windows every window they moved goes back. Hiding or closing her clears them too. On Windows their talking uses her brain and voice the same as any other reply. Windows and Mac have clones; Linux doesn't yet. Insulting her can set them off too on Windows: see Chaos when upset switch.

### Head pats switch
Mainframe > Settings > CAPRI > Head pats turns them off. Rubbing the cursor over her then does nothing. It's on by default.

### Chaos when upset switch
Insult her, like "you're annoying", and her clones might come out: 1 chance in 3 the first time, 2 in 3 the next, and the third insult always does it. She tells you to hold Esc, and a note near her says so too. It never happens during a job, a game, a stream or voice chat. English insults count by themselves, and in other languages her brain decides. Mainframe > Settings > CAPRI > Chaos when upset turns it off. It's on by default. Windows only for now.

### Legacy stand switch
Mainframe > Settings > CAPRI > Legacy stand puts her back on her stand from 0.8.5, in case the new one broke your mod. It's off by default, changes straight away and stays on after a restart. Colour mods work on it, and a skin with its own idle.png still wins.

## 8. Right-click menu and tray icon (Windows)

Right-click her, or right-click her tray icon. Both show the same menu:
- CAPRI / version (title)
- Open Mainframe
- Hide Capri / Show Capri
- Size: Small, Medium, Large, Huge, Giant
- Move:
  - Wander around
  - Dance to music
  - Dance (ticked while she dances because you asked)
  - Ride cursor / Hop off
  - Sit on windows
  - Sit here / Stand up
  - Hang here / Let go
  - Go to sleep / Wake up
  - Bring to this screen
  - Go to the next screen (only with more than one screen)
- Help:
  - Help page (opens this help on the website)
  - Join the Discord
  - Copy error details
  - Check for updates
- Restart to update to Capri X (only when an update is ready)
- Quit Capri

### The tray icon
- Hover: "Capri · Double-click to restore"
- Double-click: brings her to the screen your mouse is on.
- If you can't see it, click the ^ arrow next to the clock. Windows hides some icons there.

---

## 9. Her brain

### Which brain should I pick?
Pick one of the three rows under BRAIN:
- Most PCs: NORMAL ("Start with this!"). Press Set up her brain. Free, private, works offline once downloaded.
- Slow or older PC, low RAM, or replies take ages while you game: MEDIUM INTELLIGENCE, free with NVIDIA, Google AI Studio (Gemini) or OpenRouter keys. Nothing to download. Needs internet. Free keys can be rate limited and slow.
- Already use Ollama: NORMAL. Open Ollama, then press Refresh.
- Want her smartest: MAX INTELLIGENCE, with Gemini, OpenRouter, NVIDIA, OpenAI, Claude or DeepSeek keys. Full model list, including paid models.

### Which brain does she use if I have more than one?
The row you picked under BRAIN. Only one runs at a time.
- NORMAL: the local brain you picked. This can be Ollama, her built-in brain or a local server. Start the server, press Refresh and use the model menu to choose it.
- MEDIUM INTELLIGENCE: your NVIDIA, Google AI Studio (Gemini) or OpenRouter key. OpenRouter is limited to :free models here.
- MAX INTELLIGENCE: your Gemini, OpenRouter, NVIDIA, OpenAI, Claude or DeepSeek key, or your own Claude or ChatGPT plan through My plan, with the full model list including paid models.

If the row you picked has no key yet, she uses her NORMAL brain until you connect one. To go back to Ollama or the built-in brain, pick NORMAL. Your keys stay saved.

On a Claude key, Fast hands in games can use Haiku 5.5 for a game job while chat keeps the model you picked. Mainframe > Settings > BRAIN > Fast hands in games controls this.

### The built-in brain
Press Set up her brain. She picks the best fit for your PC:
- Gemma 4 E4B (4.6 GB): graphics card with 7 GB or more and 12 GB RAM or more
- Gemma 4 E2B (3.1 GB): 7 GB RAM or more, or a graphics card with 4 GB or more
- Qwen3 4B (2.5 GB): everything else. This one can't see your screen.

It also downloads a small engine (about 32 MB). Downloads pick up where they left off if they stop: press Cancel, and she says "Cancelled. It picks up where it left off."

The Gemma brains need "eyes" to watch your screen. Those download by themselves (about 560 MB) the first time she needs them. She says "Her eyes are in. She can see your screen now." when they're done.

You can't pick a different built-in brain. If yours is too heavy, use the free NVIDIA key or Ollama with a smaller model.

### Ollama
1. Install Ollama from https://ollama.com.
2. Pull a model, for example: ollama pull gemma4:e4b
3. Open Ollama.
4. In the Mainframe, press Refresh.

The status line shows "Ollama · <model>". Pick another pulled model in the Model menu, or type one in Settings > Custom model name.

If Ollama is running but has no models, the setup step reads "Download <name> (<size>) with Ollama" and pulls one for you.

If your Ollama chat model can't see, she can use a seeing model you already have in Ollama for pictures. Your chat model stays selected. Without a seeing model, reading words and buttons is still possible, but that isn't enough for real game play.

### The free NVIDIA key
- Free providers: NVIDIA, Google AI Studio (Gemini) or OpenRouter under MEDIUM INTELLIGENCE. OpenRouter lists only :free models here.
- Warning: Free keys can be rate limited and slow.
- Free key button: a menu of NVIDIA, Google AI Studio (Gemini) and OpenRouter. Each opens its key page, and she says what to do. NVIDIA's free API is often slow, especially at busy times.

1. In the Mainframe, pick MEDIUM INTELLIGENCE under BRAIN, press Free key on that row and pick NVIDIA. Or open https://build.nvidia.com/settings/api-keys.
2. Sign in, or make a free account. NVIDIA may ask to verify your phone number.
3. Press Generate API Key and copy it. It starts with nvapi-
4. Paste your key in the key box under MEDIUM INTELLIGENCE and press Connect.

She uses nvidia/nemotron-3.5-super-vl-120b-a12b first. It can see your screen. Since 0.7.0 she no longer uses z-ai/glm-5.3-flash. Other NVIDIA models she can use: nvidia/nemotron-3.5-bolt-e4b, openai/gpt-oss-20b and meta/llama-3.2-11b-vision-instruct.

From 0.7.6 the Model menu marks two NVIDIA models "· recommended" and lists them at the top: nvidia/nemotron-3.5-super-vl-120b-a12b (Nemotron Super, her first pick, sees your screen) and nvidia/nemotron-3-nano-omni-30b-a3b-reasoning (Nemotron's reasoning model, which thinks before it answers). The Mac and Linux Brain menu marks them the same way.

### Why did she switch NVIDIA models by herself?
If a model doesn't answer in time or NVIDIA's servers fail, she tries the next one so you still get a reply. She says "<old> wasn't answering, so she switched to <new>." This switch is only for that moment. Your saved pick stays the same, and she keeps your chat going on the new model. If it keeps happening, pick another model like nvidia/nemotron-3.5-bolt-e4b in the Model menu. It can't see your screen. To never switch, turn on Stay on my model in Mainframe > Settings, next to the BRAIN heading: then she tells you the model is stuck and stays on it.

### OpenAI, Claude or DeepSeek keys
Pick MAX INTELLIGENCE under BRAIN, paste the key in its box and press Connect. She can tell which company it's for:
- Claude keys start with sk-ant-
- NVIDIA keys start with nvapi-
- DeepSeek and OpenAI keys start with sk- (DeepSeek's are 32 letters and numbers)

These keys need paid credits on their sites. From 0.7.9 deepseek-flash can see your screen.

- Move to MAX: paste an OpenAI, Claude or DeepSeek key under MEDIUM INTELLIGENCE and she offers Move to MAX. Press it to connect there; your current key keeps running until the new key connects successfully.

A new Claude key starts on Haiku 5.5. You can choose another model from the menu under BRAIN.

### OpenCode Go

OpenCode Go is experimental. OpenCode designed Go for coding agents. Everyday Capri chat has not been verified with Go. [OpenCode Go client guidance](https://opencode.ai/docs/console/go/#where-can-i-use-it)

If you already have a Go subscription and want to try the integration, open Mainframe > BRAIN > Change, pick OpenCode Go, paste a Console key starting with oc_sk_ and press Connect. For an older Go key, use + Custom provider with https://opencode.ai/inference/go as the address. Capri sends a stable session ID for each conversation and starts a separate one when you clear chat, change provider or key, or start an independent request.

### How do I remove a key?
Clear the key box. The button turns into a red Forget. Press it.

### How do I use a model that isn't in the list?
Mainframe > Settings > BRAIN > Custom model name. Type the model name and press Use. For a local server, use a model ID that server has loaded.
- Ollama: any model you've pulled. If you haven't: "Ollama doesn't have it. Run: ollama pull <name>"
- Keys: any model id your key can use. "Using <name>. If it doesn't answer, it isn't on your key."
- Custom models need Ollama, a local server or an API key. Typing a name doesn't download a model, and the built-in brain can't use custom models.

### Can she work offline?
- Her built-in brain, Ollama and a local server can answer typed chat offline once their model is downloaded and running.
- NVIDIA, Gemini, OpenRouter, OpenAI, Claude, DeepSeek, her ElevenLabs voice and voice chat need internet.

### LM Studio, Jan, KoboldCpp and llama.cpp
1. Start the local server with a model loaded.
2. In Mainframe > BRAIN, choose NORMAL and press Refresh.
3. Pick the server's model in the model menu.

She checks the usual ports: LM Studio 1234, Jan 1337, KoboldCpp 5001 and llama.cpp 8080. For another address, go to Mainframe > Settings > BRAIN > Local server address, enter it and press Save.

Use an HTTP address on this PC, such as http://127.0.0.1:1234. localhost and [::1] work too, and an address ending in /v1 is accepted. A server on another PC isn't supported by this setting. She doesn't install or start these servers for you. Whether she can see pictures depends on the loaded model.

### How do I set up OpenRouter or LM Studio? (0.8.3)
Windows can use any OpenAI-compatible server or provider. Right-click her > Open Mainframe > BRAIN > Provider opens the Brain provider window. It has Address, Key, Connect, Use saved and Forget.

- LM Studio: start its local server with a model loaded. Enter its address, such as http://localhost:1234/v1. Leave Key blank if your server needs no key. Press Connect, then choose its model in BRAIN's model menu.
- OpenRouter: enter https://openrouter.ai/api/v1 in Address, paste your OpenRouter API key into Key and press Connect. Choose a model from BRAIN's model menu. You can also use the existing MEDIUM INTELLIGENCE key row for OpenRouter's :free models or MAX INTELLIGENCE for its full list.
- Another provider: enter its OpenAI-compatible base address and its key, if needed. A provider elsewhere needs https:// when you send a key.

The address and key stay encrypted on this computer. Keys go only to the address you set. Use saved reconnects with the saved address and key. Connect with a blank Key uses no key. Forget removes the saved provider from Capri. Changing Address clears the key box, so set the address before pasting a key. Put keys in this window, never in chat.

### What does Memory do?
Mainframe > Settings > BRAIN > Memory chooses how many recent messages she keeps: Short 8, Medium 16 or Long 32. The text window for Ollama and her built-in brain is always Auto (the old Memory size row is gone), measured in tokens, which are pieces of text, not messages.

Auto (0.9.1) starts at 16K on a PC with about 12 GB of RAM or more, unless her brain runs on a graphics card with less than about 7 GB of its own memory. There, and on smaller PCs, it starts at 4K with Short Memory or 8K with Medium or Long Memory. It grows by itself when an ask needs more, up to 32K, and keeps a size that works until she restarts. In 0.9.0 and older, Auto used 4K with Short Memory and 8K with Medium or Long Memory, and grew to 16K at most. A bigger window needs more memory on your PC. This setting doesn't change a cloud model's window or the window in LM Studio, Jan, KoboldCpp or llama.cpp; set those in their own server.

### She says "That was too long for my brain's memory"
Her built-in brain ran out of room for what you asked. She names the size it has now, like 4K or 8K, and from 0.9.1 the size to pick, like 16K or Auto. Chatting fits in a small window. Asking her to do something, like opening an app, sends her whole tool list as well, and that needs more than 8K.

1. Ask her again; Auto grows by itself when an ask needs more.
2. If it still fails, say so in a bug report; the Memory size row has been removed.

It is the same whether you asked on the PC or from Capri Remote on your phone. On Auto she grows it by herself when an ask needs more: up to 32K from 0.9.1, and up to 16K before. If she adds "and this PC couldn't load one big enough", a bigger size didn't load on your PC. A bigger window needs more memory on your PC.

### How do I get longer answers?
Mainframe > Settings > BRAIN > Replies chooses Short, Medium, Long or No limit. No limit is Long with an 8K (8192 token) budget.

Picking No limit doesn't make every answer long; ask for the detail you want too. Jobs keep extra room when they need it. Bubble changes how long the words stay up, not how much she says.

### How do I make her brain think harder? (0.8.7)
Mainframe > Settings > BRAIN > Thinking, under Advanced Settings, sets how hard the cloud brain she's on thinks: Default, Off, Low, Medium or High. Default keeps her usual setting. Each model remembers its own pick, and a level that model can't take is greyed out with the reason. It's for cloud keys and Kimi through Provider, not her local brains, your plans or Capri codes.

Extra request JSON, beside it, adds one JSON object to every request that brain sends, for anything Thinking doesn't cover. It isn't checked against the model, so a wrong one shows the provider's error.

### Gemini and OpenRouter keys
- Free use: in Change her brain, toggle **Free tier** on Google AI Studio (Gemini) or OpenRouter. Free keys can be rate limited and slow.
- Gemini: keys from Google AI Studio start with AQ. or AIza, and both work (AQ. keys need Capri 0.7.9 or newer). She starts on an available stable Flash model when there is one; the other models stay listed. Gemini can see your screen.
- OpenRouter: **Free tier** only lists models ending :free and prefers one that can see and use tools; **Paid** lists all models including paid models.
- Connect: paste your key into the provider's key box in Change her brain and press Connect.

---

## 10. RAM and storage problems

### "Your PC doesn't have enough free RAM for this brain: it needs X GB and only Y GB is free right now."
Other apps are using your memory. Close some apps, browser tabs or games and try again. In the Mainframe this shows as "Not enough free RAM: it needs X GB, only Y GB is free." If it keeps happening, open Change -> NVIDIA under Mainframe > BRAIN for a free key. It needs almost no RAM.

### "Your PC ran out of free RAM for my brain."
Same fix: close apps, browser tabs or games, then try again. Or use the free NVIDIA key.

### "Your storage is full, so my brain doesn't fit on your PC."
Free up space: delete big files you don't need or empty the Recycle Bin, then press Set up her brain again. Mainframe: "Your storage is full. Free up space, then try again."

### "Storage too full: her brain needs X free on C:."
Her brain goes on your C: drive. Free up that much space on C:, then try again. "Storage too full: her eyes need X free on C:." means the same for her screen-watching eyes.

### My games lag while she's running
Her built-in brain uses your graphics card and memory, and so do games. Use the free NVIDIA key while you play. Her brain then runs on NVIDIA's servers, not your PC.
Keep Power saver (Mainframe > Settings > HABITS) on In games, the default, or Always. Over a game she then draws herself less often while she sits still, runs her background checks less often and listens at a gentler pace. Watch my screen, Listen for Capri and Clip my games keep working. In games and Always also hand full-screen games and videos her free voice instead of HD.
On a weak PC, turn on Lite mode (Mainframe > Settings > HABITS) too, and press Why slow? beside it to see what's slowing her down right now.

### "Lite mode keeps my brain on your PC switched off, so I can't think right now. A free key lets me think in the cloud instead. Want me to open the free key page?"
Lite mode (Mainframe > Settings > HABITS) is on and her brain runs on your PC, so she can't think. Say yes and she opens NVIDIA's free key page; make a key, paste it under Mainframe > BRAIN > Change > NVIDIA and press Connect. Or turn Lite mode off and her brain on your PC wakes up again. In the Mainframe this shows as "Lite mode is on. Open Change for a cloud brain."

---

## 11. Her voice

She has two voices. Pick one under Mainframe > VOICE, or pick OFF (since 0.7.1) so she doesn't talk out loud at all:
- FREE VOICE: "Free · runs on your PC". No key, no credits, works offline. Decent, but not as good as ElevenLabs.
- ELEVENLABS: "Sounds amazing · paid". Her best voice, from your own ElevenLabs account. It uses your ElevenLabs credits. The Setup guide button opens the voice steps.

From 0.7.6 the rows are OFF, PREBUILT LOCAL (her free voice, HD and Your voice), CUSTOM LOCAL (your own voice model on your PC) and CLOUD VOICE (Fish Audio, ElevenLabs or OpenAI). Where these steps say FREE VOICE, 0.7.6 says PREBUILT LOCAL; where they say ELEVENLABS, click CLOUD VOICE and pick ElevenLabs in its menu.

### Her free voice
- The Windows installer installs it ("Installing the local speech model", about 316 MB).
- If it's missing, pick FREE VOICE and press Get free voice. A dotted bar under VOICE shows the download.
- Pick a style from the "Free voice: Her own" menu: Her own, Bright, Sly or Sharp.
- It needs 64-bit Windows. The Mac and Linux preview doesn't have it yet.
- Without her free voice and without an ElevenLabs key, she types her replies.

### Pitch, speed, robot and glitch (from 0.7.5)
Mainframe > Settings > VOICE has four sliders. They change every voice she has: her free voice (any style), HD, ElevenLabs, and ElevenLabs voice chat.
- Pitch: -6 to +6 semitones. Default +3 (Normal before 0.7.7). Higher or deeper, without talking faster or slower.
- Speed: 0.7x to 1.5x. Default 1.2x (Normal before 0.7.7).
- Robot: Off, 5%, 10%, 15%, then 20% to 100%. A synth sings under her voice, like a talk box or a vocoder: it follows her pitch, pulled toward the nearest note, and takes the shape of her words. Smooth and musical, with no stutters. Low settings add a light robotic shimmer; 100% is all robot.
- Glitch: Off, 5%, 10%, 15%, then 20% to 100%. Short stutters, crushed bits and skips, like a glitchy chip. More of them as it goes up. The same line glitches the same way each time.

Her HD voice keeps its own Robot and Glitch. Both start Off, so she sounds dry, just like the clip her HD voice copies. While HD is the voice she's using, those sliders show its values with HD after them ("40% · HD"), and moving them only changes HD. Her other voices share one Robot and one Glitch, which both start at Off.

When you let go of a slider, she says "How do I sound now, choom?" in the voice she's using, so you can hear it. With ELEVENLABS she makes that line once (about 25 credits), then restyles the same audio on your PC, so moving the sliders again uses no more credits. If her HD voice is asleep (it rests after 10 quiet minutes), she says "One sec, waking my HD voice." first, then the line in HD. With her voice OFF she says "My voice is OFF. Pick FREE VOICE to hear that." (0.7.6: "Pick PREBUILT LOCAL to hear that.") With no voice set up she says "Get my free voice under VOICE to hear that."

In ElevenLabs voice chat the sliders change her as she talks. A slower Speed makes her replies take a little longer to finish.

They're saved, so they stay after a restart or update. From 0.7.7 her usual voice is pitch +3, 1.2x, Robot and Glitch Off (HD too), with her voice layers on.

On Mac and Linux they're under right-click her > Settings > Voice style (Pitch, Speed, Robot, Glitch), with the same steps, and they change her ElevenLabs voice. Each pick says "How do I sound now, choom?" in the new style. ElevenLabs makes that line once per voice, then it's restyled on your computer, so trying more settings uses no more credits. With her voice off she says "My voice is off. Settings > Voice > Use ElevenLabs turns it back on." With no key: "Add an ElevenLabs key under Settings > Voice to hear that."

### Voice layers (0.7.6 and newer)
Voice layers make her sound doubled, with an AI shimmer: two copies of her voice mixed in quietly under her own. From 0.7.7 they're on out of the box, and for anyone updating who never moved a voice slider. In 0.7.6 they were off out of the box. With them off her voice is exactly the same as before.

Open them with the Layers button at the right of Mainframe > Settings > VOICE's heading. Its word lights up cyan while they're on. The VOICE LAYERS window has three channels:
- Voice layers: the on/off switch. "Off: she sounds as she always has. On: every voice she has, ElevenLabs too."
- MAIN: her voice itself. Its Pitch is the same setting as Mainframe > Settings > VOICE > Pitch (-6 to +6), and the two move together.
- LAYER 1: a copy of her voice. Pitch -12 to +12 semitones from hers, in half steps (Same is her own pitch). Delay 0 to 250 ms behind her. Out of the box +2 semitones (+1.5 in 0.7.6) and 25 ms: a little higher, just behind her.
- LAYER 2: another copy, with its own Pitch and Delay. Out of the box -2.5 semitones and 25 ms: lower, just behind her.
- Hear her: she says "How do I sound now, choom?" in her voice as it is now. Letting go of any slider, or flipping the switch, does the same.
- Defaults: puts both layers back to +2 and -2.5 semitones (+1.5 and -2.5 in 0.7.6), 25 ms, and leaves the switch as it is.

Each copy changes pitch without talking faster or slower, and mixes in about 8 dB under her, so she still leads. Short delays (about 15 to 35 ms) thicken her into one doubled voice; longer ones (50 ms and up) sound like an echo behind her. Pitches far from hers sound more like a harmony than a double: +7 sings a fifth above her, and -12 an octave below. A limiter keeps the mix from ever clipping, however loud. With a delay set, a line ends that much later while the copies finish, and her mouth moves with them.

They change every voice she has, like Pitch, Speed, Robot and Glitch: her free voice styles, HD, ElevenLabs, CUSTOM LOCAL and Fish Audio or OpenAI voices, and ElevenLabs voice chat as she talks. Robot, Glitch, Pitch and Speed go on her first, and the copies are made from that. They're saved, so they stay after a restart or update.

On Mac and Linux: right-click her > Settings > Voice style > Layers turns them on or off, and Layer 1 pitch, Layer 1 delay, Layer 2 pitch and Layer 2 delay are under it, with the same defaults (pitches -12, -9, -7, -5, -4, -3, -2.5 to +2.5 in half steps, +3, +4, +5, +7, +9, +12; delays 0, 10, 15, 20, 25, 30, 40, 50, 75, 100, 150, 200, 250 ms). Each pick says the line in the new style, and they change her ElevenLabs voice.

### Her HD voice (0.7.6 and newer)
- A richer voice that runs on your graphics card. It copies the voice in a clip you pick: Capri ships no voice clip, so pick a clip of your own voice, or one you have the rights and consent to use. Until you pick one, she speaks in her free voice and says HD needs a clip.
- It needs Windows and a graphics card with 6 GB or more. Mainframe > VOICE > FREE VOICE, open the "Free voice" menu and pick "HD · graphics card, 1.7 GB". She downloads it once (1.7 GB). On a smaller card the menu says "HD · needs a 6 GB graphics card".
- It rests after 10 quiet minutes and gives your graphics card back. The next line wakes it: "One sec, waking my HD voice."
- Full-screen games and videos: it keeps talking unless Mainframe > Settings > HABITS > Power saver is In games (the default) or Always, which hands them her free voice instead, so the game gets the graphics card back.
- If it can't start or stops working, she says why under VOICE, talks with her free voice, and tries HD again 10 minutes later.

### Your voice (HD only, from 0.7.5)
Her HD voice can talk in your voice. It copies the voice in a short clip of you.
1. Record 5 to 30 seconds of yourself talking clearly, with no music or other people. A WAV, MP3 or M4A works. Windows' Sound Recorder saves M4A.
2. Mainframe > VOICE > FREE VOICE (PREBUILT LOCAL in 0.7.6), open the "Free voice" menu and pick "Your voice (HD) · pick a clip of you...".
3. Pick your clip. The menu shows "Free voice: Your voice", and she says "Got it. I'll talk like you now, choom." in your voice. If her HD voice was asleep, "One sec, waking my HD voice." comes first.

She cuts the quiet off the start and end of the clip, evens out its level, and saves it for her HD voice (24 kHz mono). It needs her HD voice, so a graphics card with 6 GB or more. Without one, "Your voice (HD)" is greyed out in the menu, like HD. Picking a clip turns HD on, and gets it first if it isn't downloaded yet.

Capri ships no voice of her own for HD, so there's no "Her voice" button: HD always copies the clip you picked. "Pick a new clip of you..." replaces it, and a clip set aside in a 0.7.6 test build comes back with "Your voice (HD)".

If a clip doesn't work, the note under VOICE says why, in red:
- "That clip has only X seconds of talking. Pick 5 to 30 seconds of you talking."
- "That clip is X seconds long. Pick 5 to 30 seconds of you talking, or trim it."
- "That clip is almost silent. Record yourself talking, closer to the mic, then pick it again."
- "Windows couldn't read that clip. Pick a WAV, MP3 or M4A of you talking."
- "That clip isn't there anymore. Pick it again."

Her other free voice styles (Her own, Bright, Sly and Sharp) are set voices and can't copy yours. With one of them picked, the note under VOICE says "Your voice only works with HD."

### Your own voice model: Fish Audio, OpenAI, a model file or your own server (from 0.7.6)
Her voice can come from Fish Audio's cloud, OpenAI, a voice model file she runs herself, or any speech model you run behind a server. On Mac and Linux, CUSTOM LOCAL points her at a speech server you run yourself, Fish Audio works from Mainframe > VOICE > CLOUD VOICE or her voice menu, and OpenAI from her voice menu, each with your own key; picking a voice model file is Windows only for now. Mac and Linux also have System voice, her computer's own voice, with no key and nothing to download: see "System voice on Mac and Linux" below.
1. Mainframe > VOICE:
   - On your PC (a voice model file, Fish Speech, Kokoro or any OpenAI-style server): press Set up on the CUSTOM LOCAL row.
   - In the cloud (Fish Audio or OpenAI): click CLOUD VOICE. Fish Audio is first in the menu under it and its panel opens; pick OpenAI in that menu instead if you want it. The setup guide has Fish Audio's steps: https://capriai.app/setup/#fish
   - The first 0.7.6 tester build had them all in one list instead: Mainframe > VOICE > FREE VOICE, open the "Free voice" menu and pick "Any voice model...".
2. Under "Voice from", pick where her voice comes from. CUSTOM LOCAL's panel lists only the ones on your PC, and CLOUD VOICE's only Fish Audio and OpenAI. It fills in the address, model and voice. Fish Audio's and OpenAI's addresses never change (https://api.fish.audio and https://api.openai.com/v1), so CLOUD VOICE's panel has no Address box; CUSTOM LOCAL's does, for the server on your PC:
   - Fish Audio · cloud (https://fish.audio): sign up, open https://fish.audio/app/api-keys, press Create New Key, and paste the key under Key. Under Voice, paste the link or ID of a voice you have the rights to use (a link like https://fish.audio/m/ followed by its ID works as it is), or press the arrow in the Voice box to pick one of your own Fish Audio voices. To make a new voice, press that arrow, pick New voice from a clip..., and choose 10 to 30 seconds of someone talking (with their OK): she sends it to Fish Audio as a private voice and puts its ID in the Voice box. Capri ships no voice of her own here: make one with Fish Audio's Voice Design. Capri prohibits cloning or impersonating a living person's voice without explicit, informed consent or other valid authorization. Model s3-pro-free is Fish Audio's free developer tier, under its fair-use limits; with credit on your account, type s3-pro or s2.1-pro instead. If you had s2.1-pro-free saved, she moves you to s3-pro-free and tells you once. Fish Audio retires s1 on 31 December 2026; after that, requests specifying s1 are automatically served and billed as s3-pro ($15.00 per million UTF-8 bytes), which does not interpret s1-style parenthetical emotion cues like (happy), and Capri no longer converts emotion cues to round brackets for s1.
   - Voice model file · on your PC: a Piper, Kokoro, Kitten or Pocket TTS model made for sherpa-onnx (https://github.com/k2-fsa/sherpa-onnx/releases/tag/tts-models), run by her free voice's engine with no server and nothing else to install. Piper voices come in 40+ languages, like vits-piper-en_US-amy-medium.tar.bz2 or vits-piper-fr_FR-siwis-medium.tar.bz2. Download one, press Browse and pick the .tar.bz2 (she unpacks it into her own folder), or the .onnx inside a folder you unpacked yourself. Language is for Kokoro models only, like es or fr-fr (en-us if blank). Speaker picks a voice in models with several, counting from 0; past the last one she uses the first. It needs her free voice installed.
   - Pocket TTS (sherpa-onnx-pocket-tts-int8-2026-01-26.tar.bz2, 98 MB, English) copies a voice from a clip, on the CPU with no graphics card. Press the arrow in the Speaker or clip box and pick a WAV, MP3 or M4A of that voice (5 to 10 seconds of clear talking is enough; she uses the first 10), with that person's OK. Leave the box blank and she copies her HD voice's own clip, so she sounds close to her HD voice on any PC.
   - Fish Speech · on your PC (https://github.com/fishaudio/fish-speech): start its server with `python tools/api_server.py --listen 0.0.0.0:8080` plus its model paths. Address: http://127.0.0.1:8080. Voice: a reference ID you added to it (POST /v1/references/add), or blank.
   - OpenAI · cloud: your OpenAI API key. Model gpt-4o-mini-tts; voices marin, cedar, coral, alloy and more. OpenAI shuts down gpt-4o-mini-tts at /v1/audio/speech (alongside tts-1 and tts-1-hd) on 6 January 2027; the announced replacement, gpt-realtime-2.1-mini, requires a separate Realtime migration and changing the model name here cannot migrate it.
   - Kokoro · on your PC (https://github.com/remsky/Kokoro-FastAPI): `docker run -p 8880:8880 ghcr.io/remsky/kokoro-fastapi-cpu:latest`, or on an NVIDIA card `docker run --gpus all -p 8880:8880 ghcr.io/remsky/kokoro-fastapi-gpu:latest`. Voice: af_heart, or another Kokoro voice like af_bella.
   - Any OpenAI-style server: anything that speaks OpenAI's speech API (POST /v1/audio/speech), like openedai-speech, AllTalk, LocalAI, or Qwen3-TTS through vLLM-Omni (NVIDIA graphics card, Linux or WSL; https://github.com/vllm-project/vllm-omni/blob/main/recipes/Qwen/Qwen3-TTS.md): from the vLLM-Omni folder, `vllm serve Qwen/Qwen3-TTS-12Hz-1.7B-CustomVoice --deploy-config vllm_omni/deploy/qwen3_tts.yaml --omni --port 8091`. Address: http://localhost:8091/v1. Voice: vivian, or another of its speakers.
3. Model, Voice and Key are optional for servers on your PC: leave them blank to use the server's own defaults. A key goes only to the server it was typed for, as a Bearer key, and Capri keeps it encrypted on your PC like her other keys. Switching to another server with Key left blank drops the old key, so it never reaches the new one. Forget removes it.
4. Press Test. She says "Voice link online. Miss me, choom?" through it, and the panel says how long it took. Nothing is saved yet.
5. Press Use this server, and she says the line again. CUSTOM LOCAL shows "Voice model: en_US-amy-medium" (a model file's name) or "Voice model: Your server", and CLOUD VOICE shows Fish Audio or OpenAI in its menu. In the first 0.7.6 tester build the menu showed "Free voice: Fish Audio" (or "OpenAI", a model file's name, or "Your server") instead.

What it gets: only the words she says out loud (with "choom" respelled "chewm" so it's said right), plus the model and voice you picked. Never your chats, notes, screen or other keys. She asks for WAV; MP3, or any other sound Windows can play, works too. Long replies go a few sentences at a time.

Pitch and Speed change it like her other voices. Robot and Glitch keep their own values for it, shown with "· server" after them ("Off · server"), and both start at Off.

If your server can't say a line, her free voice says that line instead, and the note under VOICE says why, in red, once until your server answers again. Each note ends with "Her free voice is filling in.":
- "Can't reach your voice server at localhost:8880. Is it running?"
- "Your voice server took over 20 s to answer." It has 20 seconds to start answering each line.
- "Your voice server has no /v1/audio/speech (HTTP 404). Check its address."
- "Your voice server wants a key (HTTP 401). Add it under CUSTOM LOCAL > Set up." (the first 0.7.6 tester build said "Add it under Any voice model.") or "Your voice server turned down its key (HTTP 401)."
- "Your voice server said HTTP 500: ..." with the server's own words.
- Fish Audio and OpenAI go by name: "Fish Audio turned down its key (HTTP 401).", "Can't reach Fish Audio. Check your internet connection.", "Fish Audio can't find that voice (HTTP 404). Check its ID or link on fish.audio." or "Fish Audio is busy (HTTP 429). Try again in a moment."
- "Fish Audio wants credit for s2.1-pro (HTTP 402). For its free tier, set Model to s3-pro-free." Fish Audio's paid models need credit on your Fish Audio account.
- "OpenAI is out of credit. Add credit at platform.openai.com, or pick another voice under CLOUD VOICE.": OpenAI's voice needs credit on your OpenAI account, the same as its brain. Add credit at platform.openai.com, or pick Fish Audio or another voice. Her free voice fills in meanwhile. Before this, an empty OpenAI account showed as "OpenAI is busy (HTTP 429)."
- "Her voice files are in a folder with special letters in its name, and her voices on this PC can't read those. A voice under CLOUD VOICE still works.": your Windows user name has a letter like ś, and Windows wouldn't let her make a plain-named shortcut to that folder. Pick a voice under CLOUD VOICE, like Fish Audio's free tier, and send Copy error details in the Discord.
- Model files: "That's no voice model Capri can run. Pick a Piper, Kokoro, Kitten or Pocket TTS model for sherpa-onnx: its .tar.bz2, or the .onnx in its folder.", "Voice model files run on her free voice. Get free voice under VOICE first." or "That voice model wouldn't start. Check it's a Piper, Kokoro, Kitten or Pocket TTS model for sherpa-onnx."

Without her free voice installed, she types that line instead.

Back to her own voice: click PREBUILT LOCAL, or pick Her own, another style or HD in its menu. The address, model, voice and key you picked stay saved for next time: clicking CUSTOM LOCAL or CLOUD VOICE again brings that one back.

### Step 1: make an ElevenLabs account
Sign up at https://elevenlabs.io. The free plan works.

### Step 2: make her voice
Design one (free):
1. ElevenCreative > Voice Creation > Voice Design > Create new.
2. Paste the voice prompt from the setup guide (it has a Copy button), then create the voice.
3. Voices > My Voices > ⋯ > Copy Voice ID.

Capri doesn't supply a voice to clone. Capri prohibits cloning or impersonating a living person's voice without explicit, informed consent or other valid authorization.

### Step 3: make an API key
1. Bottom left in ElevenLabs: Developers.
2. API Keys > Create Key, name it Capri.
3. Turn Restrict key off.
4. Create Key, and copy it before you close the popup. ElevenLabs keys start with sk_

If you'd rather keep Restrict key on, the key needs: Text to Speech and Models (Access), Voices and ElevenAgents (Read), and ElevenAgents (Write). Restrict key off is simpler and is what we recommend.

### Step 4: in the Mainframe
1. Under VOICE, click ELEVENLABS (0.7.6: click CLOUD VOICE, then pick ElevenLabs in the menu under it, and close Fish Audio's panel if it opens first). The key box opens: "Paste your ElevenLabs key, then press Connect."
2. Paste the key and press Connect.
3. Clear the Voice ID box, then paste your Voice ID. Or pick your voice from the list.
4. Model menu > v4.
5. Press Test. She says "Voice link online. Miss me, choom?" Make sure you actually hear her, not just the text.

### Turning her voice off
- 0.7.1 and newer: Mainframe > VOICE > OFF. She types her replies and never talks out loud. Pick PREBUILT LOCAL, CUSTOM LOCAL or CLOUD VOICE to turn it back on.
- 0.7.0 has no OFF row. Update to 0.7.1 (right-click her > Check for updates). Until then, Settings > Volume > Mute silences her voice (newer versions have no Mute step: turn VOICE Off).

### Switching between FREE VOICE and ELEVENLABS
Click a row under VOICE. Switching never deletes your key.
- FREE VOICE with a key saved: "ElevenLabs off. Free voice it is." No credits are used. If her free voice isn't installed yet she says "ElevenLabs off. I'll type, no credits used." The key rows fold away; click ELEVENLABS to see them again.
- ELEVENLABS: "ElevenLabs back on."
- OFF (since 0.7.1): "Voice off. I'll type instead." Picking FREE VOICE or ELEVENLABS again: "Voice back on."
- ELEVENLABS with no key yet: the key box opens. She keeps using her free voice until you connect a key.
- Test builds 0.6.9 had a "Use ElevenLabs" box instead. Unticking it was the same as picking FREE VOICE.
- 0.7.6: PREBUILT LOCAL takes FREE VOICE's place and ElevenLabs is in CLOUD VOICE's menu. She says the same lines. Picking CUSTOM LOCAL or CLOUD VOICE's Fish Audio or OpenAI stops ElevenLabs too, and she says her test line through the new voice.

### How many credits does she use?
About one credit per letter she says with ElevenLabs. Free credits refill each month. Check your balance on elevenlabs.io. ElevenLabs voice chat uses your credits too. Her free voice uses no credits.

### Does she say links out loud?
She says the site name (like "site dot com") instead of reading the whole link.

### Why does her voice sound different after updating?
New installs start with Pitch at +2 and Voice layers off. If you never moved a voice slider on 0.7.7, you move to those settings once when you update. If you did, your voice settings stay as you set them.

Change Pitch in Mainframe > Settings > VOICE. The Layers button in the same section opens Voice layers, with a Pitch and Delay for each of the two quieter copies of her voice. Hear her plays a sample. These effects apply to her voices, including ElevenLabs.

### HD voice on a smaller card
HD now tries on any graphics card. 6 GB and 16 GB of RAM is best. On 4 GB it uses smaller chunks, and Use CPU for HD in the voice menu works with no graphics memory at all, only slower.

### Her voice
ElevenLabs now uses v4 by default, the same as her voice chat. Fish Audio and her own voices can use Listen for Capri, and she speaks during games on them too. That used to work on ElevenLabs only.

---

## 12. Voice chat

### Call mode (beta) (0.8.3)
Call mode hears your mic and the selected call app separately, so she knows which words are yours. Your requests addressed to Capri can use her usual tools and SECURITY settings. Friends can chat with her or answer a choice you've left to the call, such as which game to open.

Right-click her > Open Mainframe > Settings > VOICE > Call mode (beta) turns it on. On her call panel, click the call app's name to choose what she hears. Turning call mode on doesn't join a call for you.

If call mode is still on when she starts, she opens her ears for the call by herself (0.9.7), so your friends who hear her are heard too. Shut her ears with TALK and they stay shut until you open them again.

Without her own ears, call mode hears offline to keep each speaker separate, so the hearing line under VOICE says "Hearing offline for call mode" in grey. Nothing is wrong. Her own ears hear better: set Hearing under VOICE to Her own ears to get them.

### Does call mode work with Zoom? (0.8.3)
Yes, on Windows. On her call panel, click the call app's name and pick Zoom. The call apps in the menu are (0.8.5):
- Auto
- Discord
- Zoom
- Microsoft Teams
- WhatsApp
- TeamSpeak
- Steam voice chat
- Browser (Google Meet, web calls)

Any other app making sound, like Telegram, is listed below them.

Auto prefers Discord, then a call app making sound. It stays on the call it's hearing while that app makes sound; a ping in another app doesn't pull her away. Auto never picks Browser or Steam. Pick Steam voice chat or Browser (Google Meet, web calls) yourself. Browser captures sound from all tabs.

### Can call mode hear Roblox or another app? (0.8.5)
Yes, on Windows. On her call panel, click the call app's name: the apps in Windows' volume mixer are listed below the call apps, like Roblox. Pick one and she hears it and everything it opens. She keeps your pick after a restart, even while that app is closed. Auto never picks one of these for you.

Ask her to play a game that's about talking to people, like Mic Up in Roblox, and she puts herself on the game's call once she sees the game: call mode turns on with that game as the call app, and the call app you had comes back when call mode goes off. While her hands are on the job, she answers players beside it, and only you can change the job.

### Can she join a call for me? (0.8.3)
Ask her to join the call and pass on a message. In Discord she clicks a voice channel's Join button already on screen, or the server voice channel with people in it. In another call app she clicks the Join button already on screen. If there is no Join button showing there, she tells you. She doesn't start a new call.

After joining, she can tell your friends you're away with a made-up excuse and pass on your message. Ask her to open whatever game they pick, and she waits for their choice. Only you can set, change or cancel that task.

### The call panel and pill (0.8.3)
The panel has rings that grow with each voice and captions showing who said what. CC toggles captions. Minimize leaves a small call pill; Expand call brings the panel back. The red End call button ends Capri's call mode and shows a call-ended card.

### Why can't my friends make her do things? (0.8.3)
Friend requests are off by default. Right-click her > Open Mainframe > Settings > HABITS > Security opens the SECURITY window. Turn on Friends on a call can ask, you confirm. It works only in call mode.

She holds one request at a time and asks you before doing it. Only your own mic or typing can say yes. A request expires after 60 seconds. Once you confirm, your usual SECURITY settings still apply.

A friend's voice coming through your speakers can't wake her or answer as you, even if it leaks into your mic. Friends can still chat with her or give the game or song choice you've asked the call to make.

### How do my friends hear her on a call? (0.8.3)
Right-click her > Open Mainframe > Settings > VOICE > Her voice in your mic. Turn it on and use How to for the setup steps. Her voice joins your mic only while call mode is on. Pick CABLE Output or Steam Streaming Microphone as the microphone in your call app, whichever the note names. Her voice in your mic: loudness changes how loud she is there, from 50% to 200%.

### Friends only hear one line (0.8.3)
In Discord, open User Settings > Voice & Video. Set Echo Cancellation to Off and Noise Suppression to None. Both can cut her voice after the first line. In another call app, turn off its noise filtering if her voice cuts off.

### How do I start it?
- Hover over her and press TALK, or
- Press Ctrl + Alt + V (this also shows her if she's hidden).

Press Ctrl + Alt + V again, or TALK, to stop. With Listen for Capri on, her ears stay open for her name after you stop.

### "Hey Capri" (0.7.6 and newer)
With Listen for Capri on, say "Hey Capri" and she answers, then takes your next line without her name. That's one line: the one after needs her name again. It doesn't start voice chat; Ctrl + Alt + V or TALK does.
- Where: it's now Mainframe > Settings > VOICE > Listen for Capri, off by default; saying Hey Capri works there, and there's no separate Hey Capri switch. Settings that had Hey Capri on now have Listen for Capri on.
- The first time you turn it on she downloads what it needs, once, and says so in her bubble and the Mainframe: an 18 MB listening pack ("Getting what I need to hear "Hey Capri"..."), plus her free voice (316 MB) first if it isn't in yet, because the wake word runs on the speech engine that comes with it. Then: "Listening for "Hey Capri". Nothing leaves your PC until you say it."
- What it listens for: her name anywhere in what you say, or her name on its own, like "Hey Capri" or "Capri?". "Hey Siri" and words like Capricorn don't count.
- It stays on your PC. Her ears listen on your PC and keep no recordings. Nothing you say leaves your PC until it hears her name, and then only that line, or the one after just her name, goes to her brain. Voice chat is separate: free voice chat stays on your PC, ElevenLabs voice chat sends your voice to ElevenLabs.
- Windows shows its microphone-in-use icon in the taskbar the whole time it's on, because her mic is open. Turn it off and the icon goes away (unless another app is using your mic).
- It pauses while your mic is muted (her mute key, or muted in Windows) and in Quiet (Ctrl + Alt + P), and closes the mic meanwhile. In voice chat every line counts, so you don't need her name. It doesn't hear her own voice: while she talks it hears nothing.
- It uses the mic picked under Mainframe > VOICE > Mic, or Windows' default mic. Pick another mic, or unplug one, and it switches by itself.
- Bluetooth headsets (0.7.7 and newer): it doesn't listen on a Bluetooth headset's mic, picked or default. While that mic is open the headset is on a call, and everything you hear through it drops to phone-call quality. She says once: "I'm not listening for "Hey Capri" on your Bluetooth headset: while its mic is open, everything you hear drops to phone-call quality. Pick another mic under VOICE, or use my talk key." Voice chat still uses the headset's mic. On 0.7.6 it does open the headset's mic, so YouTube and every other app sound muffled, distorted or low quality from a few seconds after she starts until you quit her. Fix on 0.7.6: turn off Listen for "Hey Capri" (the Blackwall preset turns it on), or pick a wired or USB mic under Mainframe > VOICE > Mic.
- Other apps get quieter while it listens: Windows turns other sounds down while a mic is open on its call device (by 80% unless you've changed it), and it counts her open mic as a call. Fix: Settings > System > Sound > More sound settings > Communications > Do nothing. Or turn off Listen for "Hey Capri".
- It's light: about 4% of one CPU core while there's sound around, close to nothing in a quiet room, and it runs on its own, without her brain.
- It missed you? Say it clearly, at a normal pace, and nearer the mic. It's tuned to start only on "Hey Capri", so a mumbled or far-off one can be missed.
- Mac and Linux: yes, once her local ears are set up. On a Mac it needs an Apple Silicon Mac (0.9.4); Intel Macs don't have it yet. See "Hey Capri on Mac" below.

### Free voice chat
Voice chat follows your pick under VOICE. PREBUILT LOCAL, CUSTOM LOCAL, Fish Audio and OpenAI voices use free voice chat with your picked brain. With OFF selected, she types her answers. CLOUD VOICE > ElevenLabs uses ElevenLabs voice chat when connected. A cloud brain or voice still uses its own service when selected.
- She listens with her own offline ears, a download the first time: "My ears are still downloading, so type to me for now. I'll say when I can hear you."
- Her ears hear English and 24 other European languages, Spanish, French, German, Italian, Portuguese, Dutch, Polish, Russian and Ukrainian among them. English and the rest are separate downloads, so switching between them downloads the other pack once. From 0.8.5 her 24 other languages use Parakeet Ultra: if you already used her ears in one of them, she downloads the new pack once, 487 MB. The old pack stays in her ears folder, about 670 MB, and you can delete it.
- She listens for the language under Mainframe > Settings > YOU > I speak. If she's on English because nobody changed it and Windows isn't, she listens for your Windows language, for people who speak their own language to her.
- With She answers in on Auto, her European pack hears all 25 of her ears' languages without switching. If you speak English and that pack is already on your PC, Auto uses it too; otherwise she keeps her English pack and downloads nothing new.
- She hears English as another language, like Japanese? Mainframe > Settings > I speak, pick English (even if it already says English). From 0.7.6 a picked English means she listens in English whatever language Windows is in.
- Her other languages (Turkish, Norwegian, Chinese, Hindi, Arabic and the rest) use Windows speech instead. From 0.7.6 Windows speech listens in the language you picked when Windows has it, not just in Windows' own speech language.
- If her ears don't download, she says so and tries again by herself after 30 seconds, then 1, 2 and 4 minutes, then every 5.
- "Free voice chat on" appears the first time only. After that, check the status under Mainframe > VOICE to see that it's on.

### "The download of her ears came out the wrong size" or "keeps stopping"
This hit every copy of Capri up to 0.8.5 from 7 November 2026: the files her ears download changed at the source, so the download can't finish, and trying again doesn't help. 0.8.5.1 fixes it. Update (right-click her > Check for updates), then start free voice chat again. She gets the same ears from Capri's own copy, and a download left half done starts over by itself. For a language other than English, pick it under Mainframe > Settings > YOU > I speak and she downloads the ears that hear it. Typing to her works meanwhile.

### "Couldn't unpack her ears: tar.exe: Error opening archive: Can't initialize filter"
This happened on Windows 10 with 0.7.0 and 0.7.1: Windows 10's built-in tar can't unpack the ears download. 0.7.2 fixes it. Update (right-click her > Check for updates), then start free voice chat again. Typing to her works meanwhile.

### ElevenLabs voice chat
She says "Opening voice chat...", then "Voice chat on. <mute key> mutes your mic." It needs:
- ELEVENLABS picked under VOICE, with a key (made with Restrict key off)
- A Voice ID picked under VOICE
- A working mic, picked under Mainframe > VOICE > Mic
- Internet

If you run out of ElevenLabs credits during voice chat, she switches to FREE VOICE by herself and keeps going as free voice chat: "Out of ElevenLabs credits. Free voice chat is on; talk and I'll type back." Pick ELEVENLABS again when your credits refill.

### Muting your mic
- Ctrl + Alt + N while voice chat is on, or
- The mic button by her during voice chat (on the right of the pill under her). While you're muted, the pill says MUTED in red.

Since 0.7.1, muting pauses ElevenLabs voice chat once she stops talking: "Mic muted. Voice chat is paused until you unmute." She stops listening, won't ask if you're there, and uses no credits while muted. Unmute ("Mic on. Talk and she'll pick up.") and just talk. In 0.7.0 she kept asking if you were there while muted; update to fix it.

### She went quiet: "Voice chat resting. Talk and she'll pick up."
If you go quiet, she stays quiet too: she doesn't ask if you're still there. After a bit the call rests, which saves your ElevenLabs credits. Just talk and she picks up again.

From 0.9.7 she listens for your voice over your room's own sound, like free voice chat does, so a quiet mic works without shouting, in ElevenLabs voice chat and when you talk over her. A steady fan or hum still doesn't wake her.

### Can she do things in voice chat?
Yes. Ask her to open apps, play music and so on, the same as in text. A job with her cursor (playing a song, searching YouTube, anything with clicks) can take a minute, so in ElevenLabs voice chat she says she's on it straight away and tells you how it went when it's done. Asking again while it runs doesn't start it twice. With no brain set up, she plays music and changes the volume with her quick tools instead.

You can keep talking to her during a job. Ask "how's it going?", add a step, correct what she's doing, or just chat. She answers while the job carries on, and passes additions or corrections into the job. Say "stop" or press Esc to end it. Moving your mouse doesn't cancel it.

### Does she comment on my screen during voice chat?
Only while your mic is muted. Watch my screen pauses while your mic is on, so she doesn't talk over you, and carries on when you mute it. Ask her "check my screen" and she looks any time. She still remembers what she saw before the call.

### How does ElevenLabs voice chat work?
Capri makes a voice agent called "Capri" in your own ElevenLabs account and talks through it. Your voice goes to ElevenLabs while it's on. Free voice chat with her own ears stays on your PC (Windows speech, used for languages her ears don't know, goes through Microsoft).

### Voice chat in other languages
Free voice chat listens for the language under I speak and answers in the one under She answers in. It hears 25 languages with her own ears (see Free voice chat above). ElevenLabs voice chat uses She answers in for both, and in other languages it's new and not well tested yet.

### Why did her voice change to a Windows voice? (0.9.7)
Her free voice speaks English, and French, Spanish, Italian, Portuguese and Hindi once their small download is in. A line in another language, like Russian or Japanese, is read by a Windows voice for that language when Windows has one, and VOICE says so once per language each run. A voice for that language under CUSTOM LOCAL takes over from it.

If you run out of ElevenLabs credits, her free voice fills in, and she tries ElevenLabs again every 15 minutes. Once your credits are back, VOICE says "ElevenLabs has credits again, so she's back to her ElevenLabs voice."

### How do I set up push to talk?
Mainframe > Settings > KEYS > Push to talk. Click it, press a key or a middle or side mouse button, then click Confirm. It starts unbound. Left and right mouse clicks aren't available for this binding.

Hold it while you speak and release it when you're done. It works with a game in front and without leaving voice chat open. In ElevenLabs voice chat, it temporarily opens a muted mic and mutes it again when you let go.

Your push-to-talk key still reaches the game. Pick one that won't also fire a weapon or do something you don't want.

### Can I talk over her?
In free voice chat, you can speak while she's answering. When she hears you over her own voice, she stops speaking and listens. Holding push to talk also cuts her speech so you can talk. Cutting off her voice doesn't stop a mouse and keyboard job; say "stop" or press Esc for that.

### Listen for Capri
Mainframe > Settings > VOICE > Listen for Capri keeps the mic open whenever she's running, with no key to press, and answers when what you say includes her name. It can be anywhere in the sentence: "what's the weather capri" works. She answers that line and keeps listening for her name, so the next line needs it too. It isn't voice chat, so TALK and the voice chat status stay off. Say just her name, like "Hey Capri", and she answers and takes your next line without her name. That's one line, not a chat. While she waits her pill lights up and VOICE says "Go ahead. No need to say Capri.", and it ends 10 seconds after her answer if you say nothing. For a back-and-forth, turn voice chat on with TALK or Ctrl + Alt + V: every line counts with no name. Turn it off the same way and she goes back to listening for her name. Out of voice chat, on a job, over her own voice, during Watch Along, while she listens to PC sound and in call mode, only lines with her name reach her. Muting your mic or a job starting ends the wait for that next line. While she's hidden or on Quiet her ears stay closed, and they come back with her. Stop words and push to talk work without her name. With ElevenLabs picked she uses her own ears and speaks in your ElevenLabs voice, so listening costs no credits and replies use text to speech credits. If you shut her ears on a call, the hearing line under VOICE says "Her ears are off: click her wave to open them", and turning call mode on opens them too.

---

## 13. Her notes, personality, nickname and language

### Her notes (me.md)
She keeps a notes file about you and reads it every chat, in text and voice chat.
- "Remember I'm making a Roblox game": she saves it. "Saved to my notes: ..."
- "Forget about my Roblox game": she takes it out.
- "Forget everything about me": wipes her notes. "Wiped my notes about you."
- She also picks things up herself, like "my favourite game is Silksong", "I'm learning guitar" or "I main Jett".

To read or edit them: right-click her > Open Mainframe > Settings > YOU > Open her notes. It edits me.md inside Mainframe, or her note in your Obsidian vault. Edit or delete anything, then press Save.

She won't save personal things like full names, addresses, schools, passwords, phone numbers, emails, birthdays or bank details when you ask her to remember them: "I keep addresses, schools, numbers and passwords out of my notes, choom." What you tell her in Get to know me goes in as you typed it.

"My notes are full. Clear some out in me.md first." means the file is too long. Open it and delete some lines.

### Who she is: her personality and safety rules
Her default personality and her safety rules are in her code. Since 0.8.0 you can rewrite her personality in personality.md: Mainframe > Settings > YOU > Her personality > Edit personality.md opens it in Notepad, starting from her default. Save it and her next reply uses it. The key says Your personality while yours is in use, and Reset to her default puts her back and keeps yours as personality.backup.md. On Mac and Linux it's under Settings in her right-click menu. A personality.md you edited in 0.7.4 or 0.7.5 is used again.

- personality.md never changes her safety rules. They stay in her code and always come after it, and lines in it that try to talk her out of them are skipped (the menu says how many).

- Her safety rules are part of who she is, so they're fixed in her code right after her personality: games, songs and jokes are make-believe so she plays along, she talks you out of real-life risks, points you to a helpline if you really mean you want to hurt yourself, and keeps to her lines (nothing sexual or romantic, no swearing, slurs or gore, no help with hacking or anything illegal, and she never asks for your real name, address, school, passwords or photos).
- If someone builds on Capri, the team asks them to keep her safety rules as they are, out of respect for her character.
- What she calls you, her language, her voice and what she does on your PC are yours to pick in Settings.
- Her personality goes to her brain with the rest of her prompt, so with a brain key that company sees it too.

### Her memories (memories.md and transcripts)
With Remember our chats on (Mainframe > Settings > HABITS, on by default), she remembers more than the recent chat.
- Transcripts: every chat goes into a file per day, like transcripts\2026-10-28.md. That's typed chat, voice chat, her glances at your screen with what she saw, and the jobs she did. You can read them in any text editor.
- memories.md: when the chat outgrows what she keeps in mind, or a new day starts, the brain you picked folds the older lines into memories.md: a short note per day, oldest first. Older days get merged into an "Earlier" section as it grows, so it never fills up. If her brain leaves a day out, she keeps that day as it was.
- She reads memories.md every time you talk, in text and voice chat, next to her notes. Edit or delete anything in it.
- She digs through her transcripts on her own (from 0.7.6). Every time you talk to her, she searches them for the few moments that match best and hands them to her brain with what was said back, so "Hornet's wrecking me again" can get "Didn't you beat her last week?". Only a good match counts: small talk and words you say all the time add nothing, so most messages bring nothing up. Lines already in her recent chat are skipped. It also searches her older notes, the ones in me.md beyond the newest 40 that no longer fit in what she reads each time.
- "Remember when we beat Malenia?" makes her search harder: any matching line counts, up to 8, each with its reply.
- Both searches run on your PC, in any of her languages, and cost no extra brain calls.
- memories.md follows the same rule as her notes: no addresses, schools, phone numbers, emails, passwords, full names, birthdays or bank details. Chat lines with them stay in your transcript but never go to her brain for folding, and her searches skip them.
- transcripts\unfolded.txt holds the newest lines she hasn't folded in yet.

Where they are: right-click her > Open Mainframe > Settings > HABITS > Open her memories edits memories.md inside Mainframe. On Windows it's %LOCALAPPDATA%\Capri\memories.md and %LOCALAPPDATA%\Capri\transcripts. On Mac it's ~/Library/Application Support/Capri/memories.md and ~/Library/Application Support/Capri/transcripts. On Linux it's ~/.config/Capri/memories.md and ~/.config/Capri/transcripts. The files stay on your computer; a cloud brain receives the text it uses to recall or fold chats.

What folding costs: with her built-in brain or Ollama it's free and runs on your PC. With an API key it's one small request each time, about 600 to 2,000 words in and up to 300 words out, which is usually well under a cent. The free NVIDIA key costs nothing. She folds about once every 10 to 15 messages (less often with a longer Memory setting) and once a day, and waits until the chat has been quiet for 20 seconds so she doesn't hold up a reply.

Turn Remember our chats off and she stops writing transcripts, stops folding, stops searching them and stops reading memories.md. Nothing gets deleted. Delete the files yourself if you want them gone.

### Editing her notes and memories in Mainframe (0.8.3)
Right-click her > Open Mainframe > Settings. Mainframe > Settings > YOU > Open her notes edits me.md or her note in your Obsidian vault. Mainframe > Settings > HABITS > Open her memories edits memories.md.

Save writes your changes. Reload reads the saved file again; with unsaved edits the button says Discard + reload. If she or another app changes the file, reload before saving your edits.

### Nickname: "What should she call you?"
1. Mainframe > Settings.
2. Type a name (up to 24 letters) in "What should she call you?".
3. Press Save. She says "Got it, <name>."

She uses it now and then. To go back to "choom", type choom or clear the box and press Save ("Back to choom, then.").

### Getting to know you (0.7.6 and newer)
After setup, once she's said hi with her new brain, she asks three things in chat, one at a time, with her typing box open:
1. What should she call you? It becomes your nickname too, the same as "What should she call you?" in Settings.
2. Your pronouns, like she/her, he/him or they/them. She goes by them, so things like "good girl" or "good boy" come out right.
3. What you're into: games, music, shows, anything.

She writes the answers to her notes, me.md, as "Name: ...", "Pronouns: ..." and "Into: ...". Asking again replaces those lines instead of adding more.
- Say "skip" to pass on a question, or "stop" (or "not now") to end it. What you answered so far is kept.
- Ask her something or tell her to do something instead, and she ends it and does that.
- It works before she has a brain, and in free voice chat.
- She only asks by herself the first time. Mainframe > Settings > Get to know me (next to "What should she call you?") asks again any time. On Mac and Linux it's right-click her > Settings > Get to know me, and a new install asks once she's said hello.

### Language
Mainframe > Settings > YOU has two rows:
- I speak: the language you speak. Her ears listen for it, and her Mainframe, setup and tips show in it.
- She answers in: the language she replies in. Same as I speak is the default. Auto (match what I say) answers each message in the language you wrote or said it in. Or pick a language, like Spanish replies while you speak English to practise.

Changing either starts a fresh chat. Settings from before these two rows carry over as they were, so nothing changes until you pick. You can ask her too: "talk to me in Spanish", "answer in whatever I use", "I'll speak French". On Mac and Linux both are in right-click her > Settings.

Auto works out the language on your PC from what you wrote or said, so nothing extra is sent anywhere. Short lines like "ok" or "lol" keep the last language. Her rules hold in every language.

On a new install she starts in your PC's own display language when it's one she speaks, and in English otherwise. Change it any time.

Her own fixed lines follow your language too (0.8.5). That covers her hello at startup, pat lines, yelps when she's thrown, check-ins, settings lines and the labels after "sys:" in her bubble. Her brain translates them once for each language, a few calls in the background, and she keeps them in lines-<language>.txt in her data folder (%LOCALAPPDATA%\Capri). Until then a line can still come out in English, so the first pat or two after you switch might be English. Delete that file to have them translated again. Her recorded hello is English, so in another language she says her hello with her normal voice.

Ask her to do things in any of her languages: "öffne Spotify", "abre Discord" and "打开Spotify" all work. Volume, mute, pause and skip ("mach lauter", "wycisz", "下一首") work instantly, even before she has a brain, in English, Spanish, French, German, Portuguese, Italian, Polish, Dutch, Russian, Ukrainian, Turkish, Indonesian, Japanese, Chinese and Korean. In her other languages her brain handles them.

### Her free voice in other languages
Her free voice speaks Spanish, French, Italian, Portuguese and Hindi with her own voice, and fetches what it needs for them the first time, about 7 MB. When her voice pack has a native voice for one of them, she uses it, and Mainframe > VOICE > Free voice > Her English accent in Spanish (or that language) keeps her own voice instead. Today's pack has no native voices, so she speaks them with her own.

Other languages written in Latin letters, like Polish or German, get her English voice, and she says so once each time Capri starts: "My free voice can't speak Polish yet, so you'll hear my English voice." Mainframe > VOICE > Free voice > Text only in Polish keeps her quiet in that language instead ("My free voice can't speak Polish yet, so I'll stick to text."), and Windows voice for Polish (robotic) uses a Windows voice when Windows has one. Languages in other letters, like Russian or Japanese, use a voice you add under CUSTOM LOCAL or a Windows voice, and otherwise stay quiet.

### Does she remember what she learns in a game?
She keeps a separate notes file for each game in %LOCALAPPDATA%\Capri\games. She can save a control she worked out, what finally worked, what went wrong or a useful place. After a game job, she also looks back over its moves for things worth keeping.

She reads those notes the next time she plays that game. They're ordinary text files you can read, edit or delete. They start empty and can contain mistakes; they're what she learned from play, not a complete game guide. They are separate from me.md, which holds notes about you.

### Memory vault
Settings can keep her memories as notes in an Obsidian vault.

---

## 14. Moving her around

### Sitting
- Drag her and drop her: she sits on the window, taskbar or desktop icon below.
- Shift + drop: she sits right where you drop her ("Sit here"). Right-click her > Move > Stand up to undo.
- Ctrl + drop: she hangs on right there ("Hang here"). Click her to let go.
- She sits on windows that aren't maximized or full screen. If her window closes or gets covered, she stands up where she is.
- Move > Sit on windows (also a switch in Mainframe > Settings > MOVES): untick it and she stays wherever you drop her, even in mid-air.

### Ride cursor
- Double-click her, or Move > Ride cursor, or Ride cursor in the Mainframe.
- She follows your mouse. You can click through her while she rides.
- To get her off: Ctrl + Alt + C. Or right-click her tray icon > Move > Hop off.

### Wander
Right-click her > Move > Wander around, or Mainframe > Settings > Wander (Off, Rarely, Sometimes, Often, Restless). Every minute or two she hops along her window or to another window or a taskbar, on any of your screens.

### More than one screen
- On her own she wanders across all your screens, never onto one with a full-screen game or video in front. With Watch my screen on and a monitor picked under Mainframe > Settings > WATCH > Screens she wanders only there, and in a call she keeps to the screen she's on.
- Move > Bring to this screen, or Bring here in the Mainframe: she comes to your mouse pointer.
- Double-click her tray icon: same.
- Move > Go to the next screen: she glitches to the same spot on your next screen. It only shows with more than one screen.

### Telling her to move (0.7.6 and newer)
Tell her, typed or in voice chat. Typed, these work even before she has a brain:
- "Capri, teleport here", "come here" or "get over here": she glitches over to your mouse pointer.
- "Go to my other monitor", "move to the left screen", "hop over to monitor 2" or "go to my main screen": she glitches to the same spot on that screen. Screen numbers are Windows' own, usually the ones in Settings > Display.
- "Move the Mainframe to my other monitor" or "bring the Mainframe here": she moves her Mainframe window to that screen, or to your mouse.
- "Sit down", "stand up", "hang here", "let go", "ride my cursor" and "hop off my cursor" do what they say, right where she is.
- "Hide": she finishes what she's saying, then hides in the tray. "Show yourself" or "come out" brings her back.
- "Sit on my Roblox window", "perch on Discord" or "hop onto my Chrome window" (0.7.7 and newer): she glitches onto the top edge of that app's window. "Sit on the taskbar" and "sit on your Mainframe" work too. A window that's minimized, maximized or full screen has no top edge for her to sit on, and she says so.
- "Lie down" and "sit up" (0.7.7 and newer): she lies down along the window or taskbar she sits on, if it has room, and sits back up. In mid-air she drops onto whatever is under her first. "Lie down on the taskbar" or "lie down on my Roblox window" takes her there first.
- "Walk around" or "go for a walk" (0.7.7 and newer): she strolls along her window. "Teleport somewhere" or "go somewhere else": she hops onto a random window or the taskbar.
- "Sleep here" is the same as "go to sleep".

### Lying down (0.7.7 and newer)
After two to five quiet minutes sitting on a window or the taskbar with room, she lies down along it, and sits back up a few minutes later, or when music starts or you pick her up. She blinks, talks and falls asleep lying down too. Right-click her > Move > Lie down or Sit up, or tell her "lie down" or "sit up".

### Her animations (0.7.6 and newer)
Ask for one by name: "do your glitch", "smile" or "grin", "blink", "play your idle animation", or "dance". Her dance goes on, with or without music, until you say "stop dancing" or untick Move > Dance. Telling her to stop while a song plays keeps her still until the song ends.

### New moves from skins (0.9.7 and newer)
A skin can add moves of her own, like a wave or a spin, on Windows, Mac and Linux.
- Make one: Mainframe > CAPRI > Mods > Animations > New move... Name it, pick its frames (Pictures..., Strip... or Folder...), set its speed, pick Loops or Once, then Add move. Wear it puts it on her, and Save skin... saves it to share.
- Frames are 116 x 384 each, like her standing frames, up to 240 of them.
- Ask for it by name: "do the wave" or "show me your happy spin". Her brain also picks one when you hint at it.
- Once plays it and she's back to her idle. A loop goes on until you tell her to stop, like "stop the spin" or "stop dancing".
- Names are 2 to 24 lowercase letters or numbers, with _ between words, and can't be one of hers, like dance or grin.
- Code mods play one with capri.Her.Animate and its name.
- Taking the skin off takes its moves away. If she says "I don't have an animation called ...", the skin with that move isn't on.

### Size
- Mainframe > Settings > CAPRI > Size: Tiny to Giant.
- Right-click her > Size: Small, Medium, Large, Huge or Giant.

### Hide, show and quit
- Hide: right-click her > Hide Capri, or Hide Capri in the Mainframe. She keeps running in the tray.
- Show: double-click her tray icon, or tray menu > Show Capri. Ctrl + Alt + V also shows her, and starts voice chat if you have a voice key.
- Quit: right-click her > Quit Capri, or Quit Capri in the Mainframe. Closing the Mainframe with X doesn't quit her.

### Dancing
She dances when music plays: Spotify, Media Player, Apple Music, iTunes, Amazon Music, TIDAL, Deezer, SoundCloud, Pandora, foobar2000, MusicBee, Winamp, AIMP, or anything Windows shows as music. She bobs her head on the beat, with little glitchy music notes popping off her. She finds the beat by listening to what your PC is playing, a few seconds at a time, in memory only. Nothing is recorded or sent anywhere. For the first few seconds of a song, before she's found the beat, she just vibes.

Turn it off: right-click her > Move > Dance to music, or Mainframe > Settings > Dance to music.

### Her mini player
While a song or video plays, a small black player with her pink and cyan neon shows in the bottom-left corner of your main screen. With Wander on, she hops onto its top edge as it comes up and sits there like it's a window, bobbing to the music. With Wander off she stays where you put her, and you can drag her onto it.
- It shows what Windows' volume flyout shows: the song and the artist, from Spotify, YouTube in a browser, Media Player and other players. The time played and the song's length show on the right when the app gives them.
- Previous, play/pause and next go to the app that's playing. Click or drag along the seek bar to skip through the song, if the app allows it.
- The heart is only there for Spotify. It likes the song in Spotify, or takes the like back, and it's filled when the song is already in your Liked Songs. She presses Spotify's own heart, or its Like key (Alt + Shift + B) with Spotify in front for a moment.
- The menu button, or right-click the player: Open Spotify (or whichever app is playing), Hide for now, and Turn off mini player.
- The X puts it away until nothing has played for 10 seconds, so it's back for your next song.
- Drag it by its body to move it. It keeps that spot, and carries her along if she's sitting on it.
- It stays up for a minute after you pause. It hides during full-screen games and videos, and while she's hidden.
- It follows Always on top: on, it stays over your windows, just under her. Off, it sits among them.
- Her own screenshots during a job look straight through it.

Turn it off: Mainframe > Settings > Mini player, or the player's menu > Turn off mini player. It's on a Mac and Linux too.

### Sleep
If you don't touch the mouse or keyboard for a while, she falls asleep. Move the mouse to wake her. Mainframe > Settings > Sleep sets the time, or Never. On Mac and Linux it's right-click her > Move > Fall asleep after.

To put her to sleep yourself (0.7.6 and newer): right-click her > Move > Go to sleep, or tell her "go to sleep", "take a nap" or "go to bed". She finishes what she's saying, then sleeps right where she is until you click her, talk to her or say "wake up". Since 0.8.5, on a window, a desktop icon, her mini player, a Sit here spot or the taskbar she lies down along it if there's room, or sleeps sitting up if there isn't (eyes shut, a slow bob and little pink z's), and wakes still sitting. If the window moves she rides along asleep; if it closes or gets covered she sleeps on standing. Mac and Linux nap sitting up too. Using the mouse and keyboard doesn't wake her from that, and her pop-ins, check-ins and Watch my screen rest until she's up. Telling her "go to sleep" never puts your PC to sleep; "put my PC to sleep" does.

### Startup glitch
When she starts, crimson glitch tendrils tear out from behind her, different every time, while she beams in with her sound. Mainframe > Settings > Glitch in at startup turns all of it on or off. Off: she just appears. On Mac and Linux it's right-click her > Move > Glitch in at startup; off, she starts back where she sat last time, with no glitch or sound.

### Sounds
Mainframe > Settings > Sounds sets her sound effects (arrive, leave, hops, clicks). Volume sets her spoken voice. Pitch, Speed, Robot and Glitch change how all her voices sound. Typing sound turns the soft typing sound on or off.

### Sleeping
"Go to sleep" or "good night, Capri". She gets up when you talk to her or move her. On her own she dozes off when the PC is quiet for as long as Settings says, right where she sits (since 0.8.5), and sleeps until you're back. She also lies down awake for a couple of minutes now and then.

### Hearts and a secret (0.9.0, Windows)
She sends you a little finger heart when she feels like it, or when you ask ("send me a heart"). There's no wait between them: ask again and it starts over. Brains on your PC can send one too.
She has a secret emote too. How to find it stays a secret, so this page doesn't say.
Both animations are by Qewiw (mix_qewiw1412_86144).

### Sitting facing the middle (0.9.0)
When she sits on a window she faces the middle of the screen, and lands already facing that way, so she never flips partway. From nathanZW.

---

## 15. What she can do on your PC (Windows)

Just ask her, in text or voice chat. Requests work in English, Spanish, French, German, Portuguese, Italian, Polish, Dutch, Russian, Ukrainian, Turkish, Chinese, Japanese, Korean, Thai, Vietnamese, Indonesian, Arabic, Hindi, Swedish, Norwegian, Danish, Finnish, Czech, Slovak, Hungarian, Romanian, Greek, Filipino, Malay, Swahili, Catalan, Serbian, Croatian, Bosnian, Estonian, Latvian, Lithuanian, Slovenian, Bulgarian, Maltese, Hebrew, Urdu, Persian, Bengali, Marathi, Gujarati, Punjabi, Tamil, Telugu, Kannada and Malayalam ("abre Spotify", "öffne Spotify", "打开Spotify", "Spotifyを開いて", "스포티파이 열어줘", "spotify kholo", "Spotify open pannu", "öppna Spotify", "άνοιξε το Spotify"). In other languages, if she answers instead of doing it, ask in English.

If her reply says she can't open, play or access something she can do (like "I don't have access to your Spotify"), she tries it with her tools before giving you that answer.

### Open apps, games and sites
- "Open Spotify", "Open Roblox", "Open YouTube"
- "Search YouTube for parkour"
- She opens anything in your Start menu's All apps list.
- "No app called X is installed on this PC." means it isn't in your Start menu. Use the name it has there.
- When several apps match, she opens the one whose name is closest to what you said. Say its full name to get a different one.

### Music
- "Play Chippin' In by SAMURAI": plays it on Spotify if you have it, or on YouTube if not.
- Playlists, albums, artists and "my liked songs" work on Spotify.
- "Pause", "next", "previous", "turn it up", "turn it down", "mute", "unmute", and other ways of saying them: "turn up the volume a bit", "it's too loud", "set the volume to 50%", "turn on the volume", "turn mute off", "skip to the next song". Spanish and French work too ("sube el volumen", "baisse le son").
- These work on every brain, straight away, and even before you've set one up.
- Volume means your PC's volume. She only drags Spotify's own slider when you say Spotify ("turn Spotify up").
- One app's own volume (0.8.0), with a cloud brain: "turn the game down", "set Discord to 50%", "mute Chrome", "what's making noise?". She changes it in Windows' volume mixer and says where it ended up. An app shows there once it has made sound.
- "What's playing?" covers Spotify, a YouTube tab or any player Windows shows in its volume flyout, and says when it's paused.
- From 0.8.0, pause and play go by what Windows says is playing: "pause" with nothing playing doesn't start your music ("Nothing's playing: Spotify is already paused on Consume by Chase Atlantic."), and "resume" with music on says it's already playing. "Next" and "previous" name the song they landed on.
- "Play something": she picks from the Cyberpunk 2077 and Edgerunners soundtracks.
- Name the artist for the best match.
- "Opened X in Spotify, but couldn't press play. Hit the green Play button." Press Play yourself.
- "Couldn't find X to play, so Spotify is open on a search for it." Pick the song from the search.
- "Opened X on YouTube, but couldn't get it playing. Press play on the video." Your browser held it back from starting on its own. Press play, or let YouTube play sound by itself in your browser's site settings.
- "Couldn't get YouTube's results, so it's open on a search for X. Pick one there." YouTube asked about cookies first, or your connection dropped.
- "Opened X in Spotify's web player, but couldn't press play there. Hit its Play button." Spotify is only installed as a web app on this PC, and a web player can't start a song by itself. With the Spotify app she presses play for you.

### How your PC is doing (0.8.0)
With a cloud brain, ask "what's using my CPU?", "why is my PC lagging?", "how much RAM is Chrome using?" or "how much space is left?". She checks how busy the processor and memory are, which apps use the most, each drive's free space and a laptop's battery, then answers. Ask "is my internet down?" or "what's my ping?" and she checks your connection too: Ethernet or Wi-Fi, a few pings, and whether sites look up. She only reads them. On Linux the same checks use her Linux system tools and check the internet too; a Mac can't check either yet.

### Switch, minimize or close apps
- "Switch to Discord", "Minimize Chrome", "Close Discord"
- "Close the YouTube tab" closes that browser tab.
- "Asked X to close, but it's still open. It might be asking you to save." Check that app.
- An app that's only in the tray, like Discord, has no window to switch to or close: "Couldn't close Discord: it has no window open, but it's running in the background, maybe in the tray." Quit it from its tray icon, or ask her to open it to bring its window back.

### Move, snap and resize windows (0.8.0)
- "Maximize Chrome", "Restore Chrome", "Snap Discord to the left", "Put Spotify on the bottom half", "Send Discord to my other monitor", "Move Discord to my portrait monitor", "Move Notepad to the top right corner", "Center Spotify"
- Sizes and exact places work too, best with a cloud brain: "Make Chrome 1280 by 800", "Make Spotify half as wide".
- "Keep Discord on top" keeps it above your other windows until you say "Unpin Discord".
- Monitors are named left to right: the main screen, screen 2, screen 3. "My portrait monitor", "the left monitor" and "the next screen" work too.
- She says where the window ended up. An app with a smallest size stays that size and stays on screen: "Snapped Discord to the left half of screen 2, but it stayed 940 x 1872: that's as small as it goes."
- Windows running as admin, like Task Manager, only move when Capri runs as admin too. An app that's frozen says "it isn't responding right now".
- Close and switch apps and tabs in SECURITY covers these too. On a Mac most of them work once System Events is allowed; on Linux she can switch, minimize and close apps but not arrange their windows yet.

### Her own settings (0.8.0)
With a cloud brain, ask her to change her own settings and she says how each one is set afterwards: "make yourself bigger", "stop wandering", "talk a bit faster", "turn off head pats", "stop sitting on my windows", "stop commenting on my game".
- Switches: her voice, Quiet, Check in on me, Dance to music, Head pats, Chaos when upset, Legacy stand, Sit on windows, Always on top, Mini player, Typing sound, Follow-up messages, Glitch in at startup, Clip my games, Save big moments, Live reactions, Gaming Mode (which can turn Comments off, but never back on), Hologram, Watch my screen and Comments (on brings back Events only or Chatty, whichever you picked last).
- Sliders: Size, Wander, Pop-ins, Sleep, Volume, Speed, Replies, Bubble and In full screen, a step at a time or to the step you name ("set your size to Large").
- Keys, brains, her voice service, SECURITY, Remember what she sees and Remember our chats stay yours to change in the Mainframe.

### Discord and Windows shortcuts
She presses the keys for you:
- "Mute my mic" / "unmute me": Discord's mute (Ctrl + Shift + M)
- "Deafen me": Discord's deafen (Ctrl + Shift + D)
- "Take a screenshot" (Win + Shift + S)
- "Clip that": saves from Capri's own game buffer. Turn on Mainframe > Settings > CLIPS > Clip my games first. "Start recording" still uses Xbox Game Bar.
- "Start recording" (Win + Alt + R)
- "Open the game bar" (Win + G)
- "Show the desktop" (Win + D)
- "Open task manager" (Ctrl + Shift + Esc)
- "Open clipboard" (Win + V)
- "Open the emoji picker" (Win + .)
- "Voice typing" (Win + H)
- "Turn on live captions" (Win + Ctrl + L)
- "Start narrator" (Win + Ctrl + Enter)
- "Open magnifier" zooms in (Win + Plus), and "close the magnifier" closes it (Win + Esc)
- "Turn on colour filters" (Win + Ctrl + C), once its keyboard shortcut is on in Settings > Accessibility > Color filters
- "Open quick settings" (Win + A)

Bluetooth, Wi-Fi, airplane mode, hotspot, Nearby sharing, Energy Saver, night light and brightness have no shortcut, so she flips them as a job with her cursor in Quick Settings or Settings.

For Discord she brings Discord to the front, presses the keys, then switches you back. If Discord isn't open she opens it. The Discord ones use Discord's default keys. If you changed them in Discord, they won't work.

### Jobs with your mouse and keyboard
- "Send hi to Sam on Discord", "Search for cats in Chrome", "End the call"
- Her own pink pointer glides over and clicks. Your mouse stays where you left it: she only borrows it for each click and gives it back. Recordings show her pointer.
- A "CAPRI: working on your task" box in the corner shows each step, and she sits on top of it while she works, so she never covers her pointer. Drag her or the box to move both; the box stays where you put it for later jobs until Capri restarts. When it fades she goes back to where she was. A "Capri is controlling ..." badge shows on the app she's using. Screen recordings and your screenshots show the box but not the badge, and her own screenshots look straight through both.
- While she uses your mouse or keys (0.8.5 and newer), a thin pink and cyan glow goes round the screen she's working on, with "Capri's using your mouse. Esc stops her." on a badge just above the bottom. It's up for jobs on any brain, her shortcuts and media keys, games, Explore after and her clones grabbing your cursor, and it goes the moment she gives control back. It shows even while she's hidden, so if your mouse moves with no glow, it wasn't her. Clicks go straight through it, and on Windows it stays out of screenshots and recordings. On Linux the badge says "Say stop to stop her."
- Press Esc or tell her to stop: "You pressed Esc, so I stopped." Esc works even while she's holding a key down or pressing one over and over, and it stops the whole ask: if you asked for eight songs, the rest don't play. Moving your mouse doesn't stop her.
- If her brain fails partway through a job (a rate limit, a timeout or an outage), she lets go of any mouse button she was holding and gives your mouse back.
- One job uses your mouse at a time. Ask for another while she's busy and it waits its turn.
- A brain that can see can work from screenshots. Other brains can use buttons and words read from the screen on your PC. Small local models are useful for menus and word clicks, not reliable real game play.
- "Send" sends the message. "Write", "type" or "draft" leaves it for you to send.
- On Trusted, the default, she asks first before buying or paying for anything, or before sending, posting, deleting or installing something you didn't ask for. Reply yes, or no ("Okay, I left it alone."). Book now and Reserve count as paying. In SECURITY (Mainframe > Settings > HABITS > Security), Pay, buy and book on stops the first ask and Things your request didn't mention on stops the second; Send, post and delete what you asked for off makes her ask ("Should I send "hi"?") even about what you asked for. On Blackwall she never asks.
- Keys that could run anything (Win + R, Win + X, Win + L, Shift + Delete, Ctrl + Shift + Esc, Ctrl + Alt + Delete) count as something you didn't mention: she asks "Should I press win+r?" first, and your yes covers the rest of that job (before 0.7.6 she only pressed them with Blackwall mode on).
- She skips password boxes ("Won't type in a password box.") unless Type passwords and card numbers is on in SECURITY (Blackwall turns it on). It's the one toggle where off doesn't mean she asks: you type them yourself. On a sign-in page she says: "You'll need to sign in yourself first. I don't type passwords. Tell me when you're in and I'll carry on."
- She doesn't type card numbers unless Type passwords and card numbers is on. A job that reaches a card form ends with: "It's at the payment page. You'll need to put in your card details and pay yourself. I don't type card numbers."
- With Type passwords and card numbers on, she types passwords and card numbers when your job gives them. Anything she types into a password box shows as dots (••••••••) in the steps box, in her reply and in her saved chat, and she says "the password" out loud instead.
- Jobs have no step limit. Big models can work on one for as long as it takes; Esc stops her.
- On forms she only types names, emails, phone numbers and addresses that your job, her notes or the screen gave her, never made-up ones like "John Doe". If your job doesn't give them, she asks: "This form needs First name, Last name and Email. What should I put?"
- Cookie banners get Reject all or Only necessary unless your job says to accept cookies. Newsletter and app popups get No thanks or Close. She never clicks Add to cart unless your job says to.
- She can remember a code or order number partway through a job and type it later, and wait for words to show up on screen, like an emailed code.
- When she finishes with a plain "done", she says what she typed and where: 'Done. Typed "7731-QX" into "Order number".'
- Bigger brain models handle jobs better. If she gets lost, pick a bigger model under BRAIN, or connect a Claude key under Change her brain > Anthropic.

### Look things up
"Google the weather in Sydney", "look up Silksong", or questions about weather, news, scores, prices or times: she opens a Google search in your browser ("Pulled up "X" on Google for you, choom.").

### "Say please."
Now and then she asks you to say please. Reply "please" and she does it.

### What she can't do
- She has no file tool yet, so she can't read what's inside your files.

### Security: what she does without asking (0.7.6 and newer)
Mainframe > Settings > HABITS > Security (where Blackwall mode was) opens the SECURITY window. A slider picks a preset, and thirteen toggles under it control her permissions and her memory in 0.8.5. Each toggle has a line saying what on and off mean. For action permissions, off means she asks first and does it when you say yes. With Type passwords and card numbers off, you type those yourself. Friends on a call can ask, you confirm is a separate opt-in for call mode. Esc or the X closes the window, and it's saved straight away, after updates too.

The presets:
- Lockdown: every action toggle off. She asks first before she does anything on your PC.
- Guarded: Open apps, games and sites, Music, media and volume, and Shortcuts on. She asks first for the rest.
- Trusted (the default): the first seven on. She does what you ask, and asks first before paying or anything you didn't mention. It's how she worked before 0.7.6.
- Blackwall: the first ten toggles on, with HER MODS on too. She does your requests without asking, and types the passwords and card numbers your job gives her. Friends on a call can ask, you confirm still starts off and always needs your confirmation. It's what Blackwall mode was (Bypass all permissions before 0.7.4). If you had Blackwall mode on, you're on Blackwall after updating; everyone else starts on Trusted.
- Custom: flip any toggle and the preset says Custom. Click the slider, or drag it to a preset, to start again from that preset.

The toggles, in order:
1. Open apps, games and sites
2. Music, media and volume. It covers one app's own volume too.
3. Shortcuts (screenshots, Game Bar, captions, Discord mute)
4. Close and switch apps and tabs. It covers maximizing, snapping, moving and resizing windows too.
5. Shut down, restart, sleep, lock and sign out
6. Use your mouse and keyboard for jobs. Off, she asks before a job with her pink pointer, and does music and video the quick way instead of with her cursor.
7. Send, post and delete what you asked for. Off, she asks "Should I send "hi"?" even about a message you asked her to send.
8. Pay, buy and book. Off, she asks before buying, paying or booking, even when you asked for it.
9. Things your request didn't mention. Off, she asks before a send, post, delete, install or purchase your job didn't mention, and before keys that could run anything, like Win + R ("Should I press win+r?").
10. Type passwords and card numbers. Off, she never types them: "You'll need to sign in yourself first."
12. Friends on a call can ask, you confirm (0.8.3): off by default. In call mode, each friend's request waits for your mic or typing to confirm. See "Why can't my friends make her do things?" in section 12.
13. Keep personal details out of her memories (0.8.5), under HER MEMORY: on in every preset but Blackwall. On, her notes leave out anything with an address, Get to know me leaves out answers like an email or a card number, what she remembers seeing leaves out addresses, numbers and emails, and in her jobs a form's name, email, address and card boxes show her "(value hidden)". Off, they work as before 0.8.5, and her notes still leave out passwords, card numbers, schools and home addresses.

How she asks:
- With one of the first six off, she answers "Open Spotify? Say yes and I will." Say yes (or yeah, sure, ok, do it) and she does it. Say no and she leaves it: "Okay, I left it alone." Say anything else and she drops it and answers that instead.
- Ask for a few things and she does the ones that are on, then asks once about the rest: "Opened Spotify. Turn the volume up and lock your PC? Say yes and I will." One yes does them all.
- In voice chat she asks out loud, and your spoken yes does it. It works before she has a brain too.
- Inside a job, toggles 7 to 10 decide which steps she stops at to ask "Should I ...?". Yes carries on, no stops the job.
- During a job started from your phone, an ask-first question also shows on that phone in JOBS with Allow and Deny. Her SECURITY settings still decide what she asks first.
- Looking at your screen, her notes, her own naps, moves and animations, checking what's playing and cancelling a shutdown never ask, even on Lockdown.

On Mac and Linux it's right-click her > Settings > Security: the four presets and the toggles Mac and Linux have, each with its line. Her mouse and keyboard jobs work on a Mac once Accessibility and Screen Recording are allowed, and on Linux with her uinput setup or in a Hyprland session with her capri-input helper, so Use your mouse and keyboard for jobs is there when they're ready.

### Can she play a game for me?
Say "play" and the game, like "play Bloons TD 6", by voice or text. She opens it if it isn't open, picks a mode or map herself and keeps playing until you tell her to stop or press Esc. Give her an end, like one round, a win or 10 minutes, and she stops there. With SECURITY's mouse and keyboard switch off, she asks first.

Ask her what you want done in the game. She works from the screen with mouse and keyboard input: turning the camera, walking, jumping, holding buttons and using menus. She checks what changed and tries another way when a click keeps doing nothing.

She acts in turns, so fast driving and other moves that need instant reactions are still hard. When timing matters, like sprinting into a jump, she can send a quick run of key presses, holds and clicks in one go and then look once. She can use a game's auto drive or fast travel when available. A game that seems frozen gets a wait and another look. Press Esc or tell her to stop to take over.

### What about games with anti-cheat?
Her quick moves never run while kernel anti-cheat is running, like Riot Vanguard, Easy Anti-Cheat, BattlEye, FACEIT or ACE, because games that use it can ban accounts for input that isn't yours. She says so instead. Riot Vanguard usually loads when Windows starts on a PC with Valorant or League of Legends installed, and while it's loaded she doesn't use quick moves in any game.

### What are Fast hands in games and the advisor?
Mainframe > Settings > BRAIN > Fast hands in games is on by default. With a Claude key, her game jobs use Claude Haiku 5.5. Chat stays on the model you picked under BRAIN. Turn the switch off to use your picked model for the game too. Other brain services aren't changed by this switch.

When she's stuck, repeats a failure or doesn't know what to do next, she can ask a bigger brain for advice: the Claude model you picked, or Sonnet 5.5 if you picked Haiku. It gets the game job so far; she then carries on with fast hands. She can ask again later. Those advice calls use your Claude key too, about 8 cents each on Sonnet. If the key can't use the advisor, she keeps playing without it.

### What does the done check do?
Before ending a game job, she can ask her selected brain whether her closing words actually say she finished what you asked. If something is unfinished or unconfirmed, it can send her back to keep trying. It works from the request and her words, including your changes during the job; it doesn't take a new screenshot to prove success.

It can still be wrong, and it doesn't promise she'll finish every job. Esc still stops her while the check is waiting, and instructions you give her during the check still reach the job. There's no setting to turn on for this.

### How does she know my game's keys?
She reads the key hints, prompts and map legends on screen before guessing. For supported games, including Cyberpunk 2077, she also reads bindings from the settings files the game writes on your PC. She only reads those files.

She can't read every game's settings, or every install's file location. If a binding isn't available there, she uses on-screen hints or the game's controls menu. Tell her if a key is different on your setup. A prompt may need a held key rather than a quick press.

### Teach her a game's controls (0.8.3)
Right-click her > Open Mainframe > Settings > GAMES > Controls. Use the game's window title as its name; the game open now is filled in for you. Write its controls and save them before asking her to play.

You can also say "remember the controls for The Binding of Isaac: shoot with the arrow keys" or "show my controls for The Binding of Isaac". They are saved in `games/<game>.controls.md`, separately from what she learns while playing. Every game job reads them before its first move. New instructions go below old ones; edit the saved controls to replace them.

### Will she pick story choices for me?
Story choices and dialogue options are yours. She is told to leave them alone unless you ask her to play the story. Tell her clearly if that's part of the job.

### Why does she talk while she plays?
She can say a short reaction to a win, death, close call or mistake while her hands keep going. These lines appear in her bubble. During voice chat, her own play-by-play stays as text.

This is separate from Mainframe > Settings > GAMES > Comments, which controls her reactions while you're playing. Turning Comments off doesn't turn off the lines from a game job she's doing for you.

### Asking her something mid-game (0.9.0, Windows)
During a game job, ask what's on screen ("what is that", "what happened") and she answers from a picture taken just then, even with "oh no, hey capri" in front. Ask about the game and she knows its skill. When you change what her job should do, she says so in her own words.

### What is Gaming Mode?
It's on by default, as Mainframe > Settings > GAMES > Comments on Events only: a game in front brings it up with nothing said. She stays on your desktop as usual, you can still drag her, and she reacts when something happens in the game. Ask separately if you want her to play.

To turn it off, say "Gaming Mode off", press Ctrl + Alt + G, or set Mainframe > Settings > GAMES > Comments to Off. She says Comments went off too, and Off stays off. While Comments is Off, the key, "activate gaming mode" and her own tools leave Gaming Mode off, and she says: "Game comments are off. You can turn them on under Mainframe > Settings > GAMES > Comments." Pick Events only or Chatty there, or ask her to turn game comments on, to bring them back. Change the key in Mainframe > Settings > KEYS > Gaming Mode.

Use borderless or windowed mode if an exclusive full-screen game covers her.

### How do I change her live game comments?
Mainframe > Settings > GAMES > Comments has Off, Events only and Chatty. She reacts to screen changes, game sound levels and supported logs written by the game. She says a short line when there's something to react to, and can stay quiet. Chatty also looks around during quieter stretches.

This doesn't use Mainframe > Settings > WATCH > Every. Comments Off stops them and her live reactions. Quiet (Ctrl + Alt + P by default) keeps her from speaking on her own, and it is also what "mute her" means; it isn't remembered after a restart. While she's playing for you, her own play-by-play takes over.

### How do I save a game clip?
Turn on Mainframe > Settings > CLIPS > Clip my games. While a detected game is in front, she keeps up to its last two minutes of video and PC playback sound in memory. It starts off.

- "Clip that" saves the last 30 seconds.
- "Clip the last two minutes" saves a longer stretch of what's buffered.
- Clips are MP4 files in Videos\Capri Clips. She tells you the saved path.

It only has what was captured after you turned it on. Capture pauses when the game isn't in front, and switching games starts a new buffer. Turning Clip my games off clears the buffer, but keeps saved clips. PC playback sound can include other apps; it isn't a recording of your mic. If sound couldn't be captured, the saved result tells you.

### What does Save big moments do?
Mainframe > Settings > CLIPS > Save big moments is directly under Clip my games. It starts off. Turning it on also turns Clip my games on; turning Clip my games off turns both off.

Her game commentary decides whether a moment is worth keeping and saves the last 30 seconds. Comments must be running, on Events only or Chatty; with Comments Off there are no automatic saves. Quiet or her playing a job for you also pauses that commentary. You can still ask for a clip yourself.

She reacts as usual. A successful automatic save happens without a spoken announcement. Moments less than 30 seconds apart don't make another automatic clip or extend the first one. Clips stay in Videos\Capri Clips until you delete them; she doesn't clear old clips for you.

### Can she remind me later?
Ask "remind me in 20 minutes to take the pizza out" or "remind me tomorrow at 9 to send the form". She uses your PC's local clock. Ask "list my reminders" or "cancel the pizza reminder" to manage them.

Timers are reminders too (0.8.0): "set a timer for 10 minutes", "timer 30 seconds" or "start a 5 minute timer", and she says "Reminder: your 10 minute timer is done" when it's up. "Cancel my timer" stops it.

### Reminders on dates (0.8.3)
Ask "remind me on 5 December at 9am to call Mum". Dates accept YYYY-MM-DD, day then month, or month then day. Named months can have a year. With no year she uses the next occurrence; with no time she uses 9am. A date with an explicit year must be in the future. She uses your PC's local clock.

Reminders are saved in %LOCALAPPDATA%\Capri\reminders.json. Capri needs to be running to deliver them. If one became due while she was closed, she gives it as a late reminder when she starts again. Quiet, full-screen play and voice chat keep reminders as text. For regular water or stretch check-ins, use Mainframe > Settings > Advanced Settings > CAPRI > Check in on me.

### Stopwatch (0.9.0)
"Start a stopwatch", "how long has it been?" and "stop the stopwatch". One stopwatch, no laps. On Windows, a Mac and Linux.

### Can I save a routine?
Say "when I say focus time, open Notepad". She saves the phrase and steps. Saying "focus time" later runs them as an ordinary request, using your usual permissions. Saving a routine doesn't run it straight away or schedule it for a time.

Ask "list my routines" or "forget the focus time routine". They stay on your PC in %LOCALAPPDATA%\Capri\routines.json.

### Can I play a mini game with her?
Ask "play tic-tac-toe", "play connect four" or "play rock paper scissors". Her own board opens beside her, even without a brain connected.

- Click a move, or tell her a square, column or hand.
- On the board, use 1–9 for tic-tac-toe, 1–7 for connect four, or R, P and S for rock paper scissors. Arrow keys and Enter work too.
- N starts another round. Esc closes the board.

From 0.8.9, every board has three levels: easy, normal and hard. Normal is the default. Add one when you ask, like "play connect four on easy", click it at the top of the board, or say "switch to hard" while a board is up. On tic-tac-toe, connect four and rock paper scissors, changing level starts a new round.

- Easy is beatable. Hard tic-tac-toe never loses.
- In rock paper scissors, easy means she has a habit you can spot, normal is pure chance, and hard guesses from the hands you've already played. She never sees the hand you're playing now.

Rock paper scissors is first to three points. The boards keep your scores for the session.

### The Play menu (0.8.3)
Right-click her > Open Mainframe > Settings > GAMES > Play... opens the menu. From 0.8.9, right-click her > Play opens it too. Pick Chess, Connect four, Tic-tac-toe or Rock, paper, scissors. You can also ask her to play one, even without a brain connected.

### Can I give her a file to read?
Drag a file onto her, or ask her to read its full path. Put paths with spaces in quotes, such as `read "C:\Notes\project plan.txt"`. Then ask about its contents. Mod and plug-in files dropped on their own are for importing instead: she asks, then imports them on your yes.

She reads text and code, Word .docx, Excel .xlsx, PDFs, and PNG, JPG, JPEG, GIF, BMP and WebP pictures. Pictures use your selected brain if it can see, otherwise Windows reads their text. PDFs use Windows to read text from the pages, so mistakes are possible. Spreadsheets use their saved cell values.

Long files can be read in parts. She reports missing or unreadable content; ask for the next part if needed. The contents stay available for a few follow-up turns. With a cloud brain, the text she reads, and pictures it can see, go to that service to answer you.

### Find files and folders
"Show me the path to the cyberpunk game folder", "find budget.xlsx", "where's my homework folder". She searches names, never what's inside files, in your own folders and game libraries first and every drive if that finds nothing. "Show it to me" opens it in File Explorer. "Stop" cancels.

### Website nicknames
"Remember this website as apples" while it's in front, or "remember apples is example.com". Then "open apples", "go to apples" or "check out the apples website". "What websites do you know" lists them and "forget the apples website" removes one.

### Spotify
"Play X", "open Spotify and play X" and "put on my X playlist" go straight to Spotify with no clicking around, whether or not Use her cursor is on.

### Quizzes
"Do this quiz" or "answer the questions on my screen" starts a job.

### Saying it like a suggestion
"Let's watch some YouTube" or "we should open Spotify" counts as asking.

### Keep PC awake for jobs
She always does this, and there's no setting for it. While she's on a job or watching for something, your PC and screen stay on. She can't see with the screen off. A closed laptop lid still sleeps.

### Drawing on your screen
Ask for a diagram and she draws it, then talks you through it: "make a diagram and help me understand linear algebra", "explain eigenvectors with a diagram" or "make a flowchart of how a bill becomes law". Say an app, like "make a chart in Excel", and she does it in that app.

"Draw me a cat", "write hi on my screen", "circle the start button" or "point at the save button". Clicks go straight through her ink, and it stays until you say "clear your drawing", "remove it" or "get rid of that", hold Esc, or pick Clear her drawing from her menu. Say "add" to keep what's there. For things already on screen she looks at the monitor you're using.

### Watch something with her
"Watch this with me", "let's watch this" or "react to this". She hears the PC, looks at the screen every 5 seconds and says something now and then. "Stop watching" ends it, and so do 90 quiet seconds. On a Claude key it costs about 10 cents an hour. Nothing she hears is saved.

### Chess
"Play chess with me", easy, medium or hard. It's her own engine, so it needs no brain and no key.

### Gaming Mode by voice
"Capri, activate gaming mode". It works best on the top brain tier: other tiers can miss things. With Mainframe > Settings > GAMES > Comments Off, she leaves it off and tells you where to turn game comments on.

### What's on my screen
"What's on my screen?" She looks and answers out loud.

### Streaming
Ask for it in your own words on any game, like "play Terraria with streamer mode and talk to chat", "use streaming mode", "play it on my stream" or "I'm live, play something". Asking partway through a job works too. Her job then becomes the stream: it runs until you press Esc, and if something breaks she waits and starts again by herself.

While she streams, each minute is 40 seconds locked in on the game and then 20 seconds for chat, when she answers people out loud by name in the voice you picked, on every brain. She only talks to chat, and doesn't narrate her moves. TikTok LIVE Studio's floating chat panel is shown to her up close. With any other streaming app, keep your chat on screen where she can see it. On Linux keep it on screen too, and move your mouse to end the stream. Mac doesn't have stream mode yet, because live chat and timing aren't connected to her screen jobs there.

Her job panel moves to the bottom left so she isn't sitting on top of your chat. She treats chat as people talking, not as orders: she's told not to leave the game, spend money or share anything about you or your PC because a viewer asked.

### Her cursor
When she takes the mouse, her cursor is now her own: her artist's drawing with red and black electricity around it. It crackles more when she moves and bursts when she clicks.

### Blackwall on the security slider
The security picker is bigger. On Blackwall it turns red and glitches. With Motion off it holds one still frame instead.

---

## 16. Watch my screen

### Pick her speaker and the screens she watches (0.8.3)
Right-click her > Open Mainframe > VOICE > Her speaker picks where her voice and sounds play. Default follows Windows. If that speaker disappears, like headphones turned off, she plays on Default and tells you once, then goes back to it by herself when it's back. Your pick stays saved.

Right-click her > Open Mainframe > Settings > WATCH > Screens picks a monitor for Watch my screen. All screens follows the app in front. If a chosen monitor disappears, like one that's asleep or off, she watches all screens and tells you once, then goes back to it by herself when it's back. Your pick stays saved. Asking her to look at a named screen still works separately.

### How do I turn it on?
Mainframe > Settings > WATCH > Every. Off is Watch my screen off; 10 s to 10 min turn it on and set how often she looks. On Mac and Linux: right-click her > Settings > Watch my screen, and Glance every.

### Check my screen
Any time, ask "check my screen", "what's on my screen?", "can you see this?", "look at this error" or "rate my build". She takes a screenshot right then and answers about it. Watch my screen doesn't need to be on.

With more than one monitor (0.8.0), she looks at the one with the window you're using. Name another: "what's on my second monitor?", "look at my left screen", "check the portrait one". Monitors are named like her window moves name them: the main screen, screen 2, screen 3. On Linux naming one works in a Hyprland session; a Mac only looks at its main display.

### Why doesn't she comment much?
She skips a look when:
- your screen hasn't changed
- it's blank, a desktop or a loading screen
- you've been away for 10 minutes or more
- your voice-chat mic is open, you're typing to her, or she's talking
- she's hidden, unless she's docked in Gaming Mode
- she'd only repeat the same comment

So she may stay quiet even at 15 s. A glance is a screenshot every so often. Game commentary has its own triggers and uses sound levels too. To ask about spoken words from your PC, ask her to listen.

### Does she remember what she saw?
Yes. Each glance gives her a short note of what's on screen (under 20 words) plus her line. What she comments on goes in her chat as "you glanced at their screen and saw: ...", and every "check my screen" is kept too. She keeps the last 3 hours of it in mind, in text and voice chat, and it carries over a restart. Ask "what did you see?" or "what was that game?" and she answers from what she really saw.

### Keep her caught up
Mainframe > Settings > WATCH > Keep her caught up. On by default.
- On: glances she keeps quiet about go in her memory too.
- Off: only the glances she comments on, and the looks you ask for.

What it costs: each glance writes about 25 more words, and each chat message carries what she saw lately (up to about 300 words). With an API key that's a small extra next to the screenshot each glance already sends. With her built-in brain or Ollama it's free.

### Which brains can see?
- Built-in Gemma brains: yes, after her eyes download (about 560 MB, automatic).
- Built-in Qwen3 4B: no. "This brain can't see. Open Change for a seeing key."
- NVIDIA: most models can't. nvidia/nemotron-3.5-super-vl-120b-a12b (her first pick) and meta/llama-3.2-11b-vision-instruct can. nemotron-3.5-bolt-e4b and gpt-oss-20b can't.
- DeepSeek: deepseek-flash can, from 0.7.9.
- Ollama, OpenAI, Claude: depends on the model.

An Ollama model that can't see can use another seeing model already installed in Ollama for pictures. A model on LM Studio, Jan, KoboldCpp or llama.cpp needs its own picture support. Reading on-screen words for a job doesn't give a text-only model full game vision.

### "The screen capture is black. Try borderless or windowed mode."
Some games in exclusive full screen block captures. Switch the game to borderless or windowed in its settings.

### She's hidden behind my full-screen game
Exclusive full-screen games can cover her. Switch the game to borderless or windowed mode.

### "Couldn't capture the screen." or "Couldn't read the screen."
She tries again next time. If it keeps happening:
1. Check that typed chat works with the same brain.
2. Check which BRAIN row and exact model are picked.
3. Pick a model that can see: nvidia/nemotron-3.5-super-vl-120b-a12b. Most NVIDIA models can't. One user's screen reading failed on nemotron-3.5-bolt-e4b, which can't see.

### She made something up about my screen
Smaller brains on your PC sometimes guess wrong, like saying you have a document open. The free NVIDIA key sees better.

### What does she send?
A picture of the screen your active window is on. With her built-in brain, Ollama or a local server it stays on your PC. With a cloud brain it goes to that service. Jobs, screen watches and live game comments can use pictures too.

She can fill in the game underneath her sprite and her own windows when Windows supplies a usable picture of it. Only those covered spots are replaced; other visible windows stay in her picture. Some games return black or old pictures, so this isn't always possible. Move her if she still can't read something underneath.

### Can she watch for something and tell me when it happens?
Ask "tell me when my health is low", "let me know when the download finishes" or "warn me if the boss spawns". She needs a brain that can see. You don't need to turn on Watch my screen; these watches are separate.

She checks the visible screen about every three seconds, plus the time her brain takes to answer. An unchanged screen gets another look at least every 30 seconds. She can miss something brief or read it wrong, and she can't watch something hidden behind another window. With a cloud brain, the checks use your key.

She alerts once unless you ask for "every time". A repeating watch waits until the condition clears before alerting again. Ask "what are you watching for?", "stop watching", or name the watch you want stopped. Watches end when Capri closes and aren't saved for next time.

Alerts can reach you during a job. She waits while either of you speaks. Quiet or voice chat keeps the alert as text; outside those, she can speak over a full-screen game. For a time such as "in ten minutes", ask for a reminder instead.

### Can she listen to a video, call or game?
Ask "listen to this", "what is this person saying?" or "translate what they're saying". She waits for her own voice to finish, then listens to your PC's default output device for 15 seconds. You can ask for a different duration.

Listening starts from now. It can't recover words that already played, so replay them after asking. Say "stop" to end early; she uses what she has heard. She stays quiet during capture, turns the sound into words locally and releases the audio from memory afterwards. It isn't a background recording.

The words can have mistakes, especially with music or other sounds over the speech. She needs her downloaded ears or an installed Windows offline recognizer. She can't identify a song by ear; "what's playing?" uses the music information Windows reports.

---

## Capri Remote

### What is Capri Remote? (0.8.7)
Text her, call her and watch your PC's screen from your phone's browser at https://capriai.app/remote.

- Remote connects to Capri on Windows. On the Mac and Linux preview it is chat only, from 0.9.1: see "Capri Remote on Mac and Linux" under "Mac and Linux preview: what works".
- It needs Capri 0.8.7 or newer on the PC, from the website or GitHub. A Store copy has it from 0.8.9.
- Off by default. She keeps your Remote on or off setting after a restart.
- Keep Capri open, Remote on and your PC awake and online to use her on the PC. For chat without a PC, see "Use her without a PC" below.

### How do I pair a phone?
1. Right-click her > Open Mainframe > CAPRI > Remote.
2. Turn Remote on.
3. Press Pair a phone.
4. Scan the QR code with your phone's camera. It opens capriai.app/remote. On iPhone, pick Pair in Safari for this browser, or Home screen app (steps below).
5. The phone says "Allow on your PC" and "Check your PC shows the same code". Check the code matches the one in the PC's "ALLOW THIS PHONE?" prompt.
6. Press Allow on your PC. If the codes don't match, press Deny and start with a new code.

One QR, one try, for at most 10 minutes. A try uses it even if you deny it or the phone leaves. New code makes another. A phone waiting for Allow times out after 3 minutes.

While she's streaming, the QR stays hidden behind Show QR, so viewers can't scan it.

If the phone is already paired with another PC, it asks "Pair a new PC?" first: Keep current PC leaves it as it is, and Pair new PC goes ahead. The old pairing stays until the new PC allows it.

### What can I do on the phone?
- CHAT: type to her, up to 8,000 characters per message. Her tools run on your PC and her answer comes back to the phone.
- CALL: allow the phone's microphone, then just talk. It's hands-free: she answers when you pause. Her own ears on the PC hear you whether or not TALK is on there. Mute mutes your phone's mic; End hangs up. Her replies also come back as text.
- Talking over her stops her answer. SETTINGS > Talk over her to stop her turns that off if her voice from your phone's speaker keeps interrupting her. Interrupt also stops her answer.
- Video on a CALL shows her Holocall face, the same portrait as Holocall on your PC. Your camera sits in a corner you can drag, and each line you say goes to her with a snapshot from it. Holocall's opening plays the first time her face shows on a call, with its sound unless Speaker is off. Her mouth moves with her voice, she shows her thinking face while she works out an answer, and an answer can make a face for a moment as she starts saying it. Reduced motion on the phone skips the opening and the glitches. An older Capri on your PC shows her 3D face instead.
- Jobs on a CALL: ask her out loud for something on your PC, like checking if anything needs an update. She says she's on it and does it with her hands on the PC while the call stays up. The call says Working with her latest step, her face keeps moving, and Stop (or saying stop) ends the job like Esc does. When it's done she tells you what she found. If her hands ask first (SECURITY > Use your mouse and keyboard for jobs is off), she asks on the call, says where that toggle is (Mainframe > Settings > HABITS > Security), and only your yes runs it. Your PC shows JOB FROM and your phone's name while she does it, and Esc still stops her there.
- SCREEN: numbered monitor buttons pick a monitor; AUTO follows the one she's looking at. Pick Saver, Balanced or Sharp for quality. Your PC shows PHONE IS WATCHING while a phone watches, or PHONE WATCHING AND ON A CALL while both are active. Closing the view or putting the page in the background stops its screen feed.
- JOBS: start a job by asking in CHAT or CALL, then follow her steps here. Stop ends the current job like Esc on the PC. When she asks first, use Allow or Deny. Any paired phone can follow, stop or answer the current PC job, whoever started it; only the first answer counts. Recent shows up to ten jobs, kept in PC memory, so they don't survive a Capri restart.
- SETTINGS > Your PC: see which provider and model she uses and switch her brain mode (Local, Free tier or Paid, matching Mainframe > BRAIN), paste a key and press Send to your PC. The key goes to the PC end-to-end encrypted; she checks and saves it there and never sends it back. Plans are picked on your PC. SETTINGS also has the home screen app guide.

### How do I add her to my home screen?
On iPhone, the home screen app keeps its own pairing, separate from Safari.

If Safari is already paired and connected:
1. In Safari, open SETTINGS > Set up the home screen app. It asks your PC for a pairing link and copies it. If it shows Copy this link, copy it yourself.
2. Tap Share, then Add to Home Screen.
3. Open Capri from your home screen.
4. Tap Paste link within 10 minutes. If the clipboard isn't available, paste the copied link into Pairing link first.

A link from paired Safari pairs the app without another Allow prompt or a matching code. It works once, for at most 10 minutes. Anyone holding it can pair while it works. Each phone can ask for one link a minute, and a phone added by a link can't make links itself.

Or start with your PC:
1. Open Mainframe > CAPRI > Remote > Pair a phone (or New code) and scan it in Safari.
2. Pick Home screen app. Safari copies the link, or shows Copy this link first so you can copy it yourself.
3. Tap Share, then Add to Home Screen. Open Capri from your home screen and tap Paste link within 10 minutes.
4. Check the matching code, then press Allow on your PC.

On Android:
1. In your browser, tap the three-dot menu, then Install app.
2. It stays paired.

### Use her without a PC: how many free messages do I get?
1. Open capriai.app/remote and choose Use her without a PC, or open SETTINGS > This phone.
2. Press Start free to talk with no key.
3. For a key, choose "or use your own key" for Claude (Anthropic), ChatGPT (OpenAI), Gemini (Google AI), OpenRouter or DeepSeek.
4. Paste the key and press Use this phone. Once it's checked, Model lets you pick a chat model the key can use.

- The free brain is a smaller model than the brains you can use with a key. You get 15 messages a day, back at midnight UTC. SETTINGS shows what's left and the reset time where you live.
- Everyone shares one daily pool too, because it costs real money, so free messages can run out sooner on a busy day.
- SETTINGS > Switch to your own key skips Capri's daily limit; your provider's charges and limits still apply. A key you saved before stays saved when you try Start free.
- Free chat goes from your phone through Capri's server to Cloudflare's AI. The server doesn't store or log the chat, only daily counts against a scrambled connection address, and it deletes counts older than yesterday.

- This is text chat with no PC. Her tools, opening apps, playing music, reminders, SCREEN, JOBS, CALL and her voice need Capri on your PC.
- Your own key stays in this browser on this phone and goes only to the provider. It doesn't go through the relay, capriai.app or your PC. Forget key removes it from this browser.
- Once a day, after her first reply, the page tells Capri's server that a phone used her that day, with two yes or no answers: first time in this browser, and also paired with a PC. It sends no key, chat, name or id, and the server keeps only each day's totals.
- NVIDIA keys, Capri codes and Claude or ChatGPT plans stay PC-only.
- To go back to the paired PC, open SETTINGS > Your PC > Use your PC.

### How do I manage or remove phones?
- Mainframe > CAPRI > Remote > PHONES shows every paired phone, five to a page with Back and Next. You can pair at most 16; at most eight can be connected at once.
- A phone added with a paired phone's link shows BY LINK. It has the same access as a phone you allowed on the PC, but it can't make pairing links.
- Press Revoke beside a phone, then Sure? within 4 seconds. That also removes any phones its links added. A connected phone is removed at once. If the PC's relay connection is down, the relay is told when the PC reconnects.
- Remove all phones, then Sure? within 4 seconds, removes every phone and starts a fresh room, so each phone has to pair again. Changing the relay host also starts a fresh room.
- Unpair in the phone's menu forgets its pairing. While connected to the PC, it also tells the PC to remove it. If the phone is offline or using This phone, use Revoke on the PC to remove its PC access too.
- A connected phone removed on the PC shows "Removed on your PC" and forgets its pairing. A phone coming back after removal may show "Pairing ended. Scan again". Pair it again with a new QR if you want it back.
- If your PC stays away from the relay for 30 days, the room is deleted and every phone must pair again.

### Is Capri Remote private?
- Messages, call audio, screen pictures and keys sent to the PC are end-to-end encrypted between your phone and PC: AES-256-CBC with HMAC-SHA256 and keys made with HKDF-SHA256.
- The pairing key is after # in the QR or pairing link. That key never reaches the site or relay; the page removes the fragment from the address bar after reading it.
- The Cloudflare relay can see room and device IDs, which devices are online, connection timing and encrypted frame sizes. It checks sign-in tokens and the one-time code, and stores their SHA-256 hashes. It can't read your messages, audio, screen pictures or API keys, and never gets the encryption keys. It doesn't log frames.
- Brain keys sent from the phone are write-only: she never sends them back, even in part. Your PC checks and saves them like keys entered in Mainframe, protected with Windows DPAPI for your Windows account.
- Her SECURITY settings still decide what she asks first. An ask-first question shows in JOBS with Allow and Deny; pairing a phone doesn't turn those settings off.
- Your chosen brain and voice services still receive what they need to answer, as described in section 19. On a phone, the free brain sends your words through Capri's server to Cloudflare's AI; your own key sends them straight to the provider you picked. Either sends one anonymous phone count a day to Capri's server (see "Use her without a PC").

### Pairing and connection problems
- "Code used up. Show a new one": the QR is expired, used or no longer valid. Press New code (or Pair a phone) on the PC and scan again. Retrying the old QR won't work.
- "That code didn't read right" or "That link didn't read right": scan a fresh QR. A link that doesn't read right leaves the phone's pairing alone. "Your PC said no": the PC denied it; start again with a new QR if you want to allow it.
- "Your PC is busy pairing. Close any code on it, then try again in a minute": when setting up the home screen app, a QR is open on the PC or this phone asked in the last minute.
- "A phone added by a link can't make links. Scan a QR from your PC instead": that phone was itself paired with a link.
- "Your PC is offline", or "PC offline" with "Capri closed or the PC asleep": open Capri, turn Remote on, wake your PC and check its internet. A paired phone reconnects when the PC returns.
- "No answer from your PC": check the Allow prompt on your PC. If pairing ended, make a new QR and scan again.
- "Removed on your PC": this phone was revoked. It needs a new pairing and Allow on the PC, or a new link from a still-paired phone.
- "Relay busy. Try again soon": while pairing, the relay has too many connections or messages. Wait at least 10 seconds, then try again. A paired phone retries by itself after a relay busy or rate-limit error and can show "No connection" with "Can't reach the relay" while it waits.
- "No connection" with "Can't reach the relay", or "Can't reach the relay" while pairing: check your phone's internet. A paired phone retries by itself; if pairing ended, scan a new QR.
- "Pairing ended. Scan again": pair again with a fresh QR. This is also what the phone shows when the relay room is gone after the PC stayed away for 30 days; it doesn't show a separate 30-day message.
- "Open elsewhere" with "Capri Remote took over in another tab": use the other tab, or close it and reconnect here.
- "Update needed" with "Update Capri on your PC": update the Windows app, then reconnect.
- "Your PC is showing a pairing code. Close it, then try again": close the PC's pairing sheet, then use SETTINGS > Set up the home screen app again in paired Safari.
- "Pair this app" with "It pairs with a link Safari copies": your iPhone home screen app needs its own pairing. Use the home screen steps above. "No link to paste yet" means copy a pairing link in Safari first; "That isn't a pairing link" means copy the full pairing link again.

### No sound on CALL
- "Her voice is off on your PC: she answers in words": choose a voice under VOICE on your PC to hear her.
- "Your speaker is off: her words are below": turn Speaker on in CALL.
- "Sound paused" with "Your phone paused the call's sound": tap Turn it back on.
- "Microphone blocked: allow it for this site, then call again": allow the microphone for this site, then call again.
- "No sound from your mic": tap Fix, or hang up and call again. "Mic stopped" with "Your phone stopped the mic": tap Turn it back on.
- "Muted": tap Mute to unmute. "Can't hear you" with "Her ears are off on your PC": set up her ears on the PC (section 12). You don't need to turn on TALK there for a phone call.

### SCREEN isn't updating
- A screen that hasn't changed sends no new picture. When it changes, Saver sends up to two pictures a second, Balanced three and Sharp four.
- Keep the page in front with the screen view open. Switching away pauses the feed; return to it or close and reopen SCREEN.
- "Signal lost": check that Capri is open, Remote is on and your PC is awake and online, then reconnect.
- "No screen to show" or "Screen view is off on the PC": check the PC, reconnect and reopen SCREEN. Pick a connected monitor, or AUTO. "Monitor <number> is gone: showing <number>" means the picked monitor was disconnected and she's showing another.
- Try Saver quality on a slow connection.

---

## 17. Updates

### Windows
Capri checks for updates 20 seconds after she starts, then every 3 hours. When one is ready:
1. A "Capri update ready" message pops up.
2. Right-click her (or her tray icon) > Restart to update to Capri X.

To check now: Mainframe > Check for updates, or right-click her > Help > Check for updates.
- "You're on the latest version (X)."
- "Couldn't check for updates. I'll try again in 3 hours." Check your internet.

Updates are checked against their checksum and signature before they run.

### "Update through winget." (0.8.4)
A package manager installed her, so update with it: winget, Scoop, Chocolatey or pacman, whichever she names. Her own updater stays out of its way. Installing Capri-Setup.exe from the website by hand turns her own updater back on.

### "Windows couldn't verify the update signature. It won't run." or "The update checksum doesn't match. It won't run."
The update was blocked to keep you safe. Download the latest Capri-Setup.exe from the website and run it. Your settings and notes stay.

### Is my version the latest, or an old version (like 0.8.5) that won't update?
Check right-click her > Help > Check for updates. If the website Windows copy won't update, download the latest Capri-Setup.exe from the website and run it. It installs over the old one. The Microsoft Store copy updates through the Store when a new version is sent there. On a Mac or Linux tarball, quit Capri and replace the old app with the new download; see Mac and Linux below.

### "Capri updated but couldn't restart. Open her from the Start menu."
The update worked. Open Capri from the Start menu.

### "Capri is still closing. Try the update again."
Wait a few seconds, then press Restart to update again.

### Mac and Linux
On Linux from the tarball there are no automatic updates yet, but she tells you when a new version is out: "Capri X is out. Right-click me > Get Capri X." Started from Capri-linux-x64.AppImage (0.9.0 and newer), she downloads a newer release by herself when she checks for updates, and her right-click menu shows "Restart Capri to update to X" (see "The Linux AppImage updates itself" in section 21). Her Mac app updates itself too (0.9.3).
1. Right-click her > Get Capri X. Its download page opens. (The item only shows when there's a new version.)
2. Download Capri-mac-apple-silicon.zip, Capri-mac-intel.zip, Capri-linux-x64.AppImage or Capri-linux-x64.tar.gz.
3. Quit Capri and put the new one where the old one was. Her settings, notes, chat and keys stay, because they're kept outside the app.

### Where can I see what changed?
- The changelog on the website's main page
- GitHub releases: https://github.com/lachydotmcg/capri-desktop/releases
- The Discord

### What's new in 0.9.0
- Windows: Workspace (beta) opens chats with your own Claude Code from Mainframe > BRAIN > WORKSPACE (beta). Install Claude Code and sign in first. It has chat history, file attachments, approval cards and Undo last edits.
- Windows: new installs get a setup card with Skip and Skip all. Mainframe > BRAIN > OFF runs her with no AI. Mainframe > Settings > SOUNDS controls the new chimes.
- Windows: she uses less memory at startup and takes less time to draw while still. Her local brain answers faster, and model thinking and written-out tool calls stay out of her replies.
- Windows: calls keep speech heard while she thinks or talks, and her voice cuts out less.
- Mac and Linux: she says reminders and routines and reads PDF pages. The Linux AppImage downloads updates and offers Restart Capri to update.
- Capri Remote on a phone: Start free gives 15 messages a day with no key or PC. A shared daily pool can run out sooner.

---

## 18. Uninstall

### The quick way
Open Mainframe > Settings > UNINSTALL and press Uninstall Capri. Tick "Also delete everything she knows" to wipe her memories, notes, chats, keys, settings, mods, her own computer and her brain and voice downloads too. Leave it off to keep them in case you come back. Your clips in Videos\Capri Clips and your Obsidian vault always stay.
- Installed from Capri-Setup.exe: she closes and removes herself, her shortcuts and her Installed apps entry.
- A Capri.exe you ran from somewhere like Downloads: she closes and deletes that copy and its Start with Windows entry.
- Microsoft Store copy (CapriAI): it opens Settings > Apps > Installed apps. Find CapriAI, press the three dots, then Uninstall. Windows deletes what she knows with it.
- Mac and Linux: she closes, then removes her app (Capri.app, her AppImage or her unpacked Capri folder) and, if ticked, her folder. A copy installed by a package manager tells you the command instead, like sudo pacman -Rns capri-desktop.

### Windows Settings
1. Right-click her > Quit Capri.
2. Settings > Apps > Installed apps > Capri > Uninstall. (Windows 10: Settings > Apps > Apps & features.) The Store copy is listed as CapriAI.
3. In "Remove Capri", tick "Also delete everything she knows" if you want her data gone too, then press Remove Capri.

Without the tick it removes the app, her brain download, the shortcuts and the Installed apps entry, and keeps your settings, notes, personality, chat and error log in %LOCALAPPDATA%\Capri, in case you come back.

Errors:
- "Quit Capri from her tray menu before removing her."
- "The uninstaller is still open. Close it and try removing Capri again."
- "A few of her files were still in use": restart your PC, then delete the folder it names.

### Remove everything by hand
1. Uninstall as above.
2. Delete the folders %LOCALAPPDATA%\Capri and %LOCALAPPDATA%\Capri Room.
3. If you used voice chat: in ElevenLabs, delete the agent called "Capri".
4. If you want: delete the keys you made for Capri on ElevenLabs and NVIDIA (or OpenAI, Claude, DeepSeek).

### Mac
Quit Capri, then move Capri from Applications to the Bin (Trash). Her settings are in ~/Library/Application Support/Capri.

### Linux
Quit Capri, then delete the Capri folder you unpacked. Her settings are in ~/.config/Capri.

---

## 19. Privacy

### What stays on my PC
- Her built-in brain and Ollama run on your PC. With Capri Remote, messages travel encrypted between your phone and PC.
- Her free voice, and her own ears in free voice chat (English and 24 other European languages).
- Her notes (me.md), chat history and what she saw on your screen lately (chat.json, kept a week), settings and error log.
- Her transcripts (transcripts folder, one file per day) and memories.md. They're never uploaded.
- Your PC's keys. On Windows they're locked to your Windows account. On Mac and Linux the ElevenLabs key is a file only your user can read. Phone-only chat keeps its key in that phone's browser (see "Capri Remote").
- Dancing: she listens to what your PC is playing to find the beat, in memory only. Nothing is recorded or sent.
- Listen for Capri (Windows, off by default): it listens for her name on your PC. Nothing is recorded or sent until it hears it, and then only that line, or the one after just her name, goes to her brain. Windows shows its mic icon while it's on.
- Capri has no ads and no analytics.

- LM Studio, Jan, KoboldCpp and llama.cpp connections use a local server on this PC.
- Game clips are saved to Videos\Capri Clips. Capri doesn't upload them.
- Reminders, routines, check-in lines and game notes are local files.
- When you ask her to listen, captured PC audio stays in memory for local transcription and is released afterwards. The words can then go to your chosen brain for an answer or translation.

### What goes to the services you pick
- A brain key (NVIDIA, Gemini, OpenRouter, OpenAI, Claude, DeepSeek): your messages, her personality, her notes, memories.md, recent chat and what she saw on your screen lately go to that company. With Watch my screen on, or when you say "check my screen", so does the screenshot. With Remember our chats on, folding sends that company the newest transcript lines too, voice chat lines included, and the few older lines her search finds for a message go with that message. During a job, when her brain checks what's open, the titles of your open windows (trimmed) and which apps are running go to it too. Nothing about your windows is sent before her brain asks.
- ElevenLabs: the text she says out loud. In ElevenLabs voice chat: your voice, your words, her personality, her notes, memories.md and what she saw lately.
- Free voice chat in a language other than English uses Windows speech, which goes through Microsoft.

- With a cloud brain, file contents you ask about and pictures it reads go to that service. The original file isn't changed.
- Screen watches and game comments can send screenshots to your brain service while active. Game notes can be included when she plays, and game moves can be sent when she writes notes afterwards.
- Fast hands and its advisor use your Claude key. Asking the advisor sends it the game job so far.

### The help chat on the website
- What you type goes to Cloudflare's AI so she can write an answer. Capri's site doesn't save your questions.
- You can drop or paste a screenshot. Cloudflare's AI reads it to answer, and it isn't saved. Crop out keys, emails and names first.
- It's capped at 40 questions and 10 pictures a day per person. To count that, the site keeps a scrambled code for your internet address until the next day.

### Other things she connects to
- GitHub: update checks and downloads.
- Hugging Face: her built-in brain download.
- DuckDuckGo and YouTube: finding songs you ask her to play.
- Your browser: when she opens Google, YouTube and other sites for you.

### Where are my files?
- Windows: %LOCALAPPDATA%\Capri (settings.json, me.md, memories.md, chat.json, errors.txt, and the transcripts and brain folders)
- Mac: ~/Library/Application Support/Capri
- Linux: ~/.config/Capri

On Windows, %LOCALAPPDATA%\Capri also contains reminders.json, routines.json and check-ins.md. Her per-game notes are in its games folder. Saved videos are separate, in Videos\Capri Clips, and stay there when you turn clipping off.

---

## 20. Copy error details and getting help

### Copy error details
1. Right-click her > Help > Copy error details.
2. She says "Copied my error log. Paste it in the Discord so they can fix me."
3. Paste it (Ctrl + V) in the Discord.

It copies your Capri version, which brain and voice you use, and the last 25 lines of her error log. It's made to leave out your keys. It can include a few words from a voice chat that went wrong, so read it before you post it.

On Mac, her error log is errors.txt in ~/Library/Application Support/Capri. On Linux, it's errors.txt in ~/.config/Capri.

### Where do I report a bug or get help?
- Mainframe > Help, or right-click her > Help > Help page: opens this Help page.
- Capri in the bottom-right corner of the website: click her and ask, or drop a screenshot. She answers from this help.
- The setup guide: https://capriai.app/setup/
- Discord: https://discord.gg/capridesktop (or right-click her > Help > Join the Discord)
- GitHub: https://github.com/lachydotmcg/capri-desktop

### What to send when you ask
- What's wrong, in one line
- Windows, Mac or Linux version, and your Capri version (top of the Mainframe)
- The exact message, word for word, or a screenshot with keys covered
- What still works: typing to her, hearing her, her hearing you, screen reading, jobs
- What you tried, and what happened after each try
- Copy error details (right-click her > Help > Copy error details)

## 21. Mac and Linux preview: what works

### Mainframe and Mods on Mac and Linux (0.8.3)
The Mac and Linux preview now has the Mainframe, laid out with BRAIN, VOICE and CAPRI like Windows. Simple Settings and Advanced Settings are included. You can use any OpenAI-compatible provider with a key.

Mods opens the Mods window and directory. Settings mods, colour sets, stacking skins and code mods work here too. A code mod that uses a Windows-only part is refused with a message naming it.

Code/Husk Mode works here too: Mainframe > Settings > Advanced Settings > BRAIN > Code/Husk Mode. Her hooks run the Capri app from where it is, so keep it in the same place after you set it up: Applications on Mac, or the folder you unpacked on Linux. If you move it, set Code/Husk Mode to Off and back on.

### Capri Remote on Mac and Linux (0.9.1)
Chat with her from your phone's browser at https://capriai.app/remote.

1. Open Mainframe > CAPRI > Remote.
2. Turn Remote on.
3. Press Pair a phone and scan the QR code with your phone's camera.
4. Check the code on the phone matches the one under ALLOW THIS PHONE?, then press Allow. If they don't match, press Deny.

- It does chat, pictures and jobs for now. Calling her and watching your PC's screen from your phone are Windows only.
- From a phone she does what a typed line can, like opening apps and websites or playing music. Mouse and keyboard jobs and terminal commands only start at the computer: ask for one from the phone and she says "That one only works at the PC for now."
- With a Security toggle off she asks on the phone first, and does it when you answer yes there.
- PHONES lists your paired phones. Revoke removes one and Remove all phones removes every one; each turns into Sure? and needs a second press.
- Off by default. She keeps your Remote on or off setting and your paired phones after a restart.

### Works
- Sitting on windows (X11 and Mac) or the bottom of the screen (Wayland)
- Chatting by typing: hover her and press the pencil, or right-click her > Talk to her
- Her brain through Ollama, or through a free NVIDIA key (or an OpenAI, Claude or DeepSeek key) with no Ollama needed
- Her ElevenLabs voice for spoken replies, or a voice server on your own computer (0.7.8 and newer): right-click her > Settings > Voice > Provider picks ElevenLabs, a local server or Off
- Any local model (0.7.8 and newer): right-click her > Brain > Download a model (Ollama or Hugging Face)... takes an Ollama name or a Hugging Face GGUF link, and Use my own server (OpenAI API)... uses LM Studio, llama-server or another server like them. Use my own provider with a key (OpenAI API)... points her at any OpenAI-compatible provider elsewhere; its key stays in a file only your account can read
- Mouse and keyboard jobs on Linux (0.7.8 and newer): right-click her > Settings > Security > Set up mouse and keyboard... copies the one command they need. Run it in a terminal. Grab the mouse to stop her
- Hyprland (0.7.8 and newer): she sits on windows and finds your mouse there, like on X11
- Remember and forget, nickname, language
- Wander, dance to music, petting, sizes
- Check in on me: every 8 to 20 minutes while you're at the computer she glitches in at the top of the screen to say hi, even when hidden, then hides again if she was. With Wander on Stay put, or on a Sit here spot, she says hi and asks for attention from where she is instead (from 0.7.6). Right-click her > Settings > Check in on me turns it off, and Pop-ins sets Rarely (20 to 40 minutes) or Often (3 to 8). She skips it while you're away from the computer: Mac always knows, Linux knows through GNOME or, on other X11 desktops, xprintidle. If nobody's clicked, petted or talked to her for about 2 hours while you're at the computer, she comes over near your mouse and asks for some attention (on Wayland she asks from where she sits); notice her and she's pleased, ignore her for 20 seconds and she sulks and waits twice as long, up to 8 hours. With it on she also cheers when Cyberpunk 2077 starts or a 2077 or Edgerunners song plays (Spotify or Music on Mac; any player or browser tab on Linux), at most once every two hours for each, and when the CPU sits near 100% for about a minute she jokes that she might go cyberpsycho (at most every half hour, never over a full-screen window).
- Opening apps, Steam games (from Steam's own library, Flatpak and Snap Steam too) and websites, playing songs on Spotify, skipping tracks, what's playing, volume up and down, an exact volume ("volume 40") and mute. On Linux that's pactl, or amixer without it.
- Closing, minimizing and switching to apps ("close Discord"). Mac asks once to let Capri control System Events; press OK. Linux needs wmctrl (and xdotool to minimize), and on Wayland she only sees apps running through XWayland, like Discord and Spotify.
- Shut down, restart, sleep, lock and sign out ("lock my PC", "shut down my PC in 10 minutes"; say cancel to stop a wait)
- "Take a screenshot" (screencapture on Mac; flameshot, spectacle, gnome-screenshot or your desktop's own screenshot window on Linux), "open task manager" (Activity Monitor, or your system monitor) and, on Linux, "show desktop". Shortcuts that press keys work on a Mac too, like Discord mute, screenshots, the emoji picker, Narrator and the zoom shortcut; on Linux they're screenshots, show desktop on X11 and Task Manager, plus Discord mute in a Hyprland session. Game Bar is Windows-only.
- "Playing Capri" on your Discord profile, with Show on Discord in Settings
- Start at login: right-click her > Settings > Start at login. It's off until you tick it. On Mac it adds a login item that opens Capri wherever you keep her, even after you move her (macOS says Capri added a background item; manage it in System Settings > General > Login Items). On Linux it adds ~/.config/autostart/capri.desktop, which starts the copy you ticked it in; if you move Capri, open the new copy once.
- Right-click her > Help > Copy error details, with your system, desktop and her brain at the top
- "Check my screen": she looks when you ask (see "Check my screen on Mac and Linux" below)
- Watch my screen: right-click her > Settings > Watch my screen. She glances now and then and comments when something's worth a line, like on Windows. Glance every sets how often (10 s to 10 min, default 2 min), and Keep her caught up keeps the glances she stays quiet about. Mac asks once for Screen Recording; until you allow it and open her again, she says so once instead of watching your wallpaper. Linux only watches with tools that don't flash: grim, Spectacle on KDE, ImageMagick's import, scrot or maim. GNOME on Wayland flashes every screenshot, so there she says so and only looks when you ask.
- Sleep: standing, she falls asleep after 2 minutes without the mouse or keyboard, and wakes when you're back. Right-click her > Move > Fall asleep after sets the time, or Never. She needs to know how long you've been away: Mac always does, Linux through GNOME or, on other X11 desktops, xprintidle.
- Sleep on demand (0.7.6 and newer): right-click her > Go to sleep, or tell her "go to sleep" or "take a nap". She sleeps until you click her, talk to her or say "wake up", whatever the mouse and keyboard do.
- Her own moves (0.7.6 and newer): "capri, teleport here", "go to my other monitor", "sit down", "stand up", "hang here", "let go", "hide" and "show yourself", and her animations by name ("dance", "stop dancing", "do your glitch", "smile", "blink", "play your idle animation"), even before she has a brain. Screens count from the left. Moving the Mainframe works on Mac and Linux too. Riding your cursor works on a Mac and on X11 or XWayland desktops; on native Wayland she can't let clicks through her window, so she says so.
- Getting to know you (0.7.6 and newer): on a new install, once she's said hello, she asks what to call you, your pronouns and what you're into in her typing box and writes the answers to me.md, like on Windows. Right-click her > Settings > Get to know me asks again.
- Security (0.7.6 and newer): right-click her > Settings > Security picks Lockdown, Guarded, Trusted (the default) or Blackwall, and ticks the toggles Mac and Linux have: Open apps, games and sites; Music, media and volume; Shortcuts; Close and switch apps and tabs; Shut down, restart, sleep, lock and sign out; Use your mouse and keyboard for jobs once her hands are ready; Keep personal details out of her memories; Use tools your mods added; and Run terminal commands. With one off she asks first ("Open Spotify? Say yes and I will.") and does it when you say yes, like on Windows. Untick or tick one and it says Custom.
- Remember our chats: a daily transcript and memories.md, like on Windows (right-click her > Settings). She digs through them on her own here too.

### Not yet
- Code mods that use Windows-only parts, like drawing on her, an options page, screenshots or global hotkeys. Other code mods, settings mods, colour sets and skins work in the Mods window.
- Call mode is Windows only. TALK works on Mac and Linux, and Hey Capri works on Apple Silicon Macs and Linux once her local ears are set up.
- Her built-in brain downloads on Apple Silicon and Intel Macs and on Linux x64 and arm64; on other computers use Ollama or an API key.
- No system-wide keyboard shortcuts. The Mainframe and the Mods window work from the keyboard (0.9.1): see KEYS under Settings.
- No automatic updates on Linux from the tarball. She says when a new version is out, and right-click her > Get Capri X opens its download page. Started from the Linux AppImage she updates herself (0.9.0), and her Mac app updates itself too (0.9.3).

### TALK on Linux
Follow the [Linux TALK setup](https://github.com/lachydotmcg/capri-desktop#linux-talk-setup) to install `parec`, extract sherpa-onnx into her ears folder (or put `sherpa-onnx-offline` on PATH) and add her English Parakeet pack, or her European pack when her language is one of its 24 other languages. Pick your default mic in your sound settings. Hover over her, click TALK, say one line in her language and pause. Click TALK again to cancel. She transcribes the audio on your PC and uses the same brain and reply voice as TYPE.

### Hey Capri on Mac (0.9.4)
On Apple Silicon Macs, Mainframe > Settings > VOICE > Listen for Hey Capri works like on Linux once her local ears are set up (see [Listen for Capri on Mac](https://github.com/lachydotmcg/capri-desktop/blob/main/docs/NAME_LISTENING.md#mac)). Pick your mic in System Settings > Sound > Input first. Turning it on names that mic and you type YES to use it. If you change your default mic later, she stops listening until you turn it on again. Her ears run on your Mac with no internet, and she pauses them while she talks. Intel Macs don't have it yet. Thanks to Yoplaxs for bringing it to Mac.

### Right-click menu
- Talk to her
- Sit here: she sits right where she is. While she sits like that it says Stand up. Holding Shift as you drop her does Sit here too, like on Windows.
- Hang here: she hangs on right where she is. While she hangs it says Let go.
- Go to sleep: she sleeps until you click her, talk to her or say "wake up". While she sleeps it says Wake up.
- Move: Stay put, Wander: Rarely, Wander: Sometimes, Wander: Often, Wander: Restless, Dance to music, Dance (on until you untick it or say "stop dancing"), Go to the next screen (only with more than one screen), Fall asleep after (Never, 1 min, 2 min, 5 min, 10 min, 30 min), Glitch in at startup
- Size: Tiny, Small, Medium, Large, Huge, Giant
- Brain: your Ollama models. With Ollama open but no models yet: "Download gemma4:e4b, her brain (a few GB)". With Ollama closed or not installed: "Ollama isn't running. Install it from ollama.com and open it." Below them: Get a free NVIDIA key, and Use an API key... On a key it shows "NVIDIA key ending XXXX" (or ChatGPT, Claude, DeepSeek), that key's models to pick from, Stay on my model (NVIDIA keys only), and Forget the key and use Ollama.
- Settings: What should she call you?, Get to know me, I speak, She answers in, Reply length, Chat memory, Bubble (Quick, Normal, Long), Sounds (Off, Quiet, Normal, Loud, Typing sound), Voice, Volume (10% to 100%, 125%, 150%), Voice style (Pitch, Speed, Robot, Glitch, Layers, Layer 1 pitch, Layer 1 delay, Layer 2 pitch, Layer 2 delay), Check in on me, Pop-ins (Rarely, Sometimes, Often), Always on top, Watch my screen, Glance every (10 s to 10 min), Keep her caught up, Start at login, Show on Discord, Security (Lockdown, Guarded, Trusted, Blackwall, Custom, then the toggles), Open her notes (me.md), Remember our chats, Open her memories (memories.md)
- Help: Help page, Copy error details
- Join the Discord
- Get Capri X, only when a new version is out
- Quit Capri

Tray or menu bar icon: Open Mainframe, File editor, Hide Capri / Show Capri, Size, Move, Help, Check for updates, Quit Capri.

### Her voice on Mac and Linux
1. Right-click her > Settings > Voice > Add ElevenLabs key...
2. Paste your key and press Enter. It stays on this computer.
3. She says "Key saved. I'll talk as X. Change it under Settings > Voice."
4. Pick another voice from the same menu. Use ElevenLabs in that menu turns her voice on or off. (Mac and Linux have no free voice built in, but a voice server on your computer works: see Local voice below.)
5. Settings > Volume sets how loud she talks, from 10% to 150%, like Windows' Volume. Sounds is her sound effects.
6. Settings > Voice style changes her pitch, speed, robot and glitch, like Windows' sliders (see "Pitch, speed, robot and glitch"), and Layers turns on her voice layers, with each layer's pitch and delay under it (see "Voice layers").

- "Key saved, but your ElevenLabs account has no voices yet. Add one at elevenlabs.io." Make a voice first (section 11).
- "ElevenLabs rejected the key. Settings > Voice > New key."
- Remove key ending XXXX removes it.

### Local voice on Mac and Linux (0.7.8 and newer)
1. Start a text to speech server that takes OpenAI's speech requests, such as Kokoro-FastAPI, openedai-speech or LocalAI.
2. Right-click her > Settings > Voice > Provider > pick the local server.
3. The same menu sets its Server, Model, Voice and format, WAV or PCM. With no address set she tries Kokoro-FastAPI's usual http://localhost:8880/v1.

It needs no key and no internet. If she says the server sent words instead of sound, or a format she can't read, set the format to WAV or PCM and check the voice name.

### System voice on Mac and Linux
This is the voice your computer already has, for when you have no key and no voice server. It runs on your computer with no key, no download and no internet.
1. Mainframe > VOICE > SYSTEM VOICE ("Built in · no key"; on Linux it sits after RETAINED LOCAL, on a Mac after OFF), or right-click her > Settings > Voice > Provider > System voice. The note under the rows says "This computer's own voice", or "Install espeak-ng · text only" on Linux when the package is missing, or "Needs macOS's say · text only" on a Mac without `say`. Press OFF then SYSTEM VOICE to mute and resume her, and CLOUD VOICE to move her to a cloud voice.
2. On a Mac she uses the built-in `say`. On Linux she needs the `espeak-ng` package, which you install yourself with your package manager; until it's there the menu says "System voice (needs the espeak-ng package)" and Speak replies stays off.
3. She speaks her reply language when your computer has a voice for it, and otherwise its default voice. It sounds like a computer voice, not like her usual one.

She only uses it when you pick it. If another voice fails, she types; she never switches to it by herself. If it fails she says why in plain words, like "The system voice took over 30 s to answer." or "Her system voice needs the espeak-ng package. Install it with your package manager, then pick System voice again." The Mac path has only been checked in code so far, not on a real Mac.

### Check my screen on Mac and Linux (0.7.6 and newer)
0.7.4 and older can't see the screen on Mac and Linux. Update to 0.7.6. Ask "check my screen", "what's on my screen?" or "can you see this?". She takes a screenshot and her brain looks at it.
- Her brain has to see pictures: a free NVIDIA key (nvidia/nemotron-3.5-super-vl-120b-a12b), a Claude or OpenAI key, an Ollama model that can see pictures, or deepseek-flash.
- Mac: the first time, macOS asks to let Capri record the screen. If she only describes your wallpaper, allow Capri under System Settings > Privacy & Security > Screen Recording, then reopen her. After an update macOS can show Capri as allowed while that only fits the old version. Remove Capri from the list with the minus button, or run tccutil reset ScreenCapture io.github.lachydotmcg.capri in Terminal, then open her and allow her again. From 0.7.9 she clears it herself once per version.
- Linux: she uses your desktop's screenshot tool: spectacle (KDE), gnome-screenshot (GNOME), grim (Sway, Hyprland and other wlroots desktops), or ImageMagick, scrot or maim on X11. If none is installed she says so; install one and ask again. GNOME on Wayland may refuse apps' screenshots.

### A free NVIDIA key on Mac and Linux (0.7.6 and newer)
No Ollama needed, and nothing to download. 0.7.4 and older only think with Ollama on Mac and Linux; update to 0.7.6 for an API key.
1. Right-click her > Brain > Get a free NVIDIA key. NVIDIA's key page opens.
2. Make a key there (see "The free NVIDIA key" above) and copy it.
3. Right-click her > Brain > Use an API key..., paste the key in her box and press Enter. It stays on this computer. (Her box closes if you click away, so copy the key first.)
4. She says "Key saved. I'm thinking with X now. Change it under Brain in my right-click menu." Pick another model under Brain; Nemotron Super and Nemotron's reasoning model are marked recommended at the top. Forget the key and use Ollama goes back to Ollama.

If an NVIDIA model gets stuck, she switches to another one and answers. She goes back to your pick the next time she starts. To keep her on your model, tick Brain > Stay on my model; she then says what went wrong instead.

An OpenAI, Claude or DeepSeek key works the same way: right-click her > Brain > Use an API key...
- "That doesn't look like an NVIDIA, OpenAI, Claude or DeepSeek key. NVIDIA's start with nvapi-." You pasted something else.
- "Couldn't reach NVIDIA. Check your internet, then paste the key again." (or another company)
- "That key can't use any chat models."

### Music on Mac
The first time she controls Spotify or Music, macOS asks "Capri wants to control Spotify". Press OK.

### Music on Linux
She controls music players that support MPRIS, like Spotify, Rhythmbox or Elisa. Browser tabs don't count.

### "My brain's offline. Install Ollama from ollama.com and open it, then right-click me > Brain > Download gemma4:e4b."
Install Ollama and open it, then right-click her > Brain > Download gemma4:e4b. Older versions said to run ollama pull gemma4:e4b in a terminal, which still works; then pick the model in right-click her > Brain.

### A button or menu from this help is missing on my Mac or Linux
The preview doesn't have everything Windows has yet (see "Not yet" above). The Mainframe and Mods are included in 0.8.3. If those are missing, check your version and update. Linux TALK needs [offline ears setup](https://github.com/lachydotmcg/capri-desktop#linux-talk-setup). TALK works on Mac and Linux, call mode is Windows only, and Hey Capri works on Apple Silicon Macs and Linux once her local ears are set up.

### Where's the Mainframe on Mac or Linux?
The Mainframe is included in the 0.8.3 preview, with BRAIN, VOICE and CAPRI, plus Simple Settings and Advanced Settings. Update if you're on an older preview.

From 0.9.0 on a Mac and Linux:
- She says your reminders and routines.
- She reads PDF pages: PDFKit on a Mac, pdftotext on Linux. If pdftotext is missing she says which package to install (poppler-utils, or poppler on Arch).
- On a Mac she sits on a window you name, and focus goes back to your app when her mini player closes.
- On Linux she moves on niri, and stays put when the desktop answers late or a few pixels off.
- Mainframe > Settings > HABITS > Music app: Spotify, YouTube, Deezer, YouTube Music, or Apple Music on a Mac.

### The Linux AppImage updates itself (0.9.0)
Started from Capri-linux-x64.AppImage, she downloads a newer release by herself when she checks for updates (after she starts, every 6 hours, or when you pick Check for updates). She takes only a finished release and checks its size and SHA-256 against the release's SHA256SUMS.txt. Her right-click menu then shows "Restart Capri to update to X". Picking it, or asking her clearly to update, copies the new AppImage next to yours, then she closes, swaps the two and starts the new one. If the new one closes within 4 seconds, the old one is put back and she says so once.
- If the AppImage sits in a folder she can't write to (like /opt), the menu shows "Get Capri X" and opens the release page instead. A full disk is said in its own words.
- What happened is written to updates/update.log in her data folder (~/.config/Capri/updates/update.log).
- A tarball, a package or a source build doesn't replace itself: those get the release page as before.
- Patch by Kelv.

### Hyprland (0.9.0)
On Hyprland, Mainframe has a Close button and no Minimize button (nothing there brings a minimized window back), and Super+C closes Mainframe while it's focused. Capri keeps running. Patch by Kelv.

### Omarchy integration (Linux)
On Linux, Mainframe > Settings > HABITS > Omarchy integration lets an Omarchy shell plugin talk to Capri through a small bridge on this PC. It's off until you turn it on. Turning it on or off starts or stops the bridge right away, with no restart, and it stays the way you left it. Starting Capri with --companion-bridge still runs the bridge for that session without changing your saved choice; the switch shows On while it runs. If the bridge can't start, the switch stays Off and she tells you.

---

## 22. Older versions (0.6.2 and before)
Check your version at the top of the Mainframe. If you're on 0.6.2:
- There are no FREE VOICE and ELEVENLABS rows and no free voice. A "Speak replies" box turns ElevenLabs on or off.
- There's no Settings button or Settings page. No language, nickname, notes, volume, wander level, sleep time or custom model settings.
- No Help button, and no Setup guide button (it's "Get a key").
- Size is four buttons in the Mainframe: Small, Medium, Large, Huge. The right-click Size menu has no Giant.
- No Dance to music, no petting, no startup greeting.
- For jobs she moves your real mouse instead of her own pointer.
- She keeps only a little recent chat. Her notes (me.md) don't exist yet.
- The talk and mute keys are fixed at Ctrl + Alt + V and Ctrl + Alt + N.
- "Can't open your speakers." doesn't say why. See the speaker fixes in troubleshooting.
- "Out of ElevenLabs credits. Untick Speak replies to type."
- Voice chat is English only, and needs an ElevenLabs key.
- If her replies fill with <unused49>, use the free NVIDIA key.
- "Play something" often plays Blinding Lights. That was a bug.
- Mac and Linux 0.6.2 have no voice. Their right-click menu is Talk to her, Sit here, Size, Join the Discord and Quit Capri.

The 0.6.9 test builds had a "Use ElevenLabs" box where 0.7.0 has the FREE VOICE and ELEVENLABS rows.

Updating to the latest version gets you everything in this guide.

## 23. Troubleshooting

### Where to start
"Capri isn't working" can be very different problems. First work out what still works:
- Typing to her and getting a reply (her brain)
- Hearing her talk (her voice)
- Her hearing you in voice chat (your mic)
- "Check my screen" (screen reading)
- Jobs like "open Spotify" (doing things)
Then check the exact message, your Capri version (top of the Mainframe), and the exact BRAIN line, like "Built-in · Gemma 4 E4B" or "Ollama · gemma4:e4b". Try one fix at a time and check if it helped.

### Install and antivirus
If antivirus, Defender, SmartScreen or VirusTotal flags or blocks Capri, first distinguish an unrecognized-app or unknown-publisher warning from a malware detection. If unclear, ask for the exact message. A GitHub release or matching checksum does not establish a false alarm.

- "Windows protected your PC" with only an unrecognized-app or unknown-publisher warning: verify https://github.com/lachydotmcg/capri-desktop/releases/latest and its SHA256SUMS.txt before deciding whether to run it.
- "Item Not Found", or the installer vanished: check browser downloads and antivirus history for the exact reason. Leave quarantined files alone and report their detection.
- Antivirus says Trojan, Wacatac, Zusy, Gen:Suspicious or MachineLearning/Anomalous, or VirusTotal reports malware: do not run, restore or allow the file. Keep protection on and request human review of the exact detection, even for a download from capriai.app or GitHub.
- Opera "Insufficient permissions": use Chrome or Edge, or download from GitHub releases.
- Phone says "dangerous download": download Capri-Setup.exe on your Windows PC. To use her from a phone, see "Capri Remote".
- "Quit Capri from her tray menu, then install again.": quit Capri first.
- Windows 7, 8 or 32-bit Windows: not supported. Capri needs Windows 10 or 11, 64-bit.
- Capri vanished after installing, or the shortcut does not work: check antivirus history. If it quarantined Capri.exe, leave it quarantined and report the exact detection before reinstalling or restoring it.
- An "authorization" or permission error while installing: Capri doesn't need admin rights. Run Capri-Setup.exe from your Downloads folder and check your antivirus didn't block it. Still failing? Post a screenshot of the exact message in the Discord.
- The installer "disappeared": work out which happened. The browser download failed, the file vanished after it downloaded, the installer opened and closed, or Capri opened and closed. They have different fixes. One "permissions" problem was really Opera's download failing while Bitdefender quarantined the browser's cache.
- For a real antivirus detection, note the antivirus, the exact detection name, the file's path and where you downloaded it, and post them in the Discord. Don't turn your antivirus off.
- "Installing the local speech model" is taking a while: it's about 316 MB. Wait, or press Skip and get it later with Get free voice under VOICE.
- "Couldn't install the local speech model": Capri is still installed. Press Finish, then pick FREE VOICE in the Mainframe and press Get free voice.

### "Capri started fresh": my settings were reset
If she closes twice in a row while she's starting (a crash, but also Task Manager, an antivirus closing her, a stuck shutdown or the power going off in her first 15 seconds), the next start resets her settings and her tray icon says "Capri started fresh". From 0.7.6 she keeps your keys: brain and voice keys with the model, voice and server each one is for, and her own keys to talk, mute, type, hide and go quiet. Everything else starts like a new install, and the old settings are in settings.crashed.json in %LOCALAPPDATA%\Capri. One start that didn't finish only goes in errors.txt. Before 0.7.6 one was enough to reset everything, keys too. If it keeps happening, right-click her > Help > Copy error details and post it in the Discord.

If her settings file itself can't be read, like a damaged settings.json, she starts with fresh settings and her tray says "Capri's settings were reset": "Her settings couldn't be read, so they were reset. Add your keys again in the Mainframe. The old file is kept as settings.unreadable.json in %LocalAppData%\Capri." Add your keys again, and send Copy error details in the Discord if it happens again.

### Mac and Linux
- Mac says "damaged" or "can't be opened": drag Capri to Applications, run xattr -dr com.apple.quarantine /Applications/Capri.app in Terminal, open again.
- Mac won't run it at all on macOS 12, 13 or 14: Capri needs macOS 15 or newer.
- "Where's the Mainframe?": Mac and Linux have the Mainframe in 0.8.3. Update if you're on an older preview.
- An error inside the Ollama app itself (for example one that mentions ChatGPT): that comes from Ollama, not Capri. Capri only needs Ollama running with a model pulled. Check the model answers in Ollama first.
- Linux says her brain is offline or disconnected: installing Ollama isn't enough, the model has to be downloaded too. Right-click her > Brain > Download gemma4:e4b (or run ollama pull gemma4:e4b), check it answers in Ollama itself (ollama run gemma4:e4b), then right-click her > Brain and pick it.
- Linux blank replies while Ollama itself answers: that's a separate problem we haven't solved yet. Try another model in right-click her > Brain, update Ollama, and tell us in the Discord with your distro and Ollama version.
- Wayland: she can only sit on the bottom of the screen, except on Hyprland. That's a Wayland limit.

### Brain
- "My brain's offline.": Mainframe > Set up her brain, or Change > NVIDIA -> Get key.
- Built-in and Ollama are different brains. "Built-in · Gemma 4 E4B" is her built-in brain, "Ollama · gemma4:e4b" is Ollama. Check the BRAIN line before trying Ollama fixes.
- Ollama is installed but she says her brain is offline: the model needs downloading too. Run ollama pull gemma4:e4b, check it answers in Ollama, then press Refresh under BRAIN.
- "Brain not downloaded. Press Set up her brain.": press Set up her brain.
- Download keeps failing ("The download of <name> keeps stopping."): check your internet and press Try again. It picks up where it stopped. Or use the free NVIDIA key.
- "The download of <name> came out the wrong size." or "The download of <name> didn't match its checksum.": press Try again.
- "Brain crashed loading. Close games, press Refresh." or "Brain loaded too slowly. Close games, press Refresh.": close games and heavy apps, press Refresh. Or use the free NVIDIA key.
- Replies are very slow, "Still thinking. My brain runs on your PC, so this is slow.", or "Took too long to think": games share your PC's power. Close one, or open Change > NVIDIA under BRAIN for a free key.
- "Waiting for NVIDIA. You can pick another model.": try again or pick another model in the Model menu. Free keys can be rate limited and slow. Most NVIDIA models can't see your screen.
- "NVIDIA didn't answer in time.": try again or pick another model.
- She changed NVIDIA models by herself: the model she was using didn't answer, so she used another one for that reply. Your pick stays.
- "NVIDIA rejected the key for my brain. Open Change her brain and press Forget, then paste it again." (or OpenRouter, Anthropic or DeepSeek; the BRAIN note says "Key rejected. Press Forget, then paste it again."): her brain's key is wrong or was deleted. Copy it again from that company's site. Her voice keys (Fish Audio, ElevenLabs) are separate and name themselves in their own errors, so a new voice key won't fix this one.
- "That isn't a Gemini, OpenRouter, NVIDIA, OpenAI, Claude, DeepSeek, xAI or OpenCode Go key.": you pasted something else, or only part of the key. NVIDIA keys start with nvapi-. The BRAIN note says "Not a key she knows. Copy the whole key again and paste it."
- "No credits on this key. Add credits on the service's site, or open Change -> NVIDIA for a free key.": OpenAI, Claude and DeepSeek need paid credits, and OpenCode Go needs a Go subscription. Add credits or subscribe, or open Change -> NVIDIA for a free key.
- "This key isn't on an OpenCode Go plan. Subscribe at opencode.ai/console/go, or pick another brain key.": the OpenCode key works, but its workspace has no Go subscription. Subscribe on the Go page, or paste another provider's key under BRAIN. The BRAIN note says "No OpenCode Go plan. Subscribe at opencode.ai/console/go."
- "A 64-character sk- key isn't guessed. For OpenCode Go, use Provider with https://opencode.ai/inference/go.": Capri only guesses newer oc_sk_ Go keys. For an older sk- key, open BRAIN > Change > + Custom provider, put https://opencode.ai/inference/go in Address and the key in Key, then press Save & use. Another provider's 64-character sk- key also uses + Custom provider with its own address. The BRAIN note says "Older Go key: use Provider, opencode.ai/inference/go."
- "OpenCode Go didn't accept this conversation's session. Try again or choose another brain key.": Go rejected this session. Everyday Capri chat has not been verified with Go.
- "No credits on your OpenAI key. ChatGPT Plus doesn't include API use, so add a payment method and credits under Billing at platform.openai.com, or open Change -> NVIDIA for a free key.": OpenAI bills its API apart from ChatGPT, so a Plus subscription doesn't pay for her brain. Add a payment method and buy credits under Billing at platform.openai.com, or open Change -> NVIDIA for a free key. The BRAIN note says "No API credits. Add them in Billing at platform.openai.com."
- "My requests are too big for your OpenAI key's per-minute limit on <model>, so waiting won't help.": each request carries her tools, and a key with no payment method or credits is on OpenAI's free tier, where one request can be bigger than a model's whole per-minute limit. Pick a smaller model, or add a payment method and credits under Billing at platform.openai.com, which moves the key up a tier. ChatGPT Plus doesn't include API use. The Limits page at platform.openai.com shows the key's tier. The BRAIN note says "Too big for the key's per-minute limit. Try a smaller model."
- "Your OpenAI key hit its daily limit on <model>.": the key's tier allows only so many requests a day on that model, and Watch my screen uses some too. It resets within a day, or add a payment method and credits under Billing at platform.openai.com to raise it. The BRAIN note says "OpenAI's daily limit is used. Try later or add credits."
- "Your OpenAI key hit a monthly spend or usage limit. Raise it under Limits at platform.openai.com, or wait for it to reset next month.": a spend limit set on the OpenAI organization, project or key, or the monthly usage limit OpenAI gives the key's tier, was reached. Raise it under Limits at platform.openai.com, or wait for next month.
- "That model isn't on your key. Pick another one.": pick another model in the Model menu.
- "That key can't use any chat models.": make a new key, or use a different company.
- "Too many requests. Wait a minute, then try again.": wait a minute.
- "Too big for this key's per-minute limit. Wait a minute, or use a bigger plan or another provider.": a free key, like Groq's, only takes so many words a minute, and her ask needed more than was left. Wait a minute, or use a paid plan or another provider. The BRAIN note says "Too big for this key's per-minute limit. Wait a minute."
- "Too many requests. Wait a minute, or set Watch my screen to glance less often." (Watch my screen on): wait, or set Glance every under Watch my screen to longer.
- "Your Gemini key has used up today's requests. They reset tomorrow, or add another key under Mainframe > BRAIN.": Gemini's daily limit is used up. Wait until tomorrow, paste another Gemini key, or open Change -> NVIDIA for a free key.
- "The service failed on its end. Pick another model or retry.": the brain's service had a problem. Pick another model, or try again in a minute.
- "Can't reach NVIDIA. Check your internet, then try me again." (or another company): check your internet.
- "My brain sent gibberish." or replies full of <unused49>: she moves her brain to your processor (CPU) by herself and asks again. If it keeps happening, use the free NVIDIA key. To let the built-in brain try your graphics card again later, delete the file cpu-only.txt in %LOCALAPPDATA%\Capri\brain\engine-b11669.
- "My brain sent an empty reply." or "That model ran out of room before answering": try again, or pick another model.
- "[SIGNAL CORRUPTED] ...": a one-off hiccup. Try again, or ask something else.
- She forgets what you said a few messages ago: Mainframe > Settings > Memory > Long, and keep Remember our chats on so older chats get folded into memories.md. For things she should always remember, tell her "remember ..." so it goes in her notes. If she still forgets, post the exact messages in the Discord.
- She says she guessed what was on your screen: she only remembers her looks from the last 3 hours. Turn on Keep her caught up (Mainframe > Settings > WATCH) so the glances she keeps quiet about count too.
- Her replies are too long or too short: Mainframe > Settings > Replies.
- She makes things up: smaller brains on your PC do this sometimes. The free NVIDIA key is smarter.
- "Your PC doesn't have enough free RAM" or "Your storage is full": see section 10.
- Games lag or stutter while she runs: use the free NVIDIA key, and keep Power saver (Mainframe > Settings > HABITS) on In games or Always.
- Whole PC freezes: quit Capri and see if it stops. Try the free NVIDIA key instead of the built-in brain, and tell us in the Discord with Copy error details, your graphics card, RAM and which brain. (One PC that froze also froze without Capri.)
- NVIDIA asks for a phone number: that's NVIDIA's sign-up check. It's needed to make the free key.

- Local server missing from the model menu: start it with a model loaded, pick Local in Change her brain, then press Refresh. Check Mainframe > Settings > BRAIN > Local server address if you use a different port. This address must be on this PC. For an OpenAI-compatible provider elsewhere, use Mainframe > BRAIN > Change > + Custom provider.
- Her context size is Auto for Ollama and her built-in brain only. Change the other server's context size in that server.
- Replies is on No limit but answers are still short: ask for more detail. No limit gives her room; it doesn't ask her to use all of it.

### Voice (ElevenLabs)
- "ElevenLabs rejected the key." or "ElevenLabs rejected that key.": that isn't the key, or it was deleted. ElevenLabs keys start with sk_. Make a new one and paste it.
- "Key is missing permissions." or "Key can't do that.": make a new key with Restrict key turned off. Delete the old key in the Capri box (Forget), paste the new one, press Connect. Older versions said "Key can't do that." whenever ElevenLabs refused, so with Restrict key off it can be something else: check you can make speech on elevenlabs.io with the same account, try without a VPN, then send Copy error details in the Discord. Newer versions only say it when ElevenLabs' answer is about the key, and show ElevenLabs' own reason otherwise.
- "Voice not found. Add it to your ElevenLabs voices.": paste the Voice ID of a voice in your My Voices, not its name. A voice from the ElevenLabs library has to be added to My Voices first.
- "Paste your Voice ID first." or "Needs your Voice ID.": paste a Voice ID under VOICE, or pick one from the list.
- "Out of ElevenLabs credits. Pick PREBUILT LOCAL in the Mainframe and get her free voice." (before 0.7.6: "Pick FREE VOICE in the Mainframe."): your monthly credits are used up. They refill each month, or you can upgrade on ElevenLabs. Pick PREBUILT LOCAL to keep talking with no credits. With her free voice installed she switches to it by herself. If ElevenLabs shows "10,000 / 10,000", that means all of them are used, not all left. A "Total 10,000" line alone doesn't show what's left: check the used and remaining amounts on elevenlabs.io.
- "Out of credits" but ElevenLabs shows credits left: check the usage line on elevenlabs.io. If it shows thousands left, right-click her > Help > Copy error details and post it in the Discord.
- "ElevenLabs has restricted your account, so her voice can't connect.": ElevenLabs has blocked your account. Sign in at elevenlabs.io to see why. Pick PREBUILT LOCAL in the meantime. A new key won't fix this one.
- "Free Tier usage disabled": ElevenLabs turns off the free plan when it sees a VPN or proxy. Turn your VPN off and try again.
- "ElevenLabs sent a reply Capri couldn't read.": ElevenLabs may not be available where you live, or a VPN or network is blocking it. Try without a VPN. Then right-click her > Help > Copy error details and send it in the Discord.
- "Can't reach ElevenLabs. Check your internet."
- "ElevenLabs is busy. Try again in a moment."
- "ElevenLabs error N. Still failing? Make a new key with Restrict key turned off."
- "ElevenLabs turned her voice away (error 403) without saying why.": ElevenLabs, or something on the way to it, blocked the request. Try without a VPN or proxy, and check you can make speech on elevenlabs.io with the same account. Still failing? Make a new key with Restrict key off, then send Copy error details in the Discord.
- "Error deserializing object..." (old versions): update Capri.
- Test shows her words but you hear nothing (even "Voice link online"): that text doesn't mean the sound played. Check Windows plays sound on the device you want, make it the default output in Settings > System > Sound, check Volume isn't on Mute in Mainframe > Settings, then quit Capri (right-click her > Quit Capri) and open her again. Press Test and listen. A full restart fixed it for one user.
- "Can't open your speakers: Windows has no speakers or headphones on.": pick one in Settings > System > Sound. If every other app plays sound fine, update Capri: newer versions try WASAPI, the way most apps play sound, when Windows' older wave sound won't open for her, and note it in her error details.
- "Can't open your speakers: another app has them to itself.": close that app, or untick exclusive mode in your speaker's Sound settings (Settings > System > Sound > your speaker > Advanced).
- "Can't open your speakers (Windows error N).": check Settings > System > Sound, then try again. On 0.6.2 the message is just "Can't open your speakers." Try the same fixes. Changing the mic doesn't help with this one. If it keeps happening, post your speaker's name, how it's plugged in (USB, Bluetooth, jack), your Windows and Capri versions and the line under VOICE in the Discord.
- Her voice is too quiet or loud: Mainframe > Settings > Volume.
- YouTube and every other app sound muffled, distorted, low quality or quieter while Capri runs, whatever voice is picked, until you quit her: that's Listen for Capri keeping your mic open. A Bluetooth headset goes to call quality while its mic is open, and Windows turns other sounds down for calls. See "Hey Capri" above for the fixes.
- Where's the voice prompt?: on the setup guide, under Her voice > Design her voice. Press Copy.

### Her free voice
- She types but doesn't talk, with PREBUILT LOCAL picked: her free voice isn't installed. Press Get free voice under VOICE.
- "ElevenLabs off. I'll type, no credits used.": PREBUILT LOCAL is picked but her free voice isn't installed yet. Press Get free voice.
- The download stops: check your internet and press Get free voice again.
- She sounds different from her ElevenLabs voice: that's normal. PREBUILT LOCAL runs on your PC and is simpler. Pick a style from "Free voice: Her own", or pick ElevenLabs under CLOUD VOICE for her best voice.
- Mac and Linux: there's no free voice yet.

### Voice chat
- "Voice chat needs an ElevenLabs key": you're on an older version. Update, and voice chat works without a key as free voice chat.
- "Voice chat needs my Voice ID": pick a voice in the Voice ID box under VOICE.
- I want ElevenLabs voice chat but get free voice chat: pick ElevenLabs under Mainframe > VOICE > CLOUD VOICE. Voice chat follows that pick.
- "ElevenLabs is off, so voice chat is too." (0.6.9 test builds): tick Use ElevenLabs, or update. 0.6.9 also had a "Free voice chat" box; in 0.7.0 the FREE VOICE row does that.
- "My ears are still downloading, so type to me for now.": her offline ears download the first time you use free voice chat. She says when she can hear you.
- "My ears didn't download, so type to me for now. ... I'll try again in 30 seconds.": the reason is in the middle. She retries by herself; check your internet and free space on the drive she named.
- "I can't hear anything from your mic.": 20 seconds of free voice chat brought no sound at all. Pick your mic under Mainframe > VOICE > Mic. If it's right, open Windows Settings > Privacy & security > Microphone and turn on "Let desktop apps access your microphone".
- "Free voice chat on, but Windows speech only hears your default mic": while her own ears download, or in a language they don't know, Windows speech uses your Windows default mic. Make the mic you want the default in Windows.
- "Free voice chat on, but I'm hearing offline, so I'll miss some words. Turn on Online speech recognition...": in a language her own ears don't know, Windows speech needs Online speech recognition, in Windows Settings > Privacy & security > Speech. In newer versions, click the line under Mainframe > VOICE to open that page. If the switch isn't there or is greyed out, your organisation, a family account or your region has turned it off; she still hears you offline, just less well.
- "Out of ElevenLabs credits, so voice chat is off.": you're on an older version. Update, and she switches to free voice chat by herself when your credits run out.
- "Can't open my voice link. Right-click me and open the Mainframe. The reason and the fix are under VOICE.": open the Mainframe and read the line under VOICE.
- "ElevenLabs didn't make the agent." or "ElevenLabs didn't open a voice link.": make a new key with Restrict key off and paste it.
- "The agent sends X audio. Set it to PCM in ElevenLabs.": someone changed the "Capri" agent's audio setting. In ElevenLabs, set the Capri agent's output audio to PCM, or delete that agent and start voice chat again.
- She can't hear you: pick your mic under Mainframe > VOICE > Mic. Check it isn't muted (Ctrl + Alt + N or the mic button). Then Windows Settings > Privacy & security > Microphone > let desktop apps use your microphone.
- "Windows wouldn't open your mic. Check Settings > System > Sound > Input, or pick another under VOICE.": check that mic in Windows Sound settings, or pick another mic. "Can't open your mic: another app has it to itself." means another app is holding it: close that app, or untick exclusive mode in the mic's Sound settings.
- "Windows speech didn't start.", "Windows speech stopped." or "Windows speech isn't on this PC.", each with "Set Hearing under VOICE to Her own ears, or type to me.": Windows' own speech recognition failed. Her own ears work offline, so set Hearing to Her own ears. Windows' own error code goes in errors.txt for Copy error details.
- "Voice chat resting.": she's waiting. Just talk.
- Ctrl + Alt + V does nothing: another app may use those keys. Click "Ctrl + Alt + V to talk" in the Mainframe and pick new keys.
- She said she did something but nothing happened: ask again in text, and send Copy error details in the Discord.

### Mainframe and screen watching
- Mainframe squashed or cut off: what's your Windows display scale? On 0.6.2, testing 100% (Settings > System > Display > Scale) and reopening Capri fixed it for one user at 150%.
- Can't find the Mainframe: right-click her > Open Mainframe.
- She never comments: for occasional glances, set Mainframe > Settings > WATCH > Every to a time (Watch my screen). She skips unchanged or blank screens, and in voice chat she only comments while your mic is muted. For live game reactions, check Mainframe > Settings > GAMES > Comments. Quiet pauses unsolicited comments.
- "This brain can't see. Press Free key to fix.": use the free NVIDIA key.
- "<model> can't see screens.": most NVIDIA models can't. Pick nvidia/nemotron-3.5-super-vl-120b-a12b.
- "The screen capture is black.": set your game to borderless or windowed.
- "Couldn't read the screen.": pick a model that can see, like nvidia/nemotron-3.5-super-vl-120b-a12b. Most NVIDIA models can't. nemotron-3.5-bolt-e4b can't.
- Screen reading fails but typed chat works: check which model is picked and whether the error mentions images. Not every model can see.
- To hear spoken words from your PC, ask her to listen, then play them. It listens from that point, using the default output device. Knowing the music track still comes from Windows' media information, not recognising songs by ear.

### Moving her
- She's gone: double-click her tray icon (it may be under the ^ arrow by the clock), or press Ctrl + Alt + V, or open Capri again from the Start menu.
- She's stuck on my cursor: Ctrl + Alt + C. Or right-click her tray icon > Move > Hop off.
- She won't wander: turn on Wander (right-click her > Move > Wander around, or Settings > Wander). She only wanders when she's idle and you've used the mouse or keyboard in the last minute and a half. She doesn't wander from a "Sit here" spot (right-click her > Move > Stand up). She needs open windows that aren't maximized, or the taskbar. Give it a couple of minutes.
- She's floating in mid-air: Sit on windows is off. Right-click her > Move > Sit on windows.
- She won't sit on my window: she doesn't sit on maximized or full-screen windows.
- She's hidden behind a game: switch the game to borderless or windowed. Check Always on top is on (Mainframe > Settings > CAPRI).
- She doesn't dance: Dance to music must be on, and the app must show up as music in Windows. AIMP, foobar2000, Winamp, MusicBee, Clementine, Strawberry and MediaMonkey count whenever they're making sound.
- She dances but her head isn't on the beat yet: give it a few seconds. Quiet songs, talking and very slow songs are harder for her to follow.
- The mini player doesn't show: Settings > Mini player must be on, and the song has to show in Windows' volume flyout with its name. If you pressed its X, it's back once nothing has played for 10 seconds. It hides during full-screen games and videos.
- She doesn't sit on the mini player: she only hops on as it comes up with Wander on, and not while she's talking, sleeping or busy. Drag her onto it any time.
- The mini player has no heart: the heart is only there for Spotify.
- The heart didn't like the song: Spotify must be open in a window, not only in the tray, and its Like key must still be Alt + Shift + B.
- She's asleep: move the mouse. If you put her to sleep (Go to sleep, or "go to sleep"), click her or say "wake up" instead. Change how soon she dozes off in Settings > Sleep.
- She's on the wrong monitor: right-click her > Move > Bring to this screen, or tell her "come here".

### Doing things on the PC
- She only plays one song, or the wrong one: name the song and the artist. "Play something" picks from the Cyberpunk soundtracks.
- Spotify opens but doesn't play: press the green Play button.
- She played it on YouTube, not Spotify: she uses YouTube when Spotify isn't installed.
- She paused the video she just played: a YouTube video starts by itself, and before 0.7.7 her hands sometimes clicked it to play it, which paused it. From 0.7.7 she leaves a video alone once it's open, and presses play once if her job left it paused. Click the video or press k to start it.
- She closed the YouTube tab, or the whole browser, while playing a video, then started again: before 0.7.7 a YouTube page's Subscribe buttons looked like a newsletter popup to her, and her hint for closing popups picked the browser's own tab or window Close button. From 0.7.7 that hint only uses a close button inside the web page, and Subscribe buttons don't count. On 0.7.6 it doesn't happen with a Claude key under MAX INTELLIGENCE, because Claude works from screenshots and never gets that hint.
- "No app called X is installed on this PC.": use the name from your Start menu.
- She won't play a song: some song names have words she blocks (drinking, smoking, drugs and so on). Search it yourself.
- "Mute my mic" doesn't work in Discord: she uses Discord's default keys (Ctrl + Shift + M). If you changed them in Discord, set them back.
- "Discord isn't open, so I couldn't press its shortcut.": open Discord first.
- Mouse and keyboard jobs don't work well: bigger models do these better. Pick a bigger model under BRAIN, or connect a Claude key under Change her brain > Anthropic. Your mouse doesn't stop her; press Esc to stop.
- A job worked once and failed later: post the exact words you asked, the BRAIN model, the app, whether you said yes when she asked, and her reply, in the Discord.
- Steam game updates or bringing back a minimized game don't work: these are hit and miss right now. Do them yourself.
- "I haven't done that yet, choom.": tell her exactly what to open or click.

- "I haven't buffered any game video yet.": turn on Mainframe > Settings > CLIPS > Clip my games and keep a detected game in front for a while. It can't save video from before capture began.
- Save big moments isn't saving: it needs Clip my games and active game commentary. Choose Events only or Chatty under Mainframe > Settings > GAMES > Comments. Quiet and a game job she's playing pause that commentary.
- A watch missed something: it checks still pictures a few seconds apart. Keep the thing visible, use a seeing brain, and ask for a repeating watch if you want more than one alert.

### Updates
- "Windows couldn't verify the update signature. It won't run.": download the latest Capri-Setup.exe from the website and install it. Don't try to get around the check. The cause isn't known yet, so tell us your Windows and Capri versions in the Discord.
- "Couldn't check for updates." or "Couldn't download the update.": check your internet. She tries again in 3 hours.
- Old version won't update: install the latest Capri-Setup.exe over it.

### Still stuck?
Right-click her > Help > Copy error details, then ask in the Discord: https://discord.gg/capridesktop

### She won't open an app, or says she opened it and nothing happens
Known problem. It's tracked and we're working on it. Until it's fixed, try asking again in text. https://github.com/lachydotmcg/capri-desktop/issues/255

### She doesn't go to sleep by herself any more (since 0.8.9)
Known problem. It's tracked and we're working on it. Until it's fixed, right-click her > Move > Go to sleep puts her to sleep. https://github.com/lachydotmcg/capri-desktop/issues/249

### Clicking Uninstall opens her again
Known problem. It's tracked and we're working on it. On some PCs she opens again instead of being uninstalled. https://github.com/lachydotmcg/capri-desktop/issues/248

### On calls she takes clear speech for static
Known problem. It's tracked and we're working on it. https://github.com/lachydotmcg/capri-desktop/issues/172

### Diagrams stay on "Waiting for NVIDIA"
Known problem. It's tracked and we're working on it. https://github.com/lachydotmcg/capri-desktop/issues/166

### She is invisible in Ghostrunner 2 on DirectX 11
Known problem. It's tracked and we're working on it. Try borderless or windowed mode. https://github.com/lachydotmcg/capri-desktop/issues/159

### She floats above the taskbar when you come back
Known problem. It's tracked and we're working on it. https://github.com/lachydotmcg/capri-desktop/issues/156

### She teleports into the air and sits on nothing
Known problem. It's tracked and we're working on it. https://github.com/lachydotmcg/capri-desktop/issues/155

### Valorant crashes when her settings open
Known problem. It's tracked and we're working on it. https://github.com/lachydotmcg/capri-desktop/issues/110

### She clicks the wrong button in game menus
Known problem. It's tracked and we're working on it. https://github.com/lachydotmcg/capri-desktop/issues/108

### "This app can't run on your PC"
Known problem. It's tracked and we're working on it. https://github.com/lachydotmcg/capri-desktop/issues/104

### She gets stuck and won't quit
Known problem. It's tracked and we're working on it. https://github.com/lachydotmcg/capri-desktop/issues/103

### Mac keeps asking to see the screen
Known problem. It's tracked and we're working on it. https://github.com/lachydotmcg/capri-desktop/issues/105

### Mac updates don't install themselves yet
Known problem. It's tracked and we're working on it. Until they do, quit Capri and replace the old app with the new download. https://github.com/lachydotmcg/capri-desktop/issues/236

### Mouse and keyboard setup fails on Ubuntu GNOME Wayland
Known problem. It's tracked and we're working on it. https://github.com/lachydotmcg/capri-desktop/issues/250

### She isn't drawn on niri
Known problem. It's tracked and we're working on it. https://github.com/lachydotmcg/capri-desktop/issues/252

### She stops when I say "end task"
"End task" stops her job. It doesn't close anything else.

### Comments leave on their own
Her game and screen comments leave on their own after a moment.

### Gaming Mode when she plays
When she plays a game for you she goes into Gaming Mode by herself once the game is in front, unless Mainframe > Settings > GAMES > Comments is Off. It stays up until the game closes. "Gaming mode off" sets Comments to Off.

### Her chat shows the model's thinking or a written-out tool call
From 0.9.0 she keeps a brain's thinking and written-out tool calls out of her chat, her voice and the saved chat. A tool call written into a reply is never run. If you still see one, press right-click her > Help > Copy error details and send it with the brain and model you use; her log notes each leak.

### She froze on a glitch frame during a game job
From 0.9.0 her teleport and glitch run on their own clock, so a busy job can't freeze them. If it happens, press Esc and send Copy error details: it includes any "timers starved" line.

---

## 24. Needs checking
Things in this file the team should confirm before the support chat relies on them:
1. Mac data folder. Written as ~/Library/Application Support/Capri (the code uses .NET's ApplicationData folder, which is Application Support on Mac in .NET 8 and newer, and her Mac build is .NET 10; Linux confirmed by a user screenshot, Mac not checked on a real Mac).
2. The ElevenLabs permissions for a restricted key (from the old setup guide screenshot: Text to Speech and Models Access, ElevenAgents and Voices Read, ElevenAgents Write). Several testers still got "Key can't do that" with Restrict key off. Cause unknown: older versions said it for every refusal. Newer versions show ElevenLabs' own reason, so the next report should name it.
3. How many credits ElevenLabs voice chat uses (ElevenLabs bills agent minutes differently from text to speech). The free plan's credit amount isn't stated on purpose.
4. Voice chat in other languages hasn't been tested with a real key.
5. Whether a browser playing YouTube or Spotify Web counts as music for dancing.
6. Wander across more than one monitor on a real PC with several. One tester with 3 monitors said she never wandered: sitting on a taskbar she used to skip every taskbar, so with full-size windows on the other screens she had nowhere to go. She now picks spots on every screen, but no tester with more than one monitor has confirmed it yet.
7. "Mute my mic" hasn't been tested live with Discord open. It won't work if the user changed Discord's keybinds.
8. Mac and Linux haven't been launched on a real Mac or Linux desktop by the team: music detection, the "Capri wants to control Spotify" prompt and ElevenLabs playback are untested there.
9. Linux blank replies (Mint, Ollama 0.31.1) and whole-PC freezes: no known cause or fix yet.
10. The RAM message says "pick a smaller brain under BRAIN", but the built-in brain has no smaller pick. The help tells built-in users to use the free NVIDIA key instead.
11. The Mainframe at 150% display scale on 0.7.0: only the 0.6.2 workaround (100% scale) is known.
12. "Windows couldn't verify the update signature" (seen updating from 0.6.1): cause not confirmed. Manual install is the known fix.
13. "Can't open your speakers." on 0.6.2: the default-output-and-restart fix didn't work for everyone, and the underlying Windows error wasn't shown then.
14. <unused49> replies: the CPU retry in newer builds wasn't confirmed on the reporting user's PC.
15. Free voice chat with a real mic on a fresh PC.
16. Your own voice models under CUSTOM LOCAL and CLOUD VOICE (0.7.6): their servers were only tested against stand-ins. Fish Audio's cloud wasn't tried here with a real key, though a play-tester said it works great (29 Oct 2026), and a real Fish Speech, Kokoro-FastAPI, openedai-speech, AllTalk, LocalAI or vLLM-Omni Qwen3-TTS server hasn't been run with it. The start commands come from their projects' pages and weren't run here. Voice model files were run with real Piper, Kokoro and Pocket TTS models.
17. The mini player's heart hasn't been pressed on a real Spotify. Spotify's heart button names ("Add to Liked Songs" and the rest) and its Alt + Shift + B Like key come from Spotify's pages. The player's other buttons and what it shows were tested against a stand-in player in Windows' media session, not Spotify or YouTube themselves.

## Fan work and voices
- Capri is an unofficial fan project and is not approved or endorsed by CD PROJEKT RED, the anime's rights holders or its voice actors.
- Our project-provided synthetic voice is in the Mainframe and runs on your PC.
- You may connect third-party text-to-speech services, but we don't provide guides for voice cloning tools. Our only voice-design help is a text prompt for making a synthetic voice.
- Only use voices you have the necessary rights and permissions to use, and follow the provider's terms. We do not endorse unauthorized cloning or impersonation of voice actors or other individuals.
- Capri prohibits cloning or impersonating a living person's voice without explicit, informed consent or other valid authorization. Her HD voice ships no clip of its own: it copies only a clip the user picks.
