# Joseon — Game Design Document (GDD)

**Version:** 0.1  
**Engine:** Unity  
**Language:** C#  
**Primary Platform:** PC / Steam  
**Release Model:** Steam Early Access  
**Genre:** 2D Top-down Survivor-like / Action Roguelite  
**Primary Reference:** Vampire Survivors  
**Target Audience:** Global Steam players  
**Localization:** Korean / English  
**Visual Style:** 2D pixel art or lightweight stylized graphics  
**Tone:** Serious historical framing + moderately casual gameplay presentation  

---

# 0. Codex Usage Notes

This is the original v0.1 planning baseline, retained for reference. The current implementation and later user-confirmed revisions are consolidated in [the current production design](Joseon_Production_Design_v0.1.md), updated 2026-10-19. Original TBDs and proposed systems below are not claims that those features are currently implemented.

## Rules for implementation
- Do not invent unconfirmed game systems without marking them as TBD.
- Prefer reusable, data-driven systems over hardcoded content.
- Keep the core gameplay close to the structure of Vampire Survivors.
- The main differentiation is the Joseon historical theme, historical chapter structure, Korean weapons/culture, and special stages.
- Build systems so later chapters, enemies, weapons, passives, bosses, collectibles, and special modes can be added without large rewrites.
- Prioritize maintainability, extensibility, and performance.
- PC/Steam is the primary target.
- Mobile-specific systems such as rewarded ads are out of scope for the initial version.
- Any historical facts used in narration or content should be researched and verified before final release.

---

# 1. High Concept

A 2D top-down survivor-like game set around major historical events surrounding the founding and history of Joseon.

The player controls a Joseon-era soldier who:
1. Moves manually.
2. Attacks automatically with equipped weapons.
3. Defeats large numbers of enemies.
4. Collects dropped EXP orbs.
5. Levels up.
6. Chooses 1 of 3 upgrades.
7. Builds a set of weapons and passives.
8. Evolves weapons by meeting weapon + passive conditions.
9. Survives timed enemy waves.
10. Defeats minibosses and a stage boss.
11. Earns currency and collectibles.
12. Uses meta progression between runs.

The project intentionally starts from the proven gameplay structure of Vampire Survivors and adds a Joseon historical identity.

---

# 2. Project Goals

This is not intended to remain a portfolio prototype.

The target is:

**Develop → Release on Steam Early Access → Gather player feedback → Patch → Balance → Add chapters/content → Operate the game**

Portfolio value should come from demonstrating:
- Unity production experience
- Scalable code architecture
- Large enemy-count optimization
- Object pooling
- Data-driven design
- Weapon/passive/evolution systems
- Enemy behavior systems
- Boss behavior
- Save/load
- Localization
- Steam release
- Early Access operation
- Live patching and updates

---

# 3. Core Design Philosophy

## 3.1 Follow the Vampire Survivors core loop

The project should preserve the basic survivor-like loop:

- Movement-focused control
- Automatic attacks
- Large enemy swarms
- EXP drops
- Level-up choices
- Multiple simultaneous weapons
- Passive items
- Weapon evolution
- Time-based enemy waves
- Minibosses
- Bosses
- Meta progression

## 3.2 Historical theme, not historical simulation

Historical events, people, weapons, and broad context should be treated seriously.

Gameplay may exaggerate effects for fun.

Recommended content balance:
- 70–80% historically grounded weapons/items
- 20–30% humorous or exaggerated elements

Example:
- Sword: historically grounded
- Spear: historically grounded
- Bow: historically grounded
- Matchlock: historically grounded
- Hwacha / explosives: historically grounded
- Garlic-based evolved area attack: exaggerated/comedic

## 3.3 Serious history, casual game feel

Historical framing:
- Relatively serious
- Short narration
- Avoid turning major events into pure comedy

Gameplay:
- Fast
- Readable
- Visually exaggerated
- Some humorous evolved weapons/items allowed

---

# 4. Platform

## Primary
PC / Steam

## Controls
Primary control:
- WASD movement

Future-compatible:
- Gamepad

## Not initial priority
- Mobile release
- Rewarded ads
- Touch control

---

# 5. Release Strategy

## Steam Early Access

Do not wait until every planned historical chapter is finished.

Release once:
- Core combat is polished
- Meta progression exists
- Several chapters are playable
- Save/load is stable
- Korean/English localization exists
- Basic Steam-ready settings are implemented

