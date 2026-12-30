# Changelog

## macOS 2.3.0 (prepared, not released) — 2026-12-30

- Wireless preparation uses Wireless debugging, finds a changed port and reconnects;
  code pairing was added. Includes the keep-active change below, optional Bluetooth
  audio retention, 120 FPS confirmation, recent apps and resolutions, direct receive
  saving, scrcpy 5.0.1, the official Companion 3.0.0 (code 18) APK and a DMG. See [release notes](RELEASE_NOTES_macos-v2.3.0.md).
- 무선 디버깅 연결·바뀐 포트 자동 재연결·코드 페어링을 추가하고, 아래 휴대폰 활성 유지
  변경과 Bluetooth 소리 유지, 120 FPS 확인, 최근 앱·해상도, 받는 폴더 직접 저장,
  scrcpy 5.0.1, 공식 Companion 3.0.0(코드 18) APK와 DMG를 포함했다.

## Unreleased — 2026-11-16 loopback keep-active

- In hidden-preview (loopback / native DeX) mode, per-device stay-awake on
  adds the fixed `keep-active` helper argument. After READY, while the lease
  is alive, the helper signals user activity for default display 0 about every
  4 s with NO_CHANGE_LIGHTS; it stops on STOP / 15 s heartbeat expiry / ownership
  loss. It changes no Android settings, holds no wakelock, calls no
  wakeUp/goToSleep/keyguard/display-power APIs, and needs nothing restored.
  With stay-awake off, the helper command line is unchanged.
- If the hidden call is unavailable, the helper warns once with
  `DXM_LOOPBACK_WARN keep_active_unavailable`, the host logs a warning and DeX
  continues. Real-device WARN behavior is untested.
- Source and single-phone observations explain the change: scrcpy 4.1/5.0.1
  `--keep-active` targets only its own display; the test phone's loopback DeX
  and built-in display used separate groups. Mac never sets the charging-only
  `stay_on_while_plugged_in` setting and previously relied on scrcpy alone.
- Stay-awake on can leave the phone panel on (possibly dimmed) for the whole
  hidden-DeX session. Dimming, battery and heat impact are untested. Manual
  locking is not prevented by design, and locking during a session is untested.
- Follow-up on 2026-11-16 (Asia/Seoul), same one Galaxy SM-S942N, Android 17 /
  SDK 37, One UI 9.0, timeout 120 s, `stay_on_while_plugged_in=0`: Smart Stay
  OFF, charging USB ADB, direct helper from Mac with Homebrew scrcpy 4.1. Phone
  untouched with helper keep-active about 5 min: built-in group awake beyond
  two timeouts, keyguard not showing. Without it, about 3 min: built-in group
  slept at about 120 s while DeX stayed awake; keyguard was not showing during
  the roughly 60 s observed afterward. Actual DeX window locking is still unobserved.
- Correction: regular (lights-changing) last-user-activity time reset about
  every 95–100 s in every helper keep-active session, also with Smart Stay OFF,
  and not in the control. Smart Stay face detection is an unsupported attribution;
  logs did not identify the mechanism. This is observed Samsung behavior on this
  phone/firmware, not a guarantee.
- New Wi-Fi ADB behavior on battery (not charging), Smart Stay OFF, was observed
  once through a local, unreleased Mac 2.2 app build with Hide phone preview and
  stay-awake ON. Helper `keep-active` and bundled scrcpy 4.1 `--keep-active` on
  DeX were observed. About 7 min untouched: built-in group awake beyond three
  timeouts, keyguard not showing; helper and scrcpy still running at the end,
  with the same 95–100 s reset pattern. Mac app start is observed once; Windows
  paths remain untested. No old Wi-Fi control was run, and old-behavior keyguard /
  DeX window locking has not been observed anywhere in this record. Mac app stop,
  disconnect, host crash and normal timeout return were not measured. All other
  [untested acceptance items](PHONE_PREVIEW_MODE.md) remain Unverified.
  Reported automated results and the local test build are in [SESSION](SESSION.md).
- A new version/package is required to ship this helper from the released
  v2.2.0 line; that release has not been prepared, signed, notarized or
  published. The observed Mac test build (helper SHA-256 `65d12bd3…79e3`) was
  local only: not signed for release, not notarized and not published.
  `dist/local-keep-active-test/` is git-ignored local testing only.
  Panel fully off with DeX alive, PC/Mac audio volume control and upstream
  Windows v3.0.0 (NativeDex helper) were out of scope and not done.

### 한국어

- 숨김(loopback / native DeX) 모드에서 기기별 잠자기 방지가 켜지면 helper에
  고정 인자 `keep-active`를 추가합니다. READY 이후 lease가 유효한 동안 약
  4초마다 NO_CHANGE_LIGHTS로 기본 display 0의 활동을 알리고 STOP·15초 heartbeat
  만료·소유권 상실 시 중지합니다. Android 설정 변경·wakelock·wakeUp/goToSleep/
  keyguard/display-power API 호출은 없고 복원할 상태도 없습니다. 옵션을 끄면
  helper 명령행은 기존과 같습니다.
- 숨겨진 호출을 사용할 수 없으면 `DXM_LOOPBACK_WARN keep_active_unavailable`을
  한 번 출력하고 호스트는 경고를 기록하며 DeX를 계속합니다. 실제 WARN 경로는
  미확인입니다.
- 소스와 단일 기기 관찰상 scrcpy 4.1·5.0.1의 `--keep-active`는 자신의 대상
  디스플레이에만 활동을 알리며, 시험 기기의 loopback DeX와 내장 화면은 서로
  다른 그룹이었습니다. Mac은 충전 중에만 동작하는 `stay_on_while_plugged_in`을
  설정하지 않고 변경 전에는 scrcpy에만 의존했습니다.
