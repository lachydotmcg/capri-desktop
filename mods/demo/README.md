# Demo mods

Small mods that show what each kind can do. Install one by dropping it in Capri's `mods` folder, or from **Mainframe > CAPRI > Mods > Import mod**.

| File | Kind | What it shows |
|---|---|---|
| `checkers.capri-code` | Code mod | A brain tool, a WinForms window of the mod's own, a menu item, timers and the store. Ask her for a game of checkers, or open **Mods > Checkers** in her right-click menu. Click a piece, then where it goes. She plays the other side, with forced captures, multi-jumps and kings, and keeps the game between runs. Asks for `tools` only. Windows only, since the board is a WinForms window |
| `currency-rate.capri-tool` | Recipe tool | Takes a currency code, like `USD`, and gives her what one euro is worth in it today, from Frankfurter's European Central Bank rates |
| `mini-app-demo.capri-app` | Mini-app | Mini-app demo, a slingshot physics game on a night-city rooftop. Drag back from the sling to aim, with a dotted arc, and fling glitch orbs at towers of glass, carbon and alloy to knock out the surveillance drones inside. Five rooftops, limited shots, one to three stars each, and the best stars kept in its own notes. Needs no network. Tell her "next level" or "level 3" while it's open, for a level that's unlocked. Windows only, like every mini-app for now |
| `../companions/` | Companion packs | Pip and Bramble, two sample companions made from one drawing each in **Mods > New companion**. Their text is there; the packs come out of the smoke run |

## Recipe tools

A `.capri-tool` is a JSON recipe for a tool her brain can use: up to three `https` GETs to the sites in its `domains`, values kept from each JSON answer, and a line she's told back. It runs no code. An older Capri without recipe tools won't import them.

The currency tool needs no API key and sends only the currency code she looks up.

## Mini-app demo

`mini-app-demo.capri-app` is one 42 KB page with no images: the city, rain, blocks, drones and glow are canvas shapes in
her Night City red and cyan. Its physics is written into the page, after Box2D Lite: boxes and circles with
gravity, friction, contacts that keep their impulses from step to step, and a little rolling resistance so drones come to
rest. It moves in steps of 1/240 s of real time, however fast the screen refreshes, so a full-power orb can't pass through the
thinnest plank and motion stays even at 75 or 144 Hz. The dotted arc allows for the same air drag as the orb. Everything sleeps until a shot, so stacks never jitter while you aim.

A block or drone takes damage from how hard it's hit and by how heavy a thing hits it. Glass breaks easily, carbon
takes a shot or two, and alloy shrugs most off. A level is cleared when every drone is down. Unused shots are worth
10,000 each, and the stars come from the score: one for clearing it, two with a shot to spare or half the build's
points knocked down, and three with a shot to spare plus 35% of the build's points, or two shots to spare. Clearing a rooftop unlocks the next one. A level clear or a three-star run puts one short line
in her bubble.
