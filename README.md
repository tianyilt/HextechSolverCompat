# HextechRunes × CombatSolver Compatibility

## 0.2.250 Windows preview

Install **HextechSolverCompat** in the game's `mods/HextechSolverCompat` folder. Use Steam Workshop for [CombatSolver 1.1.1](https://steamcommunity.com/sharedfiles/filedetails/?id=3790899961), [HextechRunes 0.11.0](https://steamcommunity.com/sharedfiles/filedetails/?id=3747501308), and [RitsuLib 0.6.27](https://steamcommunity.com/sharedfiles/filedetails/?id=3747602295). This preview requires the reviewed Slay the Spire 2 **0.115.0 Windows** binary. The Workshop versions listed here are the reviewed builds. Other dependency builds log a warning and proceed to patch installation. A patch installation failure disables the bridge and rolls back its patches.

### Supported effects

- **Player combat runes** — Arcane Punch, Back to Basics, Big Knife, Blade Waltz, Blank Check, Blunt Force (`BigStrengthRune`), Bloodthirst, Bone Guard, Burning Interest, Can't Touch This, Circle of Death, Clown College, Color Discovery, Core Overload, Corpse Explosion, Corrupted Branch, Deadeye, Deviant Cognition, Draw Your Sword, Duff's Vintage, Dual Wield, Eight-Penny Gate, Eureka, Explosion Art, Fan the Hammer, First Aid Kit, Forgotten Soul, Furious Glare, Galactic Gift, Giant Slayer, Glass Cannon, Growing Stronger, Happy Accident, Hasty Scribble, Heavy Hitter, Held Shot, Hitting Stride, Immortal Bone, Infernal Conduit, Infinite Loop, Jeweled Gauntlet, Kingdom Army, Life Flow, Mad Scientist, Master of Duality, Mind Over Matter, Misery, Mixed Feelings, More Universal Scope, Most Universal Scope, Myriad Swords Return, Nightmare, Ominous Pact, Orb Symbiosis, Parting Shot, Precision Cognition, Rallying Call, Reforged Helmet, Rekindle, Scared Stiff, Shrink Ray, Singularity AI, Summon Forth, Swift and Safe, Tanks' Shield, Tap Dance, Tarot Cloth, Taunt, The More the Merrier, Tri-Prism, Ultimate Refresh, Unbroken Song, Unsealed Throne, Universal Scope, Upgrade: Bodyguard, Upgrade: Brand, Upgrade: Claw, Upgrade: Corrosive Wave, Upgrade: Defend, Upgrade: Feed, Upgrade: Grand Finale, Upgrade: Hang, Upgrade: Heavenly Drill, Upgrade: Jackpot, Upgrade: Misery, Upgrade: My Shinies, Upgrade: Oblivion, Upgrade: Pact's End, Upgrade: Royalties, Upgrade: Soul, Upgrade: Storm, Upgrade: Strike, Upgrade: Venerate, Upgrade: Violent Chord, Upgrade: Whirlwind, and Vampire Crawler.
- **Player runes that resolve before the first combat decision** — Badge Brothers, Beginning and End, Easy Does It, Forbidden Grimoire, Ghost Form, Hard Bones, Keystone Hunter, Monarch's Gaze, Overlord Blood Armor, Startup Routine, Super Brain, Swordsmanship, Symphony of War, Thornmail, Unmovable Mountain, and Wizardly Thinking.
- **Player runes that affect rewards, the loadout, or other room interactions** — All Hail the King, Apotheosis, Attack-Defense Unity, Barbarian Way, Careful Selection, Cross Orb, Dice Maniac, Donation, Double Vision, Extreme Speed, Godslayer, Gold Card Customer, Good Luck, Hattrick, Hundred Refinements, Jinlian's Box, Mirror Reflection, Mobile Home, Nonupeipe's Generosity, Orobas's Blessing, Portable Sleeping Bag, Prismatic Egg, Red Envelope, Ribbit?, Stats!, Stats on Stats!, Stats on Stats on Stats!, Stoke, Tezcatara's Mercy, Vaku's Mockery, and Watch Out, Cupcake.
- **Player Upgrade: Echo Form, Upgrade: Mythic Form, Upgrade: Serpent Form, and Upgrade: Void Form** — the solver simulates single-card first-turn autoplay after setup choices. Plain Void Form batches combine into one autoplay. Other batches with multiple eligible Forms use native setup.
- **Player Solid Time** — the solver captures combat after native first-turn playback of stored Powers. HextechRunes handles removing and storing played Powers from the permanent deck.
- **Player Upgrade: Demon Form and Upgrade: Reaper Form** — the solver imports the resulting powers and card piles after native first-turn autoplay.
- **Player forgers with simulated combat callbacks** — Attack (Silver, Gold, and Prismatic), Block Forger, Prepared Forger, Stars Forger (Silver and Gold), Summon Forger, and Vigor Forger.
- **Player forgers that resolve by combat entry** — Arrow, Artifact (Gold and Prismatic), Buffer, Constitution, Dark Embrace, Dexterity, Disaster, Echo, Fireworks, Flesh, Focus (Gold and Prismatic), Juggernaut, Noxious Fumes, Plating (Silver and Gold), Pocket, Recovery (Silver), Regen, Ritual, Shrink, Slippery, Strength, Thorns, Venom, and Void.
- **Player forgers that resolve at acquisition or rewards** — Ballast, Embers, Fortune, Glam, Life (Silver and Gold), Momentum, Scissors (Silver and Gold), Souls Power, Swift, Vigorous, and Upgrade (Silver and Gold).
- **Enemy Hexes** — All Hail the King, Ancient Wine, Anthony's Bias, Apotheosis, Archmage, Astral Body, Attack-Defense Unity, Back to Basics, Blood Pact, Bloodthirst, Blue Candle Medkit, Blunt Force (`BigStrength`), Brutal Force, Can't Touch This, Cerberus, Charge Up, Clown College, Compensation, Corrupted Branch, Courage of Colossus, Dawnbringer's Resolve, Devil's Dance, Divine Intervention, Duff's Vintage, Dual Wield, Endless Rotation, Enlightenment, Escape Plan, Fan the Hammer, Fey Magic, Final Form, Firebrand, First Aid Kit, Forgotten Soul, Frost Wraith, Giant Slayer, Glass Cannon, Golden Spatula, Goldrend, Goliath, Hand of Baron, Heavy Hitter, I Grip, I Hunger, I Look Closely, Jeweled Gauntlet, Judicator, Light Em Up, Loop, Manipulate Reality, Master of Duality, Mikael's Blessing, Mind Over Matter, Mind to Matter, Mirror Reflection, Miserable Fate, Mountain Soul, Near-Death Feast, Nightstalking, Ominous Pact, Omni Dragon Soul, Pandora's Box, Porcupine, Protective Veil, Protein Shake, Recycle Bin, Red Envelope, Reforged Helmet, Repulsor, Serpent's Fang, Shrink Ray, Singularity AI, Solid Time, Something for Nothing, Soul Eater, Speed Demon, Spin to Win, Stats!, Stats on Stats!, Stats on Stats on Stats, Sturdy, Swift and Safe, Tank Engine, Tanks' Shield, Tezcatara's Mercy, Twilight Veil, Tormentor, Twice Thrice, Unmovable Mountain, Upgrade: Aeonglass, Upgrade: Ancient Statue, Upgrade: Byrdonis, Upgrade: Ceremonial Beast, Upgrade: Chomper, Upgrade: Corrupt Heart, Upgrade: Entomancer, Upgrade: Exoskeleton, Upgrade: Fossil Stalker, Upgrade: Globe Head, Upgrade: Haunted Ship, Upgrade: Infested Prism, Upgrade: Inklet, Upgrade: Kin Priest, Upgrade: Lagavulin Matriarch, Upgrade: Leaf Slime, Upgrade: Living Fog, Upgrade: Mecha Knight, Upgrade: Myte, Upgrade: Owl Magistrate, Upgrade: Phantasmal Gardener, Upgrade: Phrog Parasite, Upgrade: Queen, Upgrade: Scroll of Biting, Upgrade: Shrinker Beetle, Upgrade: Skulking Colony, Upgrade: Soul Fysh, Upgrade: Spiny Toad, Upgrade: Test Subject, Upgrade: The Forgotten, Upgrade: The Lost, Upgrade: Thieving Hopper, Upgrade: Tungsten Rod, Upgrade: Vantom, Upgrade: Vine Shambler, Vampirism, Vitality Surge, Warmog's Spirit, and Zealot.

All active Hextech effects must be supported for a fight to be solved. CombatSolver can handle turn setup choices in supported fights. For other effects, continue the fight manually.
Mikael's Blessing can require manual play when a debuff has an unported removal callback.

The 0.2.29 additions reuse the allowlist and CombatSolver's live importer. The game awaits `BeforeCombatStart` before either a turn-one setup capture or a play-phase capture. The importer reads the resulting HP, Block, power stacks, slots, card piles, and enchantments. Later actions use CombatSolver's vanilla mechanics. Reward and pickup effects still run in the game, and each resulting forger or other model goes through the existing compatibility checks. Pocket Forger is subject to CombatSolver's 12-potion-slot limit.

Pocket Forger is subject to the solver's potion capacity. Third-party forge rewards are checked when the resulting model enters combat.