Post-release:
- Add historical chapters
- Balance based on feedback
- Fix bugs
- Expand weapon/passive pool
- Add special stages
- Add cosmetics
- Add harder modes later

---

# 6. Historical Chapter Roadmap

## Tutorial
### Battle of Hwangsan (1380)
Single tutorial stage.

Purpose:
- Introduce controls
- Introduce automatic attacks
- Introduce EXP
- Introduce level-ups
- Let the player briefly experience a stronger-than-normal character/build
- Give an immediate feeling of late-run power

The tutorial should feel like a powerful preview before the player begins normal progression.

## Main Chapters

### Chapter 1
Wihwado Retreat

### Chapter 2
First Strife of Princes

### Chapter 3
Gyeyu Coup

### Chapter 4
Imjin War

### Chapter 5
Jeongyu War

### Chapter 6
Manchu Invasion of Korea / Byeongja Horan

Not every chapter must ship in the first Early Access build.

---

# 7. Chapter Structure

Default:
- 1 chapter = 5 stages

Example:
- 1-1
- 1-2
- 1-3
- 1-4
- 1-5

General structure:
- Stages 1–4: normal survival stages
- Stage 5: boss stage or special chapter climax

Special stages are allowed but are designed later.

---

# 8. Historical Narration

Avoid long cutscenes.

Narration should be short and unobtrusive.

Recommended:
- Stage 1 start: short historical context
- Stage 5 start: key situation
- Stage 5 clear: short historical result

Target length:
- ~2–4 sentences

Localization:
- Korean
- English

---

# 9. Special Stage Policy

Special stages are allowed but are not fully designed yet.

Known ideas:

## Gyeyu Coup
Possible concept:
- Protect Danjong

## Imjin War
Planned concept:
- Naval battle

## Jeongyu War
Possible:
- Expanded naval content

## Byeongja Horan
Possible:
- Special defensive scenario

Status:
**TBD — Detailed mechanics will be designed later.**

---

# 10. Core Run Flow

Main Menu  
→ Stage Select  
→ Character Select  
→ Enter Stage  
→ Start at Lv.1  
→ Enemy waves begin  
→ Automatic attacks  
→ Defeat enemies  
→ EXP orbs drop  
→ Player collects EXP  
→ Level up  
→ Choose 1 of 3 upgrades  
→ Build weapons/passives  
→ 3:00 Miniboss  
→ Reward chest  
→ 6:00 Miniboss  
→ Reward chest  
→ 10:00 Main Boss  
→ Defeat boss  
→ Stage Clear  
→ Receive currency / possible collectible  
→ Meta progression  
→ Next stage

---

# 11. Player Controls

## Direct player input
Movement only.

No regular attack button.

## Facing direction
- Player facing direction follows movement direction.
- When stopped, retain the last facing direction.
- No automatic aim correction for directional weapons.

---

# 12. Automatic Attack System

All weapons attack automatically.

Each weapon may use a different attack pattern.

Examples:

### Sword
Front arc melee attack

### Spear
Long forward linear thrust / piercing attack

### Bow
Forward projectile attack

### Matchlock
Slow but powerful forward ranged shot

### Coin
Orbiting weapon around the player

### Fire area weapon
Creates damaging ground area

### Explosive weapon
Thrown projectile + explosion

### Hwacha
Multi-projectile attack

Important:
Not every weapon must use the same targeting method.

The weapon's attack behavior is part of its identity.

---

# 13. Starting Characters

Initial basic characters: 4

---

## 13.1 Swordsman

Unlock:
- Available from the start

Starting weapon:
- Sword

Starting passive:
- 1 passive item
- Exact passive TBD

Character growth theme:
- Attack power

---

## 13.2 Spearman

Unlock:
- Currency purchase

Starting weapon:
- Spear

Starting passive:
- 1 passive item
- Exact passive TBD

Character growth theme:
- Attack area / range

---

## 13.3 Archer

Unlock:
- Currency purchase
- More expensive than Spearman

Starting weapon:
- Bow

Starting passive:
- 1 passive item
- Exact passive TBD

Character growth theme:
- Projectile-related stat

---

## 13.4 Gunner / Firearm Soldier

Unlock:
- Automatically unlocked at a specific historical progression point
- Candidate: entry into the Imjin War chapter

Starting weapon:
- Matchlock

Starting passive:
- 1 passive item
- Exact passive TBD

