# 1단계 맛보기 버전 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 초원 마을 지도에서 궁수와 투석기로 해골 2종의 웨이브 5개를 막는, 완성 수준의 화면과 손맛을 갖춘 안드로이드 APK를 만든다.

**Architecture:** 전투 규칙은 Unity를 참조하지 않는 순수 C#(`MiniKingdom.Core`)으로 1/60초 고정 간격으로 계산하고, 결과를 이벤트로 내보낸다. Unity 쪽(`MiniKingdom.Game`)은 상태를 읽어 그리고 이벤트에 맞춰 효과와 소리를 낸다. 장면, 프리팹, 설정은 에디터 스크립트가 코드로 만들어 언제든 다시 생성할 수 있다.

**Tech Stack:** Unity 6000.4.3f1, URP 17.4.0, uGUI 2.0.0(TextMeshPro 포함), Input System 1.19.0, NUnit, dotnet(규칙 테스트)

**Spec:** `docs/superpowers/specs/2026-12-19-miniature-kingdom-td-design.md`

## Global Constraints

- 프로젝트 루트: `/Users/nicekkong/Desktop/claude_repo/game/game01` (아래 경로는 모두 이 기준)
- 가로 화면, Linear 색 공간, IL2CPP, ARM64, min API 29, target API 36, 인터넷 권한 없음
- 임시 앱 ID는 `com.example.minikingdom.dev` (정식 ID는 출시 준비 때 확정)
- 화면 문구는 한국어이며 `Assets/Game/UI/Strings.cs` 한 곳에만 둔다.
- 무료 에셋만 쓴다. 추가할 때마다 이름, 제작자, 주소, 라이선스를 `docs/ASSETS.md`에 적는다. 라이선스 파일이나 페이지로 확인하지 못한 것은 넣지 않는다.
- 모델은 KayKit만 쓴다. Unity 기본 UI 그림과 기본 글꼴이 화면에 보이면 안 된다.
- 벌룬TD의 원숭이, 풍선, 이름, 화면 디자인을 쓰지 않는다.
- `MiniKingdom.Core`는 `UnityEngine`을 참조하지 않는다. C# 9까지만 쓰고 `record`와 `init`은 쓰지 않는다.
- 명령으로 Unity를 실행할 때 같은 프로젝트가 에디터에 열려 있으면 안 된다. 사용자가 켠 Unity는 끄지 말고 닫아 달라고 요청한다.

**이번 단계에서 뺀 것 (2단계):** 나머지 타워 3종과 적 3종, 지도 2개, 난이도, 별과 점수, 중간 저장, 공유, 말풍선 안내

## Review Focus

1. 전투 중 전화가 오거나 앱이 뒤로 가면 자동으로 일시정지되고, 돌아왔을 때 적이 건너뛰지 않아야 한다. → Task 1, Task 10
2. 타워 카드를 끌다가 UI 위나 화면 밖에서 손을 떼면 금화가 줄지 않고 취소되어야 한다. → Task 9
3. 날아가던 화살의 목표가 먼저 죽거나 쏜 타워가 팔려도 오류 없이 처리되고 보상은 한 번만 주어야 한다. → Task 4
4. 마지막 적이 성에 닿아 목숨이 0이 되면 승리가 아니라 패배여야 한다. → Task 3
5. 금화가 모자라거나 버튼을 빠르게 두 번 눌러도 금화가 음수가 되거나 두 단계가 오르지 않아야 한다. → Task 5

## 파일 구조

| 경로 | 책임 |
|---|---|
| `Assets/Core/` | 전투 규칙 (asmdef `MiniKingdom.Core`, `noEngineReferences: true`) |
| `Assets/Core/Tests/` | 규칙 테스트 (asmdef `MiniKingdom.Core.Tests`, Editor 전용) |
| `Assets/Game/Battle/` | 전투 진행, 적·타워·투사체 표시 |
| `Assets/Game/UI/` | HUD, 카드, 타워 메뉴, 결과 화면, 문구 |
| `Assets/Game/Fx/` | 효과, 소리, 카메라 흔들림, 진동 |
| `Assets/Game/Tests/` | 화면 쪽 테스트 (asmdef `MiniKingdom.Game.Tests`, Editor 전용) |
| `Assets/Editor/` | 프로젝트 설정, 장면·프리팹 생성, 스크린샷, 빌드 |
| `Assets/Art/`, `Assets/Audio/`, `Assets/Fonts/` | 외부 에셋 |
| `tools/core-tests/` | 같은 규칙 테스트를 dotnet으로 실행하는 프로젝트 |
| `tools/unity.sh` | Unity 명령 실행 도구 |

---

### Task 1: 프로젝트 뼈대, 길, 시간

**Files:**
- Create: `Packages/manifest.json`, `ProjectSettings/`, `Assets/Editor/ProjectSetup.cs`, `tools/unity.sh`, `tools/core-tests/core-tests.csproj`
- Create: `Assets/Core/{MiniKingdom.Core.asmdef,Vec2.cs,MapPath.cs,BattleClock.cs}`
- Test: `Assets/Core/Tests/{MapPathTests.cs,BattleClockTests.cs}`
- Modify: `.gitignore` (`!tools/**/*.csproj`, `tools/**/bin/`, `tools/**/obj/` 추가)