The 0.2.29 batch has source, Release build, and Steam main-menu startup verification. Live combat verification is pending for the new entries, player Bone Guard, and enemy Upgrade: Inklet. Enemy Blunt Force was already mapped to `BigStrength` in 0.2.28.

Run `dotnet build HextechSolverCompat.csproj -c Release` in the standard Windows Steam installation. Use [local.props.example](local.props.example) for another library location. Install `bin/Release/net9.0/HextechSolverCompat.dll` and `HextechSolverCompat.json` together. The Python packaging tools and `versions.lock.json` below correspond to the historical release.

In 0.2.30, Can't Touch This grants Buffer in the simulated AfterCardPlayed callback based on the effective energy value. Enemy Something for Nothing and Final Form already have simulation hooks. Live verification is pending for all three.

In 0.2.31, Corrupted Branch captures its generation pool and per-copy exhaust ordinal. I Grip tracks manual card plays across turns and deducts energy at its tier threshold. Both need live combat verification.

In 0.2.32, enemy Fan the Hammer imports the pending follow-up and simulates the early Monster AI roll, same-turn execution, and carryover. It shares move execution with Jeweled Gauntlet and clears the pending move when a forced move takes over. A live Bowlbugs fight exposed a continuation mismatch after an enemy died. Version 0.2.33 compares queued moves by stable combat ID so importing a smaller roster preserves their identity. Live regression verification is pending.

In 0.2.34, Ultimate Refresh adds a replay for cards with an effective energy cost of at least two. I Hunger exhausts the first qualifying manual non-Power plays according to its tier and counts replays once. Enemy Pandora's Box modifies encounter card rewards through the native reward hook. Live verification is pending.

In 0.2.35, Core Overload grants Focus after each Defect orb evoke. Upgrade: Lagavulin Matriarch applies Strength and Dexterity loss at player-side start on the tier's due rounds. Extra turns share the round's trigger. Live combat verification is pending.

In 0.2.36, enemy Archmage reproduces the seeded cost increase after a qualifying manual Skill play. The increase expires at turn end or when the selected card is played. Enemy Divine Intervention grants living enemies Intangible at player-side start every fourth round, once per round. Live combat verification is pending.

In 0.2.37, Upgrade: Voltaic replays the ordered combat history of supported orb channels. The solver holds up to 240 qualifying channels. Enemy Blood Pact grants temporary Strength on the first two unblocked hits per enemy between player turn starts. Enemy Escape Plan grants Block and Shrink once per enemy below half HP, including the opening turn callback for enemies already below the threshold. Live combat verification is pending.

In 0.2.38, Tarot Cloth imports the native opening Tarot cards and replays subsequent Tarot plays for the Fool, including auto-plays. Enemy Can't Touch This gives a surviving enemy Buffer when it deals unblocked damage to a surviving player-side creature. Live combat verification is pending.

In 0.2.39, enemy First Aid Kit multiplies enemy Block and healing by 1.25 before rounding. Player Mirror Reflection already imports the deck from its pickup effect. Enemy Blood Pact remains supported through its temporary Strength and per-enemy hit tracking. Live verification is pending for First Aid Kit.

In 0.2.40, Clown College imports Trick Magic and simulates its draw, Buffer, and next-Attack replay. Enemy Mind Over Matter already raises the cost of the first drawn card when eligible. Enemy Fan the Hammer retains its queued-move simulation and stable combat-ID comparison. A live Axebots fight successfully played Trick Magic and continued through its next Attack. Broader coverage is pending.

In 0.2.41, the Fan the Hammer continuation stamp omits queued moves for enemies that left the roster. This corrects the turn-four Axebots replan after Stock replaced the original Axebot. Live regression verification is pending.

In 0.2.42, Master of Duality imports its opening stats and adds current Dexterity to powered attack damage and current Strength to powered Block. Enemy Upgrade: Queen adds Chains of Binding at enemy-side start on even rounds, up to three stacks per living player creature. Enemy I Grip already tracks manual plays across the fight. Live combat verification is pending for the new effects.

In 0.2.43, Furious Glare grants Strength based on the Vulnerable stacks the player successfully applies to enemies. Enemy Golden Spatula boosts damage and max HP by its tier multiplier and halves enemy Block and healing. Opening HP imports from the game, and the solver applies the multiplier to newly spawned enemies. Live combat verification is pending.

In 0.2.44, enemy Protein Shake converts modified Block into healing and grants any unconverted Block. Skulking Colony's delayed healing Block pays out at player-side start without converting again. Player Dice Maniac already runs through the native victory reward path. Enemy Something for Nothing already sends effective-zero-cost plays to Exhaust. Live combat verification is pending for Protein Shake.

In 0.2.45, Corpse Explosion applies Poison equal to a defeated enemy's max HP to the other hittable enemies. Deaths that prevent removal, including boss phase transitions, skip the trigger. Enemy Upgrade: Phrog Parasite puts a vanilla Infection on top of the player's discard pile when enemy damage gets through and the player survives. Live combat verification is pending.

In 0.2.46, Vigor Forger grants Vigor during simulated player-turn setup, including the opening turn. Previously, a fight with this forger fell back to native setup and left Gambling Chip's choice outside the solver. Live verification of the choice is pending.

In 0.2.148, Fey Magic resolves before Omni Dragon Soul at player-side turn start. On Decimillipede turn three, the solver placed Vulnerable before Shrink and No Draw, while live combat placed it after both. The Release build and Steam main-menu startup passed. Live continuation reuse verification is pending.

In 0.2.250, Something From Nothing draws cards after each Ethereal card play, including replays.

In 0.2.249, Thought Overwrite replays Ethereal cards using the live rune value and imports the deck keywords already applied by HextechRunes.

In 0.2.248, enemy Death Warrant adds 10% damage per distinct active debuff type on the attacker.

In 0.2.247, Icathia's Fall imports saved block progress, awards one configurable Growth reward on quest completion, and reflects blocked damage on later powered attacks.

In 0.2.246, Upgrade: Bullet Time prevents the card from giving its owner No Draw.

In 0.2.245, Double Existence grants one Echo Form stack before the player turn ends.

In 0.2.244, Giant Serpent's Fang removes half of an enemy's remaining Block after qualifying player damage and dispatches Block Break when it removes the last point.

In 0.2.243, Solid Time appears in Growth. Each distinct deck Power stored by the planned route earns one reward at the configured HP allowance.

In 0.2.242, player Blue Candle Medkit allows Status and Curse cards to be played, waives their fixed costs, and sends them to Exhaust.

In 0.2.241, Devil’s Dance gains max HP after every three Attack plays, and enemy Slimed Berserker adds Slimed cards to the discard pile at combat start.

In 0.2.240, Send Them In generates the same minion card as the live Regent rune before hand draw and imports its generation count for route recalculation.

In 0.2.239, the Hunter Abyssal Contract reduces Snakebite energy cost by one and auto-plays the first available Snakebite after every two Skill plays.

In 0.2.238, Endless Rotation uses the native end-of-turn energy expiration and matches live card identities during deployment.

In 0.2.237, player Endless Rotation makes cards already in hand free when the player shuffles. The solver imports the live star-cost waiver when starting mid-turn.

In 0.2.236, Earth Awakens starts a separate Rolling Boulder for every eight cards drawn and rolls multiple boulders together at player turn start.

In 0.2.235, enemy Bad Taste heals an enemy that receives a qualifying debuff for 1% of its max HP, rounded down with a minimum of one.

In 0.2.234, Overtone grants energy once per melody per player turn. The solver imports the live reward mask and keeps it when the player loses and reacquires melodies during the same turn.

In 0.2.233, player Golden Spatula uses the live stack multiplier for simulated damage, block, and healing. Max HP is imported from the live player.

In 0.2.232, Wooglet's Witchcap grants one configurable Growth reward when the quest completes. The solver imports current-turn progress and models the energy and draw bonuses on subsequent turns.

In 0.2.231, player Speed Demon draws two cards after the first qualifying unblocked hit each player turn. The adapter imports the live trigger flag and resets it at player-side turn start. Thieving Hopper opening setup and live combat verification are pending.

In 0.2.230, enemy Gold Card Customer is allowed during combat capture. The Workshop hex adds 50, 75, or 100 to merchant base prices and has no combat callbacks. Devoted Sculptor live capture is pending.

In 0.2.229, Three Sacred Treasures awards one configurable Growth reward when the quest first completes. The solver tracks the required Attack, Skill, and Power plays in a single turn and models the first replay of each type on later turns. The rune’s saved completion flag prevents future fights from awarding the quest again. Nibbits live verification is pending.

In 0.2.228, Color Discovery starts CombatSolver’s setup search while the opening picker is available and identifies the generated-card choice by its rune. The Thieving Hopper log showed the opening Voltaic selection preceding solver playback. Live takeover verification is pending.

In 0.2.227, enemy Vampirism heals the attacker for 50%, 75%, or 100% of unblocked damage dealt to a surviving player, rounded down with a minimum of one. Thieving Hopper live verification is pending.

In 0.2.226, Workshop dependency fingerprints are advisory. The adapter still checks for required assemblies, compatible patch targets, and supported gameplay effects.

In 0.2.225, the bridge accepts the installed Workshop RitsuLib 0.6.27 runtime for game 0.115.0. The previous build rejected that binary before it could install its patches for the Shrinker Beetle run.

In 0.2.224, enemy Soul Eater grants surviving enemies max HP and healing equal to one quarter of the dead enemy’s reward max HP, rounded down with a minimum of one. Turret Operator setup and a live multi-enemy death are pending verification.

