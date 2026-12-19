# 에셋 목록

모든 라이선스는 받은 묶음 안의 라이선스 파일로 확인했다(2026-12-19).

## 외부 에셋

| 이름 | 제작자 | 주소 | 라이선스 | 위치 |
|---|---|---|---|---|
| KayKit: Medieval Hexagon Pack 1.0 | Kay Lousberg (kaylousberg.com) | https://github.com/KayKit-Game-Assets/KayKit-Medieval-Hexagon-Pack-1.0 | CC0 1.0 | `Assets/Art/KayKit/Medieval/` (`LICENSE.txt`) |
| KayKit: Character Pack Skeletons 1.0 | Kay Lousberg | https://github.com/KayKit-Game-Assets/KayKit-Character-Pack-Skeletons-1.0 | CC0 1.0 | `Assets/Art/KayKit/Skeletons/` (`LICENSE.txt`) |
| KayKit: Adventurers Character Pack 1.0 | Kay Lousberg | https://github.com/KayKit-Game-Assets/KayKit-Character-Pack-Adventures-1.0 | CC0 1.0 | `Assets/Art/KayKit/Adventurers/` (`LICENSE.txt`) |
| Jua 글꼴 | The Jua Project Authors (2018) | https://github.com/google/fonts/tree/main/ofl/jua | SIL Open Font License 1.1 | `Assets/Fonts/` (`OFL.txt`) |
| Fantasy UI Borders 1.0 | Kenney (kenney.nl) | https://opengameart.org/sites/default/files/kenney_fantasy-ui-borders.zip | CC0 1.0 | `Assets/Art/UI/KenneyBorders/` (`License.txt`) |
| UI Pack: RPG Extension | Kenney Vleugels (kenney.nl) | https://opengameart.org/sites/default/files/UIpack_RPG.zip | CC0 1.0 | `Assets/Art/UI/KenneyRpg/` (`license.txt`) |
| TextMeshPro 필수 리소스 (셰이더와 설정) | Unity Technologies | Unity 패키지 `com.unity.ugui` 2.0.0의 `Package Resources/TMP Essential Resources.unitypackage` | Unity Companion License | `Assets/TextMesh Pro/` (`LICENSE.md`) |

CC0는 출처 표시가 필수는 아니지만 크레딧에 Kay Lousberg와 Kenney를 적는다. Jua는 글꼴 파일만 따로 팔 수 없고, 배포할 때 `OFL.txt`를 함께 둔다.

### 가져온 파일

- Medieval: `hexagons_medieval.png`
  - Tiles: `hex_grass.fbx`
  - Nature: `hills_A.fbx`, `hills_A_trees.fbx`, `hills_B_trees.fbx`, `hills_C_trees.fbx`, `mountain_A_grass_trees.fbx`, `mountain_B_grass_trees.fbx`, `rock_single_C.fbx`, `rock_single_D.fbx`, `rock_single_E.fbx`, `tree_single_A.fbx`, `tree_single_B.fbx`, `trees_A_large.fbx`, `trees_A_medium.fbx`, `trees_A_small.fbx`, `trees_B_large.fbx`, `trees_B_medium.fbx`, `trees_B_small.fbx`
  - Buildings: `building_castle_blue.fbx`, `building_grain.fbx`, `building_home_A_red.fbx`, `building_home_B_red.fbx`, `building_tower_A_blue.fbx`, `building_tower_A_green.fbx`, `building_tower_A_red.fbx`, `building_tower_A_yellow.fbx`, `building_tower_B_blue.fbx`, `building_tower_B_green.fbx`, `building_tower_B_red.fbx`, `building_tower_B_yellow.fbx`, `building_tower_base_blue.fbx`, `building_tower_base_green.fbx`, `building_tower_base_red.fbx`, `building_tower_base_yellow.fbx`, `building_tower_catapult_blue.fbx`, `building_tower_catapult_green.fbx`, `building_tower_catapult_red.fbx`, `building_tower_catapult_yellow.fbx`, `building_well_blue.fbx`, `building_windmill_red.fbx`, `fence_wood_straight.fbx`, `projectile_catapult.fbx`, `wall_straight_gate.fbx`
  - Props: `barrel.fbx`, `crate_A_big.fbx`, `bucket_arrows.fbx`, `flag_blue.fbx`, `flag_green.fbx`, `flag_red.fbx`, `flag_yellow.fbx`, `resource_lumber.fbx`, `sack.fbx`, `wheelbarrow.fbx`