**Interfaces (Produces):**
- `readonly struct Vec2(float x, float y)`: `X`, `Y`, `Length`, `Normalized`, `+ - *`, `static float Distance(Vec2, Vec2)`. 화면에서는 `(X, 0, Y)`로 바꿔 쓴다.
- `class MapPath(IReadOnlyList<Vec2> points)`: `float Length`, `Vec2 PointAt(float d)`(0~Length로 제한), `Vec2 DirectionAt(float d)`, `float DistanceTo(Vec2 p)`
- `class BattleClock`: `const float Step = 1f/60f`, `const int MaxSteps = 8`, `int Advance(float realDelta, int speed)`(이번 프레임에 계산할 횟수. 넘치는 시간은 버린다)
- `tools/unity.sh <method>`: `-batchmode -quit -executeMethod`로 실행. 로그에서 `error CS`, `Exception`, `[MK]` 줄만 출력하고 Unity의 종료 코드를 돌려준다.
- `tools/unity.sh test`: EditMode 테스트 실행(`-quit` 없이 `-runTests`). 통과·실패 수를 출력하고 실패가 있으면 1을 돌려준다.

- [ ] **Step 1:** 임시 폴더에 `-createProject`로 빈 프로젝트를 만들고 `Assets`, `Packages`, `ProjectSettings`만 루트로 복사한다. manifest에 URP 17.4.0, ugui 2.0.0, inputsystem 1.19.0, test-framework를 넣는다.
- [ ] **Step 2:** `ProjectSetup.Apply()`를 만들어 Global Constraints의 설정, 새 입력 방식, URP 에셋 2개(`Assets/Settings/URP_High.asset`, `URP_Low.asset`)를 적용한다.
- [ ] **Step 3:** 실패하는 테스트를 쓴다.

```csharp
static MapPath L() => new MapPath(new[]{ new Vec2(0,0), new Vec2(10,0), new Vec2(10,5) });
[Test] public void Length_sums_segments() => Assert.AreEqual(15f, L().Length, 1e-4);
[Test] public void PointAt_turns_the_corner() { var p = L().PointAt(12); Assert.AreEqual(10f, p.X, 1e-4); Assert.AreEqual(2f, p.Y, 1e-4); }
[Test] public void PointAt_clamps() { Assert.AreEqual(0f, L().PointAt(-5).X, 1e-4); Assert.AreEqual(5f, L().PointAt(99).Y, 1e-4); }
[Test] public void DistanceTo_uses_nearest_segment() => Assert.AreEqual(2f, L().DistanceTo(new Vec2(5,2)), 1e-4);

[Test] public void Clock_accumulates() { var c = new BattleClock(); Assert.AreEqual(0, c.Advance(0.01f,1)); Assert.AreEqual(1, c.Advance(0.01f,1)); }
[Test] public void Clock_double_speed() => Assert.AreEqual(4, new BattleClock().Advance(2.01f/60f, 2));
[Test] public void Clock_drops_long_gap() { var c = new BattleClock(); Assert.AreEqual(8, c.Advance(30f,1)); Assert.AreEqual(0, c.Advance(0f,1)); }
```

- [ ] **Step 4:** `dotnet test tools/core-tests`를 실행해 타입이 없어 실패하는 것을 확인한다.
- [ ] **Step 5:** 위 타입을 구현하고 `dotnet test tools/core-tests`에서 7개가 통과하는지 확인한다.
- [ ] **Step 6:** `tools/unity.sh ProjectSetup.Apply`와 `tools/unity.sh test`가 모두 0으로 끝나는지 확인한다.
- [ ] **Step 7:** 커밋 `feat: Unity 프로젝트 뼈대와 길 계산 추가`

### Task 2: 지도와 배치 규칙

**Files:** Create `Assets/Core/{MapDef.cs,Placement.cs}`, Test `Assets/Core/Tests/PlacementTests.cs`

**Interfaces:**
- Consumes: `Vec2`, `MapPath`
- Produces: `readonly struct Circle(Vec2 center, float radius)`, `class MapDef(string id, MapPath path, float pathHalfWidth, Vec2 min, Vec2 max, IReadOnlyList<Circle> obstacles)`, `enum PlacementResult { Ok, OutOfBounds, OnPath, Blocked, OverlapsTower }`, `static PlacementResult Placement.Check(MapDef map, Vec2 pos, float radius, IEnumerable<Circle> towers)`. 검사 순서는 enum 순서와 같다.

- [ ] **Step 1:** 실패하는 테스트를 쓴다. 지도는 길 (0,0)→(10,0), 폭 절반 0.45, 범위 (0,-4)~(10,4), 장애물 (5,3) 반지름 0.8이다. 타워 반지름은 0.55다.

