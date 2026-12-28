# 에셋 목록

모든 라이선스는 받은 묶음 안의 라이선스 파일로 확인했다(2026-12-19). 소리는 받은 페이지의 라이선스 칸이 CC0인 것을 하나씩 확인했다(2026-12-19). v0.2에서 더 가져온 Medieval 모델과 rubberduck 소리도 같은 묶음을 다시 받아 같은 방법으로 확인했다(2026-12-25: Medieval `LICENSE.txt`, 두 소리 페이지의 라이선스 칸 CC0).

## 외부 에셋

| 이름 | 제작자 | 주소 | 라이선스 | 위치 |
|---|---|---|---|---|
| KayKit: Medieval Hexagon Pack 1.0 | Kay Lousberg (kaylousberg.com) | https://github.com/KayKit-Game-Assets/KayKit-Medieval-Hexagon-Pack-1.0 | CC0 1.0 | `Assets/Art/KayKit/Medieval/` (`LICENSE.txt`) |
| KayKit: Character Pack Skeletons 1.0 | Kay Lousberg | https://github.com/KayKit-Game-Assets/KayKit-Character-Pack-Skeletons-1.0 | CC0 1.0 | `Assets/Art/KayKit/Skeletons/` (`LICENSE.txt`) |
| KayKit: Adventurers Character Pack 1.0 | Kay Lousberg | https://github.com/KayKit-Game-Assets/KayKit-Character-Pack-Adventures-1.0 | CC0 1.0 | `Assets/Art/KayKit/Adventurers/` (`LICENSE.txt`) |
| Jua 글꼴 | The Jua Project Authors (2018) | https://github.com/google/fonts/tree/main/ofl/jua | SIL Open Font License 1.1 | `Assets/Fonts/` (`OFL.txt`) |
| Fantasy UI Borders 1.0 | Kenney (kenney.nl) | https://opengameart.org/sites/default/files/kenney_fantasy-ui-borders.zip | CC0 1.0 | `Assets/Art/UI/KenneyBorders/` (`License.txt`) |
| UI Pack: RPG Extension | Kenney Vleugels (kenney.nl) | https://opengameart.org/sites/default/files/UIpack_RPG.zip | CC0 1.0 | `Assets/Art/UI/KenneyRpg/` (`license.txt`) |
| 50 RPG sound effects | Kenney (kenney.nl) | https://opengameart.org/content/50-rpg-sound-effects | CC0 1.0 | `Assets/Audio/` (아래 "소리" 표) |
| 80 CC0 RPG SFX | rubberduck | https://opengameart.org/content/80-cc0-rpg-sfx | CC0 1.0 | `Assets/Audio/` (아래 "소리" 표) |
| 100 CC0 SFX | rubberduck | https://opengameart.org/content/100-cc0-sfx | CC0 1.0 | `Assets/Audio/` (아래 "소리" 표) |
| Interface Sounds | Kenney (kenney.nl) | https://opengameart.org/content/interface-sounds | CC0 1.0 | `Assets/Audio/` (아래 "소리" 표) |
| Bones Rattle | congusbongus (blukotek의 freesound 249319, CC0를 고친 것) | https://opengameart.org/content/bones-rattle | CC0 1.0 | `Assets/Audio/` (아래 "소리" 표) |
| Swishes Sound Pack | artisticdude | https://opengameart.org/content/swishes-sound-pack | CC0 1.0 | `Assets/Audio/` (아래 "소리" 표) |
| Happy and sad tuba fanfare | Trex0n | https://opengameart.org/content/happy-and-sad-tuba-fanfare | CC0 1.0 | `Assets/Audio/` (아래 "소리" 표) |
| Fireplace Sound Loop | PagDev | https://opengameart.org/content/fireplace-sound-loop | CC0 1.0 | `Assets/Audio/` (아래 "소리" 표) |
| Medieval: Battle | RandomMind | https://opengameart.org/content/medieval-battle | CC0 1.0 | `Assets/Audio/` (아래 "소리" 표) |
| Medieval: Minstrel Dance | RandomMind | https://opengameart.org/content/medieval-minstrel-dance | CC0 1.0 | `Assets/Audio/` (아래 "소리" 표) |
| Medieval: Victory Theme | RandomMind | https://opengameart.org/content/medieval-victory-theme | CC0 1.0 | `Assets/Audio/` (아래 "소리" 표) |
| Medieval: Defeat Theme | RandomMind | https://opengameart.org/content/medieval-defeat-theme | CC0 1.0 | `Assets/Audio/` (아래 "소리" 표) |
| TextMeshPro 필수 리소스 (셰이더와 설정) | Unity Technologies | Unity 패키지 `com.unity.ugui` 2.0.0의 `Package Resources/TMP Essential Resources.unitypackage` | Unity Companion License | `Assets/TextMesh Pro/` (`LICENSE.md`) |

