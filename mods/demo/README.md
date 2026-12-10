# Demo mods

Small mods that show what each kind can do. Install one by dropping it in Capri's `mods` folder, or from **Mainframe > CAPRI > Mods > Import mod**.

| File | Kind | What it shows |
|---|---|---|
| `checkers.capri-code` | Code mod | A brain tool, a WinForms window of the mod's own, a menu item, timers and the store. Ask her for a game of checkers, or open **Mods > Checkers** in her right-click menu. Click a piece, then where it goes. She plays the other side, with forced captures, multi-jumps and kings, and keeps the game between runs. Asks for `tools` only. Windows only, since the board is a WinForms window |
| `currency-rate.capri-tool` | Recipe tool | Takes a currency code, like `USD`, and gives her what one euro is worth in it today, from Frankfurter's European Central Bank rates |
| `chess-review.capri-app` | Mini-app | A chess.com-style game review in its own box: paste a PGN or a lichess.org link, or hand her a game. Every move gets a label (brilliant, great, best, excellent, good, book, inaccuracy, mistake, miss, missed win, blunder), with the best move where it went wrong, an eval bar and each side's accuracy. Reaches only `lichess.org`. Windows only, like every mini-app for now |
| `../companions/` | Companion packs | Pip and Bramble, two sample companions made from one drawing each in **Mods > New companion**. Their text is there; the packs come out of the smoke run |

## Recipe tools

A `.capri-tool` is a JSON recipe for a tool her brain can use: up to three `https` GETs to the sites in its `domains`, values kept from each JSON answer, and a line she's told back. It runs no code. An older Capri without recipe tools won't import them.

The currency tool needs no API key and sends only the currency code she looks up.

## Chess review

`chess-review.capri-app` is one 47 KB page with its own small chess engine: a 0x88 move generator checked against the
standard perft counts, and an alpha-beta search with a transposition table, null moves and a capture search. Two copies
run in background workers, each taking half the game at about 0.7 seconds a move, so a 40-move game takes about half a
minute. They reach about 4 to 6 moves deep, far shallower than Stockfish, so the labels are close but not chess.com's:
a deep sacrifice can show as a mistake.

How it labels a move, from the mover's win chance before and after it. That's lichess's win-chance formula, with the
engine's score capped at ±10 pawns:

- **Book** for the first moves of about 50 common openings.
- **Brilliant** for the best move when the piece it moves can be taken for less, or isn't guarded, and the mover still
  stands at least even. **Great** for the best move when the next best is at least 15% worse and the mover keeps at
  least 40%. Plain recaptures and mating moves are never brilliant or great: they're best.
- **Best**, then **Excellent** up to 2% lost, **Good** up to 5%, **Inaccuracy** up to 10%, **Mistake** up to 20% and
  **Blunder** past that.
- **Missed win** when the mover was at 90% or more and ends between 35% and 75%. Below 35% it's a mistake or blunder.
  **Miss** when the other side has just slipped, the mover was at 65% or more, and lets up to 20% of it go.

Accuracy is lichess's per-move formula, with its one-point allowance, averaged as half the mean and half the harmonic
mean, without book moves.
The last game reviewed is kept in the app's own notes and shows again next time.
