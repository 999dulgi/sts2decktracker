# CLAUDE.md — sts2decktracker

Slay the Spire 2 덱 트래커 Harmony 모드. Godot 4 + C# + HarmonyLib으로 작성됨.

---

## 외부 리소스

- **게임 디컴파일 소스**: `C:\Users\rlawh\sts2Decompile` — 게임 내부 클래스(NCombatUi, NCombatRoom, CardPileCmd 등) 동작을 확인할 때 이 폴더에서 찾는다.
- **게임 DLL**: `C:\Program Files (x86)\Steam\steamapps\common\Slay the Spire 2\data_sts2_windows_x86_64\sts2.dll` (csproj의 Reference 대상)
- **모드 배포 폴더**: `C:\Program Files (x86)\Steam\steamapps\common\Slay the Spire 2\mods\SlayTheSpire2DeckTracker` (빌드 시 자동 복사)

### 게임 내부 클래스 메모

- `NCombatUi`는 **싱글턴이 아님** — 일반 `Control` 노드. `NCombatRoom`의 자식(`%CombatUi`)으로 존재하며, 전투마다 `NCombatRoom.Create()`로 새 인스턴스가 생성됨. 따라서 `_Ready` Postfix는 전투당 1회 실행된다.
- `NCombatRoom.Instance`는 `NRun.Instance?.CombatRoom`을 통한 동적 싱글턴.

---

## 프로젝트 구조

```
DeckTrackerInjectionPatch.cs   # Harmony 패치 진입점, 패널 생성/위치 관리
DeckTrackerCombatWonPatch.cs   # 전투 승리 시 패널 제거
NGameReturnToMenuPatch.cs      # 메인 메뉴 복귀 처리
CardListPanel/
  CardListPanel.cs             # 드로우/디스카드 파일 표시 패널 (핵심)
  CardRowFactory.cs            # 행 UI 빌더 (BuildRowCore: 아트+배경+라벨+배지, 코스트 아이콘). 패널과 미리보기가 공유
  OpacityFader.cs              # idle/active 투명도 전환 공용 상태
  CardHoverTracker.cs          # 카드 호버 툴팁 판정
  MiniSettingsPanel.cs         # ⚙ 버튼 미니 설정 팝업
  TopCardPanel.cs              # "▲ NEXT" 탑 카드 표시 패널
  TopCardTracker.cs            # 맨 위 카드 등록부 (HashSet)
SettingsUI/
  ModSettings.cs               # 설정 모델 + JSON 직렬화 + UI 진입점
  SettingsStore.cs             # 설정 파일 입출력 (ModStorage, 옛 파일 마이그레이션/삭제)
  ModSettingsPanelNode.cs      # 인게임 설정 UI 노드 (동작 설정 위주)
  CardAppearanceWindow.cs      # 카드 외형 설정 오버레이 + Strike 미리보기 (초안 복사본 편집, Apply 시 반영)
  SettingsWidgets.cs           # 두 설정창 공용 행 빌더(슬라이더/체크박스/드롭다운/색/버튼)
  ArrowInputRow.cs             # 숫자 입력 위젯 (화살표 버튼 + TextEdit)
```

---

## 핵심 아키텍처

### Harmony 패치 목록 (`DeckTrackerInjectionPatch.cs`)

| 클래스 | 대상 | 방식 | 역할 |
|---|---|---|---|
| `DeckTrackerInjectionPatch` | `NCombatUi._Ready` | Postfix | 전투 시작 시 패널 생성 |
| `DeckTrackerCombatWonPatch` | `NCombatUi.OnCombatWon` | Postfix | 전투 승리 시 패널 숨김 |
| `CardPileTopTrackPatch` | `CardPileCmd.Add` | Prefix | Top 위치 카드 등록 |
| `NGameReturnToMenuPatch` | `NGame.ReturnToMainMenu` | Prefix | 메인 메뉴 복귀 처리 |
| `ModdingScreenSettingsPatch` | `NModInfoContainer.Fill` | Postfix | 설정 UI 주입 |