Character growth theme:
- Attack interval / firepower

---

# 14. Character Growth

No separate permanent “unique passive” system is needed.

Each character has one growth identity.

Every 5 character levels, the character automatically receives an additional bonus based on that identity.

Example:
- Lv.5 bonus
- Lv.10 bonus
- Lv.15 bonus
- Lv.20 bonus
- etc.

Examples:
- Swordsman: attack power growth
- Spearman: area/range growth
- Archer: projectile stat growth
- Gunner: attack interval or damage growth

Exact values:
**TBD**

There is no need to define a hard maximum character level for a run.

---

# 15. Run Reset Rules

Each stage is an independent run.

At stage start:
- Character Lv.1
- Starting weapon Lv.1
- Starting passive Lv.1
- Previous run weapons removed
- Previous run passives removed
- Previous run weapon evolutions removed

Persistent:
- Account upgrades
- Collectible bonuses
- Unlocked characters
- Stage progression
- Currency
- Settings

---

# 16. Equipment Slots

## Weapons
Maximum:
**5**

At run start:
- 1 slot occupied by starting weapon
- 4 additional weapon slots available

## Passives
Maximum:
**5**

At run start:
- 1 slot occupied by starting passive
- 4 additional passive slots available

---

# 17. Passive System

Passives affect the entire build.

They are not weapon-exclusive upgrade materials.

Examples of passive effects:
- Attack power
- Area
- Attack cooldown
- Projectile speed
- Movement speed
- Pickup radius
- Other general combat stats

At the same time, a passive may act as the evolution requirement for a specific weapon.

Example concept:
Sword + Attack Power Passive → Evolved Sword

Exact mappings:
**TBD**

---

# 18. Level-Up System

Enemies drop EXP orbs.

Player moves near an EXP orb.

Orb is pulled into the player within pickup radius.

EXP reaches threshold.

Level up occurs.

Game pauses.

Three upgrade cards/options appear.

Player chooses one.

Combat resumes.

---

# 19. Level-Up Choice Pool

Possible choices:
- New weapon
- Upgrade owned weapon
- New passive
- Upgrade owned passive
- Weapon evolution when eligible

Rules:
- If 5 weapon slots are full, no new weapon options
- If 5 passive slots are full, no new passive options
- Maxed items should not appear as normal upgrades
- Eligible evolutions may appear as choices

Reroll / skip / banish:
**TBD / Later**

---

# 20. Weapon Evolution

Initial version:
- One evolution per weapon
- No branching evolution tree

Concept:
Weapon reaches required level  
+  
Assigned passive reaches required level  
→  
Evolution condition is satisfied  
→  
On a later level-up, evolved weapon may appear  
→  
Player chooses evolution  
→  
Weapon changes into its final evolved form

Example:
Sword Lv.3  
+ Attack Passive Lv.3  
→ Evolved Sword becomes available

Initial target rule:
- Weapon Lv.3
- Passive Lv.3

Exact level requirements may change during balancing.

A weapon evolves only once per run.

No second evolution stage in the initial design.

---

# 21. Weapon Design Direction

Most weapons should come from historical weapons, military technology, or recognizable Joseon-era objects.

Current weapon candidates:
- Sword
- Spear
- Bow
- Matchlock
- Cannon/artillery-related weapon
- Bigyeokjincheolloe
- Hwacha
- Coins
- Fire area weapon
- Other historical or cultural items

Exact launch weapon list:
**TBD**

---

# 22. Humorous Evolution Direction

Humorous content is better used as a reward/evolution rather than dominating basic equipment.

Example concept:

Normal fire-area weapon  
→ Upgrade  
→ Upgrade  
→ Evolution  
→ Garlic-themed powerful damage zone

This preserves historical tone early and provides surprise/comedy later in a run.

---

# 23. Coin Weapon

Concept:
Coins orbit around the player.

Possible upgrade parameters:
- Number of coins
- Damage
- Orbit radius
- Orbit speed
- Size
- Duration behavior if needed

Evolution idea:
- Multiple rings / denser orbit pattern

Exact design:
**TBD**

---

# 24. Horse / Mounted State

Do not create cavalry as a basic separate character.

Instead, riding a horse is a late-stage movement-speed growth reward available to any character.

Possible condition:
Movement-speed passive reaches a high or maximum level.

Result:
- Character sprite changes to mounted version
- Movement speed increases or movement feel changes
- Other small bonus possible