- 잠자기 방지를 켜면 숨김 DeX 세션 내내 휴대폰 화면이 켜지거나 어두워진 채
  남을 수 있습니다. 어두워짐·배터리·발열 영향은 미확인입니다. 설계상 수동 잠금을
  막지 않으며 세션 중 수동 잠금 실기는 미확인입니다.
- 2026-11-16(Asia/Seoul) 후속 관찰도 같은 Galaxy SM-S942N 한 대이며 Android
  17 / SDK 37, One UI 9.0, timeout 120초, `stay_on_while_plugged_in=0`입니다.
  Smart Stay OFF, 충전 중 USB ADB, Mac의 직접 helper·Homebrew scrcpy 4.1에서
  휴대폰을 건드리지 않고 keep-active로 약 5분 관찰했습니다. timeout 두 회를
  넘겨 내장 그룹이 깨어 있었고 keyguard는 표시되지 않았습니다. keep-active 없는
  약 3분 대조 실행에서는 약 120초에 내장 그룹이 잠들고 DeX는 깨어 있었습니다.
  이후 관찰한 약 60초 동안 keyguard는 표시되지 않았고 DeX 창 실제 잠금도
  미관찰 상태입니다.
- 정정: Smart Stay OFF를 포함한 모든 helper keep-active 세션에서 일반
  (lights-changing) last-user-activity 시각이 약 95–100초마다 갱신되었고 대조
  실행에서는 없었습니다. Smart Stay 얼굴 감지라는 설명은 근거가 없으며 로그에서
  원인을 식별하지 못했습니다. 이 휴대폰·펌웨어의 Samsung 동작 관찰이며 보장이 아닙니다.
- 충전하지 않는 배터리 Wi-Fi ADB, Smart Stay OFF에서 로컬 미출시 Mac 2.2 앱의
  미리보기 숨김·잠자기 방지를 켠 새 동작을 한 번 관찰했습니다. helper의
  `keep-active`와 번들 scrcpy 4.1의 DeX 대상 `--keep-active`가 있었습니다.
  약 7분 건드리지 않아도 timeout 세 회를 넘겨 내장 그룹이 깨어 있었고 keyguard는
  표시되지 않았습니다. 마지막에도 helper·scrcpy가 실행 중이었고 약 95–100초 갱신도
  같았습니다. Mac 앱 시작은 한 번 관찰했으며 Windows 경로는 미시험입니다. 이전
  Wi-Fi 동작의 대조 실행은 없고 이 기록 전체에서 이전 동작의 keyguard·DeX 창
  실제 잠금은 관찰되지 않았습니다. Mac 앱 중지·연결 해제·호스트 비정상 종료·정상
  timeout 복귀는 측정하지 않았습니다. [수용 표](PHONE_PREVIEW_MODE.md)의 나머지
  미시험 항목은 미확인으로 남깁니다. 전달받은 자동 검증·로컬 시험 빌드는 [SESSION](SESSION.md)에
  기록합니다.
- 공개 v2.2.0 계열에서 새 helper를 배포하려면 새 버전·패키지가 필요하며 해당
  릴리스는 준비·서명·공증·게시하지 않았습니다.
  관찰한 Mac 시험 빌드(helper SHA-256 `65d12bd3…79e3`)는 로컬 전용이며 릴리스용
  서명·공증·게시를 하지 않았습니다. Git에서 제외된 `dist/local-keep-active-test/`는
  로컬 시험용입니다. DeX 유지 중 패널 완전히 끄기·PC/Mac 오디오 볼륨 제어·upstream
  Windows v3.0.0(NativeDex helper)은 범위 밖이며 수행하지 않았습니다.

## macOS 2.1.0 — native GUI release

Open `.app` without Terminal, configure devices/modes with native controls, use
Mac key conversion, F8 capture and the attached mini bar, and track upstream changes
with the source map. Includes the missing-icon crash fix and display-bound resize.
Validation and remaining platform differences are documented in the release notes.

`.app`에서 Terminal 없이 기기·모드 설정, Mac 키 변환·F8 캡처·미니바를 사용한다.
아이콘 누락 충돌과 화면 밖 크기 조정을 보정했고, 원본 대응표와 업데이트 검사
도구를 포함한다. 검증 범위와 남은 차이는 2.1.0 릴리스 설명에 기록한다.


## macOS GUI resize correction / 창 크기 보정

The mini-bar original-size command now constrains the owned scrcpy window to the
current Mac display's usable area after resizing. It retains 1:1 size when it fits.

미니바 원래 크기 조정 후 창이 화면 오른쪽으로 벗어나는 사용자 보고에 따라,
해당 scrcpy 창의 위치와 필요한 경우 크기를 현재 Mac 화면 안으로 맞춘다.


## Unreleased — macOS native GUI preview

- Add an AppKit control window launched directly by `.app`, with a private C# host.
- Add device/mode settings, original main checkboxes, connection/settings/diagnostic
  pages, per-app profiles and existing service integration.
- Add upstream source mapping and read-only change review tooling.
- Native GUI-only checks passed after launch approval: isolated settings save, invalid
  input rejection, slot separation, language/theme, logs and graceful quit/relaunch.
- Fix live appearance colors, pin run/save controls outside the scroll area, update
  menu language and identify the active mode.
- Add focused-session key conversion, configurable F8 capture and attached mini bars.
  Keep injected modifier presses/releases balanced and revalidate the captured device.
  Add explicit Accessibility/Screen Recording permission controls.
- Fix a real-device startup crash caused by an unavailable mini-bar SF Symbol: fall
  back to a text button. Include the nil-image case in native regression checks.
- The user subsequently authorized phone testing; record its current results in SESSION.md.
  Windows-specific key differences remain documented.