`Assets/StreamingAssets/licenses.txt`에는 위 표의 묶음 이름을 모두 적는다(`App_credits_every_external_pack_listed_in_assets_md`). CC0는 출처 표시가 필수는 아니지만 크레딧에 Kay Lousberg, Kenney, RandomMind, rubberduck, artisticdude, congusbongus, blukotek, Trex0n, PagDev를 적는다. Jua는 글꼴 파일만 따로 팔 수 없고, 배포할 때 `OFL.txt`를 함께 둔다. 그래서 `Assets/StreamingAssets/licenses.txt`에 OFL 전문과 위 제작자 이름을 적어 APK 안에 `assets/licenses.txt`로 넣는다. 글꼴이나 제작자가 바뀌면 함께 고친다. 게임 안의 크레딧 화면은 아직 없다.

### 가져온 파일

- Medieval: `hexagons_medieval.png`
  - Tiles: `hex_grass.fbx` (강 판의 물과 다리는 육각 타일과 줄이 맞지 않아 코드로 그린다. 그래서 받았던 `hex_water`, `hex_river_*`, `hex_coast_*`는 Task 11에서 지웠다)
  - Nature: `waterlily_A.fbx`, `waterlily_B.fbx`, `waterplant_A.fbx`, `waterplant_B.fbx`, `waterplant_C.fbx`, `hills_A.fbx`, `hills_A_trees.fbx`, `hills_B_trees.fbx`, `hills_C_trees.fbx`, `mountain_A_grass_trees.fbx`, `mountain_B_grass_trees.fbx`, `rock_single_C.fbx`, `rock_single_D.fbx`, `rock_single_E.fbx`, `tree_single_A.fbx`, `tree_single_B.fbx`, `trees_A_large.fbx`, `trees_A_medium.fbx`, `trees_A_small.fbx`, `trees_B_large.fbx`, `trees_B_medium.fbx`, `trees_B_small.fbx`
  - Buildings: `building_mine_blue.fbx`, `building_mine_green.fbx`, `building_mine_red.fbx`, `building_mine_yellow.fbx`(금광 단계별 색), `building_watermill_red.fbx`(강 판 장식. 다른 색 물레방아와 높은 돌다리 `building_bridge_A/B`는 쓰지 않아 Task 11에서 지웠다), `building_castle_blue.fbx`, `building_grain.fbx`, `building_home_A_red.fbx`, `building_home_B_red.fbx`, `building_tower_A_blue.fbx`, `building_tower_A_green.fbx`, `building_tower_A_red.fbx`, `building_tower_A_yellow.fbx`, `building_tower_B_blue.fbx`, `building_tower_B_green.fbx`, `building_tower_B_red.fbx`, `building_tower_B_yellow.fbx`, `building_tower_base_blue.fbx`, `building_tower_base_green.fbx`, `building_tower_base_red.fbx`, `building_tower_base_yellow.fbx`, `building_tower_catapult_blue.fbx`, `building_tower_catapult_green.fbx`, `building_tower_catapult_red.fbx`, `building_tower_catapult_yellow.fbx`, `building_well_blue.fbx`, `building_windmill_red.fbx`, `fence_wood_straight.fbx`, `projectile_catapult.fbx`, `wall_straight_gate.fbx`
  - Props: `barrel.fbx`, `crate_A_big.fbx`, `bucket_arrows.fbx`, `flag_blue.fbx`, `flag_green.fbx`, `flag_red.fbx`, `flag_yellow.fbx`, `resource_lumber.fbx`, `sack.fbx`, `wheelbarrow.fbx`