```csharp
[TestCase(5f, 1.1f, PlacementResult.Ok)]
[TestCase(5f, 0.9f, PlacementResult.OnPath)]
[TestCase(5f, 2.0f, PlacementResult.Blocked)]
[TestCase(5f, -3.8f, PlacementResult.OutOfBounds)]
public void Check(float x, float y, PlacementResult expected) => Assert.AreEqual(expected, Placement.Check(Map(), new Vec2(x,y), 0.55f, new Circle[0]));
[Test] public void Towers_may_touch_but_not_overlap() {
  var t = new[]{ new Circle(new Vec2(5,-2), 0.55f) };
  Assert.AreEqual(PlacementResult.OverlapsTower, Placement.Check(Map(), new Vec2(6.0f,-2), 0.55f, t));
  Assert.AreEqual(PlacementResult.Ok, Placement.Check(Map(), new Vec2(6.11f,-2), 0.55f, t)); }
```

- [ ] **Step 2:** 실패를 확인하고, 구현한 뒤 `dotnet test tools/core-tests` 통과를 확인한다.
- [ ] **Step 3:** 커밋 `feat: 타워 배치 규칙 추가`

### Task 3: 적, 웨이브, 승패

**Files:** Create `Assets/Core/{Enemy.cs,Waves.cs,BattleEvent.cs,Battle.cs}`, Test `Assets/Core/Tests/{BattleFlowTests.cs,TestBattles.cs}`

**Interfaces (Produces):**
- `enum EnemyKind { Minion, Rogue }`, `class EnemyDef(EnemyKind kind, float hp, float speed, int reward, int leakDamage)`
- `class Enemy`: `int Id`, `EnemyDef Def`, `float Hp`, `float Distance`, `float StunLeft`, `bool Alive`
- `class SpawnGroup(EnemyKind kind, int count, float interval, float startDelay)`, `class WaveDef(params SpawnGroup[] groups)`
- `class BattleConfig(MapDef map, IReadOnlyList<WaveDef> waves, IReadOnlyDictionary<EnemyKind,EnemyDef> enemies, int startGold, int startLives)`
- `enum BattleState { Preparing, Fighting, Intermission, Won, Lost }`
- `class Battle(BattleConfig config)`: `State`, `int Gold`, `int Lives`, `int WavesStarted`, `float Countdown`, `IReadOnlyList<Enemy> Enemies`, `bool StartNextWave()`, `void Tick(float dt)`, `void DrainEvents(List<BattleEvent> into)`, `void Damage(Enemy e, float amount)`
- `enum BattleEventType { WaveStarted, WaveCleared, EnemySpawned, EnemyHit, EnemyDied, EnemyLeaked, TowerPlaced, TowerUpgraded, TowerSold, TowerFired, ProjectileImpact, FireStarted, Won, Lost }`, `readonly struct BattleEvent { Type, int Id, Vec2 Position, float Amount }`

**규칙:** 첫 웨이브는 플레이어가 시작한다. 웨이브의 적이 모두 사라지면 금화 `40 + 10 * 웨이브 번호`를 주고 12초 쉰 뒤 다음 웨이브를 자동으로 시작한다. 쉬는 동안 `StartNextWave()`를 부르면 남은 초를 올림한 만큼 금화를 더 준다. 그 밖의 상태에서는 `false`를 돌려준다. `Won`, `Lost` 뒤에는 `Tick`이 아무 일도 하지 않는다.

- [ ] **Step 1:** 실패하는 테스트를 쓴다. `TestBattles.Make(...)`는 길이 10인 직선 길, 병사(체력 30, 속도 1, 보상 6, 피해 1)를 쓰는 도우미다.

```csharp
[Test] public void Nothing_spawns_before_first_wave()      // 5초 진행 → Enemies 0, State Preparing
[Test] public void Group_spawns_at_interval()              // 3마리, 간격 1 → 0.5초 뒤 1, 1.5초 뒤 2, 2.5초 뒤 3
[Test] public void Leak_costs_lives_and_gives_no_gold()    // 1마리 통과 → Lives 19, 금화는 웨이브 보너스 50만 증가
[Test] public void Kill_pays_reward_once()                 // Damage(e,100) 두 번 → 보상 6 한 번, EnemyDied 한 번
[Test] public void Early_call_pays_remaining_seconds()     // Countdown 8.2에서 호출 → +9, State Fighting
[Test] public void Intermission_ends_by_itself()           // 12초 뒤 WavesStarted 2
[Test] public void Clearing_last_wave_wins()               // State Won, Won 이벤트 한 번
[Test] public void Last_enemy_leaking_at_one_life_loses()  // Lives 1, 마지막 적 통과 → Lost, Won 이벤트 없음
[Test] public void Start_is_refused_while_fighting()       // false, WavesStarted 그대로
```

- [ ] **Step 2:** 실패를 확인하고, 구현한 뒤 통과를 확인한다.
- [ ] **Step 3:** 커밋 `feat: 적과 웨이브, 승패 규칙 추가`

### Task 4: 타워 공격과 투사체

**Files:** Create `Assets/Core/{Tower.cs,TowerCatalog.cs,Projectile.cs,FirePatch.cs}`, Modify `Assets/Core/Battle.cs`, Test `Assets/Core/Tests/CombatTests.cs`