Exact condition/effect:
**TBD**

---

# 25. EXP Orbs

Enemies drop EXP objects.

Player must collect them.

Different EXP values are distinguished by color.

Example tiers:
- Low
- Medium
- High

Later chapters and stronger enemies should increasingly drop higher-value EXP orbs.

Exact colors/values:
**TBD**

---

# 26. Field Drops

Current planned field drops:

## Healing
Restores player HP.

## EXP Magnet
Pulls all/current-map EXP orbs toward the player.

## Currency
Persistent meta currency.

## Collectible
Low-probability collectible drop.

Exact drop rates:
**TBD**

---

# 27. Stage Timing

Default 10-minute stage structure:

## 0:00–3:00
Early wave

## 3:00
Miniboss #1

## 3:00–6:00
Mid wave

## 6:00
Miniboss #2

## 6:00–10:00
Late wave

## 10:00
Main boss appears

Stage ends when the main boss is defeated.

Some normal stages may be shorter:
- ~5–10 minutes

Special stages may use different timing.

---

# 28. Minibosses

Minibosses appear at fixed stage times.

Default:
- 3:00
- 6:00

Miniboss characteristics:
- Stronger than normal enemies
- Simpler than main bosses
- Distinct visual presence
- Drops reward chest on defeat

---

# 29. Reward Chest

Miniboss drops a chest.

Chest upgrades one or more currently owned weapons/passives.

Default:
- Usually 1 upgrade

Lucky results:
- Multiple upgrades at once

Possible reward tiers:
- 1 upgrade
- 2–3 upgrades
- Very rare higher multi-upgrade result

Exact probabilities:
**TBD**

Important:
Weapon evolution does NOT depend on chests in the current design.
Evolution is triggered through level-up selection after meeting conditions.

---

# 30. Luck Stat

Luck should affect only two systems initially:

1. Probability of multi-upgrade chest results
2. Collectible drop/reward probability

Luck should NOT affect:
- Healing drop rate
- Currency drop rate

This keeps the stat simple.

---

# 31. Enemy Design

Enemies must feel different by troop type.

Do not create enemies that only differ in HP/sprite.

Possible troop behaviors:

## Infantry
Directly chase player.

## Spearman
Approach to attack distance and perform longer melee attack.

## Archer
Ranged attacks.

## Matchlock Soldier
Slow attack preparation / reload, powerful shot.

## Cavalry
Fast movement and/or charge.

## Elite Soldier
Higher stats and stronger behavior.

Exact enemy lists vary by chapter.

---

# 32. Difficulty Scaling

Difficulty increases on two axes.

## 32.1 Within a stage
As time passes:
- More enemies
- Denser waves
- Stronger troop types
- More ranged threats
- Elite enemies appear

## 32.2 Across chapters
Later chapters:
- Higher base enemy HP
- Higher base damage
- More dangerous troop compositions
- Stronger bosses
- More high-value EXP drops

Do not rely only on HP inflation.

---

# 33. Main Bosses

Default boss stage:
- Survive/fight through ~10-minute stage
- Boss appears at 10:00
- Defeat boss
- Stage immediately clears

Bosses may include:
- Generic commander
- Elite officer
- Special troop type
- Historical figure
- Scenario-specific boss

Not every boss should be a real historical person.

Historical figures should be used selectively when meaningful.

---

# 34. Historical Special Characters

Famous historical figures are not part of the normal basic roster.

They can become temporarily selectable in related special stages.

Example:
- Yi Sun-sin

Goal:
Make historical-character appearances feel special.

They do not need to become permanently playable by default.

---

# 35. Naval Battle Concept

Imjin War chapter-final special content, stage 4-5.

Reuse the normal survivor-like framework as much as possible.

Detailed design: [Naval Stage Design v0.1](Joseon_Naval_Stage_Design_v0.1.md).
The naval-specific data, ship artwork, combat, sea terrain and UI are implemented in the prototype. Direct gameplay validation remains separate.

## Commander

Start with the stage-exclusive Yi Sun-sin. The controlled in-game unit is his ship.

## Player unit

Panokseon

## Enemies

Japanese ships

## Control

Movement only

## Attacks

Automatic

## Level-up system

Reuse normal leveling framework

## Weapon pool

Naval-only weapons and passives. Land weapons and evolutions are excluded.