- Skeletons: `Skeleton_Axe.fbx`, `Skeleton_Blade.fbx`, `Skeleton_Crossbow.fbx`, `Skeleton_Mage.fbx`, `Skeleton_Minion.fbx`, `Skeleton_Rogue.fbx`, `Skeleton_Shield_Large_A.fbx`, `Skeleton_Shield_Large_B.fbx`, `Skeleton_Shield_Small_A.fbx`, `Skeleton_Shield_Small_B.fbx`, `Skeleton_Staff.fbx`, `Skeleton_Warrior.fbx`, `skeleton_texture.png`
- Adventurers: `arrow.fbx`, `RogueHooded.fbx`(궁수 모습과 석궁), `rogue_texture.png`, `Knight.fbx`, `Barbarian.fbx`, `Mage.fbx`(영웅 셋. 쓰는 동작 여섯 개만 가져온다), `knight_texture.png`, `barbarian_texture.png`, `mage_texture.png` (2026-12-26 같은 묶음에서 받음. 무기는 모델 안에 들어 있어 따로 받은 `axe_2handed.fbx`, `staff.fbx`는 넣지 않았다), `sword_1handed.fbx`, `shield_badge.fbx`(v0.4 훈련소 병사의 칼과 방패. 2026-12-26에 같은 묶음에서 받아 둔 것을 2026-12-28에 넣었다. 기사 색표를 쓴다. 병사의 창은 받지 않고 코드로 만든다)
- Jua: `Jua-Regular.ttf`
- Kenney Fantasy UI Borders: `panel-border-005.png`(PNG/Double/Border)
- Kenney UI Pack RPG: `panel_beigeLight.png`, `arrowBrown_right.png`
- TextMeshPro: 함께 들어 있던 글꼴(Liberation Sans)과 그림 문자는 쓰지 않으므로 지웠다.

### 소리

`tools/audio/bake.py`가 위 묶음에서 잘라 겹치고 크기를 맞추어 만든다(numpy가 필요하다. v0.2의 10개는 임시 venv에 numpy만 넣고 `... bake.py <묶음> <나갈 폴더> MagicFire,MagicHit,...`로 그 이름만 구웠다). 효과음은 `Assets/Audio/Sfx/`, 음악은 `Assets/Audio/Music/`에 있다. 모두 CC0다.

