<p align="center">
  <a href="README.md"><img alt="한국어" src="https://img.shields.io/badge/%ED%95%9C%EA%B5%AD%EC%96%B4-%ED%95%9C%EA%B5%AD%EC%96%B4%EB%A1%9C%20%EB%B3%B4%EA%B8%B0-6e7681?style=for-the-badge"></a>
  <a href="README.en.md"><img alt="English (this page)" src="https://img.shields.io/badge/English-This%20page-1f6feb?style=for-the-badge"></a>
</p>

### ⚠️ IMPORTANT NOTICE / DISCLAIMER

- **Original Author:** sgtlaggy
- **Original Repository:** spt-quest-tweaks
- **Original Link:** https://github.com/sgtlaggy/spt-quest-tweaks
- **License:** MIT (the original repository's `LICENSE` file is preserved unchanged)

1. **Reflection & Take-Downs:** I deeply reflect on the ECOT incident. As an AI-assisted "vibe coder," I will immediately delete files if the original authors ask.
2. **No Re-Distribution:** These ported builds are unverified, temporary fixes. Please do NOT re-upload or share them anywhere else.
3. **Do Not Pester Original Authors:** Never report bugs or pester original modders regarding issues from my unofficial ports.
4. **Full Credit & Respect:** I will always credit original creators on GitHub and prioritize their decisions above all else.
5. **Support Original Creators:** Instead of using my ports, please visit the original authors' Forge pages to leave kind words or tips.

---

## Changelog

The full changelog (12 entries) is in the [`changelog/`](changelog/) folder, 10 per file (higher number = newer, latest: [`CHANGELOG-002.md`](changelog/CHANGELOG-002.md)). Per-release summaries: [Releases](../../releases).

---

# sgtlaggy's Quest Tweaks (zzap fork)

⚠️ Removing the mod is generally safe, but its effects may remain on quests already in progress.

## Installation

Extract the zip directly into the SPT folder (`E:\SPT 4.1`).

| File | Location | Purpose |
|---|---|---|
| `sgtlaggyQuestTweaks.dll`, `config.json`, `README.md` (original English), `README_KR.md` | `SPT_Runtime\user\mods\sgtlaggyQuestTweaks\` | Server mod (the quest relaxation functionality) |
| `QuestTweaksLive.dll` | `BepInEx\plugins\` | F12 settings menu (optional — the server mod works with `config.json` alone) |

## New feature 1: relaxation tags

Use `QualityOfLife.showRelaxedTag` in `config.json` (default `true`), or F12 → `1. 표시` (Display) →
`완화 표시 붙이기` (Add relaxation tags). Tags are red (change with F12 → `완화 표시 색상` (Relaxation tag color), e.g. `#FFD040` for yellow).

```
삼림(Woods)에서 볼트액션 소총을 사용하여 헤드샷으로 PMC 사살하기 [퀘스트 완화됨: 무기 무관 · 부위 무관 · 목표 5→3]
```

Types of tags added:

| Tag | Meaning |
|---|---|
| 대상 무관 (Any target) / 무기 무관 (Any weapon) / 부착물 무관 (Any attachments) / 부위 무관 (Any body part) / 거리 무관 (Any distance) / 시간대 무관 (Any time of day) | The corresponding restriction is removed |
| 맵 무관 (Any map) / 구역 무관 (Any zone) / 구역→맵 전체 (Zone → entire map) | Location restrictions are removed or expanded |
| 착용 장비 무관 (Any worn gear) / 적 장비 무관 (Any enemy gear) / 본인 상태 무관 (Any player condition) / 적 상태 무관 (Any enemy condition) | Gear/health condition requirements are removed |
| FIR 불필요 (FIR not required) | Removes the found-in-raid requirement for handed-over items |
| 목표 5→3 (Target 5→3) / 수량 10→5 (Quantity 10→5) | Changes the kill count / handover or placement count |
| 설치 20→5초 (Placement 20→5 seconds) | Changes item/marker placement time |
| 한 판 제한 없음 (No single-raid restriction) | Removes the "in a single raid" requirement |
| TRG M10 허용 (TRG M10 allowed) | Adds the M10 to The Tarkov Shooter |

## New feature 2: live F12 settings

In-game, press **F12** (BepInEx Configuration Manager) → `Quest Tweaks Live (F12)`.

- At game startup, loads the server's `config.json` values into the F12 menu (**the server is authoritative**).
- Changes in F12 are sent to the server after about 1 second. The server saves them to `config.json`
  and reapplies quest relaxation from scratch (**no server restart needed**).
- Results appear under `0. 상태` (Status) → `서버 연결 상태` (Server connection status), e.g. `적용 완료 (10:21:03, 문구 17개 갱신)` (Applied at 10:21:03; 17 texts updated).
- Settings unavailable in F12: `exemptQuests`, `onlyQuests`, `questOverrides` (quest ID
  lists, so edit them directly in `config.json`).

## What to check if tags do not appear

1. **At least one relaxation setting must be enabled** — the default `config.json` has everything set to `false`,
   so no requirements are relaxed and no tags appear. Example: F12 → `2. 조건 제거` (Remove conditions) → enable `부위 제한 해제` (Remove body part restriction).
2. Check the **server console** for `[QuestTweaks] tagged N relaxed quest objectives (kr)` (if N is 0, see item 1).
3. Check that **F12 → `0. 상태` (Status)** says `서버와 동기화됨` (Synced with server); failure means the plugin cannot communicate with the server.
4. Check **`BepInEx\LogOutput.log`** for `relaxed-quest tags received: N` and `relaxed-tag patch failed`.
5. Make sure the game language is **Korean** (tags are Korean only).

## Known limitations (important)

- **Relaxations that do not normally affect quests accepted before enabling them**: daily/weekly quest requirements (saved in the profile when generated),
  quest waiting timers already running (their end time is saved in the profile), and starter quests already recorded as locked in the profile.
  → The `이미 받은 퀘스트에도 적용` (Apply to already accepted quests) option can address this (see the changelog above). Regular quest requirements/counts already apply to existing progress.
- Daily/weekly quests do not receive kill count, handover count, time, map, zone, gear, or health condition relaxation (this limitation also existed in the original mod).

- **No server restart is needed, but when changes appear in the game is unverified.**
  - Text (relaxation tags): the plugin immediately overwrites Korean text already loaded by the game.
    The code should apply it immediately, but **this is unverified in-game**. You may need to close
    and reopen an already open quest window. If it does not change, restart only the game (leave the server running).
  - Quest requirements (actual checks): changes apply immediately on the server, but the game uses
    quest information it has already downloaded, so expect them **from the next raid; restarting the game is the reliable option**.
- Relaxation tags are **only for the Korean (`kr`) client**. English and other languages retain their original text.
- Daily/weekly repeatable quest tags cover only target/weapon/body part/distance/FIR (these are the only settings the server applies to repeatables).
- Loads last among all mods. When used with `AddMissingQuestRequirements`, that mod adds
  modded weapons first, then this mod relaxes the resulting requirements (enabling weapon restriction removal
  clears the expanded weapon list as well = any weapon is allowed).
- Changing a value in F12 resaves `config.json`, removing comments (`//`) from the file.

## Existing features (original)

### Quality of life (`QualityOfLife`)

- **Reveal all hidden objectives** (`revealAllQuestObjectives`) — shows objectives from the start
  that would normally appear after completing other objectives. ⚠️ Objectives may be completed out of order,
  and revealed objectives stay visible on in-progress quests after disabling the setting or removing the mod.
- **Reveal unknown rewards** (`revealUnknownRewards`) — shows the actual items instead of "Unknown reward."
- **Remove waiting times** (`removeTimeGates`) — removes waiting times between quests such as Gunsmith.

### Remove conditions (`GlobalConditions`)

🔃 marks settings that also apply to repeatable quests by default (`affectRepeatables`).

- 🔃 Kill target (PMC, Scav, boss, etc.) — `removeTarget`
- 🔃 Weapons and attachments — `removeWeapon`, `removeWeaponMods`
- Gear — `removeSelfGear`, `removeEnemyGear`
- Health effects (concussion, dehydration, etc.) — `removeSelfHealthEffect`, `removeEnemyHealthEffect`
- 🔃 Body part — `removeBodyPart`
- 🔃 Distance — `removeDistance`
- Time — `removeTime`
- Map — `removeMap`
- Zone — `removeZone` (removing only the zone while keeping the map expands the zone to the entire map)
- 🔃 FIR (found in raid) — `removeFindInRaid`
- Single-raid restriction ("in a single raid") — `removeInOneRaid`
- Remove transit objectives — `removeTransit` (also removes that quest's single-raid restriction)
- Remove the final "survive and extract" objective — `removeSurviveAfter` (only for quests with other objectives)

### Kill / handover / placement counts (`GlobalConditions`)

- `eliminationCount` / `eliminationPercent`, `handoverItemCount` / `handoverItemPercent`,
  `plantItemCount` / `plantItemPercent` / `plantItemTime` (leaving items),
  `placeProtectCount` / `placeProtectPercent` / `placeProtectTime` (placing markers/cameras)
- Negative values (`-1`) leave things unchanged. A fixed value (`Count`) takes priority over a percentage (`Percent`). A percentage result of 0 becomes 1.
  **A fixed value of 0 deletes the objective itself.** `…Time` is placement time in seconds.
- Does not apply to quest items (such as the Bronze pocket watch) or keys/keycards.

### Per-quest settings

- `questOverrides` — individual quest settings. Format: `{"퀘스트ID": {"removeZone": true}}`.
  `true` = remove, `false` = original behavior, omitted/`null` = use global settings. These always apply
  regardless of `onlyQuests`/`exemptQuests`.
- `onlyQuests` — modifies only quests in this list.
- `exemptQuests` — skips quests in this list.
- `debug` — when `true`, writes `quests_before.json`/`quests_after.json` in the mod folder.
- Find quest IDs at [Tarkynator](https://tarkynator.com/quests?scope=global).
  Repeatable quest IDs: PMC daily `615ffc701c97c768137e719b`, weekly `618035d38012292db3081bf0`,
  Scav daily `62825ef60e88d037dc1eb426`.

### Special cases (`SpecialCases`)

- **Require only a level for Lightkeeper** (`lightkeeperOnlyRequireLevel`) — replaces the starting
  requirements of `Network Provider - Part 1` with this level alone. `0` disables it.
- **Add SAKO TRG M10 to The Tarkov Shooter 1–6** (`tarkovShooterM10`) — BSG added it only to 7 and 8.
- **Backport Collector prerequisites** (`collectorPrerequisiteBackport`, based on EFT 1.1.0.0) — completely
  replaces prerequisites: the 7 standard traders at LL4, Fence reputation 3+, PMC level 40, A Shooter Born in Heaven,
  The Tarkov Shooter - Part 4, Sew It Good - Part 4, and Chemical - Part 4 or Big Customer
  or Out of Curiosity. Incompatible with mods such as Start Collector Early.

## Build it yourself

```
dotnet build -c Release
```

If game files are found in `E:\SPT 4.1` (use `-p:SptRoot="게임 폴더"` for another location), the F12 plugin is also built
and included as `BepInEx\plugins\QuestTweaksLive.dll` in `dist\sgtlaggyQuestTweaks-<버전>.zip`.
If they are not found, only the server mod is built, with a `F12 plugin (QuestTweaksLive.dll) not built` warning.