한국어: Terminal 없이 여는 네이티브 GUI 미리보기와 기기별 설정·원본 업데이트
점검 도구를 추가했다. 사용자 승인 후 실제 창의 설정 저장·입력 검증·슬롯 분리·
언어·테마·로그·종료와 재실행을 확인했다. 밝은 테마의 배경과 고정 실행 버튼,
모드 표시를 보완했다. 후속 요청으로 키 변환·F8 캡처·미니바와 권한 요청 화면을
추가했다. 실제 DeX 시작에서 확인한 미니바 아이콘 누락 충돌을 글자 버튼 대체로
수정했다. 실기 결과와 Windows 키 차이는 별도 기록하며 아직 공개하지 않았다.


세부 변경은 Git 이력을 사용하고 여기에는 큰 이정표만 적는다.

## 2026-10-12 - macOS 2.0.2 community release

- Published the selected-phone settings fix, native screen-control guidance and
  optional standalone app as macOS 2.0.2; merged personal-fork PR #2 after explicit
  approval and successful Apple Silicon/Intel CI (`38211822870`).
  The earlier upstream PR #7 was withdrawn after the repository target was clarified.
- Final local build/tests and both Mac CI jobs passed. All four public downloads
  matched their verified local files. The old release page links to the new version.
- Physical evidence remains the preview.2 SM-S942N test described below;
  version/documentation and final package checks do not extend device compatibility.
- See `RELEASE_NOTES_macos-v2.0.2.md` and `SESSION.md` for source, checksums and limits.

### 한국어

- 선택 휴대폰 설정 수정·화면 제어 안내·선택형 앱을 macOS 2.0.2로 공개하고
  개인 저장소 PR #2를 제출했다. 사용자 승인과 개인 PR의 두 아키텍처 CI 통과 후
  main에 병합했다. 대상 확인 전에 만든 원작자 PR #7은 철회했다.
- 최종 로컬 빌드·테스트와 두 Mac CI가 통과했다. 공개 네 다운로드의 로컬 파일 일치를
  확인했고, 이전 릴리스 페이지에 새 버전 링크를 추가했다.
- 실기 근거는 아래 preview.2의 SM-S942N 결과이며 최종 버전·문서·패키지 검사만으로
  다른 기기 호환성을 확대하지 않는다. 소스·해시·제약은 릴리스 설명과 SESSION을 따른다.

## 2026-10-12 - 2.0.2-preview.2 validation history (superseded by 2.0.2)

- Align the terminal dashboard, settings edits, and new windows with the
  selected phone's profile; keep common defaults separate.
- Add TUI `O` as help for scrcpy's native screen shortcuts: focus its window,
  left `Option+O` for off and `Option+Shift+O` for on. Remove preview.1's
  separate screen-off helper after source review found its restoration guard
  insufficient after native screen-on. No general black-display or Galaxy
  Z Flip6 fix is claimed.
- Prepare optional `--include-app` packaging with a Finder launcher for the
  existing TUI and settings/logs outside the app bundle. Developer ID signing
  and notarization are not included; first-launch approvals may remain.
- The revised Release build passed with zero warnings/errors; xUnit 121/121
  and multi-device tests 39/39 passed. Five tests for the removed helper policy
  were removed. Both preview.2 ZIPs passed structural, checksum, architecture,
  privacy, and signature checks; native arm64 noninteractive launcher checks
  passed. See `SESSION.md` for separate preview.1 and preview.2 hashes/results.
- The preview.2 interactive app started DeX on USB SM-S942N and panel OFF was
  observed. `O` displayed help without changing the session. External settings
  and the app signature were verified after startup. The user confirmed native
  screen-on/off with normal DeX display; `2` and active-session `Q` restored
  the panel, overlay, and original settings, with clean exit and no remaining
  processes. These results apply to the tested SM-S942N only.
- Galaxy Z Flip6, folding/manual locking, x64 execution, visual Finder launch,
  and quarantined-download approval remain unverified. Published
  `macos-v2.0.1` files are unchanged; no candidate is published.

### 한국어

- 터미널 표시·설정 변경·새 창 시작을 선택한 휴대폰의 프로필과 맞추고 공통
  기본값과 구분한다.
- TUI `O`는 scrcpy 창에서 왼쪽 `Option+O`로 끄고 `Option+Shift+O`로 켜는
  기존 단축키를 안내한다. 화면 켜기 이후 복원 조건이 충분하지 않다는 소스 검토에
  따라 preview.1의 별도 화면 끄기 helper를 제거한다. 모든 검은 화면 또는
  Galaxy Z Flip6 문제가 수정됐다고 주장하지 않는다.
- Finder에서 기존 TUI를 여는 선택형 `--include-app`을 준비하고 설정·로그는
  앱 번들 밖에 저장한다. Developer ID 서명·공증은 포함하지 않으며 최초 실행
  승인이 남을 수 있다.
- 수정 후 Release 빌드는 경고·오류 0, xUnit 121/121과 다중 기기 39/39를
  통과했다. 제거한 helper 정책의 테스트 5개도 삭제했다. preview.2 두 ZIP의
  구조·체크섬·아키텍처·개인 데이터 제외·서명과 네이티브 arm64 비대화형 실행기를
  확인했다. preview.1·preview.2의 해시와 검증은 `SESSION.md`에서 구분한다.
- preview.2 대화형 앱에서 USB SM-S942N의 DeX 시작과 패널 OFF를 관찰했고 `O`는
  세션을 바꾸지 않고 안내만 표시했다. 실행 후 번들 밖 설정과 앱 서명도 확인했다.
  사용자가 화면 켜기·끄기 중에도 DeX 정상 표시를 확인했다. `2`와 실행 중 `Q`
  모두 패널·overlay·기존 설정을 복원했고 정상 종료 후 관련 프로세스가 남지 않았다.
  이 결과는 테스트한 SM-S942N에 한정한다.