**Interfaces (Produces):**
- `enum TowerKind { Archer, Catapult }`, `enum Tier { Base, Reinforced, BranchA, BranchB, FinalA, FinalB }`, `enum TargetPriority { First, Strongest, Closest }`
- `class TowerStats`: `Range, MinRange, Damage, Interval, Splash, Stun, FireDps, FireTime`(float), `int Burst`
- `TowerCatalog`: `const float Radius = 0.55f`, `static TowerStats Stats(TowerKind, Tier)`, `static int Cost(TowerKind, Tier)`
- `class Tower`: `Id, Kind, Tier, Position, Priority, Invested, Stats, int? TargetId`
- `class Projectile`: `Id, TowerKind Kind, Vec2 From, Vec2 To, float Progress`(0~1), `class FirePatch`: `Position, Radius, TimeLeft`
- `Battle`: `IReadOnlyList<Tower> Towers`, `IReadOnlyList<Projectile> Projectiles`, `IReadOnlyList<FirePatch> Fires`, `PlacementResult CheckPlacement(Vec2)`, `bool TryPlace(TowerKind, Vec2, out Tower)`

**수치 (첫 값, Task 6의 테스트를 지키며 조정 가능):**

| 타워 | 단계 | 비용 | 사거리 | 피해 | 간격(초) | 추가 |
|---|---|---|---|---|---|---|
| 궁수 | Base | 100 | 3.5 | 8 | 0.7 | |
| | Reinforced | 80 | 3.8 | 12 | 0.65 | |
| | BranchA 속사 | 150 | 3.8 | 10 | 0.9 | 3연발 |
| | FinalA | 260 | 4.0 | 12 | 0.9 | 5연발 |
| | BranchB 저격 | 160 | 6.0 | 55 | 1.8 | |
| | FinalB | 280 | 7.0 | 120 | 1.8 | |
| 투석기 | Base | 150 | 4.0 | 18 | 2.4 | 범위 1.0 |
| | Reinforced | 110 | 4.2 | 28 | 2.3 | 범위 1.2 |
| | BranchA 거석 | 190 | 4.2 | 60 | 2.6 | 범위 1.3, 멈춤 0.6초 |
| | FinalA | 320 | 4.5 | 120 | 2.6 | 범위 1.6, 멈춤 1.0초 |
| | BranchB 화염탄 | 180 | 4.4 | 30 | 2.4 | 범위 1.2, 불 초당 12, 3초 |
| | FinalB | 300 | 4.8 | 45 | 2.2 | 범위 1.6, 불 초당 28, 4초 |

투석기의 최소 사거리는 1.0이다. 화살은 초속 12로 목표를 따라가고, 연발 간격은 0.08초다. 돌은 0.8초 동안 날며 목표가 도착할 지점을 예측해 떨어진다. 멈춤은 겹쳐 쌓이지 않고 더 긴 쪽을 쓴다. 겹친 불은 가장 센 것 하나만 피해를 준다.

- [ ] **Step 1:** 실패하는 테스트를 쓴다.

```csharp
[Test] public void Archer_hits_enemy_in_range()            // 체력이 정확히 8 줄고 EnemyHit.Amount == 8
[Test] public void Archer_ignores_enemy_out_of_range()     // TowerFired 없음
[Test] public void First_priority_picks_furthest_along()
[Test] public void Strongest_priority_picks_highest_hp()
[Test] public void Closest_priority_picks_nearest()
[Test] public void Burst_fires_all_arrows()                // FinalA 한 번 공격에 화살 5개
[Test] public void Catapult_leads_a_moving_target()        // 속도 2인 적에 명중
[Test] public void Splash_hits_all_inside_only()           // 범위 안 3마리 피해, 밖 1마리 무피해
[Test] public void Stun_stops_movement_and_does_not_stack()// 0.6초 두 번 동시에 → 0.6초 뒤 이동
[Test] public void Overlapping_fires_do_not_add_up()       // 초당 12 불 두 개 → 1초에 12
[Test] public void Arrow_to_dead_target_disappears()       // 예외 없음, 보상 한 번, Projectiles 0
[Test] public void Placing_charges_gold_or_refuses()       // 250 → 150, 금화 99면 false이고 그대로
```

- [ ] **Step 2:** 실패를 확인하고, 구현한 뒤 통과를 확인한다.
- [ ] **Step 3:** 커밋 `feat: 궁수와 투석기 전투 추가`

### Task 5: 업그레이드와 판매

**Files:** Modify `Assets/Core/{Battle.cs,TowerCatalog.cs}`, Test `Assets/Core/Tests/UpgradeTests.cs`

**Interfaces (Produces):** `static IReadOnlyList<Tier> TowerCatalog.NextTiers(Tier)`, `bool Battle.TryUpgrade(int towerId, Tier from, Tier to)`, `bool Battle.TrySell(int towerId, out int refund)`, `int Battle.RefundFor(Tower)`(투자액의 70%, 버림), `void Battle.SetPriority(int towerId, TargetPriority)`

`from`은 화면이 보고 있던 단계다. 실제 단계와 다르면 거절해서 빠르게 두 번 누른 경우를 막는다.

