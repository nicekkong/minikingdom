# 타워 카드 설명 말풍선 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 아래 타워 카드를 누르면 그 카드 위에 타워 설명 말풍선이 뜬다.

**Architecture:** 글과 능력치 줄은 `Strings`와 새 `TowerInfo`(순수 계산, EditMode 시험)가 만든다. 말풍선은 HUD 캔버스의 새 `TowerInfoBubble` 컴포넌트이고 `UiBuilder`가 굽는다. `TowerCard`가 열고, 끌기와 판 누르기(`TowerMenu`)가 닫는다.

**Tech Stack:** Unity 6000.4.3f1, uGUI + TextMeshPro(Jua), NUnit EditMode/PlayMode.

**Spec:** `docs/superpowers/specs/2026-12-25-tower-card-info-design.md`

## Global Constraints

- 게임은 말풍선 때문에 멈추지 않는다.
- 문구(그대로 쓴다): 좋은 상대 — 궁수 "빠른 도적", 투석기 "몰려오는 병사", 마법 "방패병", 서리 "해골 왕과 빠른 적", 금광 "공격하지 않아요. 일찍 지을수록 이득". 끌기 안내 "끌어서 판 위에 놓으세요". 금광 한도 `Strings.Problem(PlacementResult.MineLimit)`.
- 능력치 이름은 메뉴와 같다(`Strings.Damage` "공격력", `Strings.Range` "사거리", `Strings.Slow` "감속", `Strings.Income` "웨이브 금화"), 숫자는 `Strings.Stat`/`Strings.Ratio`.
- 4개 화면비(4:3, 2176x1812, 16:9, 20:9)에서 말풍선은 화면 안이고 Purse, Wave Sign, Speed, Pause, Next Wave와 겹치지 않는다.
- 모습은 기존 나무 판 UI(메뉴, 쪽지)와 같은 재료와 글꼴을 쓴다.
- 세 묶음 시험(`dotnet test tools/core-tests`, `tools/unity.sh test`, `tools/unity.sh playtest`)을 커밋 전에 모두 돌린다. Unity는 한 번에 하나만.
- 커밋 끝줄: `Co-Authored-By: <your model name> <noreply@anthropic.com>`.

## Review Focus

1. 말풍선이 떠 있을 때 판을 누르면 말풍선만 닫히고 타워 메뉴가 열리지 않는다 → Task 2 `First_board_tap_only_closes_the_bubble`.
2. 말풍선이 떠 있는 채로 카드를 끌면 말풍선이 닫히고 짓기가 그대로 된다 → Task 2 `Dragging_a_card_closes_the_bubble_and_still_places`.
3. 일시정지, 결과 화면, 다시 하기 뒤에 말풍선이 남아 있지 않다 → Task 2 `Bubble_is_gone_after_pause_restart_and_result`.
4. 금화가 모자라거나 금광이 3개일 때도 설명은 보인다 → Task 2 `Poor_or_capped_card_still_explains`.
5. 가장 오른쪽(금광)과 가장 왼쪽(궁수) 카드의 말풍선이 좁은 화면에서도 화면 밖으로 나가지 않는다 → Task 2 `Bubble_fits_over_every_card`.

---

### Task 1: 설명 글과 능력치 줄

**Files:**
- Modify: `Assets/Game/UI/Strings.cs`
- Create: `Assets/Game/UI/TowerInfo.cs`
- Test: `Assets/Game/Tests/TowerInfoTests.cs`