- Galaxy Z Flip6, 접기·수동 잠금, x64 실행, Finder 실행 화면과 quarantine
  다운로드 승인은 미확인이다. 공개 `macos-v2.0.1` 파일은 변경하지 않았고 후보도
  공개하지 않았다.

## 2026-10-12 - macos-v2.0.1 community distribution

- Published a separate macOS release on `asyouplz/DX-Manager-mac`, preserving the
  original project's credits and attribution to macOS porter `kimdongup`.
- Selected the unchanged arm64/x64 ZIPs and SHA-256 files from upstream CI run
  `35304622556`; the tag points to its exact build source `fcbcaa124e6f`.
- Added direct downloads and first-launch guidance in English and Korean.
  All four public downloads were verified without authentication and matched
  their original SHA-256 values. See `SESSION.md` for the verification scope.

### 한국어

- 원본 제작자와 macOS 포팅 기여자 `kimdongup`의 출처를 유지하며
  `asyouplz/DX-Manager-mac`의 별도 macOS 커뮤니티 릴리스를 게시했다.
- 원본 CI run `35304622556`의 arm64/x64 ZIP과 SHA-256 파일을 변경 없이
  사용하고 실제 빌드 소스 `fcbcaa124e6f`에 태그를 고정했다.
- 영어·한국어 직접 다운로드와 최초 실행 안내를 추가했다. 네 공개 파일 모두
  로그인 없이 내려받아 원본 SHA-256과 일치함을 확인했다. 검증 범위는
  `SESSION.md`에서 관리한다.

## 2026-08 - macOS Cross-Platform / Portable Integration

- Apple Silicon arm64와 Intel x64용 self-contained 포터블 ZIP 패키징 추가
- GitHub Actions가 각 Mac 아키텍처에서 단위·통합 테스트와 다중 기기 테스트를
  실행한 뒤 미리 빌드된 ZIP과 SHA-256 파일을 artifact로 업로드하고, 버전
  태그에서는 정확한 파일명과 체크섬을 확인해 Release 초안을 만들도록 구성
- 공식 scrcpy 4.1 macOS 정적 아카이브의 SHA-256, Mach-O 아키텍처, 실행 권한,
  외부 Homebrew 경로 의존성과 배포 제외 파일을 자동 검증
- `Start DX Manager.command` 더블클릭 실행기와 macOS 패키지 전용 영어·한국어
  README 및 .NET Runtime 제3자 고지 추가
- `Q` 종료가 실행 중인 DeX·단일창·전송 서비스를 실제로 중지하고 연결된 기기의
  overlay 정리를 기다리도록 종료 경로 수정
- DeX 시작과 overlay 제거 직전에 물리 기기 identity를 다시 조회하고, 보류된
  정리를 identity별 독립 항목으로 보존해 같은 Wi-Fi endpoint를 다른 휴대폰이
  재사용해도 이전 기기의 정리 기록을 덮어쓰거나 잘못 제거하지 않도록 보강
- CLI 시작·자연 종료 대기 중 `Ctrl+C`를 실제 시작 취소와 원자적 종료 확인 경로에
  연결하고 Scrcpy 종료 이벤트마다 누락 없는 overlay 정리 작업을 예약
- USB로 시작한 세션에서 USB가 사라져도 같은 물리 identity로 검증된 Wi-Fi ADB
  transport가 남아 있으면 해당 경로로 overlay를 정리하도록 전환 복구 추가
- **macOS 크로스플랫폼 포팅 완료 (.NET 8 Native)**:
  - 플랫폼 독립적인 비즈니스 로직, 세션 레지스트리, ADB/Scrcpy 오케스트레이션을 `DexManager.Core` (.NET 8)로 분리
  - macOS 네이티브 인터랙티브 호스트 및 TUI 대시보드 `DexManager.Mac` 구현 (ANSI 컬러 콘솔, 실시간 기기 감시, 키보드 인터랙션)
  - macOS 플랫폼 서비스 구현 (`MacPlatformService`, `MacPathProvider`, `MacCaptureService` [screencapture 연동], `MacAutoStartService` [LaunchAgents plist])
  - Scrcpy 파일 드롭 가로채기 및 관리형 전송 중계를 위한 `DexManager.AdbProxy` (.NET 8) 크로스플랫폼 이식
  - C# 12 최신 문법(파일 범위 네임스페이스, 패턴 매칭, 레코드, 식 본문 멤버, 컬렉션 식) 적용 및 코드베이스 리팩터링
  - 95개 xUnit 단위/통합 테스트 (`DexManager.Tests`) 및 39개 다중 기기 독립 회귀 테스트 (`DexManager.MultiDeviceTests`) 100% 통과
  - macOS 사용자 및 개발자 가이드 문서(`docs/MACOS_GUIDE.md`) 작성

## 2026-08 - v2.0.1

- 프로그램 시작 시 첫 물리 휴대폰 identity가 초기 UI 컨텍스트에 결속된 뒤
  기기별 DeX 해상도·DPI·비트레이트·FPS·실행 옵션을 다시 표시하도록 수정
- 시작부터 여러 휴대폰이 연결된 경우에도 identity 확정 전 표시한 공통 기본값을
  어느 휴대폰의 DeX 설정에도 저장하지 않도록 최초 선택 경로를 분리
- DX Companion은 변경 없이 검증된 2.0.0(versionCode 6) APK를 유지

## 2026-08 - v2.0.0

- 구조 감사에서 더 이상 구독되지 않던 v1 단일 기기 연결·분리 이벤트 처리기를
  제거해 다중 기기 레지스트리와 중복되던 정리·자동 시작 경로를 없앰
- `MainForm`의 기기 탭 UI, 연결 수명주기, 연결 상태 보조 로직을 별도 partial로
  분리하고 설정 루트와 설정 DTO·열거형도 별도 파일로 분리