- [ ] **Step 1:** 실패하는 테스트를 쓴다.

```csharp
[Test] public void Path_is_base_reinforced_branch_final()  // Reinforced → {BranchA, BranchB}, BranchA → {FinalA}, FinalA → {}
[Test] public void Cannot_skip_or_cross_branches()         // Base→BranchA, BranchA→FinalB 거절, 금화 그대로
[Test] public void Double_tap_upgrades_once()              // TryUpgrade(id,Base,Reinforced) 두 번 → true, false, 80만 차감
[Test] public void Not_enough_gold_is_refused()            // 금화 79 → false, 금화 79
[Test] public void Sell_returns_seventy_percent()          // 100+80 투자 → 126
[Test] public void Selling_mid_shot_is_safe()              // 화살이 날 때 판매 → 예외 없이 명중
[Test] public void Selling_twice_pays_once()
```

- [ ] **Step 2:** 실패를 확인하고, 구현한 뒤 통과를 확인한다.
- [ ] **Step 3:** 커밋 `feat: 업그레이드 갈래와 판매 추가`

### Task 6: 초원 마을 내용과 밸런스 점검

**Files:** Create `Assets/Core/Content/{MeadowVillage.cs,EnemyCatalog.cs}`, Test `Assets/Core/Tests/{MeadowBalanceTests.cs,Bot.cs}`

**Interfaces (Produces):** `static MapDef MeadowVillage.Map`, `static BattleConfig MeadowVillage.CreateSlice()`, `static BattleResult Bot.Play(BattleConfig, IReadOnlyList<BotOrder>)`(`BattleState State, int LivesLeft, float Seconds`)

**내용**
- 육각 타일의 가로 간격은 2.0, 세로 간격은 1.732다. 전투 범위는 (-8,-4.4)~(8,4.4)이고, 길은 육각 타일 중심을 잇는 굽은 길로 길이 30~40이다. 왼쪽에서 들어와 오른쪽 성에서 끝난다.
- 병사: 체력 30, 속도 1.1, 보상 6, 피해 1. 도적: 체력 22, 속도 2.0, 보상 7, 피해 1.
- 시작 금화 250, 목숨 20
- 웨이브: ① 병사 8 ② 병사 14 ③ 도적 8 ④ 병사 16과 도적 6 ⑤ 병사 30과 도적 12. 간격은 1.1초에서 0.5초로 줄인다.

- [ ] **Step 1:** 실패하는 테스트를 쓴다.

```csharp
[Test] public void Path_length_is_30_to_40()
[Test] public void Doing_nothing_loses_or_bleeds()     // 타워 없음 → Lost
[Test] public void Mixed_build_wins()                  // 궁수와 투석기를 섞고 업그레이드 → Won, LivesLeft >= 12
[Test] public void Base_archers_only_is_not_flawless() // 업그레이드 없이 궁수만 → Lost이거나 LivesLeft < 20
[Test] public void Slice_lasts_3_to_6_minutes()        // 섞어 짓기 기준 Seconds 180~360
```

- [ ] **Step 2:** 실패를 확인하고 내용을 넣는다. 통과하지 않으면 테스트가 아니라 수치를 조정한다.
- [ ] **Step 3:** `dotnet test tools/core-tests` 전체 통과를 확인하고 커밋 `feat: 초원 마을 웨이브 추가`

### Task 7: 에셋과 지도 장면

**Files:**
- Create: `Assets/Art/KayKit/{Medieval,Skeletons,Adventurers}/`, `Assets/Fonts/Jua-Regular.ttf`, `docs/ASSETS.md`
- Create: `Assets/Editor/{ArtImport.cs,MeadowSceneBuilder.cs,Capture.cs}`, `Assets/Game/Battle/{MiniKingdom.Game.asmdef,BattleCamera.cs}`
- Create(생성물): `Assets/Scenes/Meadow.unity`, `Assets/Art/Materials/`

**Interfaces:**
- Consumes: `MeadowVillage.Map`
- Produces: `MeadowSceneBuilder.Build()`, `Capture.Scene()`(`Builds/shots/`에 1920×1080, 2400×1080, 1280×720 저장), `BattleCamera.Shake(float strength, float seconds)`, 장면의 빈 오브젝트 `Enemies`, `Towers`, `Projectiles`, `Fx`

**출처**
- KayKit: `github.com/KayKit-Game-Assets`의 Medieval-Hexagon-Pack-1.0(`fbx(unity)` 폴더), Character-Pack-Skeletons-1.0, Character-Pack-Adventures-1.0(화살만). 모두 CC0. 쓰는 파일만 복사하고 LICENSE를 함께 둔다.
- 글꼴 Jua: `raw.githubusercontent.com/google/fonts/main/ofl/jua/Jua-Regular.ttf`와 `OFL.txt`

