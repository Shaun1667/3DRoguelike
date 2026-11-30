# CLAUDE.md

## 프로젝트 개요
폐기된 고라니 융합체 E-07-V.D.가 되어 넓은 월드의 진행 길을 따라가며 던전(방이 연결된 맵)을 깨고 진화하는 3D TPS 로그라이크. 구조 참고: Binding of Isaac(방 연결), Hades(방 보상 선택), MoaDungeon(시드 생성 · 판 구조).
기획은 GDD.md, 작업 순서와 일지는 TASKS.md, 수치는 BALANCE.md(첫 수치가 코드에 들어갈 때 만든다).
- **새 세션을 시작하면** 이 문서 → TASKS.md 맨 위 "진행 요약" 순서로 읽고 다음 항목을 확인한 뒤 시작한다. 다른 PC면 Docs/진행상황.md도. "다음 작업: 미정"이면 후보를 먼저 묻는다.
- 수치는 BALANCE.md와 데이터 에셋 기준이며 코드에 임의로 넣지 않는다.

## 참조 문서
| 문서 | 역할 | 상태 |
|---|---|---|
| `GDD.md` | 기획, 결정, 열린 항목 | 사용 중 |
| `TASKS.md` | 진행 요약, 작업 순서, 일지 | 사용 중 |
| `BALANCE.md` | 수치 표 | 첫 수치 때 생성 |
| Notion 「세계관 기획」 (id 56181c0935cc4f7aaef99c7ce3d251d8) | 세계관 원문, 사용자 확정 2026-11-09 | 고치지 않음 |
| `Docs/Source/MY_DEV_GUIDE.md` | 작업 방식 원본 | 고치지 않음 |
| `Docs/Source/ROGUELIKE_STRUCTURE.md` | 로그라이크 구조 원본 | 고치지 않음 |

## 협업 방식
- 한국어. 1인 개발. 쉬운 말로 설명하고, 오래 걸리는 작업은 지금 무엇을 하는지 알린다.
- 설계 결정은 선택지 + 추천안으로 묻고 `결정 (날짜, 사용자): … — 이유`로 TASKS에 남긴다. 사소한 것은 정한 뒤 "정한 것 (Claude, 확인 필요)"로 보고한다.
- 한 항목 = 작업 브랜치(`phaseN-…`) 커밋 + 보고. 지시 없이 main에 커밋 · 푸시하지 않는다. "main에 병합하고 푸시" = fast-forward 병합 · 푸시 · 작업 브랜치 삭제.
- 보고: 한 일 · 정한 것 · 확인한 것 · 확인 못 한 것 · 확인 방법 · 커밋 상태.
- 테스트 실행은 사용자가 지시할 때만 (결정 2026-11-09) — Claude는 작성만 하고 "테스트 작성, 실행 안 함"을 적는다. 몇 항목마다 돌릴 때가 됐다고 알린다.

## 작업 원칙
- 한 번에 기능 하나 (TASKS 현재 항목만). 요청받지 않은 시스템을 미리 만들지 않는다 — 단 핵심 설계 규칙의 구조는 처음부터.
- 구현 전 문서를 읽고 구현 후 문서를 고친다. 다르면 문서를 실제 기준으로 고치고 알린다.
- 에디터 수작업은 목록으로 안내, 반복 생성은 여러 번 실행해도 결과가 같은 Setup 메뉴로.
- 완료 = 테스트 통과 + 확인 방법 + 사용자 플레이 확인. 구현만 = `— 플레이 확인 대기`.
- 직접 본 것만 됐다고 말한다. 실패 · 생략 · 미확인은 그대로 보고한다.

## 기술 스택
| 항목 | 값 | 상태 |
|---|---|---|
| 플랫폼 | PC (Windows) | 2026-11-09 |
| 엔진 | Unity 6000.3.25f1 (6.3 LTS) | 2026-11-09 |
| 렌더 | URP 17.3 | 2026-11-09 |
| 카메라 | Cinemachine 3.1.7 | 2026-11-09 |
| 입력 | Input System 1.20 | 프로젝트 기존 값 |
| UI | uGUI + TextMeshPro, 한글 글꼴 Noto Sans KR(SIL OFL) | 2026-11-09, 글꼴 2026-11-10 |
| 3D 에셋 | VARCO 3D, 동작은 Mixamo Humanoid | 2026-11-09 |

## 폴더 구조
저장소 루트에 문서, Unity 프로젝트는 `3DRoguelike/` 하위 폴더.
```
(저장소 루트)                  CLAUDE.md, GDD.md, TASKS.md, Docs/
└─ 3DRoguelike/Assets/Game/
   ├─ Scripts/Rules/           Game.Rules: 엔진을 모르는 판 규칙 (noEngineReferences)
   ├─ Scripts/Runtime/         Game.Runtime: MonoBehaviour, 이동, 판정, 적 AI, 화면
   ├─ Scripts/Editor/          Game.Editor: Setup 메뉴
   ├─ Tests/EditMode/          Game.Tests.EditMode: 판 규칙 테스트
   ├─ Data/                    수치 · 콘텐츠 데이터 에셋
   ├─ Art/  Prefabs/  Scenes/
```