- 한 파일에 모여 있던 선택·텍스트·숫자·단축키·드롭다운 사용자 컨트롤을
  기본 입력, 값 입력, 드롭다운 팝업 파일로 분리
- 물리 휴대폰 identity와 USB·무선 ADB transport를 분리한 모델 추가
- 동일 휴대폰의 여러 transport 병합, 서로 다른 휴대폰 분리 및 transport 선택 규칙 추가
- 상태 스냅샷·변경 이벤트와 알려진 serial의 identity·표시 이름 보존 레지스트리 추가
- `AdbService.TargetSerial`과 프로세스 전역 `ANDROID_SERIAL`을 제거하고 모든
  기기별 ADB·Scrcpy 명령을 명시적 transport serial 방식으로 전환
- DeX·단일창 시작과 종료 정리, 화면 전원, 캡처, Companion, 앱 목록 등에서
  작업 시작 시 캡처한 serial 또는 세션 serial만 사용
- 파일 전송 취소와 Companion detach가 요청한 기기에서만 수행되도록 범위 고정
- 물리 기기별 DeX·단일창·Companion·파일 전송·화면 전원 상태를 보존하는
  런타임 세션 레지스트리 추가
- Scrcpy·DeX·단일창·화면 OFF·양방향 전송 서비스를 물리 기기별 독립 묶음으로
  생성하고 한 런타임에 1:1로 결속
- 같은 휴대폰의 USB·무선 전환은 런타임과 서비스 결속을 유지하고, 다른 휴대폰의
  상태·전송 큐·정리 작업이 섞이지 않도록 분리
- 연결 해제 뒤 정리 증거를 보존하며 의미 없는 감시 주기 갱신은 상태 이벤트에서 제외
- 기존 v1 런타임에 연결하기 전 핵심 규칙을 고정하는 독립 회귀 테스트 추가
- 메인 화면에 물리 기기 선택 UI를 추가하고 기기별 독립 DeX·단일창·Companion·양방향
  파일 전송 서비스를 선택하면서 비선택 기기의 실행 세션은 유지
- 실제 휴대폰 두 대에서 DeX와 단일창 동시 실행, 탭별 상태 복원, PC→휴대폰 전송,
  각 기기의 개별 연결 해제 시 다른 기기 세션 유지 확인
- 런타임 등록과 탭 선택에는 기기 이름·serial·연결 방식을 기록하고 기기별
  Scrcpy·화면 전원·파일 전송 로그에는 serial 접두사를 추가
- Scrcpy 서버 전송 성공 stderr를 INFO로 분류하고 정상 설정 상태의 반복 경고를
  최초 1회 INFO로 줄여 다중 기기 로그의 대상을 명확하게 구분
- 물리 기기 identity별로 DeX·단일창 3개·앱 프로필·마지막 성공 설정을 분리해
  한 기기 탭의 해상도·DPI·실행 옵션이 다른 기기로 따라가지 않도록 변경
- 느린 기기의 DX Companion 설치를 최대 20초 동안 재확인하고, 실제 공식 앱이
  설치됐으면 ADB 설치 명령의 시간 초과만으로 실패 처리하지 않도록 보강
- 실제 휴대폰 두 대에서 양방향 파일 전송, Companion 진단, 연결 해제 격리와
  전체 정상 종료 후 overlay·ADB reverse·소유 프로세스 정리를 확인
- 무선 ADB 설정을 물리 기기 identity별 프로필로 분리하고 설정의 연결 페이지에
  대상 휴대폰 선택기를 추가
- USB로 무선 준비할 때 선택한 휴대폰의 USB serial만 사용하고, 해당 휴대폰에서
  감지한 IP 또는 그 휴대폰에 저장된 주소로만 연결하도록 변경
- 무선 주소 연결 뒤 실제 기기 identity를 다시 확인해 다른 휴대폰의 IP면 저장과
  전환을 거부
- 휴대폰마다 USB·무선 모드, IP, 포트와 자동 재연결을 독립 저장하고 여러 무선
  프로필의 자동 재연결을 함께 처리
- 한 휴대폰은 무선, 다른 휴대폰은 USB인 구성과 두 휴대폰 모두 무선인 구성을
  지원하도록 실행 transport 선택을 기기별 저장값과 연결
- 기기별 USB·무선 선택을 강제 정책으로 변경해 반대 transport로 자동 전환하지
  않고, 설정 라디오와 실제 감지 연결 상태를 분리해 표시
- 선택한 transport가 사라지면 해당 기기의 Scrcpy 세션·전송·ADB reverse를
  정리하고, 다시 나타날 때까지 USB 또는 무선 대기 상태를 표시
- 연결 시 DeX 자동 시작을 현재 선택 탭에 한정하지 않고, 시작 전에 연결돼 있던
  기기와 실행 중 새로 연결된 기기 모두 각자의 런타임과 저장 설정으로 독립 실행
- 기기 탭은 현재 연결 기기가 한 대뿐이면 숨기고, 실행 중 두 번째 기기가
  확인되면 표시한 뒤 한 기기가 분리돼도 해당 실행 동안 유지
- 기기 선택 UI를 왼쪽 사이드바의 별도 영역으로 이동하고, 프로그램 시작 시 이미
  연결된 기기는 최신 Galaxy 모델을 위에 배치하며 실행 중 순차 연결은 최초 연결 순서를 유지
- 연결이 끊긴 기기 항목도 마지막으로 확인한 휴대폰 이름을 유지해 serial 번호로
  바뀌지 않도록 표시 이름을 기기 컨텍스트에 보존
- Windows 세션 종료에서는 `WM_QUERYENDSESSION` 단계부터 새 ADB·보조 프로세스
  실행을 즉시 차단하고, 이미 연결된 DX Companion 세션에만 overlay·절전모드
  복원 요청을 전송