In 0.2.223, Upgrade: Strike appears in route Growth results at 0 HP and counts toward route tie-breaks. A positive allowance can trade HP for upgrades. Live route display verification is pending.

In 0.2.222, Upgrade: Strike retains deck identity through CombatSolver card-ID canonicalization. Sludge Spinner reused the turn-two route, then replanned on turn three because the planned tracker missed one of the two Strikes played. Live turn-three reuse verification is pending.

In 0.2.221, Upgrade: Strike uses stable permanent-deck indices and restores played bits from live combat history. Sludge Spinner turn two showed a single continuation mismatch in the simulated Strike relic counter. Live reuse verification is pending.

In 0.2.220, Upgrade: Strike adds a configurable Growth target. The solver credits each distinct, eligible permanent basic Strike once per fight and imports which copies have already been played. Repeated upgrades add 3 damage per level. Live Sludge Spinner verification is pending.

In 0.2.219, player Ominous Pact summons or grows Osty by the positive Doom actually applied to an enemy by the player. The Sludge Spinner loadout prompted this addition. Live verification is pending.

In 0.2.218, the Mecha Knight export identified two plain Void Forms. The solver models the combined play as one representative autoplay and a secondary power grant. Gambling Chip live verification is pending.

In 0.2.217, Upgrade: Void Form with one eligible card allows CombatSolver to handle opening choices such as Gambling Chip. The Devoted Sculptor export showed search beginning only after manual selection. The simulated opening autoplay leaves turn one active, matching HextechRunes. Live choice handling is pending.

In 0.2.216, Upgrade: Royalties pays gold equal to current Royalties at player turn start and uses CombatSolver’s existing Royalties Growth setting to prioritize gaining stacks. Live combat verification is pending.

In 0.2.215, Goldrend captures Bowler Hat's gold multiplier and Dragon Fruit's gold-gain callback even when it is the only Hextech gold source. Test Subject continuation reuse is pending.

In 0.2.214, player Goldrend grants ten gold per qualifying hit on an enemy, including blocked damage. The solver applies its existing gold and resource accounting. Devoted Sculptor live verification is pending.

In 0.2.213, enemy Overflow increases enemy damage and Block by 30%, 40%, or 50% by tier and adds one to player max Energy during combat. Bowlbugs live verification is pending.

In 0.2.212, Upgrade: Bash grants Strength after Bash or Break equal to the card's Vulnerable value. Turret Operator live verification is pending.

In 0.2.211, Upgrade: Rage makes Rage Exhaust and keeps its power across turns. Enemy Upgrade: Punch Construct grants one Artifact after qualifying Defend moves. Bowlbugs live verification is pending.

In 0.2.210, Grounded grants unpowered Block equal to the player's current Block before the turn ends. Fuzzy Wurm Crawler live verification is pending.

In 0.2.209, Misery's copied debuffs carry the card source and retain their original applier. The Knights export showed Unsettling Lamp spent in live combat on turn two while the solver left it unused. Live continuation reuse is pending.

In 0.2.208, Upgrade: Borrowed Time removes only the debuff added by the current play. Enemy Doomsday applies Disintegration before the enemy side starts. Bowlbugs live verification is pending.

In 0.2.207, Upgrade: Crash Landing fills open hand slots with Collision Course after its attack. Turret Operator live verification is pending.

In 0.2.206, enemy Corrosion applies one Frail after an enemy deals unblocked damage to the player. Upgrade: Reflect preserves the player's Reflect stacks at side start. Tunneler live verification is pending.

In 0.2.205, the adapter accepts the reviewed Sponsor Pack's Cosplay rune. The game grants Lantern and restores persistent Innate on the four marked cards as they enter combat. The solver imports those cards and their keywords for the opening draw. Nibbits live verification is pending.

In 0.2.204, player Manipulate Reality upgrades owned cards when they are generated for combat, including cards generated by enemies. Devoted Sculptor live verification is pending.

In 0.2.203, the adapter accepts the reviewed Sponsor Pack's Warrior Abyssal Contract and imports its opening Strength. Enemy Forbidden Grimoire runs during native reward selection. Shrinker Beetle live verification is pending.

In 0.2.202, Prelude's interactive selection allows pending side-start callbacks to run before moving the chosen cards into hand. On Queen turn one, native Stretch preceded Misery's Strength while the simulation applied them in the opposite order. The export confirmed native playback of all five planned cards. Live continuation verification is pending.

In 0.2.201, CombatSolver can search Prelude's opening hand as one draw-pile selection and pass the planned cards to native setup playback. Scrolls of Biting live choice and playback verification are pending.

In 0.2.200, player Prelude resolves its first-hand selection in the game. The adapter imports the resulting hand and draw pile for combat search. Scrolls of Biting live verification is pending.

In 0.2.199, the bridge accepts the installed HextechRunes 0.11.0 build. Misery picks a seeded hittable enemy by combat ID after the hand draw, applies one Strength and Dexterity loss, then grants the player one of each. Sludge Spinner live verification is pending.

In 0.2.198, the adapter accepts the remaining base All Hail the King forgers. Life percentages use saved base max HP, Protection tiers share the native sustain bonus, and turn-start forgers use their native phase. The reviewed Sponsor Pack's forge acquisitions resolve in the game. Evolution handles ordinary Damage and Block variables and fixed Power costs. Cards that grow other damage or Block variables still require native play. Live verification is pending.

In 0.2.197, Gold Protection Forger uses the native additive sustain coefficient for player Block and healing. Infested Prisms live verification is pending.

In 0.2.196, enemy Twilight Veil mirrors player-side Block to living enemies before rounding. Attack Forgers share an additive damage bonus across tiers. Player The More the Merrier scales damage, Block, healing, and max HP using the captured relic count and saved base HP. Thieving Hopper live verification is pending.

In 0.2.195, the adapter accepts player All Hail the King. HextechRunes grants two forgers at pickup and offers a Gold forge after an elite win or a Prismatic forge after a boss win. The solver checks each resulting forger independently. Fuzzy Wurm Crawler live verification is pending.

In 0.2.194, Upgrade: Hang exhausts after play and applies its stacking all-damage multiplier after the attack. Sludge Spinner live verification is pending.

In 0.2.193, player Glass Cannon boosts owned damage against enemies by 50% and caps ordinary healing at 70% of max HP, rounded down to at least one. The adapter imports the HP after the native pickup effect. Tunneler live verification is pending.

In 0.2.192, Blank Check generates a seeded colorless card after the turn draw. The solver waives fixed costs for owned colorless cards and exhausts those that would go to discard after play. Slimes live verification is pending.

In 0.2.191, enemy Upgrade: Vine Shambler applies one Tangled at player-side start on rounds divisible by 4, 3, or 2 by tier. Round one is skipped, and extra turns share the same trigger. Devoted Sculptor live verification is pending.

In 0.2.190, the solver can capture the Knowledge Demon Dominion choice before a single upgraded Mythic Form is played during late first-turn setup. Slumbering Beetle live verification is pending.

In 0.2.189, the solver mirrors the Sponsor Pack's Automaton orb conversion when its native patch is active. On Toadpoles turn one, Chill produced two Lightning orbs in the export and the simulated Frost passives had supplied four extra Block. Live regression verification is pending.

In 0.2.188, the Automaton Abyssal Contract imports the expanded orb queue and deals blockable unpowered self-damage equal to the occupied orb count before player end-of-turn orb passives. The bridge accepts the Workshop RitsuLib 0.6.26 runtime for game 0.115.0. Sludge Spinner live verification is pending.

In 0.2.187, the adapter accepts Entropy Increase from the reviewed Sponsor Pack. Its transformation runs when a new card enters the permanent deck. Combat pile moves leave the enchantment unchanged. Mecha Knight live verification is pending.

In 0.2.186, Necrobinder Forger summons Osty for six per stack during first-turn setup. Decimillipede live verification is pending.

In 0.2.185, Immortal Bone heals living Osty for half his max HP at player turn start, rounded down to a minimum of one. Thieving Hopper live verification is pending.

In 0.2.184, Spiral Forger’s Universal Spiral adds one replay through the solver’s Spiral mechanic. The reviewed Sponsor Pack’s Enchantment Master and Entropy Forger resolve outside combat. Entropy Decrease’s deck removal resolves after combat in the game. Slimes live verification is pending.

In 0.2.183, Vampire Crawler clones an owned Power to the bottom of discard on the last play in its series when the original leaves combat. Scrolls of Biting live verification is pending.

In 0.2.182, enemy Master of Duality applies one temporary Strength loss after each Skill and one temporary Dexterity loss after each Attack. Artifact can block the debuffs, and the stats return at player-side turn end. Bowlbugs live verification is pending.

In 0.2.181, Myriad Swords Return sends played Sovereign Blades to Exhaust and autoplays them from Exhaust in pile order after each shuffle. Seapunk live verification is pending.

In 0.2.180, enemy Glass Cannon boosts damage by 30%, 40%, or 50% by tier and limits healing to 70% of max HP. The solver imports opening HP and applies the current HP cap to spawned enemies and Test Subject revivals. Scrolls of Biting live verification is pending.

In 0.2.179, the solver applies Surrounded to unpowered damage. Kaiser Crab turn two had one less Block in live play because Rocket’s Thorns dealt four damage after Thunderclap. Live continuation verification is pending.