## 코딩 규칙
- 클래스 · 메서드 PascalCase, 필드 camelCase.
- 수치 · 콘텐츠는 데이터 에셋으로. 새 콘텐츠 = 표 한 줄, 종류별 분기 코드 금지. enum은 끝에만 추가한다.
- 난수는 주입하고 용도별로 나눈다 (맵 ≠ 보상 ≠ 전투 ≠ 연출).
- 결합은 이벤트로, "바뀐 것만" 알린다. Find/GetComponent는 캐시한다.
- 모델 표시용 프리팹은 `ModelPrefabSetup` 한 곳(메뉴 `Tools/Game/Setup Model Prefabs`), 새 모델 = `Models` 표 한 줄 + 메뉴 다시 실행.
- 플레이어 이동 · 시점은 `PlayerController` 한 곳, 데이터 `Data/PlayerTuning.asset`. 시험 방 · 플레이어 프리팹 · 컨트롤러는 `TestRoomSetup`(메뉴 `Tools/Game/Setup Test Room`)이 만든다.
- 맨몸 근접은 `PlayerMelee` 한 곳, 수치는 `PlayerTuning`. 맞을 수 있는 대상은 `IDamageable`을 구현한다.
- 권총 · 조준은 `PlayerGun` 한 곳(디버그 `DebugForceAim`), 팔은 `PlayerAimIK`, 카메라 줌 · 조준점은 `AimCameraZoom`. 키는 `InputSystem_Actions`의 Player 맵. 코드로 넣은 키 입력은 전달되지 않으니 확인은 공개 메서드(`TryAttack` · `TryFire`)와 `EditorApplication.Step`으로 한다.
- 구르기 · 무적 판정은 `PlayerRoll` 한 곳(`TryRoll`, `IsInvulnerable`).
- 손 모양은 `PlayerHandPose` 한 곳(애니메이터 `Hands` 레이어가 손가락만 덮음: 평소 손 · 조준 중 권총 쥔 손 · 근접 중 할퀴는 손), 값은 `Data/HandPoses.asset`(`HandPoseTable`, 조준 손목 각 `gripRoll` 포함), 포즈 클립 · 마스크 · 레이어는 `HandPoseSetup`(Setup Test Room이 부름 — 값을 바꾸면 다시 실행). 동작 클립의 손가락 커브는 쓰이지 않는다.
- 체력 계산은 `HealthPool`(Game.Rules), 무적 시간 · 이벤트는 `Health`, 맞은 표시는 `HitFlash`. 플레이어 사망 · 재시작은 `PlayerVitals`. 시험용 표적 `TargetEnemy`는 2-4에서 지움.
- 적 행동은 종류마다 클래스 한 곳(`Badger` 오소리 · `Boar` 멧돼지 · `Hare` 멧토끼 · `Toad` 두꺼비 · 도시 `RaccoonDog` 너구리 · `Fox` 여우), 공통(체력 · 나타나기 · 쫓기 · 예고/빈틈 · 플레이어 맞히기 · 죽음 · 목록)은 `Enemy`, 데이터는 종마다 `Data/Enemies/{종}Tuning.asset` 하나(Mutant · E 개체 값 같이). 모습(Mutant / E 개체)은 프리팹(`Prefabs/Enemies/{종}_Mutant|E.prefab`, 모양은 `Body` 아래 — 모델은 그 아래만 바꿈), 프리팹 · 수치 에셋은 `EnemySetup`(Setup Test Room이 부름). 어느 종이 얼마나 나오나는 구성 표 `Data/EnemyRoster.asset`(단계 = 던전 순서마다 무게 · E 비율, 종마다 자리 · 떼) → 규칙 `EnemyMix` · `EnemyMixPlanner`. 새 종 = `EnemySpecies` 끝에 한 줄 + 클래스 · 튜닝 + 구성 표 한 줄 + `EnemySetup` 모양 표 한 줄. 이동은 NavMesh(`NavMeshAgent`). 층은 `FloorRun`이 세운 뒤 굽고, 시험 방은 `BuildNavMeshOnAwake`. 방마다 적 수 · 자리 · 종은 규칙 `EncounterPlanner`가 층 시작 때 적 난수로 모두 정한다(길 위 무리는 `road` 난수). 격자 ↔ 층 좌표 변환은 `FloorSpace` 한 곳. E 개체 동작(2026-11-19): Mixamo 리깅 모델 `Art/Enemies/Models/Rigged` + 클립 `Art/Enemies/Animation`, 컨트롤러 · 구간 · 재생속도는 `EnemyAnimationSetup` 한 곳(튜닝 시간으로 재생속도를 계산해 컨트롤러에 굽는다 — 튜닝 시간을 바꾸면 Setup Test Room 다시 실행), 상태 이름은 `EnemyAnim`, 코드는 `Enemy.PlayAnimation` · `PlayLocomotion`으로 상태에 바로 CrossFade(네 발 Mutant도 2026-11-19부터 Blender 리그 `Models/Rigged/{종}_Mutant_Rigged.fbx` + 클립 `Animation/Mutant/{종}_Mutant@{상태}.fbx`(Generic) — 걷기 · 달리기 재생속도는 이 모델에 클립을 샘플해 디딘 발이 엉덩이 기준 뒤로 가는 속도로 재서 이동 속도에 맞춤(E 개체 · 멧돼지 E 돌진도 같은 방식). E 개체 달리기에는 몸 속도가 고르지 않은 Mutant Run을 쓰지 않는다 — 제자리 재생 + 일정 속도 이동에서 발이 끌림(결정 2026-11-19, 사용자: 고른 달리기 Jog Forward · Run · Fast Run 중 재생속도가 1에 가장 가까운 것). 리깅 파일이 없으면 정적 모델로 대체되고 애니메이터 null → 건너뜀). URP Lit 발광을 코드로 켤 때는 `globalIlluminationFlags`를 `RealtimeEmissive`로(`None`이면 URP가 `_EMISSION`을 바로 끔 — `TestRoomSetup.EnableFlash`). 모델 표 `EnemySetup.Models`의 `rigged` 칸 = 리깅 모델 자리(비면 `Models/Rigged/{file}.fbx` · `{file}_Rigged.fbx`), `feet` 칸 = 네 발 걷기 · 달리기 발 빠르기(m/s, 길이 1 기준, 비면 클립에서 잼) — 리깅 모델을 바꿀 때(로우폴리 등) 그 칸 하나만 바꾸고 Setup Test Room. 도시 E 개체는 VARCO 사람형 자동 리깅(Humanoid, 텍스처는 `Models/{종}_E_tex`)에 숲 E 공용 동작을 리타깃. Mutant 상태 표는 맞히는 프레임(hitFrame)을 받아 예고 시간을 그 프레임에 맞춘다.
- 난수는 `RunRandom.Create(용도, 층)` 한 곳에서 만들고(`Game.Rules`, PCG32), 받는 쪽은 `IRandom`만 안다. 판 시드는 `RunSeed`(화면에는 8글자 코드). 새 용도 = `RandomPurpose`에 한 줄, 한 번 쓴 키 글자는 바꾸지 않는다. `RunRandomTests.FixedSeed_GivesFixedValues`가 깨지면 모든 시드의 결과가 바뀐 것이다.
- 층 방 배치는 `FloorGenerator.Generate(설정, 맵 난수)` 한 곳(`Game.Rules`), 결과는 `FloorLayout`(방 · 문 · 막다른 방 · 보스 방), 수치는 `FloorLayoutSettings`(BALANCE 7번). 새 방 모양 = 모양 목록에 한 줄, 새 방 종류 = `RoomKind` 끝에 추가하고 꾸미기 난수로 막다른 방에 배정한다(맵 모양은 그대로).
- 층 진행(방 들어가기 · 문 잠금 · 방 깨기)은 규칙 `FloorProgress`, 화면은 `FloorRun`(시드 선택 · 생성 · 적 내보내기) + `FloorGeometry`(회색 도형 바닥 · 벽 · 문). 수치 `Data/FloorTuning.asset`. 층 씬은 `FloorSetup`(메뉴 `Tools/Game/Setup Floor`)이 만들고, 방은 플레이할 때 세워진다. 빌드 씬 목록은 `BuildSceneList.Ensure`로만 바꾼다.
- HUD는 `GameHud`(체력 · 탄 · 미니맵, 바뀐 것만 고침), 결과 화면은 `RunResultScreen`(R 새 층 · T 같은 층), 판 기록은 규칙 `RunStats`. 둘 다 `HudSetup`이 Setup 메뉴 안에서 만든다. 사망 원인은 `Health.TakeDamage(피해, "공격 이름")` — 새 적 = 데이터에 이름 · 공격 이름. 미니맵에 보이는 방은 `FloorProgress.Visibility`. 한글은 `Art/Fonts/NotoSansKR SDF`(동적 글꼴, SIL OFL).
- 디버그 도구는 `DebugPanel` 한 곳(`#if UNITY_EDITOR || DEVELOPMENT_BUILD`, 씬마다 저절로 생김 — 씬 · 프리팹에 넣지 않음). F1 창 · F2 원펀맨(한 마리 맞히면 살아 있는 적 전부 처치) · F3 모두 처치. 새 디버그 기능 = 이 창에 한 줄. 적 목록은 `Enemy.Alive`(종 무관), 종 · 모습을 골라 앞에 소환(시험 방은 `EnemyRosterSource`가 구성 표를 알려 줌).
- 보상은 규칙 `RewardPlanner`(층 시작 때 방마다 선택지, 보상 난수) · `SpecialRoomPlanner`(보물방, 꾸미기 난수), 판 성향은 `RunStats.TakeReward`. 보상 목록 겸 강화 표는 `Data/RewardTable.asset` — 새 보상 = 표 한 줄(성향 + 능력치 효과 `effects`, 기술이 없으면 `comingLater`). 강화 합계 · 조회는 규칙 `UpgradeSheet` 한 곳(`RunStats.Upgrades`), 플레이어 쪽은 `PlayerUpgrades.Scale(능력치)`만 묻는다. 새 능력치 = `UpgradeStat` 끝에 한 줄 + 이름 + 쓰는 곳 한 군데. 화면은 `RewardChoiceScreen`, 보상물은 `FloorRun`이 놓는다. 이동 · 달리기는 `PlayerController`(Shift 달리기 — 앞으로 달릴 때 `Fast Run` 동작, Space 점프, Ctrl 구르기는 `PlayerRoll`). 고라니 동작 FBX는 고라니 아바타로 가져온다(`ModelPrefabSetup`). 보상이 주는 도구(무기 · 기술)는 `RewardUnlock` 끝에 한 줄 + 표 줄의 `unlock`, 가졌는지는 `UpgradeSheet.Has` · `PlayerUpgrades.Has`(시험 방은 늘 가짐), 보장은 표 줄의 `guaranteed` · `guaranteeFromDungeon` → `RewardPlanner`가 시작 → 보스 길 첫 방에 놓음(3-4 첫 던전 권총, 판은 맨몸으로 시작).
- 월드는 `WorldRun` 한 곳(고정 지형 · 진행 길 · 길 위 적 무리 · 던전 입구 · 관문), 데이터 `Data/WorldTuning.asset`(BALANCE 13번), 씬은 `WorldSetup`(메뉴 `Tools/Game/Setup World`, 지형 · 나무 · NavMesh까지 굽는다 — 값을 바꾸면 다시 실행). 게임은 `World` 씬에서 시작. 판 상태 한 곳은 규칙 `RunSession`(시드 · `RunStats` · `WorldProgress` · 있는 곳 · 체력), 씬을 오가는 동안 `CurrentRun`이 든다. 던전 = 층 씬(`FloorRun`이 판을 이어받고 난수 층 번호 = 던전 순서). 새 던전 = `dungeons`에 한 줄(길 순서), 새 적 무리 = `encounters`에 한 줄, **새 지역 = `regions` 한 줄**(+ 길 점 — 지형 타일 · 바닥 레이어 · 길가 배치 · 경계 벽 · 검문소 · 분위기까지, 종류별 코드 없음, BALANCE 13-1. 숲 나무 자리는 고정 기준 `treeReference`(예전 숲 길 · 관문 · 비운 자리)로 골라 길 · 던전 · 무리를 바꿔도 남는 나무 자리가 그대로). 마을은 `VillageTuning.placeInWorld`로 켜고 끈다(2026-11-25 끔). 결과 화면 다시 시작은 `IRunRestart`.
- 숲 나무는 `TreeSetup` 한 곳(메뉴 `Tools/Game/Setup Trees`, Setup World가 부름): VARCO 줄기 + 잎 카드 FBX(`Art/Trees`) → 텍스처 설정 · 머티리얼 · 프리팹 `Prefabs/World/Tree_{id}`(줄기 캡슐 충돌 · LODGroup). 섞는 비율은 `WorldTuning.treeKinds`. 새 나무 = `TreeSetup` 모델 표 한 줄 + `treeKinds` 한 줄.
- 폐허 도시 소품은 `CitySetup` 한 곳(메뉴 `Tools/Game/Setup City Props`): VARCO FBX(`Art/City/{id}`, 1 = 1 m · 피벗 바닥 가운데 · 정면 -Z) → 텍스처 설정 · 금속/매끄러움 맵(알파 From Input) · 차폐 맵(ORM R → 회색) · 머티리얼 `City_{id}.mat` · 프리팹 `Prefabs/World/City/City_{id}`(BoxCollider · 정적 · 큰 건물 LODGroup 컬링), 바닥 지형 레이어 `Art/City/Ground/City_{이름}.terrainlayer`. 새 소품 = `Models` 표 한 줄, 새 바닥 = `Grounds` 표 한 줄 + 메뉴 다시 실행. 월드 배치는 `WorldTuning.regions`의 도시 줄(Setup World가 `CitySetup.Run`을 부른 뒤 놓음, 3-8 ④).
- 던전 안 모양은 테마 에셋 `FloorTheme` 한 곳(`Data/FloorThemes/{이름}.asset`: 재질 · 타일 · 분위기 · 장식 표), 던전마다 `WorldTuning.dungeons[].interiorTheme`으로 고름(숲 던전 1 = `ForestKennel` 무너진 사육장, 도시 대피소 = `CityShelter`, 비면 회색 층). 장식 자리는 규칙 `RoomDressingPlanner`(`dressing` 난수), 세우기는 `FloorRun` → `FloorGeometry.BuildDressing`. 재질 · 숲 장식 프리팹(`Prefabs/World/Forest`: 나무를 줄여 감싼 것 + 단순 도형을 합친 메시 `Art/Floor/Forest/Meshes`) · 테마는 `FloorThemeSetup`(메뉴 `Tools/Game/Setup Floor Themes`, Setup Floor가 부름). 장식 바닥 자리 = 프리팹 루트 BoxCollider. 새 테마 = 에셋 하나 + 던전 줄에 연결, 새 장식 = props에 한 줄, 새 도형 소품 = `ForestProps` 표 한 줄.
- 보스는 공통 `Boss`(흐름 · 체력 · 강화 · 몸통 피해 · 화면 흔들기 · 죽음, 패턴 순서 규칙 `BossPatternPlanner` · 난수 용도 `boss`) + 종마다 패턴 클래스 하나(`MagpieBoss` 까치 · `BearBoss` 반달가슴곰), 데이터는 보스마다 `Data/Bosses/{이름}BossTuning.asset`(공통 `BossTuning` + 종 수치 클래스, 고르는 패턴은 `Patterns` = `BossPatternSets`), 던전마다 `WorldTuning.dungeons[].boss`(숲 던전 1 = 곰, 도시 대피소 = 까치, 비면 보스 방도 일반 적). 프리팹 · 수치 에셋은 `BossSetup`(까치) · `BearBossSetup`(곰, Setup Floor가 부름 — 곰 시간을 바꾸면 재생 빠르기를 다시 구우려고 다시 실행). 화면은 `BossHealthBar`. 새 보스 = 종 수치 클래스 + 에셋 하나 + Boss를 이어받은 패턴 클래스 + 프리팹 한 벌 + `BossPatternSets` 한 줄, 새 패턴 = `BossPattern` 끝에 한 줄. 보스 화면 흔들기는 Impulse 채널 `Boss.ShakeChannel`(2, PlayerCamera만 들음 — 등장 연출은 채널 1). 까치 모델 · 동작은 `Art/Bosses/Magpie`(main에서 가져옴, 몸통 Humanoid + 날개 Generic, 예전 컨트롤러 `GGachi.controller` · `GGachi_Wings.controller` 신호 ChargeReady · Charge · Dive · Land · Die), 곰은 `Art/Bosses/Bear`(Blender 리그 Generic + 동작 `Animation/Bear_Mutant@{상태}.fbx`, 컨트롤러 `Bear_Boss.controller`, 상태 이름은 `BearBoss` 상수). 모델이 없으면 임시 도형.
- 보스 등장 연출: 시간표는 `Rules/Boss/BossIntroScript`, 수치는 `BossIntroTuning`, 실행은 `Runtime/Bosses/BossIntroCinematic`. 타임라인 에셋은 Setup Floor(BossSetup → BossIntroSetup)가 수치로 만들고, 시간을 고치면 Setup Floor를 다시 실행한다. 타임라인 트랙(`Cameras` · `Letterbox` · `Boss Title`)과 컷 이름(`CM_01_Wide_A` …)은 재생할 때 이름으로 씬에 잇고, 카메라 자리는 재생할 때 계산한다. Timeline 패키지를 쓰는 에디터 코드는 `Scripts/Editor/Timeline`(Game.Editor.Timeline)에 두고 Game.Editor · 테스트 어셈블리는 Timeline을 참조하지 않는다. F1 [보스 연출 다시 보기]. 연출이 없는 보스(곰)는 이름 표시 + 종 클래스의 짧은 등장 동작(`Boss.Entrance`, 곰 포효 + 흔들림, 피해 없음), 격노 전환은 `Boss.EnragePause`(곰 = 하울링 한 번, 패턴 순서 밖), F1 [보스 등장 다시 보기].
- 판 중간 저장(3-6)은 규칙 `RunSaveRules` 한 곳(무엇을 담고 되살리나 · 검사, 칸은 `RunSaveData` — 새 칸 = 필드 + `FormatVersion` 올림 + 왕복 테스트), 던전 안 진행은 `DungeonVisit`(`RunSession.Visit`), 파일은 `RunSaveStore`(persistentDataPath/run_save.json, 깨진 파일은 백업), 부르는 곳은 `CurrentRun.Save(이유)`(씬 진행자 `IRunSavePoint.SyncForSave`가 싸우는 중이면 거부) · 판 끝 `CurrentRun.RunEnded()`는 저장을 지운다. 시작 화면은 `ContinuePrompt`(월드가 코드로 세움). 새 저장 지점 = 그 자리에서 `CurrentRun.Save` 한 줄.
- 판 밖 진행(3-7, 핵심 설계 규칙 3)은 규칙 `Rules/Meta`(`MetaTree` 노드 = 표 한 줄 · `MetaProgress` 재화 · 산 노드 · 재생 횟수 · `MetaEarnings` · `MetaSaveRules`) 한 곳, 데이터 `Data/MetaTree.asset`(`MetaTreeTable`, `WorldTuning.metaTree`), 파일은 `MetaSaveStore`(persistentDataPath/meta_progress.json — 판 저장과 따로, 판이 끝나도 남음, 에디터 테스트 경로 GORANI_META_SAVE_DIR), 부르는 곳 `MetaRun`(새 판 = `ApplyOwned`, 판 끝 = `CurrentRun.RunEnded` → `Bank`, 사기 = `TryBuy`), 화면 `MetaTreeScreen`(결과 화면 · 월드 길 시작 G · F1). 새 노드 = 표 한 줄(효과는 보상과 같은 `StatEffect`), 트리가 여는 보상 = 보상 표 한 줄 + `metaLocked` + 노드의 `opensReward`. 판 저장 형식 2는 판에 건 노드(`metaNodes`)를 담는다.
- 판 안 레벨 · 진화는 규칙 `Rules/Evolution`(`LevelCurve` · `EvolutionNode`/`EvolutionTree` · `EvolutionPlanner` · `RunLevel` = `RunStats.Level`) 한 곳, 데이터 `Data/EvolutionTree.asset`(`EvolutionTable`, `WorldTuning.evolution`: 레벨 곡선 · 선택지 수 · 노드), 경험치 양은 `EnemyTuning.experience`/`evolvedExperience` · `BossTuning.experience`. 부르는 곳 `RunEvolution`(Gain · Offer · Take), 화면 `EvolutionHud`(진행자가 코드로 붙임: Lv · 경험치 막대 · 싸움이 끝나면 고르기 · Tab 트리) · `EvolutionScreen`, 싸우는 중 판정은 `ICombatPhase`(FloorRun · WorldRun). 난수 용도 `evolution`(층 자리 = 레벨). 판 밖 성장 트리(`MetaTree`)와 다른 것 — 이름은 '진화'(판 안) / '성장 트리'(판 밖), id는 `evo_` / `meta_`. 새 노드 = 표 한 줄(효과 `StatEffect` · 성향 양 · 앞 노드 · 필요한 도구). 판 저장 형식 3(`experience` · `level` · `evolutions` · `evolutionsSkipped`, 1 · 2는 레벨 1로 읽음).
- Human 총 단계(3-10)는 규칙 `Rules/Weapons/HumanWeapons`(`HumanWeaponLadder` · `WeaponSpec` · `MissileSpec` · `SkillCooldown`) 한 곳, 데이터 `Data/HumanWeapons.asset`(`HumanWeaponTable`, `PlayerTuning.humanWeapons`), 쓰는 곳 `PlayerGun`(단계는 Human · 권총에서 매 프레임 다시 계산, 바뀔 때만 알림) · E 스킬 `PlayerMissile` + `MissileProjectile`, 모델 · 머티리얼은 `WeaponSetup`(메뉴 `Tools/Game/Setup Weapons`, Setup Test Room이 부름, 플레이어 프리팹은 그대로 — 모델은 Play 때 권총 자리 아래에 붙음). 새 총 = `HumanWeapon` 끝에 한 줄 + 표 한 줄. 판 저장에 담지 않는다(성향 · 권총에서 다시 계산, 디버그로 올린 Human은 `RunStats.DebugHuman`으로 빼고 저장). E 키는 Player 맵 "Skill"(`InputSystem_Actions.inputactions`, Interact는 F).
- Beast 평타 단계(3-11)는 규칙 `Rules/Weapons/BeastMelee`(`BeastMeleeLadder` · `HasteClock`) 한 곳, 데이터 `Data/BeastMelee.asset`(`BeastMeleeTable`, `PlayerTuning.beastMelee`, `BeastMeleeSetup`가 없을 때만 만듦 — Setup Weapons가 부름), 쓰는 곳 `PlayerMelee`(속도 · 범위 · 돌진, 단계는 Beast에서 매 프레임 다시 계산) · Q `PlayerHaste`(Player 맵 "Skill2" = Q). 고속화는 `Time.timeScale`을 낮추고 플레이어 쪽은 `PlayerTime.Now`/`Delta`로 원래 빠르기 — **새 플레이어 코드는 Time.time · deltaTime 대신 PlayerTime을 쓴다**, 플레이어 애니메이터 speed 주인은 `PlayerHaste`. 저장 형식 그대로, 디버그 Beast는 `RunStats.DebugBeast`로 빼고 저장.
- 적 진화 단계(3-12)는 `EnemyGrade`(② Mutant · ③ Evolved · ① Animal — 끝에만 추가), ① 수치는 종 튜닝의 animal 칸(체력 · 피해 배율 · 경험치, 피해는 `Enemy.HitPlayer`/`GradeDamage` 한 곳). 단계마다 모습 섞기는 구성 표 `mainGrade` · `mixGrade` · `evolvedChance` · `roadMixChance`. ① 모델 · 동작은 `Art/Enemies/Animal/{종}_Animal(.fbx | @{상태}.fbx | _tex)`, 컨트롤러 `{종}_Animal.controller`(`EnemyAnimationSetup.TryBuildAnimal`, 상태 표는 수치 에셋 종류로 고름). 새 종이 기존 행동을 쓸 때 = `EnemySpecies` 끝 한 줄 + 기존 수치 클래스로 튜닝 에셋(`EnemyAnimalTunings`) + 구성 표 한 줄 + `Looks` · `Models` 한 줄 + ② · ③ 모델이 없으면 `EnemySetup.StandIns` 한 줄.
- ② 새 7종 = `Art/Enemies/MutantNew/{파일}.fbx`(+@동작 · _tex), `EnemySetup.Models`의 rigged 칸이 MutantNew면 `EnemyAnimationSetup.TryBuildMutantNew`, 리그(스킨 메시) 없는 파일은 `StandIns` ②로 대신(`HasRiggedModel`). 보스 `TigerBoss` 변이 호랑이(오염 지대), 데이터 `TigerBossTuning`, 프리팹 · 컨트롤러 `TigerBossSetup`(BossSetup이 부름, 호랑이 ② 모델 · 클립을 같이 씀 — 상태 표 `TigerBossSetup.States`, 전용 동작 Claw_R/L · Pounce · Roar · Stun_Wall). 호랑이 상태는 `TigerBoss` 상수(Pounce · ClawR · ClawL · Roar · Stun), 덮치기 · 포효는 한 클립을 구간마다 Tempo로 맞춤(클립 시각은 `TigerBossTuning`).
- ⑤ 수트 사격병(3-14)은 `Shooter` + `ShooterTuning`(공통 사격 행동, E-06도 총알 `EnemyBullet` · 동작 `ShooterAnim`을 같이 씀), 모델 · 동작 · 총 · 컨트롤러는 `SuitShooterSetup` 한 곳(Art/Facility/E06, Humanoid + 아바타 복사, 왼손 `HandGripIK`), 단계 `EnemyGrade.Suit`, 구성 표 `suitPrefab` 칸. 새 ⑤ 종 = `SuitShooterSetup.Suits` 한 줄 + 수치 에셋. 사격 적 컨트롤러 레이어: 0 Base(IK) · 1 Hit(더하기) · 2 Upper(덮어쓰기, 상체 마스크 `UpperBody.mask` — 옆걸음 사격, `ShooterAnim.SetUpper`). 한 FBX에서 클립 여럿은 `SuitShooterSetup.Clips` 표(이름 · 파일 · 구간). 보스 프로토타입 E-06(`E06Boss`, 데이터 `E06BossTuning`, 프리팹 `E06BossSetup`, 시설 던전 = dungeons[3]). 격노 뒤에만 고르는 패턴은 `BossTuning.EnragedOnlyPatterns`(비면 예전과 같은 순서).
- 숲 소품은 `ForestPropSetup` 한 곳(메뉴 `Tools/Game/Setup Forest Props`, Setup Floor Themes · Setup World가 부름): VARCO FBX(`Art/Forest/Props/Forest_{id}.fbx` + `{이름}_tex`) → 텍스처 · ORM 파생 맵 · 재질(GPU Instancing, GlowMushroom · ToxicPuddle 발광) · 프리팹 `Prefabs/World/Forest/Props/Forest_{id}`(바닥 장식 = 충돌 없음 · 그림자 없음 · LOD 컷, 나머지 = 루트 BoxCollider 바닥 자리 + 상자/캡슐 충돌). 새 소품 = `Models` 표 한 줄. 던전 바닥 장식은 테마 props의 `place = Ground` 줄 + `groundPropsPerCell` → `RoomDressingPlanner.PlanGround`(같은 dressing 난수를 이어 써서 벽 · 엄폐물 자리는 그대로, NavMesh를 굽은 뒤 세움). 월드 지역 줄의 `landmarks`(정해 둔 자리) · `groundCover`(넓이 밀도, 충돌 없음) · `siteClearRadius`(무리 · 입구 · 시작 자리 비움). 숲 길가 값: 바위 22 m · 덤불 14 m · 쓰러진 나무 80 m · 돌연변이 식물 40 m · 드럼통/철조망 75 m마다, 캠프 118 m 왼쪽, 이정표 12 · 278 m, 표지판 172 · 332 m, 바닥 0.1/m²(길 옆 4.5~20 m), layoutSeed 23 — 결과 85 + 바닥 622(정한 것, Claude, 확인 필요).
- 바람(화면만)은 공용 셰이더 함수 `Art/Shaders/GameWind.hlsl` 한 곳(재질 셰이더 "Game/Wind Lit" = URP Lit 패스 + 정점 이동, 털 셰이더도 같은 전역 값), 전역 값 `Data/Wind.asset`(`WindSettings`, `PlayerTuning.wind`) → `GameWind`(Shader 전역) · 고라니 자리는 `PlayerWind`(PlayerController가 붙임). 시간은 셰이더 `_Time`(게임 시간 — 고속화 때 같이 느려짐). 재질 바꾸기는 `WindSetup.Apply`를 Setup이 부름: 숲 소품 = `ForestPropSetup.WindLooks` 한 줄, 나무 = `TreeSetup`(키를 재서 기준 높이). 흔들리는 소품은 BatchingStatic을 끈다(정적 합치기 = 원점 없음 → 바닥 고정 깨짐). 새 흔들리는 소품 = `WindLooks` 한 줄 + Setup Forest Props. URP를 올리면 `WindLitInput.hlsl`을 새 LitInput에서 다시 만든다.
- 숲 경계 바위산은 `ForestCliffSetup` 한 곳(메뉴 `Tools/Game/Setup Forest Cliffs`, Setup World가 부름): VARCO FBX `Art/Forest/Cliffs/Cliff_{id}.fbx` → 재질(URP Lit, ORM 파생 맵, 바람 없음) · 프리팹 `Prefabs/World/Forest/Cliffs/Cliff_{id}`(바닥 자리 상자는 꺼 둠 + 위로 30 m 충돌 상자 — 올라설 수 없고 카메라가 메시에 박히지 않음, 길 쪽 면은 `Models` 표 faceYaw). 자리는 규칙 `CliffLayout`(지역 줄 `cliffs` 띠 · layoutSeed, 골짜기 가장자리 선을 따라 바위 폭 × step), `WorldSetup.BuildCliffs`가 NavMesh를 구운 뒤 세움(NavMeshModifier로 굽기에서 뺌). 새 바위 = `Models` 표 한 줄, 새 띠 = `cliffs` 한 줄 + Setup World.
- 새 지역 = regions 한 줄 + `valleyLayers` · `valleyPollution` · `tileStartZ` · `skyTint`, 소품 id "폴더/이름"은 `Prefabs/World` 아래 다른 지역 프리팹. 오염 지대 아트는 `PollutedZoneSetup`, 시설 아트는 `FacilitySetup`, 도형 소품은 `ShapePropKit` 한 곳(둘 다 Setup World · Setup Floor Themes가 부름). 지역 단계 배율은 `EnemyRoster.Stage.healthScale` · `damageScale` → `Enemy.ApplyStageScale`. 길 끝 막기(`endProps`)는 마지막 지역에서만. 저장은 던전이 늘어난 월드를 이어 읽음(`RunSaveRules.IsGrownWorld`). 던전 테마: 오염 = `PollutedWaterworks`, 시설 = `EvolutionLab`.
- 숲 던전 입구(입구 프리팹이 없는 던전 줄)의 모습은 `ForestDungeonEntranceSetup` 한 곳(메뉴 `Tools/Game/Setup Forest Dungeon Entrance`, Setup World가 부름): 코드로 만든 수풀 덩어리 메시(`Art/Forest/Entrance`, 재질 `ForestWall.mat`, 흔들리지 않음) · 아치 잎 터널 · 바람 잎 뭉치와 늘어진 잎(`Game/Wind Lit`) · 둘레 숲 소품(충돌 끔) → 프리팹 `Prefabs/World/Forest/ForestDungeonEntrance`(정면 -Z). WorldSetup은 예전 바위 상자를 충돌만 남기고 이 프리팹과 터널 안쪽 끝 Doorway를 세운다(NavMesh 그대로). 모양은 `BodyBlobs` · `Tufts` · `Dressing` 표 한 줄씩 고친 뒤 Setup World.
- (시스템이 생길 때마다 "이 시스템은 `클래스` 한 곳, 데이터는 `에셋`, 새 항목 = 표 한 줄"로 한 줄씩 더한다)