- Companion이 없거나 서명·권한 검증을 통과하지 못한 기기는 Windows 종료 중
  새 `adb.exe`를 실행하지 않고 기기 정리를 건너뛰어 네이티브 ADB 오류창을 방지
- DX Companion 2.0.0에 인증된 loopback 감시 세션과 물리 연결 손실 유예 정리를
  추가; guardian 소켓만 끊어지면 유지하고 설정된 USB/Wi-Fi까지 사라진 경우에만
  기본 5분 뒤 정리, 즉시·1분·5분·10분·30분 또는 자동 정리 안 함 선택 가능
- 사용자가 DX Manager를 정상 종료할 때는 기기 설정 복원과 overlay 정리를 먼저
  완료하고 `adb kill-server` 뒤 새 프로세스 실행을 차단하도록 종료 경로 분리
- 정상 종료와 Windows 종료의 메시지 루프가 끝난 뒤 선택 ADB·번들 scrcpy와 ADB·
  전송 프록시의 절대 경로만 최종 검사해, 분리된 ADB 서버를 포함한 잔존 프로세스가
  설치 폴더 삭제를 막지 않도록 정리
- 이름이 같은 다른 경로의 프로세스는 종료하지 않는 경로 격리 회귀 테스트를 추가하고
  .NET Framework 4.6.2 x64 Release 빌드와 총 36개 다중 기기 테스트 통과
- 메인 기기 탭을 바꿔도 설정 창을 유지한 채 대상 정보를 새로 고침
- 휴대폰→PC 수신 파일을 공통 경로 아래 휴대폰 표시 이름별 하위 폴더로 분리
- DeX·단일창 scrcpy 창 제목에 휴대폰 표시 이름을 추가해 동시 실행 창을 구분
- .NET Framework 4.6.2 x64 Release 빌드와 35개 다중 기기 회귀 테스트 통과
- DX Companion 2.0.0(versionCode 6)의 단위 테스트 7개·Release lint·v2 서명·번들 해시와
  Windows x64 Release 빌드·다중 기기 회귀 테스트 39개를 최종 재검증
- 여러 설정 저장 요청이 같은 `settings.json.tmp`를 먼저 이동할 수 있던 경합을
  제거하고, 저장별 고유 임시 파일·프로세스 간 파일 잠금·동시 저장 회귀 테스트 추가
- 진단 페이지에 현재 선택된 기기의 Android·SDK·One UI·보안 패치·연결 방식과
  참고용 호환성 판정을 표시하고 수동 새로 고침 제공
- 환경, 선택 기기 런타임, 연결 기기 요약과 최근 경고·오류에서 기기 이름·serial·
  IP·토큰·로컬 경로를 가린 진단 보고서 저장 추가
- 진단 보고서의 PC→휴대폰 상태를 실제 의미에 맞게 활성 전송 세션 수와 대기
  항목 수로 구분하고, ADB 버전 출력에서는 설치 경로를 제외
- 일반 Debug·Release 빌드도 최신 서명 Companion APK를 출력 폴더에 동기화하고,
  원본 APK가 없으면 오래된 출력 APK를 제거해 잘못된 번들 해시 경고를 방지
- RC 검증용 Windows 종료 모의 테스트를 최종 사용자 UI에서 제거
- 공개 후보 ZIP에서 PDB·로그·스크린샷·사용자 설정·서명키를 제외하고 필수
  Scrcpy·ADB·ADB 프록시·DX Companion·라이선스 파일이 모두 포함됐는지 검사
- .NET 4.6.2 targeting pack이 설치되지 않은 개발 PC에서도 검증된 참조
  어셈블리 경로를 명시해 동일한 Release 패키지를 만들 수 있도록 스크립트 보강

## 2026-08 - v1.3.0

- 전용 `SC1F2`뿐 아니라 `VK_HANGUL + extended scan 0x38`로 보고되는 일부
  한국어 노트북 한영키를 지원하고, 브라질·유럽 키보드의 AltGr는 보정 대상에서
  제외
- DX Companion에서 갤러리·내 파일 공유 또는 앱의 폴더 선택을 통해 휴대폰
  파일·폴더를 현재 ADB 연결로 PC에 전송
- 휴대폰별 ADB reverse와 세션 토큰으로 수신 대상을 고정하고, 같은 이름은
  `이름 (1)` 형식으로 안전하게 저장
- DX Companion UI, 좌우 스와이프 탭 전환, 2 × 1 위젯과 안내 문구 개선
- 서명된 DX Companion 1.3.0 APK를 포터블 ZIP의 `tools\companion`에 포함
  - 자동 설치하지 않고 진단 페이지에서 사용자가 현재 선택된 기기에만
    설치·업데이트·재설치 또는 삭제
  - 설치 전 번들 APK SHA-256과 v2 서명 인증서, 설치 후 package·버전·서명과
    권한을 다시 검증
  - 삭제 전 해당 기기의 파일 수신 세션과 ADB reverse를 먼저 정리

## 2026-07 - v1.2.0

- 다음 기능 확장에 대비해 `MainForm`을 장치·세션, 화면 전원, 실행 설정,
  앱 목록, 모드 전환, 레이아웃, 종료 처리 등의 feature partial로 분리
- `SettingsForm`을 페이지 구성, 설정값 처리, 연결, 휴대폰 폴더 탐색,
  DX Companion, 테마와 공통 UI 처리로 분리
- 파일 전송 코디네이터를 IPC, 큐 처리, ADB 실행, 원격 파일 조작,
  진행 상태와 내부 세션 상태로 분리
- 폴더 탐색, 경로 검증, 전송 항목 정렬과 크기 계산을 부작용 없는
  `FileTransferPlanner`로 분리하고 실행 결과 모델을 별도 파일로 이동
