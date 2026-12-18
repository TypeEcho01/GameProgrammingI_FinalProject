# Zombie Outbreak Response Team — Project Documentation and Postmortem

## 1. Standard Documentation

**Game Name:** Zombie Outbreak Response Team

**Game Description Short**

A zombie survival shooter focused on rescuing survivors and defending camp.

**Game Description Long**

Zombie Outbreak Response Team is a top-down zombie survival shooter built with C# and MonoGame. The player leads a small response team through dangerous areas, searching buildings for survivors, recruits, and supplies while fighting off zombies.

The player must explore the map, search buildings, rescue survivors, and escort them back to the central camp. Recruits can join the team and provide additional firepower. The player must manage their resources and prepare the camp for increasingly difficult zombie attacks.

Each mission includes exploration and combat, followed by a defensive holdout and an attempt to reach helicopter extraction. Completing missions allows the player to continue into more difficult missions and choose upgrades that improve their chances of survival.

The game includes different zombie types, weapons, power-ups, random events, recruitable allies, camp defenses, and progressively harder missions. The goal is to survive as long as possible while rescuing as many people as possible.

**Credits**

- Game design, programming, gameplay systems, and implementation: Echo Schwartz
- Engine and framework: MonoGame
- Programming language: C#
- This project used generative ai to assist in development

**Genre:** Action, Shooter, Strategy, Rougelike

---

## 2. Win, Lose, and Restart

The game includes a mission progression system with clear success and failure conditions.

**Win conditions:**
- The player completes the mission objectives and reaches the extraction phase.
- The player successfully survives the final holdout and escapes by helicopter.
- Rescuing at least one survivor allows the mission to count as a successful extraction and continue the run.

**Lose conditions:**
- The player dies or otherwise fails the mission.
- The mission ends without a successful escape.

**Restart and progression:**

The game can reset and begin a new run. The `GameWorld.Reset()` method starts a fresh run, while `StartMission()` prepares an individual mission by clearing the previous mission's characters, projectiles, pickups, and other temporary state.

The game also supports continuing into later missions. The player can retain progression benefits, including perks and members of the garrison, between missions.

Overall, the game has the required gameplay states and a restart system. One area that could be improved is making the transitions between the gameplay, victory, defeat, and restart screens more visually distinct and polished.

## 3. Replay Value

The main replay value comes from the fact that each run can play differently.

- **Randomized exploration:** Buildings can contain different outcomes, including survivors, recruits, zombies, supplies, or nothing.
- **Different zombie encounters:** Different zombie types require the player to adjust their combat strategy.
- **Progression:** Later missions become more difficult, encouraging players to improve their equipment and abilities.
- **Perks:** Upgrade choices give players different ways to improve their character and team.
- **Recruitment:** Finding recruits and building up the camp's garrison gives the player a reason to explore.
- **Random events:** Events create additional challenges and opportunities during missions.
- **Power-ups:** Temporary bonuses and healing supplies can change how the player approaches a fight.

The main reason to play again is to see how long the player can survive, how many survivors they can rescue, and how far they can progress through increasingly difficult missions. The combination of randomized encounters and upgrade choices helps prevent every run from feeling identical.

## 4. Separation of Concerns

The project separates several major responsibilities into different classes instead of putting the entire game into one class.

Some examples include:

| Class or system | Main responsibility |
|---|---|
| `Game1` | Main MonoGame application, game initialization, and high-level game flow. |
| `GameWorld` | Manages the active level, characters, combat interactions, collisions, projectiles, and communication between gameplay systems. |
| `MissionManager` | Tracks mission time, mission completion, holdout phases, and player fate. |
| `MissionSettings` | Stores difficulty and mission-specific configuration. |
| `Spawner` | Handles zombie spawning and starting forces. |
| `BuildingManager` | Manages buildings, searching, doors, and building-related gameplay. |
| `BuildingGenerator` | Creates the building layout. |
| `BuildingCollision` | Handles building collision behavior. |
| `BuildingRenderer` | Handles building drawing. |
| `Hud` | Displays gameplay information to the player. |
| `PickupManager` | Manages power-ups and pickups. |
| `EventManager` | Controls random events during missions. |
| `PerkEffects` | Stores the effects of permanent upgrades. |
| `Character` | Represents the player, zombies, survivors, recruits, and soldiers. |

This design makes it easier to work on individual features. For example, changing the way buildings are generated does not require rewriting the mission timer or the HUD.