Start with Hyeonja Chongtong, Deck Archers and Joran-hwan Scatter Fire, all at Lv1.
Accepting the Geobukseon evolution guarantees Dragon Mouth Flame at Lv1 in a dedicated ship weapon slot.

---

# 36. Naval Progression

Unlike normal stages, the naval stage begins with the three main weapons already equipped.

Level-up focuses more heavily on ship passives/upgrades.

The five naval passives start unowned:

- Hull Reinforcement
- Firepower
- Reload
- Rower Training
- Range

All five must reach Lv3 or higher within the current run to enable ship evolution.
Weapon levels and permanent account upgrade levels are not extra evolution requirements.

---

# 37. Turtle Ship Evolution

Panokseon can evolve into Geobukseon when ALL five naval passive conditions are met.

Required combination:

Hull Reinforcement Lv3+ AND Firepower Lv3+ AND Reload Lv3+ AND Rower Training Lv3+ AND Range Lv3+.

The first eligible normal level-up guarantees the evolution offer once; subsequent offers are random if declined.
Transformation occurs only when the player selects the evolution, not automatically on eligibility.

Transformation should change more than stats.

Ship evolution preserves equipment levels and adds damage reduction, dual broadside fire, wider arrow spread and small scatter-shot knockback.

Dragon Mouth Flame Lv1 is automatically and unconditionally granted on accepted evolution.
Reserve a separate ship-integrated weapon slot so ordinary slot capacity cannot block this grant.
It fires from the actual dragon mouth toward the bow, without a persistent water fire trail.
The initial design proposes fixed Lv1 operation with naval passive scaling; further weapon ranks require a separate decision.

No duplicate transformation or flame grant is allowed. Revival preserves the evolved ship and weapon.
Numerical tuning, oar-frame correction and historical/gameplay distinctions are specified in the linked naval design.

---

# 38. Death and Revival

When HP reaches 0:
- Stage fails unless revival is used

Player may revive:
- Maximum 1 time per stage
- Spend standard currency

After the single revive is used:
- Next death = stage failure

Mobile rewarded-ad revive:
- Future possibility only
- Not part of initial Steam version

---

# 39. Standard Currency

Use one standard gameplay currency.

Working theme:
**Yeopjeon / coin**

Used for:
- Character unlocks
- Account upgrades
- Revival
- Possible future non-premium systems

Avoid unnecessary multiple standard currencies.

---

# 40. Premium / Cosmetic Economy

Future feature.

If paid cosmetics are introduced:
- Use separate premium currency or Steam DLC/direct purchase
- Do not mix premium currency with gameplay progression
- Prefer cosmetics without stat advantages

Possible cosmetic themes:
- Sasin / grim-reaper-inspired
- Jeoseung-saja-inspired
- Dokkaebi-inspired
- Gumiho motifs
- Royal clothing
- Royal guard
- Traditional armor
- Gat / dopo
- Korean folklore

Not required for initial Early Access.

---

# 41. Meta Account Upgrades

Standard currency can permanently upgrade account-wide stats.

Initial categories:

1. Max HP
2. Attack
3. Defense
4. Movement Speed
5. EXP Gain
6. Pickup Radius
7. Currency Gain
8. Luck

Maximum:
**10 levels per category**

Upgrade cost:
- Increases with each level

Exact cost curve:
**TBD**

---

# 42. Collectibles

Collectibles are based on Korean history/culture.

Possible themes:
- National treasures
- Treasures
- Historical artifacts
- Traditional objects
- Cultural heritage motifs

Important:
Whether real official artifact numbering/names are used exactly must be reviewed later.

---

# 43. Collectible Effects

Collectibles are primarily collection/long-term progression content.

They provide very small permanent stat bonuses.

Example:
- Attack +0.1%
- HP +0.1%
- Movement Speed +0.1%

Collectibles must not become mandatory for basic progression.

---

# 44. Collectible Acquisition

Three possible acquisition routes:

## Stage Clear Random Reward
After clearing a stage:
- May receive no collectible
- May receive one
- May receive multiple

## Chapter Boss Reward
Stage 5 / chapter boss may guarantee a representative collectible.

## Field Drop
Low-probability direct pickup during gameplay.

Exact probabilities:
**TBD**

---

# 45. Early Access Endgame

No complex endgame mode required for initial Early Access.

After clearing available content, players can:
- Replay stages
- Farm currency
- Complete account upgrades
- Collect artifacts
- Experiment with builds
- Unlock characters