- 각 DeX·단일창 scrcpy 창을 따라다니는 선택형 미니 컨트롤바 추가
  - 휴대폰 화면 끄기/켜기, 전원 버튼, 전체 화면, 1:1 창 크기, 캡처,
    DX Manager 열기를 마우스로 실행
  - 각 버튼의 기능과 scrcpy 단축키를 툴팁으로 표시하고 접기/펴기 지원
  - 연결된 scrcpy 창의 활성화·최소화·앞뒤 순서를 따라 다른 세션 위로
    잘못 떠오르지 않도록 HWND/PID 단위로 관리
- 단일창 앱별 프로필 추가
  - 선택 앱의 해상도, DPI, 비트레이트, FPS, 실행 옵션과 추가 인자를 저장
  - 어느 단일창 슬롯에서 앱을 선택해도 같은 앱 프로필을 자동 적용
  - 현재 설정으로 덮어쓰기와 프로필 삭제 지원
- 휴대폰 저장 폴더 탐색창에서 목록 위 마우스 휠이 뒤의 설정창이 아닌
  폴더 목록을 스크롤하도록 수정
- 사용자 지정 해상도 입력을 Android overlay 한계에 맞는 네 자리 값으로
  제한하고 한국어·영어 화면의 정렬을 보완
- 선택형 Android 복구 도구 **DX Companion** 기능 확장
  - 남은 가상화면 제거와 개발자 옵션의 **절전모드 해제** 끄기를 각각 지원
  - 빠른 설정 타일과 2 × 1 위젯은 기본적으로 두 항목을 함께 정리하며,
    앱 설정에서 실행할 항목을 선택 가능
  - 실제 Galaxy 기기에서 앱 본체, 타일, 위젯과 DX Manager의 서명 검증
    권한 부여 흐름을 확인
- 이 버전의 DX Companion APK는 DX Manager 공개 ZIP에 포함하지 않고 별도로 제공

## 2026-07 - v1.1.0

- 번들 scrcpy를 4.1로 갱신하고 SDL 3.4.12, FFmpeg 62.28.102/62.12.102/
  60.26.102, libusb 1.0.30 구성과 제3자 고지를 동기화
- DeX·단일창 scrcpy 창에 놓은 파일과 폴더 전체를 설정한 휴대폰 폴더로 보내는
  DX Manager 관리형 파일 전송 추가(기본 `/sdcard/Download/`)
- Windows 7과 Windows 11에서 한글을 포함한 Unicode 파일명을 보존하도록
  ASCII 임시 이름 push 후 휴대폰에서 최종 이름을 복원
- 독립적으로 이동할 수 있는 전송 상태창에 현재 항목과 다음 4개, 파일 크기,
  경과 시간, 완료·실패·대기 수와 취소 기능을 제공하고 오해를 줄 수 있는
  퍼센트와 남은 시간은 제거
- 폴더 구조와 빈 폴더를 staging에 완성한 뒤 한 번에 공개하고 재분석 지점은
  건너뛰며, 같은 파일·폴더 이름은 `(1)`, `(2)` 접미사로 충돌 회피
- 최종 이름 반영 중 취소·ADB 응답 중단과 큐 등록 경합을 방어하고 기기 측
  P/C 커밋 표식으로 이동 완료 여부를 재확인하며, 다음 유휴 세션에서 중단된
  대용량 전송의 `.part` 잔여물을 정리
- 모든 non-terminal 요청 registry, 비동기 ADB script 입력과 세션 시작 시 대상
  폴더 snapshot으로 dequeue 취소·stdin 정지·설정 저장 경합을 방어
- 관리형 전송은 기본값으로 켜고 설정에서 끄면 새로 여는 DeX·단일창부터
  scrcpy 순정 파일 드롭 동작을 사용하도록 구성
- scrcpy 전용 ADB proxy는 세션 대상 폴더의 파일·폴더 push만 관리 큐로
  전달하고 그 밖의 shell, 서버 push, 단독 APK 설치와 DX Manager 내부 ADB
  명령은 실제 ADB로 유지
- 설정, 환경 점검과 로그의 ADB 버전을 공통 `1.0.41` 문구 대신 실제
  `Version ...` platform-tools 빌드 값으로 표시
- Android 16 / One UI 8.x를 현재 확인 기준으로 명시하고 One UI 7.x 이하의
  검은 DeX 창 가능성을 사용자 문서에 안내
- overlay 정리는 문자열 `none` 저장 대신 `settings delete global
  overlay_display_devices`로 설정 항목 자체를 삭제하도록 변경
- 파일 전송 중 기기 연결이 해제되면 중단 대상 수와 기기를 명시적으로 기록
- 진단 페이지에서 별도 DX Companion의 package와 공식 v2 서명 인증서를
  확인한 뒤 `WRITE_SECURE_SETTINGS` 권한을 부여하고 결과를 재검증
- DX Companion Android 앱에 가상화면 상태 조회·삭제 후 재검증, 빠른
  설정 타일, 홈 화면 위젯과 한국어/영어 UI 제공
- 캡처와 드롭 파일의 휴대폰 저장 폴더에 Unicode ADB 폴더 찾아보기 추가
- 보안·DRM 앱 제한, 다중 디스플레이를 지원하지 않는 앱의 휴대폰 화면 실행과
  HID 마우스 캡처 해제 방법을 한영 FAQ에 추가

## 2026-07 - v1 배포 안정화

- 한 번 실행할 때 처음 선택한 휴대폰 한 대만 관리하도록 고정하고, 같은
  휴대폰의 USB/무선 ADB 전환만 허용
- 고정 휴대폰 분리 후 감시 주기마다 ADB target serial이 해제·재등록되던
  상태 반복 제거
- 연결 감지와 기기 이름 확인 후 실제 Scrcpy 시작 전에 적용되는 0~60초
  시작 대기 옵션 추가(기본 1초)
