## Note to Reviewers
This project was developed under tight constraints (VRChat UdonSharp and networking limitations) and does not reflect my current code quality standards. For more representative examples of my work, please see my pinned repositories or visit my [portfolio](https://studioviolet.net/).

![Blackjack System 1](https://user-images.githubusercontent.com/28989460/201808178-fa195fc6-f1e8-4de0-ac4d-749f6b39109c.PNG)

#### VRCBlackjack is a prefab that allows you to create multiple tables and play Blackjack with your friends! With 7 players per table, both manual and automatic dealing, and a full chip system, it is jam-packed with features that'll make you and your friends have fun for hours!

[Demo World](https://vrchat.com/home/world/wrld_41007480-7a8b-44f3-a97e-57a83d3512ce) | [Gumroad](https://centauri.gumroad.com/l/VRCBlackjack)
---
![Blackjack System](https://user-images.githubusercontent.com/28989460/201807936-13f4e014-e947-4b1f-911b-d4e3470f99e1.PNG)
---

## Requirements

- VRCSDK3 - Latest
- Udonsharp 1.0 or higher (Get through VRChat Creator Companion)
- TextMeshPro (Should automatically import)
---
## Setup Instructions

1) Drag and drop the `Blackjack System` prefab into the root of your hierarchy! It will automatically unpack, and we will be using this for all modifications to the tables.

2) Add however many tables you'd like (recommended: 1 to 4 to keep network load low).

3) Configure individual table options from the `Blackjack System` root inspector (`BlackjackWorldController`): global chip toggle (`UseChipSystem`), per-table `UsingChips` (preserved when global chips are enabled), deck count (seeded into `BlackjackRulesManager` on start), helper displays, and `CanChangeSettings` (respected by both the dealer UI and the runtime Rules Panel).

4) Move tables where you want them while keeping them enabled on start so every UdonSharp script initializes cleanly.

5) The shipped `Blackjack.prefab` and `Player 0.prefab` already include the Cut Deck visual, Action UI (`Next Hand`, `Double`, `Split`, `Surrender`, `Insurance`), Rules Panel, Shoe & Count Indicator, Strategy Wall (with separate `18+` and `17` hard rows), and Emergency Take Over & Reset control. If you modify prefab layout builders, run `Tools > VRCBlackjack > Setup Rules & Action UI on Prefabs` in Unity Editor to regenerate them.

---

## Validation & Runtime Notes

- **Phase Deadlines & Sit-Out:** Cut Deck, Early Surrender, Insurance, and Player Turns all use server-time deadlines (`Controller.PhaseDeadlineServerTime`) with configurable timeout seconds and countdown text on `Player.Timer`. Timed-out seats auto-resolve (50% cut, decline, or stand) and sit out subsequent rounds until they act or click `NEXT HAND`.
- **Owner Recovery:** During active rounds the table owner publishes `OwnerHeartbeatServerTime` every 2 seconds. If the owner stalls past the stale threshold, non-owners see the emergency Take Over & Reset button to claim the table (`Controller`, `Dealer`, `Deck`, `RulesManager`) and reset cleanly.
- **EditMode Tests:** Run Unity Test Runner (EditMode) filtered to `CentauriCore.Blackjack.Tests` to validate rules, payouts, shoe rebuild, advisor divergences, and true-count truncation.
- **Cut Deck Fallback:** If an active cutter seat lacks a `CutDeckVisual`, the shoe auto-cuts at 50% instead of waiting indefinitely.

---

## Important Notes

While the individual tables DO support the ability to be disabled during runtime, this has not been fully tested, and the table must be enabled on world load to allow initialization!

This table only supports U# 1.0+! Any version before 1.0 are not supported!

Currently, render textures for the dealer camera are stored in Assets/BlackjackGeneratedAssets! Attempting to move this folder will just cause it to generate a new one! This will be changed in later versions!

Unless absolutely required, handle all modifications to the table settings through the Blackjack System root gameobject script. Manually editing values in each table is not fully supported!

---

## Credits

- Centauri | Developer
- Sentinel373 | Blackjack Table Mesh
- FiyCsf | Table Textures
- Three Ribbon Studios | Audio

---
Copyright 2022 CentauriCore

Licensed under the Apache License, Version 2.0 (the "License");
you may not use this file except in compliance with the License.
You may obtain a copy of the License at

    http://www.apache.org/licenses/LICENSE-2.0

Unless required by applicable law or agreed to in writing, software
distributed under the License is distributed on an "AS IS" BASIS,
WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
See the License for the specific language governing permissions and
limitations under the License.