- Skeletons: `Skeleton_Axe.fbx`, `Skeleton_Blade.fbx`, `Skeleton_Crossbow.fbx`, `Skeleton_Mage.fbx`, `Skeleton_Minion.fbx`, `Skeleton_Rogue.fbx`, `Skeleton_Shield_Large_A.fbx`, `Skeleton_Shield_Large_B.fbx`, `Skeleton_Shield_Small_A.fbx`, `Skeleton_Shield_Small_B.fbx`, `Skeleton_Staff.fbx`, `Skeleton_Warrior.fbx`, `skeleton_texture.png`
- Adventurers: `arrow.fbx`, `RogueHooded.fbx`(궁수 모습과 석궁), `rogue_texture.png`
- Jua: `Jua-Regular.ttf`
- Kenney Fantasy UI Borders: `panel-border-005.png`(PNG/Double/Border)
- Kenney UI Pack RPG: `panel_beigeLight.png`, `arrowBrown_right.png`
- TextMeshPro: 함께 들어 있던 글꼴(Liberation Sans)과 그림 문자는 쓰지 않으므로 지웠다.

## 코드로 만든 것

`Assets/Art/Generated/`의 파일은 `MeadowSceneBuilder.Build`가 만든다. 직접 고치지 않는다.

| 파일 | 내용 |
|---|---|
| `meadow_palette.png` | KayKit `hexagons_medieval.png`(CC0)에서 잔디와 나뭇잎 칸의 색만 바꾼 것 |
| `wood_planks.png`, `road.png`, `soft_shadow.png`, `scorch.png` | 나무, 길, 그림자, 그을린 자리 텍스처 (외부 그림 없음) |
| `board_frame`, `board_shadow`, `road`, `table`, `die`, `meadow_details`, `cave_dark`, `flame`, `bone`, `ground_quad` (`.asset`) | 판 테두리, 그림자 띠, 길, 탁자, 주사위, 꽃과 풀, 동굴 안쪽, 불꽃, 뼈, 바닥 사각형 모양 |
| `skull.asset` | KayKit `Skeleton_Minion.fbx`(CC0)의 머리 부분만 떼어 낸 것 |

`Assets/Prefabs/`의 파일은 `PrefabBuilder.Build`가 만든다. `Meshes/`의 메시는 위 KayKit 모델(CC0)을 합치고 단순하게 하거나 색표 위치만 바꾼 것이다.

UI 그림은 다음과 같이 만든다. 직접 고치지 않는다.

| 파일 | 만드는 곳 | 내용 |
|---|---|---|
| `Assets/Art/UI/Generated/` | `UiBuilder.Build` (`UiArt.cs`, `UiArt.Screens.cs`) | 나무 판, 버튼, 아이콘, 천 띠, 빛, 슬라이더와 스위치 (외부 그림 없음) |
| `Assets/Art/UI/Portraits/` | `Capture.Portraits` | 위 타워 프리팹(KayKit, CC0)을 배경 없이 찍은 그림 12장 |
| `Assets/Art/UI/Portraits/Castle.png`, `Castle_Won.png`, `Gate_Lost.png` | `Capture.Illustrations` | 시작 화면과 결과 화면의 성, 해골 문 그림. KayKit 성, 깃발, 바위, 해골 병사(CC0)를 배경 없이 찍은 것 |
| `Assets/Fonts/Jua SDF.asset`, `Jua SDF Outline.mat`, `Jua SDF Thick.mat` | `UiBuilder.Build` (`UiFont.cs`) | Jua(OFL)로 만든 SDF 글꼴과 테두리, 굵은 글자 재질 |
