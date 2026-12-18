# Final gameplay update

This update is based on the supplied GitHub source archive.

## Gameplay changes
- Camp tents, crates, sandbags and fence geometry still block character movement, but no longer stop hitscan bullets. Building walls and closed building doors still block shots.
- Camp approach behavior: survivors and recruits switch from following the player to pathing toward the camp once they are within 520 pixels of the camp center.
- Mission clock and initial zombie wave are delayed until the player leaves the camp zone for the first time.
- Four camp gates have independent 350 HP pools. Humans can pass through them; zombies cannot. They take damage only after the final holdout begins and are restored between missions.
- Added the Spitter zombie. It maintains distance and fires slow acid projectiles that damage human characters.
- Added Spitter Ambush and Emergency Cache events.
- Added Adrenaline power-up, plus Hardened and Adrenaline perks.

## HUD
- Reduced the main dashboard to combat/squad essentials: kills, soldiers, followers and rescued survivors.
- Moved secondary mission bookkeeping into a smaller detail line: zombie threat count, recruits remaining, buildings searched, lost survivors and gate health.
- Before the mission begins, the HUD prompts the player to leave camp instead of displaying a running countdown.

## Build / verification note
The source was inspected and edited, and the archive was checked for integrity. A C# build was not run in this environment because the .NET SDK is not installed here. Build and test the solution in Visual Studio with the project's .NET 9 and MonoGame WindowsDX12 workload.