**화면 기준 (시험에서 확인한 값)**
- 햇빛 세기 1.5, 색 (1, .88, .72), 각도 (48, -38, 0), 그림자 진하기 .75
- 주변광 하늘 (.50,.60,.78), 중간 (.42,.44,.50), 땅 (.28,.26,.24)
- 잔디 색조 3종 (.56,.80,.50), (.50,.76,.48), (.60,.82,.50)을 섞는다. 언덕과 산의 윗면도 같은 초록이 되게 전용 텍스처를 만든다(시험에서는 노란색으로 남았다).
- 지도 판은 나무 탁자 위에 놓이고 가장자리에 탁자가 보인다. 길은 타일보다 또렷하고 적 두 마리가 나란히 설 만큼 넓다(폭 0.9).
- 길이 아닌 빈 잔디에는 작은 돌, 나무, 울타리를 두되 배치할 자리는 비운다. 장식 위치는 `MapDef.Obstacles`와 일치한다.

- [ ] **Step 1:** 에셋을 받아 넣고 `docs/ASSETS.md`를 쓴다.
- [ ] **Step 2:** `ArtImport.Run()`을 만든다. 해골은 Generic 리그, `Walking`과 `Running` 동작은 반복, 재질은 URP Lit으로 하고 GPU Instancing을 켠다.
- [ ] **Step 3:** `MeadowSceneBuilder.Build()`와 `Capture.Scene()`을 만들고 실행한다.
- [ ] **Step 4:** 스크린샷 3장을 직접 보고 확인한다: 노란 잔디 없음, 길이 한눈에 보임, 16:9와 20:9에서 길 전체와 성이 보임, 탁자가 보임. 하나라도 아니면 고친다.
- [ ] **Step 5:** 사용자에게 스크린샷을 보여주고 화풍 의견을 받는다. 커밋 `feat: 초원 마을 장면과 에셋 추가`

### Task 8: 전투 보여주기

**Files:** Create `Assets/Game/Battle/{BattleRunner.cs,EnemyView.cs,TowerView.cs,ProjectileView.cs,ViewPool.cs}`, `Assets/Editor/PrefabBuilder.cs`, Modify `Assets/Editor/{MeadowSceneBuilder.cs,Capture.cs}`, Test `Assets/Game/Tests/{MiniKingdom.Game.Tests.asmdef,ViewPoolTests.cs,PrefabTests.cs}`

**Interfaces (Produces):**
- `class BattleRunner : MonoBehaviour`: `Battle Battle`, `int Speed`(1 또는 2), `bool Paused`, `event Action<BattleEvent> OnBattleEvent`, `void Restart()`
- `class ViewPool<T>(Func<T> create) where T : Component`: `T Get()`, `void Release(T)`, `int CreatedCount`
- `PrefabBuilder.Build()` → `Assets/Prefabs/{Enemy_Minion,Enemy_Rogue,Arrow,Boulder}.prefab`, `Assets/Prefabs/Towers/{Archer,Catapult}_{Tier}.prefab`
- `Capture.Battle()`: 타워 4개와 웨이브 5의 30초 시점을 저장

**모습**
- 궁수: Base `tower_base` 위에 나무 난간과 깃발 → Reinforced `tower_A` → 속사는 빨간 `tower_B`에 화살통, 저격은 초록 `tower_A`를 1.25배 높이로 → 최종은 금색 깃발과 받침
- 투석기: Base는 받침 위 투석기 → Reinforced `tower_catapult` → 거석은 파랑에 바위 더미, 화염탄은 빨강에 불붙은 통 → 최종은 금색 깃발과 받침
- 받침 크기는 `TowerCatalog.Radius`에 맞춘다. 투석기는 목표 쪽으로 돌고 쏠 때 팔이 움직인다.
- 병사는 `Walking_D_Skeletons`, 도적은 `Running_A`로 움직이며 걸음 속도가 이동 속도와 맞아 발이 미끄러지지 않는다. 맞으면 하얗게 번쩍이고 움찔한다. 체력 막대는 다쳤을 때만 보인다.
- 쓰러지면 `Death_C_Skeletons` 뒤 뼈 조각으로 흩어지고 1.2초 안에 사라진다.

- [ ] **Step 1:** 실패하는 테스트를 쓴다.

```csharp
[Test] public void Pool_reuses_released_views()          // Get, Release, Get → CreatedCount 1
[Test] public void Every_tower_tier_has_a_prefab()       // TowerKind × Tier 12개가 모두 있고 서로 다름
[Test] public void Tower_base_fits_placement_radius()    // 받침 폭 <= 2 * 0.55 + 0.1
[Test] public void No_missing_material_on_any_prefab()
```

- [ ] **Step 2:** 실패를 확인하고, 구현한 뒤 `tools/unity.sh test` 통과를 확인한다.
- [ ] **Step 3:** `Capture.Battle()` 화면에서 적, 타워, 화살, 체력 막대가 구분되는지 확인한다. 커밋 `feat: 전투 화면 표시 추가`

### Task 9: 조작과 HUD

**Files:** Create `Assets/Game/UI/{Strings.cs,Hud.cs,TowerCard.cs,PlacementController.cs,TowerMenu.cs,RangeRing.cs,SafeArea.cs,UiButton.cs}`, `Assets/Editor/UiBuilder.cs`, `Assets/Art/UI/`, Test `Assets/Game/Tests/{PlacementControllerTests.cs,UiTests.cs}`