Future modes:
- Hard Mode
- Endless Mode
- Challenge Mode
- Special-rule stages

---

# 46. Main Menu

Initial candidate structure:

- Deploy / Play
- Character
- Upgrade
- Collection
- Settings
- Quit

Future:
- Cosmetics
- Challenges
- Achievements
- DLC

---

# 47. Stage Select

Do not require a historical timeline UI.

Use simple chapter/stage numbering.

Example:

Chapter 1  
1-1  
1-2  
1-3  
1-4  
1-5

Historical context comes mainly from narration.

---

# 48. UI Direction

Use a modern, readable game UI.

Joseon/Korean identity should appear as visual accents rather than reduce readability.

Possible accents:
- Hanji texture
- Ink-line motifs
- Traditional patterns
- Wood-frame details
- Traditional color inspiration

Readability takes priority.

---

# 49. In-Game HUD

Required:
- HP
- EXP bar
- Current level
- Stage timer
- Currency
- 5 weapon slots
- 5 passive slots

Contextual:
- Boss HP
- Miniboss HP
- Special-stage objective

---

# 50. Art Direction

Camera:
- Traditional top-down 2D

Style:
- Pixel art or lightweight stylized 2D

Priorities:
- Readable enemies in crowds
- Clear troop-type silhouettes
- Clear weapon ranges/effects
- Effects must not hide gameplay
- Large enemy counts must remain visually understandable

---

# 51. Presentation

Combat should feel satisfying and exaggerated.

Possible presentation tools:
- Knockback
- Hit flash
- Damage numbers
- Critical hit presentation
- Evolution effects
- Boss entrance
- Horse transformation
- Turtle ship transformation

Avoid excessive visual clutter.

---

# 52. Audio Direction

Detailed audio design is TBD.

General direction:
- Modern game soundtrack with Korean/traditional influence
- Clear weapon differentiation
- Strong feedback for:
  - Sword
  - Spear
  - Bow
  - Matchlock
  - Cannon
  - Explosions
  - Boss events
  - Evolution

---

# 53. Localization

Minimum:
- Korean
- English

The global audience is a primary target.

---

# 54. Naming / Romanization Policy

Preserve Korean historical/cultural names where useful instead of over-translating.

Examples:
- Joseon
- Hwacha
- Panokseon
- Geobukseon

Add English explanatory text when useful.

Example:
**Hwacha — Korean Multiple Rocket Launcher**

Exact localization style guide:
**TBD**

---

# 55. Save Data

Persistent data should include:
- Chapter progression
- Cleared stages
- Character unlocks
- Standard currency
- Meta-upgrade levels
- Collectibles
- Settings
- Language
- Future cosmetic ownership

Mid-run saving:
**TBD**

Save system must be versionable and resilient to Early Access updates.

---

# 56. Unity Technical Direction

Prefer data-driven systems.

Avoid hardcoding content into gameplay logic.

Recommended content data objects:
- CharacterData
- WeaponData
- PassiveData
- WeaponEvolutionData
- EnemyData
- BossData
- StageData
- WaveData
- CollectibleData
- AccountUpgradeData

ScriptableObject is a strong candidate for static content data.

Runtime/save state should be separate from asset definitions.

---

# 57. Weapon Architecture

Use reusable behavior categories rather than unique monolithic scripts for every weapon.

Possible behavior families:
- MeleeArcWeapon
- LinearMeleeWeapon
- StraightProjectileWeapon
- OrbitWeapon
- AreaWeapon
- ExplosiveWeapon
- MultiProjectileWeapon

Common weapon data:
- Damage
- Cooldown
- Range
- Area
- Projectile speed
- Projectile count
- Pierce
- Knockback
- Level
- Evolution requirements

Goal:
Adding a new weapon should mostly involve:
1. Creating data
2. Assigning behavior
3. Creating art/audio/effects
4. Minimal new code unless behavior is genuinely unique

---

# 58. Enemy Architecture

Use common enemy base systems plus behavior/state modules.

Possible behaviors:
- Chase
- KeepDistance
- MeleeAttack
- Shoot
- Reload
- Charge
- Cooldown
- Retreat
- Summon

Do not write an unrelated complete controller for every enemy unless necessary.

---

# 59. Wave / Stage Architecture

Stage definitions should be data-driven.

StageData should be able to define:
- Duration
- Enemy waves by time
- Spawn density
- Miniboss times
- Miniboss IDs
- Boss spawn time
- Boss ID
- Background
- Chapter
- Stage number
- Narration references
- Special-stage type if any

