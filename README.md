# SF6 Training Mode Plus

A Street Fighter 6 REFramework.NET plugin that expands Training Mode (and Replays) with extra labbing tools, **integrated directly into SF6's native in-game UI** (Training Pause Menu, Shortcut Settings, and Replay Pause Menus) with full multi-language localization support.

# Installation

Requires:
- [REFramework](https://github.com/praydog/REFramework) and the C# API (REFramework.NET). Currently requires installing a [REFramework-nightly](https://github.com/praydog/REFramework-nightly/releases) build.
- [SF6 Plugin Core](https://github.com/ZGako/SF6-Plugin-Core) (`00_SF6PluginCore.dll`, v1.0+), installed separately.
- [.NET10 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) Required for the C# API to function.

Suggested installation is through [Fluffy Mod Manager](https://www.nexusmods.com/site/mods/818) (or by manually extracting the release files into your Street Fighter 6 game folder).

# Features

The mod is built around independent modules integrated directly into SF6's native menus. It also adds a dedicated **Training Mode +** tab to the Training Pause Menu where you can enable or disable each module live and configure global mod settings (all settings and custom shortcut bindings are saved automatically).

## Training Parameters and Randomizer

Integrated directly into the native Training Mode Pause Menu (extending existing rows with extra precision, submenus, and native button prompts), this module gives you finer control over training parameters, exposes values not configurable in the base game, and lets you randomize them (randomization can also be toggled globally from the **Training Mode +** tab).

The following parameters are supported:

- **Health (Vitality Gauge)**: Uses the base game's 1% increments for P1 and P2, extended with an in-game randomizer submenu (enable toggle with lower and upper percentage bounds).
- **Drive Gauge**: Toggle gauge precision directly on the slider between standard **stock increments** (0–6 bars) and **0.1 stock increments** (0.0–6.0 bars). Includes a per-player randomizer submenu with lower and upper bounds in the active precision mode, including **Burnout** values.
- **Super Art Gauge**: Toggle gauge precision directly on the slider between standard **stock increments** (0–3 bars) and **0.01 stock increments** (0.00–3.00 bars, with adjustable step increments). Includes a per-player randomizer submenu with lower and upper bounds matching the active precision mode.
- **Character-Specific (Unique) Gauges**: Dynamically displays controls for the currently loaded characters in the Unique Parameters menu:
  - **Timed installs**: Adds an **Initial Timer Value** slider (when set to Activate) so installs can start at any remaining duration rather than only max, plus randomization with configurable **Activation Probability (%)** and timer lower/upper bounds.
  - **Powerups**: Randomization with configurable **Activation Probability (%)**.
  - **Stock/resource gauges**: Randomization with configurable lower/upper stock bounds.
- **Positioning**:
  - **Player Side**: Extends the native Side option with a randomizer submenu to randomize P1/P2 side.
  - **Screen Position**: Extends the native Screen Position spinner (ordered Left to Right) with additional presets (**Left**, **Left (17%)**, **Center-Left (33%)**, **Center**, **Center-Right (67%)**, **Right (83%)**, **Right**) and a **Custom Position** option in units, plus a randomizer submenu supporting both **Preset** and **Units** bound modes.
  - **Relative Position**: Adds a native **Relative Position** option to set starting character distance regardless of screen position, with character-width-aware presets (**Point Blank**, **Close Range**, **Mid Range**, **Far Range**, **Throw Tech Distance**, **Roundstart Distance**, **Zoning Range**, **Max Range**) and a **Custom Distance** option in units, plus a randomizer submenu supporting both **Preset** and **Units** bound modes.
  - **Directional Reset Shortcut Behavior**: Keeps your chosen relative distance when using directional reset shortcuts; includes an optional **Double-Press Shortcut Reset** setting in the **Training Mode +** tab so pressing the same directional reset twice lets the game's default positioning take over.
- **Random Block Chance**: Extends the dummy's **Block -> Random** setting with an in-game submenu to customize the random block probability from **0% to 100%**.

### Using the Randomizer

Normal training mode resets do not re-randomize, allowing you to repeat and refine a generated situation. To randomize and reset:

- Use the **"Restart Battle and Randomize"** button added directly to the Training Pause Menu (Environment tab).
- Or bind the native **"Restart Battle and Randomize"** shortcut inside SF6's own **Shortcut Settings** menu (supports gamepad, keyboard, and Function modifier).
  My personal suggestion is to bind this to something like `FUNC + [your current refresh bind]` to keep your reset muscle memory and treat it like a modifier.

## Game Speed Plus

Integrated directly into SF6's native **Environment -> Game Speed** selector in the Training Pause Menu.

- Expands supported game speeds from **50% to 150%** in **10% increments** (alongside Pause and Standard 100%).
- Adds a quick **Restore to Standard** input guide action to jump straight back to 100% speed.

## Hitbox Viewer

Real-time collision box overlay (a C# port of [LL's Hitbox Viewer](https://github.com/LL5271/SF6Mods)), integrated into SF6's native UI and available in both **Training Mode** and **Replays / Replay Takeover**.

- **In-Game UI**: Adds **Hitbox Display** (`Off`, `P1`, `P2`, `P1/P2`) and **Hitbox Preset** (`Default`, `Outline`, `Custom`) directly to the **Screen Display Settings** tab in Training Mode and the Display Settings tab of both Watch Replay and Replay Takeover pause menus, plus a rebindable **"Toggle Hitbox Display"** shortcut in SF6's native **Shortcut Settings**.
- **Displayed Elements**: Hitboxes, hurtboxes (with invulnerability coloring), pushboxes, throwboxes, throw hurtboxes, proximity boxes, clashboxes, unique boxes, optional **Hitbox Ticks** (max strike range indicator), **Properties Text** (hit/hurt flags such as Standing/Crouching/Airborne, Combo Only, and invulnerability/intangibility), and **Position Marker** (with optional Wall Splat range coloring).
- **Advanced Visual Customization**: Per-player (or synced P1 & P2) visibility toggles and opacity sliders for every overlay element are available in the REFramework menu under **Hitbox Viewer**.

# Suggested Usages

## Conversion and "Lethal" Training

Set up a standard "neutral" drill with enough options to push your mental stack. For example:

| Recording | Probability |
| :--- | :--- |
| Move left 8F | `5` |
| Move right 8F | `5` |
| Jump-in | `1–2` |
| `2MK` / `2MP` | `2–3` |
| Drive Rush button | `2–3` |
| Drive Impact | `1` |
| Character-specific gimmick *(Cammy Hooligan, Kimberly OD TP, etc.)* | As needed |
| Fireball | As needed |

**How to run the drill:**

1. Enable the randomizer on whichever parameters you want to practice (for example, limit HP bounds to lower values to practice recognizing kill ranges).
2. Trigger a randomized reset and run through the drill.
3. Whenever you land a hit (whiff punish, Drive Rush check, anti-air, etc.), aim for the optimal route (kill, best oki, or resource conservation).
4. If you aren't confident in your solution, use a **normal reset** (without randomizing) to retry the exact same situation and optimize your combo or decision.

## Health, Drive Impact, and Super Awareness

While you can combine this with the neutral drill above, it helps to isolate these scenarios first so you don't overload your mental stack.

Common in-match situations that catch players off guard:

- Counter-DI'ing without enough HP to survive the armor absorb
- Counter-DI'ing with less than 1 Drive bar remaining
- DI'ing a move like Luke's Heavy Charged Knuckle while he has SA3 stocked, eating a huge punish
- Canceling a button via Drive Rush Cancel into a DI, burning yourself out and losing the ability to counter-DI
- Blocking or pressing a button into an opponent's DI that burns you out, leading to a wall-splat stun

Many of these situations have clear counterplay (chiefly Perfect Parry), but they require real-time awareness of the gauges, especially against uncommon matchups that are hard to grind through raw match experience alone.

**How to build that awareness:**

1. Set the randomizer to tight ranges around the key threshold values.
2. Start with a single variable (e.g., low vs. high HP when reacting to DI), then layer more options onto your mental stack (such as combining low/high HP with low/high Drive).
3. Once comfortable, fold these randomized parameters into the neutral drill above.

## Hitconfirms

By default, SF6's Random Block setting is locked at 50%, making hits and blocks equally likely. The problem with 50% is that it makes it easy to fall into autopilot: you can guess or react loosely and still get rewarded half the time by luck, which hides sloppy confirms.

With the **Random Block Chance** setting, you can push the block rate higher (for example, 70% to 85%) to train hitconfirming properly:

- **Prioritize 0% false positives first**: In real matches, canceling into an unsafe special on block (a false positive) is usually far more punishing than missing a confirm and staying safe (a false negative). Training yourself to never pull the trigger on block should be the primary goal, with confirming every hit coming second.
- **Break the coin-flip habit**: When the dummy blocks most of the time, defaulting to "cancel anyway" stops working. You are forced to wait and genuinely react to the hit rather than relying on anticipation or luck.
- **Match real-game pacing**: Opponents block far more often than they get hit cleanly in neutral, so a higher block rate also mirrors real match expectations more closely.

**How to run the drill:**

1. Set the dummy's Block option to **Random** and open the **Random Block Chance** submenu to raise the block rate (e.g., 75% or 80%).
2. Practice your target confirm (single-hit confirm, two-hit string, counter-hit confirm, etc.) and aim for **zero cancels on block**. Once you can consistently avoid false positives, work on tightening your reaction speed so you convert more of the hits.
3. As a cherry on top, combine this with **randomized HP, Drive, or Super gauges** (or fold it into your conversion training) so that when you do get the confirm, you also have to pick the right route for the current resources and kill range.

## Anything Really

The examples above are only a starting point, so don't let them limit what you experiment with. Introducing controlled randomness while labbing both your own character's options and counterplay to your opponent's kit goes a long way toward making your gameplay more adaptable in real matches.

Have fun labbing!

# Credits & Thanks

- **[LL (LL5271)](https://github.com/LL5271/SF6Mods)**: Original SF6 Hitbox Viewer that this mod's Hitbox Viewer module was ported from.
- **[Wael3rd](https://github.com/Wael3rd)**: Help with many discoveries during development.
- **[praydog](https://github.com/praydog/REFramework)**: Creating REFramework and its C# API.