**Interfaces:**
- Consumes: `BattleRunner`, `Battle.TryPlace/TryUpgrade/TrySell/SetPriority/CheckPlacement`
- Produces: `PlacementController.Begin(TowerKind)`, `.Move(Vec2 world)`, `.End(bool overUi, bool insideScreen) → bool`(지었으면 true), `UiBuilder.Build()`

**화면**
- 왼쪽 위에 목숨과 금화, 가운데 위에 `웨이브 2/5`, 오른쪽 위에 배속과 일시정지, 아래에 타워 카드와 다음 웨이브 버튼(남은 초와 보너스 표시)
- UI 그림은 Kenney Fantasy UI Borders와 UI Pack RPG Extension(CC0)을 쓴다. 주소는 `opengameart.org/sites/default/files/kenney_fantasy-ui-borders.zip`, `.../UIpack_RPG.zip`이다. 나무 판과 종이 카드 색으로 통일하고 타워 그림은 프리팹을 찍어 만든다.
- 끌 때 타워는 손가락보다 화면 높이의 12%만큼 위에 보이고, 사거리 원은 초록 또는 빨강이다.
- 타워를 누르면 주변에 업그레이드(갈래 단계에서는 두 개와 한 줄 설명), 우선순위, 판매가 나온다. 빈 곳을 누르면 닫힌다.
- 금화가 모자라면 버튼이 흐려지고, 누르면 금화 표시가 흔들린다. 누를 수 있는 영역은 최소 48dp다.
- TextMeshPro 필수 리소스는 `com.unity.ugui`의 `Package Resources/TMP Essential Resources.unitypackage`를 `AssetDatabase.ImportPackage(path, false)`로 넣고, 글꼴은 Jua 동적 SDF 하나만 쓴다.

- [ ] **Step 1:** 실패하는 테스트를 쓴다.

```csharp
[Test] public void Drop_on_valid_spot_builds()            // true, 금화 150
[Test] public void Drop_over_ui_cancels()                 // false, 금화 250, 타워 0
[Test] public void Drop_outside_screen_cancels()
[Test] public void Drop_on_path_cancels()
[Test] public void Second_begin_replaces_first()          // 두 손가락으로 끌어도 미리보기는 하나
[Test] public void All_text_uses_jua()                    // 장면의 모든 TMP_Text
[Test] public void No_builtin_ui_sprites()                // Unity 기본 UISprite, Background, Knob 없음
[Test] public void Buttons_are_at_least_48dp()
```

- [ ] **Step 2:** 실패를 확인하고, 구현한 뒤 `tools/unity.sh test` 통과를 확인한다.
- [ ] **Step 3:** HUD, 배치 중, 갈래 선택 화면을 3가지 비율로 찍어 잘리거나 겹치는 곳이 없는지 확인한다. 커밋 `feat: 배치 조작과 HUD 추가`

### Task 10: 시작, 일시정지, 설정, 결과

**Files:** Create `Assets/Game/UI/{StartPanel.cs,PausePanel.cs,ResultPanel.cs,GameSettings.cs}`, Modify `Assets/Game/Battle/BattleRunner.cs`, `Assets/Editor/UiBuilder.cs`, Test `Assets/Game/Tests/{GameSettingsTests.cs,LifecycleTests.cs}`

**Interfaces (Produces):** `static class GameSettings`: `float Music`, `float Sfx`(0~1, 기본 0.7과 1), `bool Haptics`(기본 true), `bool HighQuality`(기본값은 시스템 메모리 6GB 이상이면 true), `event Action Changed`. `PlayerPrefs`에 저장한다. `BattleRunner.HandleAppPause(bool paused)`.

- 시작 화면은 같은 장면 위에 제목 "미니어처 왕국"(가제)과 시작 버튼을 띄운다.
- 안드로이드 뒤로 가기: 전투 중이면 일시정지, 일시정지 중이면 계속하기, 시작 화면이면 종료한다.
- 결과 화면은 승패, 남은 목숨, 다시 하기를 보여준다.
- 낮은 품질은 `URP_Low`로 바꾼다: 그림자 1024, 부드러운 그림자와 Bloom 끔, 렌더 배율 0.8, 뼈 조각 수 절반.

- [ ] **Step 1:** 실패하는 테스트를 쓴다.

```csharp
[Test] public void Going_to_background_pauses()           // HandleAppPause(true) → Paused true
[Test] public void Returning_stays_paused()               // HandleAppPause(false) → Paused 그대로 true
[Test] public void Pause_freezes_battle()                 // Paused 상태로 1초 → 적 위치 그대로
[Test] public void Settings_survive_reload()
[Test] public void Restart_resets_everything()            // 금화 250, 목숨 20, 타워와 적 0, Speed 1
```

- [ ] **Step 2:** 실패를 확인하고, 구현한 뒤 `tools/unity.sh test` 통과를 확인한다.
- [ ] **Step 3:** 화면 4개를 찍어 확인하고 커밋 `feat: 시작, 일시정지, 설정, 결과 화면 추가`

### Task 11: 타격감과 소리