### 위치 저장 흐름

```
전투 중 드래그 → _hasCustomPosition = true, _customPosition 업데이트
전투 종료 (_ExitTree) → _isReturningToMainMenu가 false면 SaveCustomPosition(static field)
다음 전투 시작 (Postfix) → _savedDrawCustomPos/DiscardCustomPos로 SetCustomPosition 복원

메인 메뉴 복귀 (OnReturnToMainMenu):
  1. _isReturningToMainMenu = true
  2. RememberCustomPosition이 true면 패널에서 직접 읽어 settings.DrawPileX/Y에 저장
  3. static 임시 위치 필드 null로 초기화
  4. 이후 _ExitTree: _isReturningToMainMenu = true이므로 저장 스킵
```

### CardListPanel 중요 구조

- `Panel` → `VBoxContainer(mainContainer)` → `MarginContainer` → `VBoxContainer(innerContainer)` → `ScrollContainer` → `VBoxContainer(_cardList)`
- `_resetBtn`은 Panel의 직접 자식, 앵커로 우측 상단에 오버레이
- 클릭은 `SetMouseIgnoreRecursive`로 전체 무시, 드래그/리셋 버튼만 수동 복원
- 스크롤은 `_UnhandledInput`에서 수동 처리 (MouseFilter=Ignore이므로 클릭 통과됨)

---

## 설정 (`ModSettings`)

**설정 저장:** `SettingsStore`가 전담. `ModStorage.For("sts2decktracker")`의 `settings.json` (`user://{platform}/{userId}/mod_data/` 아래, 계정별·로컬 전용). `ModStorage`가 없는 게임 버전에서는 DLL 옆의 `DeckTracker.cfg`를 그대로 사용한다.

옛 설정(DLL 옆 `DeckTracker.cfg`, `%APPDATA%\SlaytheSpire2\DeckTracker.config.json`)은 새 저장소가 비어 있을 때 자동 마이그레이션되며, 설정 화면의 "Delete Old Settings Files" 버튼으로 삭제한다. 워크샵 규정(전역 파일시스템 접근 금지)에 걸리는 `System.IO` 코드는 이 파일에만 둔다.

| 필드 | 타입 | 기본값 | 설명 |
|---|---|---|---|
| `drawPileX/Y` | int | 0, 140 | 드로우 파일 기본 위치 |
| `discardPileX/Y` | int | 1670, 140 | 디스카드 파일 기본 위치 |
| `cardSize` | int | 24 | 카드/텍스트 기본 크기 |
| `idleOpacity` | float | 0.3 | 유휴 투명도 (Card Appearance 창에서 편집) |
| `activeOpacity` | float | 1.0 | 활성 투명도 (Card Appearance 창에서 편집, 미리보기에 적용) |
| `idleDelaySeconds` | float | 1.0 | 유휴 전환 대기 시간 |
| `draggable` | bool | false | 패널 드래그 가능 |
| `showCardTooltip` | bool | false | 카드 툴팁 표시 |
| `rememberCustomPosition` | bool | false | 게임 종료 후 위치 유지 |
| `cardColorMode` | int | 2 | 카드 이름 색상 모드 (0=없음, 1=강화/인챈트만, 2=희귀도 포함) |
| `nameFontPercent` / `countFontPercent` / `costFontPercent` | int | 100 | 자동 글자 크기(카드 높이 기반) 대비 배율(%) |
| `autoShrinkName` | bool | true | 이름이 행 폭을 넘으면 글자 크기를 자동으로 줄임 (`CardRowFactory.FitNameLabel`) |
| `nameMinPercent` | int | 60 | 자동 축소 하한 (설정된 이름 글자 크기 대비 %). 뱃지가 있는 행도 같은 하한을 쓴다 (뱃지 폭만큼 가용 폭이 줄어 하한에서 잘릴 수 있음) |
| `rowBackgroundEnabled` | bool | true | 행 배경 그라디언트 사용 |
| `rowBackgroundColor` | string | `#0F0F14` | 그라디언트 색 (`#RRGGBB`) |
| `rowBackgroundOpacity` | float | 0.85 | 왼쪽 단색 구간 불투명도 |
| `rowBackgroundSolidPercent` | int | 55 | 행 너비 중 단색 유지 비율(%) |
| `rowBackgroundFadePercent` | int | 45 | 단색 구간 뒤 페이드아웃 구간 너비(%), 0이면 딱딱한 경계 |
| `scrollable` | bool | false | 꺼짐: 항상 화면 하단(Y=1080)까지의 높이로 보이고 넘치면 스크롤. 켜짐: Auto Height(Y=790까지, UI 보호용)/수동 높이 선택 |
| `scrollableAutoHeight` | bool | true | 자동 높이 (790 - Y). Scrollable이 켜져 있을 때만 의미가 있다 |
| `scrollableHeight` | int | 400 | 수동 스크롤 높이 |

