# Slay the Spire 2 Deck Tracker

A mod that displays your draw pile and discard pile during combat.

## Screenshot

![Deck Tracker in Action](deck_tracker_example.webp)

## Installation

1. Download the latest release from the [releases page](https://github.com/999dulgi/sts2decktracker/releases)
2. Extract the zip file
3. Copy the `sts2decktracker.dll` and `sts2decktracker.pck` file to your STS2 mods folder (usually `C:\Program Files (x86)\Steam\steamapps\common\Slay the Spire 2\mods\`). If the mods folder doesn't exist, create it.
4. Launch Slay the Spire 2
5. When you first install the mod and enter the game, a mod activation message will appear. Activate it to enable the mod.

## Configuration

Settings can be changed in-game from the mod's settings screen.

### Cautions

- When you enable the mod for the first time, your save file will split into two saves. If you want to prevent this, use this mod: https://www.nexusmods.com/slaythespire2/mods/6

<br>
<br>
<br>

# 슬더스2 덱트레커

Slay the Spire 2 덱 트레커 모드입니다.

## 스크린샷

![Deck Tracker in Action](deck_tracker_example.webp)

## 설치 방법

1. [여기](https://github.com/999dulgi/sts2decktracker/releases)에서 최신 릴리스를 다운로드합니다.
2. zip 파일을 압축 해제합니다.
3. `sts2decktracker.dll`과 `sts2decktracker.pck` 파일을 STS2 mods 폴더에 복사합니다. (보통 `C:\Program Files (x86)\Steam\steamapps\common\Slay the Spire 2\mods\`입니다. mods 폴더가 없으면 생성하세요.)
4. Slay the Spire 2를 실행합니다.
5. 모드를 처음 설치하고 게임에 들어가면 모드 활성화 메시지가 나타납니다. 활성화하면 모드가 작동합니다.

## 설정 방법

설정은 인게임의 모드 설정 화면에서 변경할 수 있습니다.

### 주의사항

- 모드를 처음 활성화하면 세이브 파일이 두 개로 분할됩니다. 이를 방지하려면 이 모드를 사용하세요: https://www.nexusmods.com/slaythespire2/mods/6

## References

- https://github.com/jidon333/STS2_Superfast_Mod/tree/main/docs
  I referenced the information in this repository to get the basic information.

## How to Build

You can build this mod on dotnet or Godot 4.5.1

### Make DLL

1. Open the terminal and goto project directory
2. Enter `dotnet publish ./sts2decktracker.csproj`
3. DLL and PCK file will be in sts2 mod folder.
