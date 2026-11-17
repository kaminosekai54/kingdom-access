# Changelog

## 0.13.0

- **Installer**: `KingdomAccess-Setup.exe` finds the game, installs the mod and the right BepInEx version, repairs,
  updates and uninstalls, with standard windows that screen readers read. The file is not signed, so Windows
  SmartScreen can warn at the first run: "More info", then "Run anyway".
- **Automatic update** for a mod installed that way: a new version is looked for on GitHub at each start,
  announced, and installed once the game is closed. Can be turned off in the F8 menu, section "General".
- **Configuration menu in game** (F8, or LB+RB+Menu): every setting and shortcut of the mod, by
  section. Up and down to browse, left and right to change, Page Up and Page Down for the
  sections, Enter to record a new shortcut (Escape cancels, Delete disables it). Changes are saved
  to the configuration file and applied at once; no more file editing needed.
- **Options screen fixed**: each control reads its whole row, label and value, left to right
  ("Language, English, next", "Fullscreen, yes, checkbox, checked"), whatever the way the game
  groups them.
- **Olympus world map rewritten**: every island is announced when the arrows select it (the map
  used to stay silent or name the wrong island), with its name, what unlocks it, what it holds,
  and where each arrow leads from there. The island view says whether you can sail there, and that
  Left or Escape goes back (Left and Right do not change island in that view). F2 lists every
  island. The same map is used by Pharaoh Lands.
- **Pharaoh Lands**: names of the world, monarchs, islands, mounts, relics and the new enemy. Its
  puzzles and quests are not covered yet.
- **Kingdom select screen**: no more "3 of 5" on the difficulty choice either, and its texts are no
  longer read at the moment the screen appears.
- **December 2026 game update**: the mod now needs BepInEx be.793 KTC Fix, prepared by abevol for
  this game (see Installation in the README). Older BepInEx versions no longer load any mod.
- **Enemies on both sides at once**: both alerts are given, in one message and with two sounds,
  nearest side first. An alert no longer cuts the one just given for the other side.
- **Tutorial made clearer**: instructions say what to do, where, and what to press. Wrong ones are
  fixed: while waiting for a builder nothing sends you to another wall or shop any more, and the
  tree to cut is named instead of "follow the ghost". End walks to the goal of the current step.
- **"What should I do?"** (F4): goal, direction, distance, what to press and what is missing to pay.
- **New tutorial help**, each part with its own setting in the "Tutorial" section of the F8 menu: a
  short lesson before the first step (F4 skips it; it is given once), help when you have not moved
  forward for 20 seconds, progress marks (getting closer, wrong way, step completed), a reminder of
  the useful keys at each step, and fewer announcements during the starting tutorial (danger alerts
  stay). `TutorialHelp` sets it all to full, short or off.
- **F8 menu with a gamepad**: LB and RB change section.
- **"Kingdom Access" button in the game's Options screen**, just before "Controls": it opens the same
  configuration menu, without knowing its shortcut.
- While the configuration menu is open, the game's menu behind it no longer reacts to the keys.
- **Right stick of the gamepad**, without holding LB or RB: up for the time, down for coins and gems,
  left for the troop census, right for the compass and danger, click to turn the beacons off or on.
  Each one can be changed in the F8 menu. The game used this stick as a copy of the left one; it gets
  it back when all five are empty.
- **Instructions follow the device in hand**: gamepad buttons while you use the gamepad, keys from the
  first key pressed on the keyboard, in the tutorial, menus and maps.
- **Running is taught** in the tutorial lesson with the gamepad too, and an explanation is no longer
  cut short when you are already walking or running.
- **F4 goes straight to the point**: goal, place, what to press. Press it again right away for details.
- **Alt+B** turns every beacon off, and on again (before: off until the next tutorial step).
- **One volume per kind of sound**: beacons, objects, sound radar, payment chime, alerts. A sample is
  played when you change one. The general volume now also applies to the alerts.
- **Tutorial**: the ghost's hints, journal and beacon keep working when the reading of on-screen
  texts is turned off.
- **Mod sounds** come back by themselves when the audio device was removed (headphones unplugged).
- A shortcut or a sound radar range set to a former default value is no longer replaced.

## 0.12.1

Fixes reported by players.

- Kingdom (world) select screen: no more "3 of 5" read for every world; that number was the
  carousel slot, not a position. Same for the monarch choice.
- Kingdom select screen: the on-screen texts (game text, difficulty) are no longer read all at
  once when the screen opens; the screen's own narration is enough.
- Options: the selector arrows read their row (label and current value) instead of only
  "previous" or "next".
- Menus: the mod no longer selects an element of a hidden menu. When every choice of a menu is
  unavailable, it says so once and reminds that Escape goes back to the game.
- Beacons are silent while the game is paused.

## 0.12.0

**Important fix**
- **Works again with the October 2026 game update.** The game renamed its DLC window, which made
  0.11.0 fail on every frame: menus still spoke, but hover, galloping, radar, alerts and the
  tutorial stayed silent. Please update.
- **More robust**: each feature now runs on its own. If a future game update breaks one of them,
  its error is logged once, that feature is switched off, and the rest of the mod keeps working.

**Tutorial**
- **Clear instructions**, following the game's current step: what to do and where first ("Pick up
  the coins, 5 to the right", "build: Camp, 12 to the left", "Throw a coin to the vagrant",
  "Follow the ghost"), then the game's own text.
- **Tutorial beacon**: while a step is in progress, a beep leads to what the step concerns; the
  instruction is spoken when you get close, then "you are there". No step in progress, no beep
  (setting `TutorialBeacon`).