In 0.2.178, the bridge accepts the installed HextechRunes 0.10.6 build. Nine Dragon Power imports opening Regen and tracks potion-triggered max HP and healing scaling. Fuzzy Wurm Crawler live verification is pending.

In 0.2.177, enemy Stats! uses the shared enemy stat multiplier for damage, Block, healing, and max HP, with tier bonuses of 0%, 5%, and 10%. Opening max HP imports from the live encounter. Tunneler live verification is pending.

In 0.2.176, Tri-Prism resets its simulated usage flag at player turn start. The Test Subject turn-two continuation differed only because the solver carried the previous turn’s trigger marker. Live continuation reuse is pending.

In 0.2.175, Tri-Prism waives the first eligible colorless card’s Energy and Star costs each turn and adds one replay. The adapter captures whether the rune has already triggered. Devoted Sculptor live verification is pending.

In 0.2.174, Vigorous Forger resolves at pickup. The solver imports the vanilla Vigorous enchantment, including the five points on Stardust in the Entomancer loadout. Live verification is pending.

In 0.2.173, enemy Loop reduces the player’s normal hand draw by one at tiers two and three, with a minimum of zero. Bowlbugs live verification is pending.

In 0.2.172, enemy Upgrade: Mecha Knight adds one Burn to the player’s discard pile after each qualifying enemy attack move. Turret Operator live verification is pending.

In 0.2.171, Upgrade: Brand has a Growth budget in CombatSolver. Each new damage stack earns the configured HP credit. Previously earned stacks still affect damage and do not earn credit again. Set the budget to zero to disable this priority. Live route verification is pending.

In 0.2.170, enemy Ancient Wine heals each living enemy after the first play of a manual Skill series. The adapter accepts Starlight Sparkle and Gold Star from the reviewed Sponsor Pack binary. Starlight Sparkle’s elite opening powers are imported, and the game resolves pickup and victory rewards. Devoted Sculptor live verification is pending.

In 0.2.169, player Jeweled Gauntlet imports its combat roll ordinal and uses the native seeded 33% replay roll. The ordinal advances once per play series, including rolls that miss. Exoskeletons live verification is pending.

In 0.2.168, player Tanks' Shield grants three unpowered Block after each owned Attack play, including autoplay and replays. Enemy Warmog's Spirit imports combat draw progress and gives each living enemy one Plating every 8, 6, or 4 draws by tier. Devoted Sculptor live verification is pending.

In 0.2.167, Upgrade: Storm snapshots the player’s Storm stacks before each individual play and channels that many Lightning orbs after the late card-play callbacks. Tunneler live verification is pending.

In 0.2.166, Unsealed Throne grants one Energy for each positive player Star gain or spend event. Sludge Spinner live verification is pending.

In 0.2.165, Upgrade: Serpent Form plays one eligible Serpent Form at late first-turn setup. Batches of multiple eligible Forms resolve through native setup and are imported after autoplay. Turret Operator live verification is pending.

In 0.2.164, enemy Blue Candle Medkit adds one to the base Energy cost of playable Status and Curse cards before local cost modifiers. Upgrade: Skulking Colony imports the opening Hardened Shell and reapplies it in simulation when Test Subject revives without Shell. Bowlbugs live verification is pending.

In 0.2.163, Arcane Punch grants one Energy every two owned Attack plays, including replays and autoplay. Upgrade: Living Fog caps Skills at three series per player turn, counting a series before its effects resolve and applying the cap to autoplay. Slimes live verification is pending.

In 0.2.162, enemy Anthony's Bias scales damage, Block, and healing by 1% per permanent deck card in a single-player run. Rekindle imports its combat exhaust counter and grants one Energy every two owned cards exhausted, including Ethereal exhausts. Tunneler live verification is pending.

In 0.2.161, enemy Ominous Pact applies Doom equal to the unblocked damage of each surviving allied target. The optional Sponsor Pack Necrobinder Abyssal Contract uses the captured Niche RNG stream for five debuff rolls per eligible creature before each player turn. Corpse Slugs live verification is pending.

In 0.2.160, Held Shot grants six unpowered Block per available arrow before the player turn ends. Live verification is pending for Thieving Hopper.

In 0.2.159, the bridge accepts RitsuLib 0.6.23. Player Singularity AI adds a seeded Power from the character pool before hand draw and makes it free that turn. Live verification is pending for Slimes.

In 0.2.158, the bridge accepts the RitsuLib 0.6.22 runtime. Scared Stiff snapshots the Attacks in hand before player turn end, uses its seeded target order to autoplay them, and exhausts them through the normal card-play hooks. Life Flow heals for 5% of max HP after each owned card exhaust, with a minimum heal of one before modifiers. Live verification is pending for Scrolls of Biting.

In 0.2.157, enemy Upgrade: Kin Priest imports the 2/3/4 stacks of Weak and Frail applied to the player at combat start. Live verification is pending for Thieving Hopper.

In 0.2.156, the bridge accepts the RitsuLib 0.6.21 runtime used with game 0.115.0. The Fuzzy Wurm Crawler search previously failed at root capture after the adapter rejected the updated runtime. Upgrade: Pact's End always attacks all enemies and adds six damage per card in Exhaust before damage multipliers. Live verification is pending.

In 0.2.155, Color Discovery offers its seeded opening choices and puts the selected card into hand at zero cost for that combat. Giant Slayer adds normal hand draw and scales damage against enemy max HP. Enemy Shrink Ray and Firebrand apply Shrink and Burn after unblocked damage to surviving player-side targets. Live verification is pending for Devoted Sculptor.

In 0.2.154, Upgrade: Echo Form can use solver-managed Gambling Chip setup with a single Echo Form. The solver applies the opening autoplay after the turn-start choices. Live verification is pending for Tunneler.

In 0.2.153, Happy Accident counts Status cards across combat piles during the player turn-start relic pass and channels a seeded orb for each Status. The solver imports each relic copy's ordinal and advances it through normal channel hooks. Live verification is pending for Tunneler.

In 0.2.152, Orb Symbiosis channels an extra orb of the same type through the normal channel hooks. Each relic copy suppresses its own nested trigger. Duplicates still count for Mad Scientist and Upgrade: Voltaic. Live verification is pending for Turret Operator.

In 0.2.151, player Bloodthirst heals for 15% of unblocked damage attributed to the player, including pet hits. Enemy Bloodthirst heals for 20%, 35%, or 50% of unblocked damage dealt to the surviving player character, with a minimum heal of one before modifiers. The enemy damage hook also respects the native surviving-target check for Devil's Dance. Live verification is pending for Bowlbugs.

In 0.2.150, enemy Devil's Dance heals each living enemy for 6%, 8%, or 10% of its maximum HP after its first unblocked hit on a player-side creature. The trigger resets at player-side turn start. Live verification is pending for Bowlbugs.

In 0.2.149, Mad Scientist supports more than ten occupied orbs on the pinned Workshop CombatSolver build. The adapter keeps overflow snapshots outside the stock state layout and uses integer counts and capacity. The offline probe passed with 260 occupied orbs, including passive growth, evoking across the inline boundary, Focus updates, branch isolation, and packed-state round trips. Live combat verification is pending.

In 0.2.147, Mad Scientist adds an orb slot after every successful channel. The solver can represent capacity above ten slots and stops a search branch that would exceed its ten occupied orb limit. Exoskeletons previously fell back to native setup with this rune. The Release build and Steam startup passed. Live verification is pending.

The Shrinker Beetle fight failed at root capture because 0.2.145 did not support Upgrade: Claw. In 0.2.146, Upgrade: Claw adds one damage to every combat Claw after each owned Claw play, including replays. HextechRunes applies and saves the permanent deck bonus. The solver imports that bonus with each new combat and tracks the additional growth within the fight. The Release build and Steam startup passed. Live combat verification is pending.

In 0.2.145, the bridge targets the updated game and Workshop binaries. On Seapunk, 0.2.144 rejected the updated game binary at startup, and CombatSolver failed its first root capture at the Hextech Mayhem modifier. The saved Necrobinder deck contains Blade Waltz alongside the supported enemy Fey Magic and All Hail the King hexes. Blade Waltz uses nine powered hits with replacement from the CombatTargets RNG stream, then grants one Intangible. Its upgrade removes Exhaust. Upgrade: Violent Chord uses CombatSolver's card-play melody mask for first Cho and Ki triggers. The Release build and Steam main-menu startup passed. Live verification is pending for Seapunk root capture, Blade Waltz, and Upgrade: Violent Chord.

In 0.2.144, enemy Apotheosis preserves card growth restored by native downgrade callbacks. A Turret Operator export showed both Thrash copies losing their accumulated damage in the predicted turn-two state. Live regression verification is pending.

In 0.2.143, enemy Apotheosis downgrades the played combat card by one level after the first manual play in its series. Player Upgrade: Demon Form imports the resulting powers and card piles after native first-turn autoplay. Live combat verification is pending for both.

In 0.2.142, enemy Upgrade: The Lost imports the tiered opening Strength loss after the native combat-start callback. Live verification is pending.

In 0.2.141, Upgrade: Void Form uses native first-turn autoplay and its end-turn suppression. The solver captures the resulting card piles and Void Form power, including its per-turn play counter. Live verification is pending.