**Interfaces:**
- Produces:
  - `Strings.TowerRole(TowerKind kind) -> string` — 하는 일 한 문장(기본 단계 `TowerLine`을 다듬은 것, 5종 모두 다름, 26자 이하).
  - `Strings.GoodAgainst(TowerKind kind) -> string` — 위 문구 그대로. `Strings.GoodAgainstLabel = "좋은 상대"`.
  - `Strings.DragToPlace = "끌어서 판 위에 놓으세요"`, `Strings.AttackRate = "공격 빠르기"`, `Strings.PerSecond(float times) -> string` = `$"1초에 {Stat(times)}번"`.
  - `readonly struct TowerInfo.Row { string Label; string Value; }`, `static IReadOnlyList<TowerInfo.Row> TowerInfo.Rows(TowerKind kind)` — 기본 단계(`Tier.Base`) 능력치:
    - 궁수, 투석기, 마법: 공격력 `Stat(Damage)`, 사거리 `Stat(Range)`, 공격 빠르기 `PerSecond(1/Interval)` (Interval이 0이면 이 줄을 빼고 둘만)
    - 서리: 감속 `Ratio(Slow)`, 사거리 `Stat(Range)`
    - 금광: 웨이브 금화 `Stat(Income)`

- [ ] **Step 1: 시험 쓰기** — `TowerInfoTests`:
  - `Every_kind_has_a_role_and_a_good_against` (`[ValueSource] TowerCatalog.Kinds`): 둘 다 비지 않고, 역할 5개가 서로 다르고, 각 26자 이하.
  - `Good_against_lines_are_exact`: 5개 문구가 Global Constraints와 글자까지 같다.
  - `Rows_follow_the_catalog`: 궁수 Rows가 `["공격력","사거리","공격 빠르기"]`이고 값이 `TowerCatalog.Stats(Archer, Base)`에서 계산한 문자열과 같다. 서리는 `["감속","사거리"]`, 금광은 `["웨이브 금화"]`.
  - `Rows_never_divide_by_zero`: 모든 종류의 모든 값에 "∞", "NaN"이 없다.
- [ ] **Step 2:** `tools/unity.sh test` → 새 시험이 컴파일 오류로 실패(RED)를 확인.
- [ ] **Step 3:** 위 Interfaces대로 구현.
- [ ] **Step 4:** 세 묶음 시험 통과.
- [ ] **Step 5:** 커밋 `feat: 타워 설명 글과 능력치 줄`

### Task 2: 카드 위 말풍선

**Files:**
- Create: `Assets/Game/UI/TowerInfoBubble.cs`
- Modify: `Assets/Game/UI/TowerCard.cs`, `Assets/Game/UI/TowerMenu.cs`, `Assets/Game/UI/Hud.cs`, `Assets/Editor/UiBuilder*.cs`, `Assets/Editor/Capture.cs`, 장면(BuildAll로 다시 굽기)
- Test: `Assets/Game/Tests/UiTests.cs`, `Assets/Game/PlayTests/UiPlayTests.cs`

**Interfaces:**
- Consumes: Task 1의 `Strings.TowerRole`, `Strings.GoodAgainst`, `Strings.GoodAgainstLabel`, `Strings.DragToPlace`, `TowerInfo.Rows`.
- Produces: `TowerInfoBubble` (HUD 캔버스, 장면 이름 "Tower Info"):
  - `bool IsOpen`, `TowerKind? Shown`
  - `void Toggle(TowerKind kind, RectTransform card)` — 닫혀 있거나 다른 카드면 그 카드 위에 열고, 같은 카드면 닫는다.
  - `void Close()`
  - 열려 있는 동안 매 프레임: 가격이 `Battle.Gold`보다 크면 붉게(`Hud`의 DeniedColor와 같은 색), 금광이 한도면 `Strings.Problem(MineLimit)` 줄을 보인다.
- 동작 연결:
  - `TowerCard.OnPointerClick`: 언제나 `_bubble.Toggle(kind, transform)`. 그다음 한도면 `_hud.DenyMineLimit()`, 금화가 모자라면 `_hud.DenyGold()`. 더는 `ShowDragHint()`를 부르지 않는다(첫 타워 전 상시 안내는 그대로).
  - `TowerCard.OnBeginDrag`: 먼저 `_bubble.Close()`.
  - `TowerMenu.OnPointerClick`: 판을 누른 것이고 `_bubble.IsOpen`이면 `_bubble.Close()`만 하고 끝낸다.
  - 일시정지, 결과 화면, `BattleRunner` 새 판/이어 하기 때 닫는다.