`CardColorMode` enum은 JSON 직렬화를 위해 `CardColorModeInt`(int)로 저장하고, `CardColorMode` 프로퍼티는 `[JsonIgnore]`.

---

## CardPileTopTrackPatch 동작 원리

게임이 카드를 드로우 파일 **맨 위(Top)**에 추가하는 `CardPileCmd.Add` 명령을 가로채서 해당 카드를 `TopCardTracker`에 등록. `TopCardPanel`이 매 프레임 파일을 순회해 등록된 카드를 찾아 "▲ NEXT"로 표시. 카드가 드로우 파일에서 사라지면 `PruneCards`로 등록 해제.

---

## 투명도 적용 방식

패널 컨테이너에 `Modulate` 알파를 걸지 않는다. Modulate는 자식마다 따로 곱해져서, 아트 위에 반투명 배경판 레이어를 깔면 유휴 알파에서 아트가 판 뒤로 비치기 때문이다. 배경 그라디언트는 별도 레이어가 아니라 **카드 아트의 셰이더**(`CardRowFactory.RowArtShaderCode`)에서 `mix(아트, 판색, 그라디언트)`로 먼저 합성하고, 그 결과 전체에 아트의 `Modulate` 알파가 걸린다 (`CanvasGroup` 없이 합성 효과를 내는 방식). 행은 `[아트(+배경 셰이더)] < [텍스트 레이어]`이고 알파는 `CardRowFactory.ApplyRowAlpha`가 두 레이어에 직접 건다. 머티리얼은 설정값 키로 캐시되어 모든 행이 공유한다. 새 행/코스트 컨테이너를 만들면 `ApplyRowFade`(CardListPanel) / `ApplyFade`(TopCardPanel)를 다시 호출해야 한다.

---

## 주요 Godot 패턴

- **클릭 통과**: `MouseFilter = Ignore` + `_UnhandledInput`에서 휠만 수동 처리
- **ScrollContainer 스크롤바 숨기기**: `VerticalScrollMode = ShowNever` 대신 `GetVScrollBar().Modulate = Colors.Transparent` (CallDeferred로 호출)
- **레이아웃 붕괴 방지**: ScrollContainer 부모들에 `SizeFlagsVertical = ExpandFill` 필수
- **오버레이 버튼**: `AnchorLeft/Right = 1f`, `OffsetLeft/Right`로 패널 우측 밖에 배치
- **노드 해제 전 처리**: `_ExitTree` 오버라이드 사용 (`_Notification`보다 안정적)

---

## 알려진 주의사항

- `SetMouseIgnoreRecursive` 호출 후 `_scrollContainer.MouseFilter = Ignore`와 `_resetBtn.MouseFilter = Stop`을 명시적으로 재설정해야 함
- `ArrowInputRow`에서 `_updatingText` 플래그 없이 텍스트를 수정하면 무한 루프 발생
- `OnReturnToMainMenu`는 Prefix(노드 해제 전)이므로 패널에서 직접 위치를 읽어야 함; static 임시 필드는 이미 스탈할 수 있음