In 0.2.140, player Big Knife replaces generated Shivs with free, exhausting Sovereign Blades and models their Shiv tag and Fan of Knives targeting. Enemy Clown College grants one Slippery after the first unblocked hit each enemy survives between player-side turn starts. Live verification is pending.

In 0.2.139, enemy Solid Time applies tiered Galvanic after Power plays and afflicts existing eligible Powers when Galvanic first applies. Player Growing Stronger selects and discounts cards using the native seeded selection tiers for each point of Strength gained. Live verification is pending.

In 0.2.138, Upgrade: Chomper also adds Dazed after a stunned move generated during combat. The Tunneler export showed two missing Dazed after this move. Live reuse verification is pending.

In 0.2.137, enemy Upgrade: Chomper adds tiered Dazed cards to discard after surviving enemies finish moves without attack or escape intents. Player Upgrade: Whirlwind doubles resolved X at three or more without changing the Energy spent. Live verification is pending.

In 0.2.136, Upgrade: Brand imports its persistent play counter and adds three percentage points to its outgoing damage multiplier after each owned Brand play. Live verification is pending.

In 0.2.135, Hitting Stride gives the Fool Aim equal to the current combat round during player-side turn start, including extra turns in the same round. Live verification is pending.

In 0.2.134, enemy Recycle Bin moves Status cards to the top after combat reshuffles and preserves their relative order. Player Deadeye adds the live multiplier to Aim's damage contribution, including Heavy Shot. Live verification is pending.

In 0.2.133, enemy Dawnbringer's Resolve grants Regen equal to 8/10/12% of maximum HP once per enemy after an unblocked hit leaves it below half HP. The solver imports the live trigger markers. Live verification is pending.

In 0.2.132, enemy Duff's Vintage skips the player hand flush and increases eligible non-X cards' Energy costs by one until played. The live tier sets the maximum eligible cost. Live verification is pending.

In 0.2.131, Upgrade: Bodyguard heals living Osty after resolving Bodyguard. Enemy Upgrade: Soul Fysh inserts tiered Beckon cards at random draw-pile positions after shuffling. Enemy Red Envelope removes natural combat gold through the game's reward callback. Live verification is pending.

In 0.2.130, Centennial Puzzle makes separate draw requests as it does in the game. I Look Closely can prevent the first request without blocking the remaining draws. The Thieving Hopper export confirmed this mismatch. Live continuation reuse is pending.

In 0.2.129, enemy Upgrade: The Forgotten imports the tiered opening Dexterity loss. Player Taunt draws one card after each Doom amount change attributed to the player creature. Live verification is pending.

In 0.2.128, Upgrade: Soul grants one Energy after each owned Soul play, including replays and autoplay. The pickup card uses the native deck importer. Live verification is pending.

In 0.2.127, Kingdom Army imports the combat generation counter and generates a seeded Minion in hand after each positive Forge. Live verification is pending.

In 0.2.126, Test Subject phase transitions follow the native max-HP reset and heal. The adapter’s Entomancer revive reapplication predicted an extra Personal Hive in the Test Subject export and has been removed. Live continuation reuse is pending.

In 0.2.125, enemy spawn hexes run after player relics and before run modifiers and Dominion. This corrects the Personal Hive and Strength ordering in the Axebots continuation stamp. Live reuse verification is pending.

In 0.2.124, enemy Courage of Colossus grants tiered max-HP Plating on qualifying debuff applications, up to twice per enemy between player-side turn starts. Live verification is pending.

In 0.2.123, enemy Upgrade: Entomancer imports opening HP and Personal Hive. Search reapplies the tiered max-HP coefficient and adds one Personal Hive on new enemies. CombatSolver models Hive's random Dazed insertions. Live verification is pending.

In 0.2.122, enemy Attack-Defense Unity snapshots the modified attack intent damage before the move and grants that much Block after the move if the attacker survives. Live combat verification is pending.

In 0.2.121, Universal Scope, More Universal Scope, and Most Universal Scope combine their proc chances and use the native seeded roll on the last replay of an eligible Attack. A proc returns the card from Play to hand and refunds spent Energy and Stars. Live combat verification is pending.

In 0.2.120, enemy Speed Demon grants each qualifying attacker tiered max-HP Block at the next player-side turn start. Enemy Light Em Up doubles the positive energy cost of the fourth manual Attack in each cycle, sharing the live attack count with Twice Thrice. Live verification is pending.

In 0.2.119, enemy Fey Magic records the first unblocked enemy hit on the player and applies one Shrink followed by one No Draw at the next player-side turn start. The Exoskeletons export confirmed both debuffs were missing from the previous simulation. Live reuse verification is pending.

In 0.2.117, enemy Mikael's Blessing continuation checks compare trigger counts by combat ID for enemies still on the roster. This fixes the counter mismatch recorded after the second Corpse Slug died. Live continuation reuse is pending.

In 0.2.116, player Dual Wield adds one replay to owned Attacks and multiplies player-attributed damage to enemies by 0.6, including pet and unpowered damage. Live verification is pending.

In 0.2.115, Infernal Conduit applies two Burn per qualifying damage event. It counts each living enemy's Burn in groups of five at player turn end and grants that much Energy at the next early player turn start. Live verification is pending.

In 0.2.114, enemy Upgrade: Queen applies Chains of Binding only to the player creature. The Test Subject turn-three export identified an extra predicted stack on Osty. Live verification of continuation reuse is pending.

In 0.2.113, Summon Forger summons Osty for 2 HP per stack in the ordered player turn-start pass, including the opening turn when search starts from setup. Live verification is pending.

In 0.2.112, enemy Dual Wield doubles modeled attack hits and halves their fixed base damage before damage modifiers. Player Eight-Penny Gate adds a replay to Attacks and Skills and sends eligible cards to Exhaust. Live verification is pending.

In 0.2.111, enemy Upgrade: Shrinker Beetle imports the opening Shrink. Enemy Mind to Matter imports the opening max HP and adds 1% per deck card to simulated spawns and max-HP recalculation. Card theft updates the deck count. Live verification is pending.

In 0.2.110, enemy Upgrade: Owl Magistrate halves powered attack damage to affected enemies until their opening Soar stacks tick down. Enemy Upgrade: Globe Head imports the opening Galvanic debuff and afflictions, afflicts newly added Power cards, and deals blockable damage when the owner plays a Galvanized card. Live verification is pending.

In 0.2.109, Skittish records the first damage result before the shared result branches. Aeonglass’s first My Shinies hit deals 1 HP through Slippery and triggers Skittish. A first hit that is fully blocked skips the grant. Live route reuse needs a retest.

In 0.2.108, Skittish uses the first damage result for each enemy in a card attack. In the Aeonglass export the first My Shinies hit was blocked and the simulated Skittish Block absorbed 6 damage from Parrying Shield. Live route reuse still needs a retest.

In 0.2.107, Magi Knight’s Dampen removes repeat-upgrade Block from basic Defends and restores it when the upgrades return. This addresses the turn-two Block values in the Knights export. Live route reuse still needs a retest.

In 0.2.106, enemy Tank Engine tracks each enemy’s baseline max HP, last applied round, and projected max HP. It adds one 5% stack before the enemy side acts and raises current HP by the max-HP gain without running healing effects. Live verification is pending.

In 0.2.105, CombatSolver can display multi-upgraded basic Defend cards in routes. The route overlay uses the localized title and recorded upgrade level, fixing the callback exception in the Fuzzy Wurm Crawler export. Live route display needs a retest.

In 0.2.104, enemy Serpent’s Fang applies Poison after each unblocked hit on a living player-side creature. Player Upgrade: Defend imports the current Block and supports repeat upgrades during search through CombatSolver’s byte-sized upgrade limit of +255. Hextech handles permanent upgrades after victory. Live verification is pending.

In 0.2.103, enemy Hand of Baron matches HextechRunes 0.10.4. Enemies receive 70% damage from player-side creatures and deal 110%, 120%, or 130% damage by tier. This replaces the older simulated turn-start Shrink and fixes the two state differences in the Slimes export. Live route reuse needs a retest.

In 0.2.102, enemy Back to Basics limits manual card plays to 12, 10, or 8 per turn by tier. Autoplays and repeated plays in the same series do not count. Player Upgrade: Feed tracks unscaled max HP and Feed stacks so the native Fatal reward and the rune’s 15% increments compound at the correct points. Live verification is pending.

In 0.2.101, enemy Vitality Surge uses current max HP to scale outgoing damage, Block, and healing. Upgrade: Vantom imports opening Slippery. Player Upgrade: My Shinies awards gold per hit from HP actually lost and preserves the hit count chosen at the start of the card play. Live verification is pending.

In 0.2.100, enemy Swift and Safe gives each living enemy Artifact at its tiered player-draw threshold. Player Unbroken Song gives the Fool Stretch for each newly observed Melody type, tracking the rewarded count by player turn. Live verification is pending.

In 0.2.99, Test Subject respawns follow CombatSolver’s native phase transitions. Game build 0.114.0 imports the opening powers for Zealot, All Hail the King, and Upgrade: Exoskeleton at combat start. Its Test Subject respawn path leaves those opening powers off. The turn-two export exposed the extra simulated powers and 16 Block. Live route reuse still needs a retest.

In 0.2.98, enemy Tezcatara’s Mercy is supported through the live importer. Hextech handles wax conversion on relic acquisition and rewards, and melts the first eligible wax relic every fourth victory. Live verification is pending.

