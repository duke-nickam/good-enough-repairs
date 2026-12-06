# Good Enough Repairs

**Play in the browser:** https://dukenickam.itch.io/good-enough-repairs?secret=LWi6cNDbJZTWty465qGczs6kF0

Open the link and click **Run game** if itch.io shows it. No install, no account. Desktop browser with a mouse.

You are the only mechanic on a space repair station. Damaged fighters and freighters dock in your three bays, and every ship pays when it flies away repaired. Survive 7 days without going bankrupt.

## How to play

**A day:** each day starts with a screen that names the day and what to expect. Press **Start**: the day's upkeep is paid and the first ships dock. The day ends when the last ship of the day has left. A summary then shows what you earned and spent.

**Reading a ship:** a ship has five parts (engine, hull plate, shield generator, thruster, power core), each with a condition bar. A ship's card shows its payment and the level every part needs: a fighter needs 70%, a freighter 60%. Red bars are below the ship's level, green bars pass, and blue bars are far above what this ship needs.

**Controls (mouse):**
- **Drag** a part from a ship to another ship, to your inventory (10 slots) or to the **Bin**, which pays a little scrap. Dropping on an occupied slot swaps the two parts.
- **Buy** next to a slot puts a new part there at the shown price.
- **Release ship** takes the payment and sends the ship off. If a part is still missing or too weak, a warning first shows the penalty: those slots are filled from the shelf at a higher price.

**The trick:** don't buy what you can swap. A 65% engine fails a fighter, but it is good enough for a freighter. Move parts between ships and keep useful spares in the inventory. If you keep buying, the mechanic drops you a hint.

**Money:** credits may dip below 0 during the day. Only the balance when the day ends counts.

**Win or lose:** survive day 7 and you win. End a day below 0 credits and you are bankrupt. Either way, the run end screen shows credits earned, ships repaired and the mechanic's last word, and **Play again** starts a new run.

## About

Made by Nikola Bulog for the ELVTR AI Game Development course, in Unity 6 (URP 2D), built for WebGL. The game was built by a crew of AI agents (Director, Programmer, Lead Programmer, Technical Artist, QA Automation Engineer, UX Designer, Economy Balancer) on a GitHub board, with the designer approving, playing and merging. How that works: [`docs/how-it-was-built.md`](docs/how-it-was-built.md). Game design: [the GDD](docs/Good%20Enough%20Repairs%20-%20GDD.md).

Ship designs based on Luka Tilinger's art from the game jam version of Good Enough Repairs. Ships and station backdrop generated with Leonardo.Ai; docking pad drawn by Claude.