**Files:** Create `Assets/Game/Fx/{FxDirector.cs,SoundDirector.cs,SoundBank.cs,Haptics.cs,Tween.cs}`, `Assets/Editor/FxBuilder.cs`, `Assets/Audio/`, Test `Assets/Game/Tests/SoundBankTests.cs`

**Interfaces:**
- Consumes: `BattleRunner.OnBattleEvent`, `GameSettings`, `BattleCamera.Shake`
- Produces: `enum Sfx { Place, Upgrade, Sell, ArrowFire, ArrowHit, CatapultFire, BoulderHit, FireBurn, EnemyDie, Leak, WaveStart, WaveClear, Win, Lose, Button, Denied }`, `SoundBank.Clips(Sfx) → AudioClip[]`, `SoundDirector.Play(Sfx, Vector3?)`

**소리 출처 (CC0, 받은 뒤 페이지의 라이선스를 다시 확인):** `opengameart.org/content/`의 `50-rpg-sound-effects`, `80-cc0-rpg-sfx`, `100-cc0-sfx`, `interface-sounds`, 전투 음악 `medieval-battle`, 시작 화면 음악은 RandomMind의 "Medieval: Minstrel Dance", 승패 음악 `medieval-victory-theme`, `medieval-defeat-theme`

| 순간 | 효과 |
|---|---|
| 배치 | 위에서 내려와 0.12초 눌렸다 펴짐, 먼지 고리, 나무 "톡", 짧은 진동 |
| 업그레이드 | 부품이 0.25초에 떨어져 조립, 금빛 조각 |
| 화살 | 짧은 꼬리, 명중 불꽃, 높낮이 ±8% |
| 돌 | 포물선, 흙먼지와 파편, 화면 흔들림 0.08, 0.15초 |
| 처치 | 뼈 조각, `+6` 금화가 떠오름, 뼈 부딪는 소리 |
| 성에 닿음 | 화면 가장자리 붉은 번쩍임, 큰 흔들림, 긴 진동 |
| 웨이브 시작 | 나무 팻말이 내려왔다 올라감, 나팔 |

같은 효과음은 0.05초 안에 다시 내지 않고 동시에 4개까지만 낸다. 흔들림은 겹쳐도 0.25를 넘지 않는다.

- [ ] **Step 1:** 실패하는 테스트를 쓴다.

```csharp
[Test] public void Every_sfx_has_a_clip()
[Test] public void Frequent_sfx_have_three_variants()     // ArrowFire, ArrowHit, BoulderHit, EnemyDie >= 3
[Test] public void Same_clip_never_repeats_back_to_back() // ArrowFire 20번
[Test] public void Every_audio_file_is_listed_in_assets_md()
```

- [ ] **Step 2:** 실패를 확인하고, 구현한 뒤 `tools/unity.sh test` 통과를 확인한다.
- [ ] **Step 3:** 배치 직후, 돌 명중, 처치 순간을 찍어 효과가 전투를 가리지 않는지 확인한다. 커밋 `feat: 타격 효과와 소리 추가`

### Task 12: 성능 점검, APK, 폰 확인

**Files:** Create `Assets/Editor/BuildAndroid.cs`, `Assets/Game/Battle/{StressMode.cs,FpsMeter.cs}`, `docs/playtests/stage1.md`

**Interfaces (Produces):** `BuildAndroid.Apk()` → `Builds/minikingdom-stage1.apk`, `BuildAndroid.StressApk()` → `Builds/minikingdom-stress.apk`(정의 `MK_STRESS`, 앱 ID 끝에 `.stress`). 부하 버전은 적 80명과 타워 25개를 60초 유지하고 평균 fps, 하위 1% fps, 기종을 화면에 표시한다.

- [ ] **Step 1:** `dotnet test tools/core-tests`와 `tools/unity.sh test`가 모두 통과하는지 확인한다.
- [ ] **Step 2:** APK 두 개를 차례로 백그라운드에서 빌드한다(시험에서 하나에 약 5분).
- [ ] **Step 3:** `aapt2 dump badging`으로 min 29, target 36, arm64-v8a를 확인하고, `aapt2 dump permissions`로 INTERNET이 없는지 확인한다. 있으면 매니페스트에서 제거하고 다시 빌드한다.
- [ ] **Step 4:** 사용자의 폰에 설치한다. USB 디버깅으로 연결되면 Unity에 든 `adb`로 설치하고, 아니면 APK를 옮기는 방법을 안내한다.
- [ ] **Step 5:** 사용자가 확인하고 `docs/playtests/stage1.md`에 기록한다.
  - 부하 버전: 높은 품질에서 평균 58fps 이상, 하위 1% 45fps 이상
  - 전화나 홈 버튼 뒤에 돌아와도 일시정지 상태이고 정상 진행됨
  - 노치에 가려지는 버튼이 없음
  - 배치가 손가락에 가리지 않음, 타격감, 소리 크기, 한 판 더 하고 싶은지
- [ ] **Step 6:** 커밋 `feat: 맛보기 버전 빌드와 플레이 기록 추가`. 의견에 따라 규칙을 고칠지, 2단계로 갈지 사용자와 정한다.