In 0.2.97, each Captain’s Wheel and Horn Cleat settles its own Block grant during turn setup. In the Decimillipede export two Captain’s Wheels with First Aid Kit grant 22 Block each, matching the live 44. Live route reuse still needs a retest.

In 0.2.96, enemy Zealot imports tiered opening Vigor. Player First Aid Kit multiplies the owner’s Block and healing before rounding. Multiple active copies stack for Block, and healing gets one multiplier. Live verification is pending.

In 0.2.95, Skulking Colony redirects healing such as All Hail the King’s Regen into Block at the next player side start even when Protein Shake is inactive. This addresses the HP differences in the turn-two and turn-three elite export. Live route reuse remains to be rechecked.

In 0.2.94, Upgrade: Exoskeleton imports the opening Hard to Kill power. Player Tezcatara’s Mercy resolves its reward and wax-relic changes after victory. Live verification is pending.

In 0.2.93, Upgrade: Thieving Hopper compares continuation counters by active enemy combat ID even when Fan the Hammer is absent. This fixes the counter mismatch from roster compaction in the turn-three Mytes export. Live route reuse remains to be rechecked.

In 0.2.92, Upgrade: Jackpot uses the character combat-generation pool without the zero-cost filter, preserves the CombatCardGeneration stream and upgrades, and marks the generated cards free for the rest of combat. Live combat verification is pending.

In 0.2.91, Upgrade: Thieving Hopper tracks the displayed theft intent and each enemy’s theft quota. It uses Hextech’s stable card selection after the original move and models the forced escape and stolen-card outcome. Live combat verification is pending.

In 0.2.90, enemy Charge Up grants 1 Vigor after each qualifying debuff received by a living enemy. The solver uses the applied power change after Artifact and excludes temporary powers and natural stat reversion. Live combat verification is pending.

In 0.2.89, the adapter accepts the installed Workshop HextechRunes 0.10.4 and RitsuLib 0.6.18 binaries. Enemy Spin to Win defers extra draws and Energy gains during the player turn into the corresponding next-turn powers. Live combat verification is pending.

In 0.2.88, enemy Nightstalking grants living enemies 1 Slippery after every 12 player card draws. Player Galactic Gift returns 1 Star for every 3 Stars spent, retaining the remainder across turns. The Scrolls of Biting log identified Nightstalking as the capture blocker. Live combat verification is pending.

In 0.2.87, Rallying Call auto-plays same-model copies from a snapshot of the draw pile. It keeps the original target if hittable and otherwise uses the first hittable enemy by combat ID. Copies must still be in draw and cannot trigger the same rune recursively. Live combat verification is pending.

In 0.2.86, player Upgrade: Venerate grants Stars equal to the player's current Stars after each Venerate play. It uses the normal Star gain path after the card's own effect and runs on replays and autoplay. The Fuzzy Wurm Crawler log identified the rune as the capture blocker. Live combat verification is pending.

In 0.2.85, enemy Upgrade: Haunted Ship imports the 2/3/4 Dazed cards that HextechRunes inserts at the top of discard before the first setup capture. The native effect runs once per combat. The Turret Operator log identified it as the root-capture blocker. Live combat verification is pending.

In 0.2.84, enemy Tanks' Shield grants 1/2/3 Block to living enemies after each first-in-series manual Attack. Enemy Mountain Soul grants 10% max-HP Block at player-side turn start when an enemy took no unblocked damage since the previous start. Player Upgrade: Corrosive Wave adds Exhaust to the card in combat and keeps its power active across turns. Live combat verification is pending.

In 0.2.83, player Mind Over Matter generates a free Ethereal card before the hand draw. The solver uses the native unlocked combat pool, run seed, round, and owned-card draw history, and records the draw count in continuation stamps. Live combat verification is pending.

In 0.2.82, player Reforged Helmet doubles positive Strength applications received by the player, after outgoing power modifiers. The Turret Operator log identified the player rune as the root-capture blocker. Live combat verification is pending.

In 0.2.81, player Duff's Vintage skips the player hand flush and reduces eligible Energy and Star costs by one at the before-turn-end relic hook. The reductions expire when the cards are played. The Bowlbugs log identified Duff's Vintage as the root-capture blocker. Live combat verification is pending.

In 0.2.80, Upgrade: Scroll of Biting imports opening Paper Cuts and requires a powered, unblocked hit to reduce the player's max HP. Upgrade: Aeonglass adds Wither at late player turn start at tiers two and three, and upgrades all existing Withers after each shuffle at every tier. Player Apotheosis leaves pickup and deck upgrades to native gameplay. Live combat verification is pending.

In 0.2.79, enemy Unmovable Mountain imports opening Barricade and grants living enemies Block equal to 6/8/10% of max HP at enemy-side turn start. Player Eureka adds one max Energy per six owned relics at each energy reset. Live combat verification is pending.

In 0.2.78, Prepared Forger increases the turn-one hand draw by two cards per stack during the normal hand-draw modifier pass. A play-phase root imports the hand after this draw. The Infested Prisms log identified Prepared Forger as the capture blocker. Live combat verification is pending.

In 0.2.77, enemy Upgrade: Leaf Slime inserts a Slimed at the top of discard at player-side turn start on every third, second, or first round by tier. Extra turns share the round trigger. Player Upgrade: Violent Chord adds the first Cho and Ki triggers using the currently active power amount, alongside the vanilla Wah trigger. Live combat verification is pending.

In 0.2.76, player Mixed Feelings generates Joy for each Sadness the Fool generates for their own piles. Joy goes to the hand with the normal full-hand fallback to discard. The Shrinker Beetle search log identified Mixed Feelings as the unsupported relic. Live combat verification is pending.

In 0.2.75, enemy Goliath boosts max HP by 20/30/40% and damage, Block, and healing by 15/20/25%. The solver imports opening HP and scales simulated spawns. Player Nightmare deals blockable unpowered damage equal to a Dark Orb's updated evoke charge after each actual passive trigger. It targets the living enemy with the lowest current HP, breaking ties by roster order. Live combat verification is pending.

In 0.2.74, enemy Goldrend boosts enemy damage by 5/10/15% and removes up to 20 gold after an unblocked hit on the surviving player. Enemy Endless Rotation adds 1 energy cost to non-X cards in hand after each shuffle until turn end, including cards played and returned to hand. Player Watch Out, Cupcake uses the native victory reward path. Live combat verification is pending.

In 0.2.73, enemy Manipulate Reality duplicates enemy-generated Status cards using their original pile and placement rules. Enemy Twice Thrice doubles positive energy costs on every third manual Attack, with X-cost cards exempt from the cost increase. Upgrade: Heavenly Drill adds its separate attack after a play at X of 6 or more. Live combat verification is pending.

In 0.2.72, the Windows preview also accepts the reviewed Workshop RitsuLib 0.6.17 runtime for game 0.114.0. The pinned 0.6.16 runtime remains supported.

In 0.2.71, the solver consumes Slippery when it reduced a hit and a later modifier brought HP loss to zero. The Owl Magistrate export showed three retained simulated Repulsor stacks and 103 predicted HP versus no live stacks and 38 HP. Live regression verification is pending.

In 0.2.70, enemy Stats on Stats! boosts damage, Block, healing, and max HP by 5/10/15% by tier. The solver imports existing enemy HP and scales simulated spawns. Enemy Upgrade: Tungsten Rod reduces enemy HP loss by 1/2/3 after Block in the native AfterOsty pass. Player Cross Orb uses native reward and shop generation. The Scrolls of Biting log identified Stats on Stats! as the first capture blocker. Live combat verification is pending.

In 0.2.69, player Red Envelope uses native victory rewards and their saved drop-chance adjustment. Enemy Brutal Force imports opening Strength and Block equal to 8% of max HP, rounded down with a minimum of 1. Enemy Repulsor grants 1/2/3 Slippery after an unblocked hit leaves a surviving enemy below half HP. It triggers once per enemy and imports the trigger history by combat ID. Live combat verification is pending.

In 0.2.68, Upgrade: Byrdonis imports 0/1/2 opening Territorial stacks by tier. CombatSolver grants Strength from Territorial at the end of the owner's side turn when it participated. Upgrade: Grand Finale retains the all-enemy attack and can be played with cards in the draw pile. All Hail the King imports 3 Artifact and tiered max-HP-scaled Plating and Regen in elite and boss rooms. Live combat verification is pending.

In 0.2.67, Upgrade: Mythic Form uses native first-turn autoplay and imports the resulting Mythic Form power and card piles. CombatSolver generates unupgraded Tarot cards from turn two. Enemy Singularity AI inserts 0/1/2 seeded vanilla Status cards into random draw-pile positions at player-side turn start. Enemy Jeweled Gauntlet retains its seeded repeat of eligible locked moves, including the Fan the Hammer follow-up. Live combat verification is pending.

In 0.2.66, player Parting Shot captures each impaled arrow's original blocked plus unblocked damage and deals that amount as blockable unpowered damage when the arrow dislodges from a living target. Enemy Miserable Fate grants Block equal to missing HP divided by 4/3/2 at player-side turn start. Enemy Enlightenment applies a minimum energy cost of 1 after combat cost modifiers, with the native exceptions for X-cost and negative base costs. CombatSolver 1.0.9 packs up to five arrows per Impaled power, so Parting Shot with a sixth arrow on the same target is outside this preview's verified simulation coverage. Live combat verification is pending.