- **Tutorial journal** (F6, or LB+RB+X on the gamepad): every step in order, with what to do,
  whether it is done, in progress or to do, and where it is, updated each time a line is read.
  End walks there. F6 or Escape closes it.

**Beacons**
- **Sound beacon on any object** (Ctrl+B, or LB+RB+Y): on the selected item of the last list
  (scanner, radar, journal) or the object in front of you; a beep faster and louder when closer,
  only in the ear of its side; it stops with "you have arrived". Ctrl+B again stops it.
- **Alt+B** (LB+RB+B) stops every beacon, the tutorial one included until its next step.
- **Greed cave**: the heartbeat is replaced by the beacon, leading nest after nest to the bomb,
  then to the exit once the fuse is lit; each new target is announced (setting `CaveBeacon`).

**Sound**
- **Own audio output** (NAudio, MIT): the mod's sounds no longer depend on the game's volume, and
  their left/right position is exact (settings `IndependentAudio`, `ModSoundVolume`). Mount cries,
  taken from the game, still use its audio engine.

**Other**
- DLC window: also mentions the wishlist button.
- Gamepad: a shortcut held with LB no longer fires when RB is held too (LB+RB combinations).

## 0.11.0

- **Sounds of objects**: every kind of object has its own short sound (castle, wall, tower, farm,
  merchant, tree, camp, character, statue, treasure, danger, boat, puzzle, bomb, other building),
  played when the game selects it and when you gallop past it (on its side); each shop sounds like what it sells; mounts play their own cry
  from the game; the same sound lower means "to build", higher "to upgrade" (setting `HoverSounds`).
- **Sound radar** (N, or LB+Menu on the gamepad): the sound of every object around you, nearest
  first, one every 0.45 second (setting `SoundRadarDelay`), quieter when farther, only in the ear of its side. Range 30, 50 or 100, switched with
  Ctrl+N (RB+Menu), starting value in the configuration (`SoundRadarRange`).
- **Sound legend** (Alt+N): listen to every sound with its name.
- README: NVDA settings to use without the add-on (a profile for the game), and a tip for JAWS.
- The object sounds are recorded sounds from Kenney's CC0 packs (bell, pickaxe on stone, axe,
  coins, creaking wood...), one replaceable WAV file per sound in `Sounds\Earcons` (53 files).
- Sounds now play on separate audio channels, so overlapping sounds keep their side.
- Fixed: the sounds generated by the mod (pay chime, cave heartbeat) were silent: Unity 6's sound
  creation API cannot be used through Il2CppInterop; the engine's internal calls are used instead.
  A one-time audio self-test is written to the log at startup.

## 0.10.0

- **All the game's languages**: German, Spanish, Italian, Portuguese, Russian, Japanese, Korean,
  Simplified and Traditional Chinese, in addition to English and French. The new translations
  are AI-assisted and still need review by native speakers.
- **Call of Olympus world map**: the world view announces each island (oracle, god temples, quest
  islands, Mount Olympus), whether it is locked and which quest unlocks it; the island view (Enter)
  announces each island as left and right change it. The raw internal button names are no longer read.
- Startup: the title screen ("press a key"), the save warning, loading and the intro animation are
  announced, so a new player knows what is happening and when it is their turn.
- Greed cave (first version, to be reworked): a heartbeat guides you to the bomb inside the cave (faster and louder when closer, on
  the side where it is); the bomb's description gives its position, then the cliff portal's; when
  the bomb waits for its fuse, its action is "light the fuse, then get out of the cave fast".
- A short chime when the object in front of you can be paid right now (setting `PaySound`).
- DLC presentation window (new game): which DLC it presents and what Play, Buy and Cancel do.
- Peaceful difficulty warning: what it means (no Greed attacks, achievements disabled).
- The mod log lists the game's languages and their codes, for translators.
- Travel category: the boat bell and the gem chest are no longer named "boat".
- The set-sail point is no longer reported as unavailable when it is not; "unavailable right now" is only said
  in front of an object, where the game's answer is reliable.

## 0.9.0 — first public release

First public version of Kingdom Access, an accessibility mod that makes Kingdom Two Crowns
playable by blind and visually impaired players.

**Speech and controls**
- Speech through the screen reader (Tolk: NVDA, JAWS and others) with the Windows voice as a
  fallback; follows the game language (French and English included).
- Every shortcut on the keyboard and the gamepad, all configurable. Keyboard defaults avoid the
  game's keys and never use Shift (Left Shift triggers mount abilities). Gamepad: hold LB for
  navigation, RB for reports; the game ignores the pad while a layer is held.
- NVDA add-on (`kingdomAccessKeys`): game keys no longer interrupt speech while the game has the
  focus.

**Menus and screens**
- Standard menus, new game screen, map and timeline, blazon editor (every background and emblem
  described), end-of-island summary, tutorial ghost hints, on-screen texts.

**Around you**
- Object selected by the game: level, price, action (with target level), requirements or missing
  coins; moving to another object interrupts the previous announcement.
- While galloping: every useful object ridden past is announced.
- Kingdom and camp zones, day phases, reports (coins, time, mount, relic and abilities, compass,
  census).

**Finding things**
- Scanner by categories (only forest-edge trees in the trees category), radar, auto-walk and
  auto-run to any item, to the base, to the lost crown or behind the outer walls.

**Alerts**
- Enemies in three levels with directional sounds, lost crown, abilities ready.

**DLC content**
- Norse Lands puzzles (Heimdall, Thor, Hel, Loki), bomb expedition to the Greed cave, Call of
  Olympus objects, descriptions of every relic, artifact, Dead Lands monarch power and mount
  ability.

See the README for what still needs testing.