However, separation of concerns is not perfect. `GameWorld` still has many responsibilities because it coordinates characters, combat, projectiles, collisions, and other systems. It acts as the central connection point between many classes. This is useful for coordinating gameplay, but it also makes `GameWorld` one of the more complicated classes to maintain.

## 5. Single Responsibility Principle

The project generally follows the Single Responsibility Principle by giving major systems their own classes.

For example:

- `MissionManager` focuses on mission state and progression.
- `Spawner` focuses on spawning characters.
- `BuildingManager` handles building interactions.
- `PickupManager` handles collectible items.
- `EventManager` handles random events.
- `Hud` focuses on displaying information.
- `Character` contains character-related behavior and state.

The building system is a particularly good example because generation, collision, and rendering were separated into different components.

There are still classes that could be broken down further. `GameWorld` contains several unrelated gameplay operations, and `Character` handles multiple character roles and behaviors. A future version could move more specialized behavior into separate classes or systems.

Overall, the project follows the principle reasonably well, but there are places where responsibilities could be separated further.

## 6. GameComponents, Dependencies, and Testing

This project uses MonoGame rather than Unity, so it does not use Unity scenes, prefabs, or Unity components.

Instead, it uses MonoGame's `GameComponent` and `DrawableGameComponent` systems.

`GameWorld` inherits from `DrawableGameComponent`, allowing it to participate in the MonoGame update and draw loops. Characters are also registered with the game's component collection when they are added to the world. When a character is removed, it is removed from the component collection and disposed of.

The project also uses update and draw ordering. For example, `GameWorld` sets its update order so it can perform world-level operations before character movement. This helps manage the order in which gameplay systems run.

**Main dependencies:**

| Dependency | Purpose |
|---|---|
| MonoGame Framework | Game loop, graphics, input, audio framework support, and component management. |
| C# / .NET | Programming language and runtime. |
| MonoGame Content Pipeline | Loading and preparing game assets such as fonts and textures. |
| XNA-compatible framework types | Provides types such as `Vector2`, `Rectangle`, `Color`, and `Viewport`. |
| Project utility classes | Provide shared functionality for drawing, shapes, input, and other common operations. |

Dependencies are managed primarily through constructors and references between systems. For example, `GameWorld` creates or owns major gameplay managers and passes references to systems that need access to the world. This allows systems to communicate without every class independently creating its own copy of the game state.

Collections such as the character list are also exposed through read-only interfaces where appropriate. This helps prevent other systems from modifying important collections directly.

**Testing approach:**

The project does not use Unity test scenes or prefabs because it is built with MonoGame. Instead, testing is performed by running the game and testing the actual gameplay systems.

Important areas to test include:

- Starting a new mission and restarting a run.
- Completing a mission and progressing to the next one.
- Player death and mission failure.
- Zombie spawning and different zombie behaviors.
- Building collision and searching.
- Recruit movement and camp behavior.
- Camp gates and final holdout behavior.
- Power-ups, perks, and random events.
- Projectile collision with walls and camp boundaries.

A future improvement would be to add automated unit tests for systems that do not require graphics, such as mission progression, spawning rules, and damage calculations.

## 7. Developer Log: Design Decisions and Technical Debt

### Design decisions

**Top-down shooter format**

I chose a top-down perspective because it allows the player to see nearby threats and manage multiple enemies at once. It also makes it easier to show groups of survivors and zombies on the same screen. It's also partially inspired by SAS Zombie Assault, a game series by Ninja Kiwi.

**Mission-based progression**

I chose a mission structure instead of making the game one continuous survival session. Missions give the player smaller goals and provide a natural way to increase difficulty over time. It also gives the player an "out." In a game that's more so "you keep going until you die," this game lets you choose if you want to keep playing every 4 minutes or so, and you can continue later.

**Central camp**

The camp gives the player a destination and a reason to rescue survivors. It also provides a central location for the defensive portion of the game.

**Recruitment and garrison system**

I wanted rescuing people to have a gameplay benefit beyond simply increasing a survivor counter. Recruits can follow the player, help fight zombies, and eventually become part of the camp's defensive force.

**Randomized building outcomes**

Buildings make exploration more interesting because the player does not know what they will find. Searching can reward the player, introduce danger, or provide additional team members.

**Separate gameplay managers**