In 0.2.65, Circle of Death deals blockable unpowered damage equal to Block or healing gained and uses the captured target-roll ordinal. Enemy Porcupine counts unblocked hits across turns and grants tiered temporary Thorns every fourth hit in single-player. Enemy Mirror Reflection already copies the first manual play of each basic Strike or Defend to the top of discard. Live combat verification is pending.

In 0.2.64, player Hasty Scribble makes one extra draw request during late player turn setup to fill the hand to the native hand limit. The draw follows the usual prevention and shuffle rules. Live combat verification is pending.

In 0.2.63, Precision Cognition grants 2 Focus during the normal player turn-start relic pass. Enemy Corrupted Branch picks a vanilla Status after each player card exhaust and inserts it randomly into discard using the live ordinal and shuffle RNG. Live combat verification is pending.

In 0.2.62, player Ribbit? replaces basic Strike and Defend pairs at acquisition with vanilla Wah Cho Ki cards, which the solver already imports. Enemy Tormentor applies one Burn to the player after each of the first three qualifying debuffs per enemy between player turn starts. Enemy Blood Pact continues to grant temporary Strength on the first two unblocked hits. Live combat verification is pending.

In 0.2.61, Back to Basics boosts the player’s damage against enemies, Block, and healing by 40%. It blocks manual plays with an effective energy cost of 3 or more, with exceptions for X-cost cards and autoplay. Enemy Upgrade: Ceremonial Beast grants 1/2/3 Strength after a surviving enemy executes an attack move. Live combat verification is pending.

In 0.2.60, Upgrade: Spiny Toad grants enemies 1/3/5 temporary Thorns on even rounds and removes the actual gain before the player turn ends. Upgrade: Ancient Statue applies 3/5/8 temporary Slow after each player card play, including replays and autoplay. Slow lasts until the next round starts and adds to Frost Wraith Slow. Live combat verification is pending.

In 0.2.59, Test Subject uses vanilla phase HP and powers on respawn in build 0.114.0. The respawn does not invoke the HextechRunes callback that reapplies opening hexes. The live turn-3 export showed one Painful Stabs and no Enrage after the first respawn. Post-fix combat verification is pending.

In 0.2.58, Upgrade: Echo Form resolves in native opening setup before capture. Enemy I Look Closely prevents the first 0/1/2 extra draw requests per turn by tier, excluding the normal hand draw and opening setup. Live combat verification is pending.

In 0.2.57, player Draw Your Sword replaces each orb Evoke effect with 2 Focus and converts received Focus changes into equal Strength and Dexterity. Orb passives and Evoke queue handling keep their normal behavior. Live combat verification is pending.

In 0.2.56, the search and live validation paths compare the same Near-Death Feast counters. This fixes the stale-result discard seen in the Nibbits export when combat state had stayed the same. Live verification of the fix is pending.

In 0.2.55, enemy Near-Death Feast tracks negative HP debt while the enemy remains at 1 internal HP. The solver matches the tiered death threshold, grants Strength for new debt, blocks healing and Block gains while dying, and clears debt on execution and revival. Live combat verification is pending.

In 0.2.54, Upgrade: Test Subject imports opening Painful Stabs and Enrage. Live combat verification is pending.

In 0.2.53, Upgrade: Misery reapplies positive debuff stacks after Misery when its target is the only hittable enemy. Astral Body reduces enemy damage by 10% and applies tiered max HP scaling to simulated spawns. Upgrade: Fossil Stalker imports opening Suck. Live combat verification is pending.

In 0.2.52, player Fan the Hammer applies its damage multiplier only to powered damage dealt by the player. Osty retains full damage on repeated Unleash plays. This addresses the Hunter Killer HP mismatch. Live combat verification is pending.

In 0.2.51, Hand of Baron and Omni Dragon Soul apply their start-of-turn debuffs to the player in single-player combat. Applying them to Osty in simulation caused two continuation mismatches in the Thieving Hopper fight. Live verification of the targeting fix is pending.

In 0.2.50, Upgrade: Oblivion keeps player-applied Oblivion active across turns. Enemy Hand of Baron adds 2 Shrink at player-side turn start and boosts enemy damage by 5/10/15% by tier. Enemy Reforged Helmet cancels negative Strength applications to enemies before Artifact can be spent. Live combat verification is pending.

In 0.2.49, Solid Time uses native opening setup when stored Powers are present, including when setup presents a card choice. Upgrade: Corrupt Heart deals 1/1/2 blockable, unpowered damage after the first play in a manual card play series. Live combat verification is pending.

In 0.2.48, Upgrade: Grand Finale lets the solver play Grand Finale with cards in the draw pile while using its vanilla all-enemy damage. Upgrade: Infested Prism imports the opening player debuff and simulates taint on new Skills and Tainted stacks after playing afflicted cards. The card affliction reflects both the hex and active native Vital Spark. Live combat verification is pending.

In 0.2.47, Shrink Ray applies Shrink after unblocked damage credited to the rune holder. Upgrade: Phantasmal Gardener imports opening Skittish stacks. Upgrade: Myte adds tiered Toxic cards to the top of the player's hand at player-side start. A full hand redirects them to the top of discard. Live combat verification is pending.

## Historical 0.1.0 release

**Pinned-version macOS preview / 固定版本 macOS 预览版**