Special stages may use custom controllers while reusing common systems.

---

# 60. Object Pooling

Required for high-frequency runtime objects.

Pool:
- Enemies
- Projectiles
- EXP orbs
- Damage numbers
- Hit effects
- Drop items
- Some weapon effects

Avoid constant Instantiate/Destroy during combat.

---

# 61. Performance Priorities

Important profiling targets:
- CPU
- GC allocations
- Physics
- Rendering
- Spawn/update loops
- Projectile count
- Enemy count
- Object pools

The game should remain stable with large enemy swarms.

Exact performance targets:
**TBD after prototype profiling**

---

# 62. Development Roadmap

## Phase 1 — Prototype
Implement:
- Player movement
- Facing direction
- Camera
- Sword auto attack
- Basic enemy chase
- Enemy spawn
- Enemy death
- EXP orb
- EXP gain
- Level-up
- 3-choice upgrade UI

Goal:
Validate the core loop.

## Phase 2 — Core Combat
Implement:
- Multiple weapon behaviors
- Passive system
- 5 weapon / 5 passive slots
- Weapon upgrades
- Weapon evolution
- Time-based waves
- Multiple enemy troop types
- Miniboss
- Reward chest
- Main boss

## Phase 3 — Meta Progression
Implement:
- Standard currency
- Account upgrades
- Character unlocks
- 1-time revival
- Collectibles
- Save/load

## Phase 4 — Content
Implement:
- Hwangsan tutorial
- Wihwado Retreat
- First Strife of Princes
- Gyeyu Coup
- Narration
- Chapter-specific enemies
- Bosses

## Phase 5 — Steam Preparation
Implement:
- Settings
- Korean/English localization
- Resolution
- Window/fullscreen
- Audio controls
- Key remapping as needed
- Gamepad-ready input
- Stable save migration
- Optimization
- QA
- Steam build pipeline

## Phase 6 — Early Access
- Release
- Monitor player feedback
- Bug fixes
- Balance patches
- Patch notes
- User review analysis

## Phase 7 — Major Updates
Add:
- Imjin War
- Yi Sun-sin
- Naval battle
- Panokseon
- Geobukseon
- Jeongyu War
- Byeongja Horan

---

# 63. Early Access Operations Metrics

Useful metrics to observe manually or via analytics if implemented:
- Character pick rate
- Weapon pick rate
- Passive pick rate
- Evolution completion rate
- Stage clear/fail rate
- Boss death rate
- Average stage duration
- Currency acquisition rate
- Upgrade progression speed
- Collectible acquisition rate
- Build diversity
- Player reviews
- Bug reports

Analytics integration itself:
**TBD**

---

# 64. Portfolio Presentation Goals

The final portfolio should not only show gameplay footage.

Document and demonstrate:

## Architecture
- Data-driven design
- ScriptableObject usage
- Modular systems

## Performance
- Object pooling
- Large enemy-count optimization
- Profiler screenshots/results

## Combat
- Multiple weapon behavior types
- Automatic attack framework

## Enemy AI / Behavior
- Melee
- Ranged
- Distance management
- Charge
- Boss state logic

## Progression
- Level-up
- 3-choice upgrade
- Weapon/passive builds
- Evolution

## Meta
- Currency
- Account upgrades
- Collectibles
- Save system

## Release
- Steam Early Access
- Patch history
- Player feedback
- Bug fixes
- Balance updates
- Major content update

Strong portfolio message:

**Planning → Development → Optimization → Release → Feedback → Patch → Content Update**

---

# 65. Relationship to Vampire Survivors

## Shared structural DNA
- Movement-focused controls
- Automatic attacks
- Enemy swarms
- EXP pickup
- Level-up choices
- Multiple weapons
- Passives
- Weapon evolution
- Timed waves
- Bosses
- Meta progression

## Project-specific identity
- Joseon historical setting
- Historical-event chapters
- Joseon military roles
- Korean historical weapons
- Korean cultural collectibles
- Historical special characters
- Panokseon → Geobukseon evolution
- Movement-speed growth → mounted state
- Historical special stages
- Future folklore/monster content

---

# 66. Confirmed Decisions

These are currently considered confirmed unless explicitly changed later.