As the game grew, I separated major systems into managers. This made it easier to add features without putting every system directly into `Game1` or `GameWorld`.

**Perks and power-ups**

Perks provide longer-term progression between missions, while power-ups provide temporary benefits during a mission. This gives the player both short-term and long-term decisions.

### Technical debt and known limitations

Some parts of the project could be improved with additional development time.

1. **GameWorld has too many responsibilities.** It coordinates many systems and still contains some gameplay logic that could be moved into separate classes. This is definetly my biggest regret of the project.
2. **Character contains multiple roles.** The player, zombies, survivors, recruits, and soldiers share a character system. This reduces duplicated code, but it also means some behavior is controlled through role checks and conditional logic.
3. **Some systems are tightly connected.** Several managers need access to `GameWorld`. This makes communication straightforward, but it also means changes to the world can affect multiple systems.
4. **Projectile handling could be more modular.** Acid projectiles are currently represented by a nested class inside `GameWorld`. A separate projectile system would make it easier to add more projectile types.
5. **HUD font limitations.** The HUD must account for characters that may not be supported by the selected SpriteFont. Unsupported characters are filtered before drawing, but using a font with broader character support would be a cleaner solution.
6. **Automated testing is limited.** Most testing is done by playing the game. More automated tests would help catch problems when changing mission logic, collision behavior, or spawning.
7. **Audio and polish could be expanded.** More sound effects, music, visual feedback, and transitions would make the experience feel more complete.

These are not necessarily game-breaking problems, but they are areas I would address if I continued development.

---

# 8. Postmortem

## Class UML Diagram

The following diagram shows the major classes and how they relate to each other. It focuses on the main gameplay architecture rather than every helper class.

```mermaid
classDiagram
    class Game1 {
        +Initialize()
        +Update()
        +Draw()
    }

    class GameWorld {
        +Mission
        +Spawner
        +Buildings
        +Pickups
        +Events
        +Characters
        +StartMission()
        +Reset()
        +Update()
        +Draw()
        +Raycast()
        +SpawnAcidProjectile()
    }

    class MissionManager {
        +ElapsedTime
        +TimeLeft
        +HasStarted
        +HoldoutStarted
        +StartClock()
        +Update()
        +Reset()
    }

    class MissionSettings {
        +Difficulty
        +ForMission()
    }

    class Character {
        +Location
        +Health
        +Team
        +Update()
        +TakeDamage()
        +Draw()
    }

    class Spawner {
        +SpawnStartingForces()
        +SpawnInitialZombies()
        +Update()
        +BeginHoldout()
    }

    class BuildingManager {
        +Generate()
        +Update()
        +RaycastWalls()
        +PushOutOfWalls()
    }

    class BuildingGenerator {
        +Generate()
    }

    class BuildingCollision {
        +Resolve()
        +PushOutOfWalls()
    }

    class BuildingRenderer {
        +Draw()
    }

    class PickupManager {
        +Spawn()
        +Update()
        +Reset()
    }

    class EventManager {
        +BeginMission()
        +Update()
        +Reset()
    }

    class Hud {
        +Update()
        +Draw()
    }

    class PerkEffects {
        +DamageMultiplier
        +SpeedMultiplier
        +MaxHealthBonus
    }

    Game1 --> GameWorld
    Game1 --> Hud
    GameWorld --> MissionManager
    GameWorld --> MissionSettings
    GameWorld --> Spawner
    GameWorld --> BuildingManager
    GameWorld --> PickupManager
    GameWorld --> EventManager
    GameWorld --> Character
    GameWorld --> PerkEffects
    BuildingManager --> BuildingGenerator
    BuildingManager --> BuildingCollision
    BuildingManager --> BuildingRenderer
    Spawner --> Character
```

*Note: This is a simplified architectural diagram, not a generated diagram of every method and field in the source code.*

## What dependencies does your game have, and how did you handle them?

The game depends on MonoGame for its graphics, input, update loop, and component system. It uses C# and .NET for its programming logic and MonoGame's content tools to load assets.

I tried to keep gameplay systems separate from the framework wherever practical. For example, mission timing and spawning rules are handled by their own classes instead of being placed directly inside the main game class.

The game also uses shared data types and utility classes for common operations. This reduces duplicated code and makes it easier for different systems to work together.

The main dependency-management challenge is that many gameplay systems need information from `GameWorld`. I handled this by using references to the world and its managers rather than having every system independently manage the entire game state.