[Download / 下载](https://github.com/tianyilt/HextechSolverCompat/releases/tag/v0.1.0-preview-macos) · [Workshop / 工坊](https://steamcommunity.com/sharedfiles/filedetails/?id=3814083983) · [PR224（Ready for review）](https://github.com/Torch1230/CombatSolver/pull/224) · [Publication verification / 发布状态](docs/PUBLICATION.md)

**Workshop is public / 工坊已公开（2026-10-08确认）：** the actual item description is accessible without login. / 实际物品页面与说明已可匿名访问。[PR224](https://github.com/Torch1230/CombatSolver/pull/224) was merged on October6 / 已于10月6合并。

Requires **game0.111.0 / CombatSolver0.48.1 / HextechRunes0.9.7 / RitsuLib0.6.5**. This release rejects other unreviewed binaries, including newer CombatSolver versions. Workshop dependencies auto-update; subscribing to their latest versions alone is insufficient. Obtain **CombatSolver0.48.1 from its author's [official release](https://github.com/Torch1230/CombatSolver/releases/tag/v0.48.1)** and use that local installation with its Workshop copy disabled. Keep exactly one enabled source for each Mod. HextechRunes and RitsuLib must also match the reviewed versions/hashes in [versions.lock.json](versions.lock.json). Windows and a fresh complete run on this candidate are unverified.

必须使用 **游戏0.111.0 / 求解器0.48.1 / 海克斯0.9.7 / RitsuLib0.6.5**。补丁会拒绝未经审阅的新版程序集。工坊依赖会自动更新，单纯订阅最新版不足以满足要求：请从作者的[官方0.48.1发行页](https://github.com/Torch1230/CombatSolver/releases/tag/v0.48.1)获取求解器，启用本地0.48.1并停用其工坊重复来源。海克斯/RitsuLib也须匹配锁定版本和摘要。Windows与当前候选全新整局尚未验证。

**Native mechanism acceptance / 原生机制验收：234/234 Passed**, plus68 targeted checks and four guards (overlap kept separate).

![Actual native route](docs/images/visible-registered-route-0481.png)

![Actual native rewards](docs/images/visible-registered-reward-0481.png)

### What this Mod does

HextechSolverCompat is an independent compatibility Mod for **HextechRunes and CombatSolver**. It lets the solver account for Hextech effects while searching combat routes and executing actions. HextechRunes continues to provide the gameplay; CombatSolver provides search and controls.

The implementation covers all registered player runes, including default-disabled entries obtained through rewards or retained in saves, enemy Hexes, generated cards, enchantments, temporary powers, draw/discard interactions, persistent card growth and effects spanning multiple turns. In the reviewed HextechRunes 0.9.7 catalogue, this includes **371 registered player runes (333 default-selectable) and 136 enabled enemy Hexes after the two exclusions below**. These are implementation coverage figures, not a claim that every possible combination has been played individually.

### Required subscriptions and installation

Enable the matching versions of all four Mods, then restart. Use the pinned official Solver local installation described above and disable its duplicate Workshop source:

- [CombatSolver](https://steamcommunity.com/sharedfiles/filedetails/?id=3790899961)
- [HextechRunes](https://steamcommunity.com/sharedfiles/filedetails/?id=3747501308)
- [RitsuLib](https://steamcommunity.com/sharedfiles/filedetails/?id=3747602295)
- This compatibility Mod

Keep one active installation of each Mod. If switching from a local development copy to the Workshop version, remove the duplicate from the active Mod list. The package contains only this adapter, its license and documentation; it does not bundle or replace the game or its dependencies.

**BaseLib is optional.** BaseLib, RelicRewardChoices, QuickRestart and MintySpire2 can remain enabled in the tested combination. Disabling them is not an installation requirement.

### Using it

Start the game through Steam, enter a single-player Hextech combat and use CombatSolver to search a route. You can execute the current turn or enable full auto through the solver's controls. Full auto acts in your current run; leave it off if you only want advice.

Search time depends on the combat, available choices, hardware and search budget. This adapter provides compatibility; it does not guarantee an optimal route or a winning run. If it reports an unreviewed effect or patch combination, solving stops for that combat and you can continue manually.

### Compatibility and limitations

- Single-player combat is the supported scope. Multiplayer, the Tony algorithm Mod and prediction outside combat have not been validated.
- For the legacy macOS preview below, disable the **enemy Hexes `GlobeHead` and `SolidTime`** in HextechRunes settings. **The player `SolidTime` rune is supported.** Disabling future selection does not remove an effect already present in a saved run; combat containing an excluded effect remains outside solver support.
- Game/dependency updates and additional Mods that change combat callbacks can require a new adapter review. A rejected version is not proof that your save is damaged.
- The tested 11-Mod combination includes CombatSolver, HextechRunes, RitsuLib, this adapter, BaseLib, MintySpire2, QuickRestart, RelicRewardChoices, ImportVanillaSaves, sts2_god_mod and RandomForeseer. This is evidence for that combination, not a blanket guarantee for every BaseLib-dependent Mod or every Mod setting.

### What has actually been tested

The local candidate targets **game 0.111.0, official CombatSolver 0.48.1, HextechRunes 0.9.7 and RitsuLib 0.6.5**, with BaseLib **v3.4.7** in the full 11-Mod combination. All 26 previously omitted registered player runes have native-callback/state implementations. Final same-build tests cover their effects, selected combinations and affected shared mechanisms; exact results and retained failures are in the [testing report](docs/TESTING.md).

**Genuine Steam gameplay:** Warmogs repair 7af8a1 resumed a Silent Ascension 8 floor-22 saved battle, automatically completed it in seven native turns without HP loss (67/70), with all 11 daily Mods and no Lab. Screenshots and native-save readback are retained. This is one saved battle, not a full new run or acceptance of the later registered-rune candidate.

An earlier d589ae build passed 234 native inputs across 98 mechanisms (230 normal checks, four expected rejections), plus three separate checks without BaseLib. These remain historical results, not final-candidate verification.

An earlier installed 0.47.3/0.6.3 build completed Steam combat, normal exit, restart and save resume with all 11 Mods. The user also completed a full three-act Ironclad Ascension 10 win with that build. These are historical gameplay results, separate from the current candidate.

**Current candidate:** adapter8ae924 passed68 targeted native checks (29 registered-rune inputs,10 combination boundaries,29 affected shared checks), plus four refusal/manual-continuation guards. A genuine isolated save copy completed combat in five native turns with21card plays and no HP loss (67/70), all11Mods/noLab/Steam off. Ordinary-Steam install, startup, normal exit/restart and resume preserve the original save and unclaimed rewards.

The current full release matrix has **234 of234 inputs strictly verified**. This count is separate from the68 targeted checks; overlapping inputs are not added into a single total. The complete reviewed mechanism matrix has passed. Visible games were closed on the user's request; the fresh run's first battle and saved reward checkpoint do not establish full-run completion.

**Release validation pending:** a fresh complete single-player run and Windows testing. This is a pinned-version macOS preview, not Windows acceptance. The exact supported versions and public native assertions are linked above and in the testing report. Failed inputs and subsequent corrections are retained in the testing report.

### Reporting a problem

Provide your game, adapter and dependency versions, active Mod list, character, relevant rune/Hex names, the first error and reproduction steps. Export CombatSolver's problem bundle from its settings when available. Use [GitHub Issues](https://github.com/tianyilt/HextechSolverCompat/issues), [source](https://github.com/tianyilt/HextechSolverCompat), and the [testing report](docs/TESTING.md).

The adapter adds no upload service or account requirement of its own. The game, CombatSolver and RitsuLib retain their own diagnostics/upload settings. Review problem bundles before posting them publicly; remove credentials, account details and personal file paths.

Thanks to the authors of CombatSolver, HextechRunes, RitsuLib and BaseLib. This is an independently maintained compatibility project, not an official release from those authors. Its own source uses the MIT license.

---


## 中文说明

### 这个 Mod 做什么

HextechSolverCompat 是独立的 **海克斯与战斗求解器兼容 Mod**，让求解器在搜索路线和执行出牌时计入海克斯效果。海克斯仍负责原玩法，战斗求解器负责搜索和操作界面。

适配范围包括全部登记玩家符文（含默认关闭但可由奖励获得或保留在存档中的符文）、敌方海克斯、生成牌、附魔、临时能力、抽弃牌联动、永久卡牌成长和跨回合效果。以已审阅的海克斯0.9.7清单为准，代码已接入 **371个登记玩家符文（333个默认可选），以及扣除下述两项限制后的136个启用敌方海克斯**。这是实现覆盖数，不表示每种组合都单独打完了一局。

### 需要订阅什么、怎么安装

启用上述锁定版本的四项，然后重新启动游戏。求解器按顶部说明使用官方0.48.1本地安装，并停用其重复工坊来源：

- [战斗求解器 CombatSolver](https://steamcommunity.com/sharedfiles/filedetails/?id=3790899961)
- [海克斯 HextechRunes](https://steamcommunity.com/sharedfiles/filedetails/?id=3747501308)
- [RitsuLib](https://steamcommunity.com/sharedfiles/filedetails/?id=3747602295)
- 本兼容补丁

每个Mod保持一个启用来源。如果从本地开发副本切换到工坊版，先从启用列表移除重复副本。补丁包只包含本适配器及其许可、说明，不捆绑或替换游戏与依赖。

**BaseLib为可选框架。** 在已测试组合中，BaseLib、RelicRewardChoices、QuickRestart、MintySpire2可以保留开启；安装本补丁不要求停用它们。

### 怎么使用

从Steam启动游戏，进入海克斯单人战斗，用求解器搜索路线。可以执行当前回合，也可以在求解器界面开启全自动。全自动会在当前存档实际操作；只想看建议时保持关闭即可。

搜索耗时取决于战斗局面、可选动作、硬件和搜索预算。本补丁提供兼容，不保证每场都搜到最优路线或必定通关。遇到尚未审阅的效果或补丁组合时，会停止本场求解，你仍可以手动继续。

### 兼容范围与限制

- 支持范围是单人战中求解。联机、东尼算法和战前预测尚未验收。
- 使用旧版 macOS 预览时，在海克斯设置中禁用敌方 **`GlobeHead`与`SolidTime`**。**玩家符文`SolidTime`已支持。** 禁用后续抽选不会移除旧存档已持有的效果；仍带这些敌方效果的战斗不在求解支持范围内。
- 游戏、依赖更新，或其他Mod修改战斗回调后，可能需要重新适配。版本被拒绝不代表存档已经损坏。
- 已测试的11-Mod组合为：CombatSolver、HextechRunes、RitsuLib、本补丁、BaseLib、MintySpire2、QuickRestart、RelicRewardChoices、ImportVanillaSaves、sts2_god_mod、RandomForeseer。这证明的是该组合，不代表所有BaseLib依赖Mod或所有设置都已验证。

### 实际测试过什么

本地候选固定 **游戏0.111.0、官方CombatSolver 0.48.1、海克斯0.9.7、RitsuLib 0.6.5**，完整11-Mod组合保留 **BaseLib v3.4.7**。遗漏的26个登记玩家符文均已接原生回调和分支状态。最终同构建检查覆盖其真实效果、选择组合及受影响共享机制；确切结果、失败与重测以[测试报告](docs/TESTING.md)为准。

**真实Steam实战：** 狂徒专项版7af8a1继续猎手进阶8、第22层存档，7个原生回合自动获胜、实际无伤、最终67/70；11个日常Mod全部保留，无Lab。实际截图及存档回读已保留。这是一场存档战斗，不是全新整局或后来26项候选的验收。

较早d589ae构建通过98类机制、234原生输入（230正常、4预期拒绝），另有3项无BaseLib检查。均按原版本保留，不冒充最终候选。

较早安装的0.47.3/0.6.3版本已在11个Mod同时加载时完成Steam战斗、正常退出、重开及读档。用户还用该版本完成铁甲战士进阶10三幕胜利。这些是历史实战结果，与当前候选的验收分开记录。

**当前候选：** 8ae924通过68专项原生检查（29登记符文输入、10组合边界、29共享回归），另4项拒绝/手动续玩守卫通过；真实存档独立副本5回合21次出牌无伤67/70，全11Mod/无Lab/Steam关闭。普通Steam安装、启动、正常退出重开及原奖励读档均通过，原角色、牌组、遗物、地图与未领取奖励保持。

当前完整发行矩阵已有 **234/234项严格核验通过**，与68专项分开记录，不将重叠输入累加。当前完整机制矩阵已通过。可见游戏已按用户要求关闭；新局首战及保存的奖励检查点不能代替完整整局验收。

**发布验收待完成：** 全新完整单人局及Windows测试。本页是固定版本macOS预览版，不承诺Windows支持；确切版本和公开证据已提供，测试报告保留失败输入与后续修正。

### 怎么反馈问题

请附游戏、补丁和依赖版本、启用Mod列表、角色、相关符文或敌方海克斯名称、最早错误及复现步骤；可用时从求解器设置导出“问题包”。[公开源码与反馈](https://github.com/tianyilt/HextechSolverCompat)、[测试报告](docs/TESTING.md)。

本适配器没有增加自己的上传服务或账号要求。游戏、求解器和RitsuLib仍使用各自的诊断、上传设置。公开问题包前请检查内容，移除凭据、账号资料和个人文件路径。

感谢CombatSolver、HextechRunes、RitsuLib、BaseLib作者。本项目独立维护，不是上述作者的官方发行。我们自己的源码使用MIT许可。

---