## 핵심 설계 규칙 (변경 금지)
바꾸고 싶어지면 영향 범위를 표로 정리하고 사용자 결정을 받은 뒤에만.
1. **판 규칙은 순수 코드.** 맵 생성 · 보상 · 성향 · 해금 · 저장은 엔진을 모르는 어셈블리에 둔다. 이동 · 피해 판정 · 적 AI는 Unity 물리로 만든다 (결정 2026-11-09).
2. **같은 시드 = 같은 맵 · 보상.** 전투 결과까지 같을 필요는 없다.
3. **저장할 판 상태는 한 곳.** 방을 깰 때 저장하고, 전투 중 상태는 저장하지 않는다. 판 밖 데이터(영구 재화 · 해금)는 따로 저장한다.
4. **Beast/Human 수치는 고른 강화로만 오르고 매 판 초기화된다.**

## 아트 · 그래픽 규칙
- 고라니만 실제 모델, 나머지는 회색 도형으로 시작한다. 한 판이 돌면 VARCO로 교체한다 (결정 2026-11-09).
- 그래픽은 표현 레이어만 바꾼다. 데이터는 비주얼을 ID로 참조하고, 프리팹이 없으면 도형으로 그린다.
- 기존 에셋은 `main` 브랜치에 있다. 필요한 파일만 메타와 함께 가져온다.

## Git · 환경
- 커밋 메시지 `MM.DD/Phase-항목/PascalCase요약`, 수정은 `…Fix`. 커밋 전 `git status` · `git diff --cached --stat`.
- 파일을 바꾼 직후 Unity MCP가 끊기기 쉽다 → 콘솔 읽기로 깨우고, 안 되면 Unity 창 클릭을 요청한다.
- 빌드는 요청이 시간 초과돼도 계속된다 → `Logs/Editor.log`의 "Build Finished"로 확인한다.