## How did your class/component design work out? What would you change if you could start over?

Overall, the class design worked well as the game expanded. Starting with separate systems for missions, buildings, spawning, pickups, and events made it easier to add features without rewriting the entire project.

The building system benefited especially from being divided into generation, collision, and rendering responsibilities.

If I started over, I would plan the architecture around smaller gameplay systems from the beginning. I would separate projectile handling, enemy behavior, and character-specific behavior earlier. I would also reduce the number of systems that need direct access to `GameWorld`.

I would consider using interfaces for shared behavior, such as damageable objects, targets, and interactable objects. This could make it easier to add new enemies and gameplay objects without adding more conditional checks to existing classes.

## How reusable is your game codebase?

I would estimate that approximately **60% of the code is reusable gameplay or general-purpose logic**, while approximately **40% is specific to this particular game**.

This is an estimate rather than a measured percentage.

Reusable portions include:
- Mission timing and state management.
- Character and damage handling patterns.
- Spawning systems.
- Building generation and collision patterns.
- Pickup and event management.
- Shared drawing and utility methods.

Game-specific portions include:
- Zombie types and their behaviors.
- Survivor rescue and recruitment.
- Camp gates and garrison management.
- Helicopter extraction.
- The specific mission progression and upgrade systems.

Some of the code is also specifically tied to MonoGame, especially the drawing, input, content loading, and component management.

## How maintainable is your code? Is it easy to add more enemies, pickups, weapons, or levels?

The codebase is reasonably maintainable because many systems are separated into their own classes.

Adding new pickups is relatively straightforward because the project already has a pickup manager and power-up catalog. Adding new events can build on the existing event manager. New mission difficulty settings can be handled through the mission settings system.

Adding new enemy types is possible through the existing character and zombie systems, although some changes may be needed in character behavior and spawning logic. Weapons also have an existing foundation that can be expanded.

Adding more missions is supported by the mission progression and difficulty settings.

The biggest maintenance challenge is that some new features still require changes in multiple classes. For example, a completely new zombie behavior might require changes to `Character`, `Spawner`, and possibly `GameWorld`.

The project is structured well enough to expand, but it would benefit from more modular enemy and weapon behavior.

## Did you finish your game?

I consider the game to have reached a playable and functional version of its intended scope. The main gameplay loop is implemented:

1. Start a mission at the camp.
2. Explore the surrounding area.
3. Search buildings for survivors, recruits, and supplies.
4. Fight zombies and manage the team.
5. Return to and defend the camp.
6. Survive the holdout and attempt extraction.
7. Progress to another mission with additional difficulty and upgrades.

The project also includes additional systems beyond the basic gameplay loop, such as random events, perks, power-ups, multiple zombie types, recruitable allies, and camp defenses.

**Scope compared to the proposal and allotted time:**

The project grew beyond a basic zombie shooter. I added systems that make the game feel more like a survival and progression game. This made the project more interesting, but it also increased development time and created additional debugging work.

I had to prioritize getting the main gameplay systems working before spending as much time on polish.

**What is left to do?**

If development continued, I would prioritize:

- Adding sound effects and music.
- Improving menus and transitions between missions.
- Adding more enemy types and behaviors.
- Improving the visual feedback for combat and damage.
- Adding automated tests for important gameplay systems.
- Refactoring `GameWorld` and `Character` to reduce their responsibilities.
- Improving balance and testing across longer runs.

**If I could redo the proposal, what would I change?**

I would define the core gameplay loop and the required features more strictly at the beginning. I would separate required features from optional additions.

I would also reserve more time for testing, balancing, and polish. It is easy to underestimate how much time is required to make different systems work together reliably.

I would still keep the central camp, survivor rescue, and mission progression ideas because they give the game its identity. However, I would build those core systems first and only add extra features after they were stable.

---

## 9. Overall Reflection

The biggest lesson from this project was how quickly a game can become complicated as new systems are added. A basic shooter can become much more involved once it includes AI, recruitment, building interactions, mission progression, random events, and multiple types of enemies.

Separating systems into different classes helped manage that complexity. However, I also learned that simply creating more classes does not automatically make a project well organized. The classes still need clear responsibilities and manageable dependencies.

I am satisfied with the final result because the game has a complete gameplay loop, progression, replay value, and several interconnected systems. If I continued working on it, I would focus less on adding new features and more on refactoring, testing, balancing, and polish.