| 파일 | 쓴 원본 |
|---|---|
| `Place_1.wav`, `Place_2.wav` | 80 CC0 RPG SFX `wood_03`, `wood_05` + Kenney RPG `footstep08`, `footstep06` |
| `Upgrade_1.wav` | 80 CC0 RPG SFX `wood_02`, `wood_05`, `wood_03`, `item_gem_04` + Interface Sounds `confirmation_002` |
| `Sell_1.wav` | Kenney RPG `handleCoins` + 80 CC0 RPG SFX `wood_05` |
| `ArrowFire_1.wav`, `ArrowFire_2.wav`, `ArrowFire_3.wav`, `ArrowFire_4.wav` | Swishes `swish-10`~`swish-13` + Interface Sounds `pluck_001`, `pluck_002` |
| `ArrowHit_1.wav`, `ArrowHit_2.wav`, `ArrowHit_3.wav` | 100 CC0 SFX `hit_01`, `hit_02`, 80 CC0 RPG SFX `wood_02` + Bones Rattle `0` |
| `CatapultFire_1.wav`, `CatapultFire_2.wav` | 100 CC0 SFX `door_close_03`, `door_close_04` + Swishes `swish-8`, `swish-9` |
| `BoulderHit_1.wav`, `BoulderHit_2.wav`, `BoulderHit_3.wav` | 100 CC0 SFX `slam_02`, `slam_03`, `slam_04` + 80 CC0 RPG SFX `stones_01`, `stones_04`, `stones_03` |
| `FireBurn_1.wav`, `FireBurn_2.wav` | 80 CC0 RPG SFX `spell_fire_06`, `spell_fire_01` |
| `FireLoop.wav` | Fireplace Sound Loop `fire.wav`의 5초 |
| `EnemyDie_1.wav`, `EnemyDie_2.wav`, `EnemyDie_3.wav`, `EnemyDie_4.wav` | Bones Rattle `0`~`9`를 네 개씩 겹친 것 |
| `Leak_1.wav` | 100 CC0 SFX `gong_02` 두 번 + `slam_02` |
| `WaveStart_1.wav` | Happy and sad tuba fanfare `fanfarehappy` |
| `WaveClear_1.wav` | Interface Sounds `confirmation_004` + 80 CC0 RPG SFX `item_coins_02` |
| `Button_1.wav` | 100 CC0 SFX `switch_01` |
| `Denied_1.wav` | Interface Sounds `error_004` |
| `MagicFire_1.wav`, `MagicFire_2.wav`, `MagicFire_3.wav` | 80 CC0 RPG SFX `spell_01`, `spell_02`, `spell_01` + `item_gem_01`~`item_gem_03` |
| `MagicHit_1.wav`, `MagicHit_2.wav`, `MagicHit_3.wav` | 100 CC0 SFX `glass_01`~`glass_03` + `hit_03` |
| `ChainZap_1.wav`, `ChainZap_2.wav` | 100 CC0 SFX `noise_01`, `noise_02` + 80 CC0 RPG SFX `spell_02`(1.6배 높게) |
| `BeamLoop_1.wav` | 80 CC0 RPG SFX `spell_fire_03`, `spell_fire_04`를 낮춰 겹치고 1.4초로 이은 반복 소리 |
| `FrostPulse_1.wav`, `FrostPulse_2.wav` | 80 CC0 RPG SFX `spell_02`(높은 소리를 걷음) + 100 CC0 SFX `glass_04`, `glass_05` |
| `Freeze_1.wav`, `Freeze_2.wav` | 100 CC0 SFX `glass_02`+`glass_05`, `glass_03`+`glass_04` |
| `MineCoins_1.wav`, `MineCoins_2.wav`, `MineCoins_3.wav` | 80 CC0 RPG SFX `item_coins_01`, `item_coins_03`, `item_coins_04` |
| `Revive_1.wav` | 80 CC0 RPG SFX `spell_01`을 뒤집은 것 + `creature_misc_03` |
| `KingRoar_1.wav` | 80 CC0 RPG SFX `creature_roar_01`, `creature_roar_03`을 낮춘 것 |
| `KingSummon_1.wav` | 100 CC0 SFX `gong_01`, `slam_05` + 80 CC0 RPG SFX `creature_roar_02`(낮춘 것) |
| `HeroTaunt_1.wav` | 위의 `KingRoar_1.wav`를 1.3배 높인 것 + `Leak_1.wav`(징)를 1.15배 높여 작게 겹친 것 (`tools/audio/hero_sfx.py`) |
| `HeroWhirl_1.wav` | 위의 `ArrowFire_1.wav`~`ArrowFire_4.wav`를 0.62배로 낮춰 0.24초마다 이은 것 + `CatapultFire_1.wav` (`tools/audio/hero_sfx.py`) |
| `MeteorCall_1.wav` | 위의 `MagicFire_1.wav` + `FireBurn_1.wav`를 0.72배로 낮춰 점점 키운 것 (`tools/audio/hero_sfx.py`) |
| `MeteorImpact_1.wav` | 위의 `BoulderHit_1.wav`를 0.75배로 낮춘 것 + `KingSummon_1.wav` + `FireBurn_2.wav` (`tools/audio/hero_sfx.py`) |
| `SwordClash_1.wav`, `SwordClash_2.wav` | 위의 `MagicHit_2.wav`, `MagicHit_3.wav`를 1.25배, 1.1배 높여 자른 것 + `Freeze_2.wav`, `Freeze_1.wav`를 높인 것 + `ArrowHit_1.wav`, `ArrowHit_2.wav`의 앞 0.15초 (`tools/audio/hero_sfx.py`, 훈련소 병사의 칼 소리) |
| `Menu.flac` | Medieval: Minstrel Dance (120박에서 반복) |
| `Battle.flac` | Medieval: Battle (120박에서 반복) |
| `Win.flac` | Medieval: Victory Theme의 앞 6.7초 |
| `Lose.flac` | Medieval: Defeat Theme의 앞 7.1초 |

## 코드로 만든 것

`Assets/Art/Generated/`의 파일은 `SceneBuilder.Build`가 만든다(판마다 `Assets/Editor/Boards/`). 직접 고치지 않는다.

