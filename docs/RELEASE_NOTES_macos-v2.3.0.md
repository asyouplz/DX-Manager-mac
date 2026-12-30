# DX Manager for macOS 2.3.0 — Wireless debugging and reconnection

## English

This community macOS version improves wireless connection and updates scrcpy.
Requires **macOS 14 Sonoma or later**. Apple Silicon uses the arm64 ZIP and Intel
the x64 ZIP. Extract the complete ZIP and open **DX Manager.app**.

### Changes from 2.2.0

- **Prepare via USB** connects through Wireless debugging on Android 11 or later.
  Port 5555 is used only when that is unavailable, and the app says so.
- When the Wireless debugging port changes, the app asks the phone for the new
  port and reconnects without USB. Pairing with a code is available in the window
  and in the terminal edition.
- The phone stays active during hidden-preview DeX while **Stay awake** is on.
- **Keep Bluetooth audio when hidden DeX starts** (experimental, off by default).
- 120 FPS or higher asks before every start and keeps the phone screen on.
- Recent apps and custom resolutions are remembered.
- Files from the phone are saved directly in the chosen receive folder.
- scrcpy 5.0.1 replaces 4.1.

### Turning off USB debugging

On some phones, including the SM-S942N we checked, turning off USB debugging also
stops wireless although Wireless debugging still looks turned on. The app cannot
prevent this. Turn Wireless debugging off and on again on the phone; with automatic
reconnection on, the app then reconnects without USB debugging.

### Checked and not checked

- Checked on one SM-S942N (Android 17) with an Apple Silicon Mac, using a build
  with the same wireless code: preparation, reconnection to a new port, and DeX
  start and stop with USB debugging off.
- **Unverified:** code pairing, Bluetooth audio, 120 FPS and direct receive saving on
  a real phone, other Galaxy models, and Intel Mac hardware.
- The package does not include a Companion APK. Builds are ad-hoc signed unless
  Developer ID signing is configured; see [macOS signing](MACOS_SIGNING.md).

## 한국어

무선 연결을 개선하고 scrcpy를 갱신한 커뮤니티 macOS 버전입니다. **macOS 14 이상**이
필요합니다. M 시리즈는 arm64, Intel은 x64 ZIP을 받아 전체를 풀고 **DX Manager.app**을
여세요.

### 2.2.0에서 달라진 점

- Android 11 이상에서는 **USB에서 무선 준비**가 무선 디버깅으로 연결합니다. 사용할 수
  없을 때만 5555 포트를 쓰고 그 사실을 안내합니다.
- 무선 디버깅 포트가 바뀌면 휴대폰에 새 포트를 물어 USB 없이 다시 연결합니다. 창과
  터미널 버전에서 코드로 페어링할 수도 있습니다.
- **잠자기 방지**가 켜져 있으면 미리보기 숨김 DeX 중 휴대폰을 활성 상태로 유지합니다.
- **숨김 DeX 시작 시 Bluetooth 소리 유지** 옵션을 추가했습니다. (실험 기능, 기본값 꺼짐)
- 120 FPS 이상은 시작할 때마다 확인하고 휴대폰 화면을 켜 둡니다.
- 최근 앱과 직접 입력한 해상도를 기억합니다.
- 휴대폰에서 보낸 파일을 선택한 받는 폴더에 바로 저장합니다.
- scrcpy를 4.1에서 5.0.1로 갱신했습니다.

### USB 디버깅을 끌 때

확인한 SM-S942N처럼 USB 디버깅을 끄면 무선까지 멈추는 휴대폰이 있습니다. 설정에는
무선 디버깅이 켜진 것으로 보이며 앱에서 막을 수 없습니다. 휴대폰에서 무선 디버깅을
껐다가 다시 켜세요. 자동 재연결을 켜 두면 USB 디버깅 없이 다시 연결합니다.

### 확인 범위

- 같은 무선 코드를 쓴 빌드로 SM-S942N(Android 17) 한 대와 Apple Silicon Mac에서 무선
  준비, 바뀐 포트로 재연결, USB 디버깅을 끈 상태의 DeX 시작·종료를 확인했습니다.
- **미확인:** 실제 휴대폰의 코드 페어링·Bluetooth 소리·120 FPS·받는 폴더 직접 저장,
  다른 Galaxy 모델, Intel Mac 실기.
- Companion APK는 패키지에 없습니다. Developer ID 서명이 설정되지 않은 빌드는 ad-hoc
  서명입니다. [macOS 서명](MACOS_SIGNING.md)을 참고하세요.