- Unity
- PC / Steam first
- Steam Early Access
- Survivor-like structure inspired by Vampire Survivors
- Top-down 2D
- Movement-only direct control
- Automatic attacks
- Character facing follows movement
- 4 initial base characters
- Sword / Spear / Bow / Matchlock as starting weapons
- 5 weapon slots
- 5 passive slots
- Starting weapon occupies a slot
- Starting passive occupies a slot
- 3-choice level-up system
- EXP orbs are physically collected
- Weapon + passive evolution requirements
- One evolution per weapon in initial design
- Character automatic stat growth every 5 levels
- No hard player max level required
- 3-minute miniboss
- 6-minute miniboss
- 10-minute boss for default long stage
- Miniboss chest upgrades owned weapon/passive
- Luck affects chest multi-upgrade and collectible chance
- One standard gameplay currency
- One paid revive maximum per stage
- 8 account-upgrade categories
- 10 account-upgrade levels per category
- Collectibles provide tiny permanent bonuses
- Korean + English
- Historical names should preserve Korean identity where useful
- Historical special characters are stage-specific
- Early Access endgame initially focuses on replay/farming/collection/build experimentation
- Special-stage details postponed
- Stage-specific enemy-composition details postponed

---

# 67. TBD List

Do not treat the following as final.

## Combat
- Exact full weapon list
- Exact passive list
- Exact evolution pairings
- Exact weapon level caps
- Damage values
- Cooldowns
- Range values
- Projectile behavior values
- Critical hit system details

## Characters
- Exact starting passive for each character
- Exact 5-level growth values
- Exact unlock prices
- Exact Gunner auto-unlock point

## Enemies
- Full enemy roster
- Per-chapter troop pools
- Exact stats
- Exact spawn densities
- Exact miniboss roster

## Bosses
- Full boss roster
- Boss attack patterns
- Historical vs generic boss usage per chapter

## Stages
- Exact duration of every stage
- Exact wave composition
- Background details
- Special-stage mechanics

## Economy
- Currency drop amount
- Revival price
- Account-upgrade price curve
- Character price curve

## Collectibles
- Full collectible list
- Exact stat bonuses
- Drop rates
- Duplicate handling
- Exact guaranteed boss collectible policy

## Steam / Live Ops
- Price
- Early Access launch chapter count
- Achievement list
- Steam Cloud
- Analytics
- DLC model
- Cosmetic pricing

## Presentation
- Final art style
- Exact UI layout
- Music direction
- SFX list
- Narration text

---

# 68. Recommended Next Design Tasks

Use this order before implementing too much content.

## 1. Weapon Design
Define:
- Launch weapon list
- Behavior
- Levels
- Evolution
- Required passive

## 2. Passive Design
Define:
- Passive list
- Stat effects
- Levels
- Evolution relationships

## 3. Character Design
Define:
- Starting weapon
- Starting passive
- 5-level growth values
- Unlock conditions

## 4. Enemy Design
Define:
- Core troop archetypes
- Behavior states
- Ranged/melee rules

## 5. Boss Design
Define:
- Generic boss framework
- Pattern system
- Initial chapter bosses

## 6. Meta Design
Define:
- Currency economy
- Upgrade values
- Revival cost
- Collectible rules

## 7. Chapter Design
Define:
- Stage 1–5 enemies
- Stage backgrounds
- Narration
- Bosses
- Special cases

## 8. Technical Design
Define:
- Unity folder structure
- Assembly definitions if used
- Core interfaces/classes
- ScriptableObject schemas
- Save architecture
- Pool architecture
- Wave manager
- Upgrade manager
- Localization structure

---

# 69. One-Sentence Pitch

**A 2D survivor-like where players fight through the history of Joseon while building absurdly powerful combinations of Korean weapons.**

Korean working pitch:

**조선의 역사를 따라 수천의 적을 쓸어버리는 2D 서바이버라이크.**

---

# 70. Final Product Direction

Do not aim to make a more complicated Vampire Survivors.

First:
- Reproduce the clarity and addictive growth loop of the genre.

Then differentiate with:
- Joseon
- Korean historical events
- Korean weapons
- Korean military units
- Historical characters
- Korean cultural collectibles
- Naval warfare
- Turtle ship evolution
- Mounted progression
- Folklore/cosmetic expansions

The project's long-term success criteria are:

1. The core combat is fun.
2. The game can actually ship.
3. The architecture supports updates.
4. Early Access feedback can be acted on quickly.
5. The project demonstrates real-world game development and operation experience.