| 파일 | 내용 |
|---|---|
| `meadow_palette.png` | KayKit `hexagons_medieval.png`(CC0)에서 잔디와 나뭇잎 칸의 색만 바꾼 것 |
| `knight_palette.png`, `barbarian_palette.png` | KayKit `knight_texture.png`, `barbarian_texture.png`(CC0)에서 영웅의 주색만 바꾼 것(기사는 파르스름한 갑옷과 파란 망토, 바바리안은 붉은 옷). `HeroPrefabs`의 식으로 만든다 |
| `wood_planks.png`, `road.png`, `river.png`, `soft_shadow.png`, `scorch.png` | 나무, 길, 강물과 물가, 그림자, 그을린 자리 텍스처 (외부 그림 없음) |
| `board_frame`, `board_shadow`, `road`, `road_river`, `river_water`, `bridge`, `table`, `die`, `meadow_details`, `river_details`, `cave_dark`, `flame`, `bone`, `ground_quad`, `arrow_tail`, `fx_piece`, `fx_coin`, `hero_halo` (`.asset`) | 판 테두리, 그림자 띠, 길(두 지도), 강물 띠, 나무 다리, 탁자, 주사위, 꽃과 풀, 동굴 안쪽, 불꽃, 뼈, 바닥 사각형, 화살 꼬리, 파편, 금화 자리 모양, 영웅 발밑 고리 |
| `fx_puff.png`, `fx_ring.png`, `fx_spark.png`, `fx_tail.png` | 먼지, 바닥 고리, 반짝임, 화살 꼬리 (외부 그림 없음) |
| `skull.asset` | KayKit `Skeleton_Minion.fbx`(CC0)의 머리 부분만 떼어 낸 것 |

`Assets/Prefabs/`의 파일은 `PrefabBuilder.Build`가 만든다(`RewardPopup`은 `FxBuilder.Build`). 소리 목록 `Assets/Audio/SoundBank.asset`도 `FxBuilder.Build`가 만든다. 장면 전체는 `FxBuilder.BuildAll` 하나로 만든다. `Meshes/`의 메시는 위 KayKit 모델(CC0)을 합치고 단순하게 하거나 색표 위치만 바꾼 것이다. 마법 탑의 수정과 금테, 서리 탑의 얼음과 눈, 금광의 금 더미, 해골 왕의 금관은 `TowerPrefabs`와 `PrefabBuilder`가 코드로 만든 모양이고 KayKit 색표의 칸만 쓴다(외부 그림 없음). 수정은 `ArcaneGlow`(보라), 얼음은 `CrystalGlow`(하늘빛) 재질로 조금 스스로 빛난다.

UI 그림은 다음과 같이 만든다. 직접 고치지 않는다.

| 파일 | 만드는 곳 | 내용 |
|---|---|---|
| `Assets/Art/UI/Generated/` | `UiBuilder.Build` (`UiArt.cs`, `UiArt.Screens.cs`, `UiArt.Fx.cs`) | 나무 판, 버튼, 아이콘, 천 띠, 빛, 슬라이더와 스위치, 밧줄, 붉은 가장자리 (외부 그림 없음) |
| `Assets/Art/UI/Portraits/` | `Capture.Portraits` | 위 타워 프리팹(KayKit, CC0)을 배경 없이 찍은 그림 30장(5종 × 6단계) |
| `Assets/Art/UI/Portraits/Castle.png`, `Castle_Won.png`, `Gate_Lost.png` | `Capture.Illustrations` | 시작 화면과 결과 화면의 성, 해골 문 그림. KayKit 성, 깃발, 바위, 해골 병사(CC0)를 배경 없이 찍은 것 |
| `Assets/Art/Icon/` | `Capture.AppIcon` (`AppIcon.cs`) | 앱 아이콘. KayKit 성, 나무, 잔디 타일(CC0)을 찍은 앞 그림과 코드로 그린 햇살 바탕 |
| `Assets/Fonts/Jua SDF.asset`, `Jua SDF Outline.mat`, `Jua SDF Thick.mat` | `UiBuilder.Build` (`UiFont.cs`) | Jua(OFL)로 만든 SDF 글꼴과 테두리, 굵은 글자 재질 |