- DeX overlay의 실제 너비, 높이, DPI가 설정과 모두 같을 때만 재사용하고,
  하나라도 다르면 `none`으로 제거 후 재생성
- 정상 종료 시 overlay 생성 주체와 관계없이 대상 기기의 overlay를 정리
- 연결 해제와 재연결 중 DeX/단일창, 화면 OFF, stay-awake 정리 강화
- SC1F2 KeyUp이 없는 키보드에서도 한영 보정이 반복되도록 상태 해제 보강
- DPI 최솟값 120 강제와 입력 확정 시점 안내, 숫자 화살표 커서 개선
- DPI 최솟값과 사용자 지정 해상도 4096 상한 위반 시 편집 전 값 복원
- 전체 설정 초기화 시 현재 선택한 DeX/단일창 프로필만 이전 실행 옵션으로
  되돌아가던 UI 덮어쓰기 수정
- 자동 실행·자동 숨김·트레이 시작과 선택 키 보정을 끈 상태를 v1 기본값으로
  정리하고 DeX/단일창 공통 기본 화질 값을 통일
- 개발용 `bin\Release`와 분리된 `dist\DX Manager` 포터블 폴더 및 버전별
  x64 ZIP 패키징 자동화 추가
- 패키징 전에 실행 중인 앱과 번들 ADB 서버를 확인하고 Debug/Release의
  로그·스크린샷 테스트 파일을 자동 정리
- 무선/USB 전환과 Scrcpy 종료가 자동 숨김 감시와 겹칠 때의 프로세스 경합 방어
- 설정 항목을 기본/고급으로 재정리하고 환경 점검 표 간격과 스크롤 수정
- MIT 라이선스, 제작자/GitHub 링크, 파일 속성과 번들 구성요소별 제3자
  라이선스 원문/고지를 배포 형태로 정리
- README, 사용 설명서와 FAQ에 한국어/영어 스크린샷 배치
- 한국어/영어 자주 묻는 질문을 독립 문서로 분리하고 README와 설명서에서 연결
- GitHub 저장소 public 전환과 `DX Manager v1.0.0` 첫 공개 Release 게시
- 배포 ZIP에는 영어 다음 한국어 순서의 별도 HTML 없는 포터블 README 사용

## 2026-07 - 입력 및 사용성 안정화

- DX Manager 자체 소스 라이선스를 MIT로 확정
- Windows 10 이상에서는 선택한 Scrcpy 폴더의 ADB를 사용하고, 실행할 수
  없을 때 레거시 ADB로 대체하도록 선택 구조를 단순화
- 중복으로 동봉하던 별도 modern ADB 제거
- 출력 리디렉션 없이 실행하는 Scrcpy Wake-up의 인코딩 설정 오류 수정
- 연결이 끊긴 기기의 overlay 정리는 오류로 처리하지 않고 재연결까지 보류
- Scrcpy 4.0/SDL3의 오른쪽 Shift 입력 회귀를 왼쪽 Shift 치환으로 우회
- Scrcpy 버전을 감지해 3.3.4에는 `-w`, 4.0에는 `--keep-active` 적용
- 미지원 버전에서는 단일창 `--flex-display`를 자동 제외
- 경로와 일반 텍스트 필드에 네이티브 편집 엔진을 적용해 드래그 선택,
  가로 스크롤과 `Ctrl+Z` 복원
- 구형 ADB/Scrcpy의 한국어 경로 출력 인코딩 보정
- Windows 7 설정창의 마우스 휠 스크롤 보정
- 성공적으로 자동 실행한 앱을 최근 20개까지 공통 저장
- 제3자 라이선스 고지를 `licenses` 폴더로 이동

## 2026-07 - 라이트/다크 카드 UI

- `dx_manager_light_dark_design.html` 기반 메인 화면 재설계
- 보라색 강조색, 알약형 사이드바, 카드형 화면 설정/실행 옵션
- 체크박스를 토글 스위치로 변경
- 화면 설정 필드를 기본 WinForms 입력기 없는 완전 커스텀 컨트롤로 교체
- 커스텀 드롭다운, 숫자 입력, 선택·커서·키보드 동작 구현
- 원형 상태 링과 라이트/다크 색상 팔레트
- Windows 테마 자동 감지 및 라이트/다크 수동 선택
- 스크롤 없는 고정 레이아웃과 사이드바/실행 옵션 하단선 정렬
- Scrcpy 축약 옵션 표기 `-w`, `-x`

## 2026-07 - 무선 ADB

- USB TCP/IP 준비와 Wi-Fi IP 자동 감지
- 무선 연결/해제, 자동 재연결
- Android 11 페어링
- 모든 ADB/Scrcpy에 target serial 적용

## 2026-07 - DX Manager와 다국어 UI

- 제품명과 실행 파일을 DX Manager로 변경
- Windows 언어 자동 감지, 한국어/영어 수동 선택
- `.resx` 기반 UI 리소스
- 메인 실행 버튼 단순화와 변경사항 적용 링크
- 사이드바 설정 및 설정창 진단 탭
- 키보드 포커스 표시와 입력값 전체 선택
- 캡처 저장 토스트와 설정 저장 인라인 알림

## 2026-06 - Scrcpy 4.0

- 번들 Scrcpy 4.0
- 단일창 동적 크기 변경
- Windows 7 SP1~11 기본 실행 확인

## 2026-06 - 단일창

- `--new-display` 기반 슬롯 3개
- 슬롯별 화면, 앱, 제목과 옵션 저장
- DeX/단일창 동시 실행과 다중 화면 전원 안정화

## 2026-06 - DeX 안정화와 UI

- 생성 전후 비교 display ID 선택
- 사용자 지정 해상도와 앱 이름 저장
- scan code 한영/Enter 보정
- F8 캡처, 트레이 자동 숨김, 세션 로그
- .NET Framework 4.6.2와 Windows 7 지원