- 자리: 누른 카드 위, 카드 판 위쪽 가장자리에서 띄우고 화살표가 그 카드를 가리킨다. 화면 가장자리에 닿으면 판만 안쪽으로 밀고 화살표는 카드를 계속 가리킨다.

- [ ] **Step 1: 시험 쓰기**
  - EditMode `UiTests`:
    - `Bubble_fits_over_every_card` (`[ValueSource] Aspects` × 5 카드): 연 말풍선의 화면 사각형이 안전 영역 안이고 "Purse", "Wave Sign", "Speed", "Pause", "Next Wave"와 겹치지 않는다. 화살표 끝의 x가 그 카드 사각형 안이다.
    - `Bubble_shows_name_price_role_rows_and_good_against` (5종): 글이 `Strings.TowerName(kind, Tier.Base)`, `Strings.Number(TowerCatalog.Cost(kind, Tier.Base))`, `Strings.TowerRole(kind)`, `TowerInfo.Rows(kind)`의 각 Label/Value, `Strings.GoodAgainst(kind)`, `Strings.DragToPlace`를 담는다.
    - `Screens_fit_on_every_phone`과 `Touch_areas_of_one_screen_never_overlap`에 "Tower Info"를 더한다(말풍선은 누를 곳이 아니면 raycastTarget 끔).
  - PlayMode `UiPlayTests` (손가락 탭/끌기를 흉내 내는 기존 도우미 사용):
    - `Tapping_a_card_opens_then_closes_its_bubble`: 마법 카드 탭 → `Shown == Magic`; 서리 카드 탭 → `Shown == Frost`; 서리 다시 탭 → 닫힘. 탭 동안 `Time.timeScale`과 `Battle` 시간은 계속 흐른다.
    - `First_board_tap_only_closes_the_bubble`: 타워 하나를 세운 뒤 카드 탭으로 말풍선을 열고 그 타워를 탭 → 말풍선 닫힘, 타워 메뉴는 닫힌 채. 한 번 더 탭 → 메뉴 열림.
    - `Dragging_a_card_closes_the_bubble_and_still_places`: 말풍선 연 채로 궁수 카드를 빈 자리로 끌어 놓음 → 말풍선 닫힘, 타워 수 +1.
    - `Poor_or_capped_card_still_explains`: 금화를 0으로 두고 투석기 카드 탭 → 말풍선 열림, 가격 글 색이 붉음, `Hud.Denied` 한 번. 금광 3개를 세운 뒤 금광 카드 탭 → 말풍선 열림, 한도 줄이 보임.
    - `Bubble_is_gone_after_pause_restart_and_result`: 말풍선을 열고 일시정지 → 닫힘; 다시 열고 다시 하기 → 닫힘; 다시 열고 판이 끝남(진 판) → 닫힘.
- [ ] **Step 2:** `tools/unity.sh test`, `tools/unity.sh playtest` → 새 시험 실패(RED) 확인.
- [ ] **Step 3:** `TowerInfoBubble`과 연결 구현, `UiBuilder`에 말풍선 굽기, `tools/unity.sh FxBuilder.BuildAll`.
- [ ] **Step 4:** `Capture.Final`에 카드별 말풍선 장면(궁수, 마법, 금광 한도)을 더하고 4개 해상도로 찍어 원본 크기로 직접 본다. 화면 가장자리 카드는 잘라 키워 본다. 보고서에 본 그림을 적는다.
- [ ] **Step 5:** 세 묶음 시험 통과.
- [ ] **Step 6:** 커밋 `feat: 카드를 누르면 타워 설명 말풍선`
