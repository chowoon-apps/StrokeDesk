# 1.9.1 소스 복원과 1.9.2 검증 기록 · 2026-12-11

## 1. 1.9.1 소스 복원

1.9.1은 실행 파일만 있고 원본 소스가 없었습니다. 1.9 소스는 1.9.1과 다른 갈래였습니다(1.9.1에는 1.9의 궤적 구조가 없고, 1.9에는 1.9.1의 입력 수정이 없음).

- 방법: 1.8 소스(1.8 EXE와 일치 확인된 기록 있음)에 1.8 EXE와 1.9.1 EXE의 IL 차이를 옮겼습니다.
- 옮긴 내용: Native.ModifierHeld, PostMessage, NavigationCommand, KeyInput, ChordKeys, PendingReleases, Press(창, 앱, 단축키), WheelInput, Desktop.ReleaseTrail과 궤적 창 지연 생성, 설정 창 제목 1.9.1.
- 차분 검증: 같은 컴파일러(Mono mcs)로 1.8 소스와 복원 소스를 각각 빌드했습니다. 1.8 → 복원본에서 바뀐 메서드 집합(새 메서드 7개, 변경 메서드 7개)이 원본 1.8 EXE → 1.9.1 EXE와 정확히 같습니다.
- 내용 검증: NavigationCommand, ChordKeys, PendingReleases, WheelInput, ReleaseTrail, ExitThreadCore는 원본 1.9.1과 명령어 열이 같습니다. 나머지는 컴파일러 표현 차이(분기 방향, String.Empty와 "", 델리게이트 캐시 이름)만 있습니다.
- 참조 검증: 기능에 관련된 멤버 참조(UIAutomation 포함)와 어셈블리 참조 이름·버전·공개 키 토큰이 원본 1.9.1과 같습니다.
- 한계: Windows csc로 빌드해 원본과 바이트를 대조하는 1.8 방식 검증은 하지 못했습니다. Windows에서 git의 1.9.1 복원 커밋을 build.cmd로 빌드하면 할 수 있습니다.

## 2. 1.9.2 빌드

- 빌드 환경: Linux, Mono mcs(-sdk:4.8, /codepage:65001), Mono 4.8 참조 어셈블리. UIAutomation은 컴파일 전용 대체 참조를 쓰고 참조 토큰을 Microsoft 토큰으로 바꿨습니다(tools/linux-build).
- 결과 EXE: AnyCPU, IL 전용, GUI, 런타임 v4.0.30319, 아이콘 포함으로 원본과 같은 형식입니다. 어셈블리 참조 9개는 이름·버전·토큰이 원본 1.9.1과 같습니다. 파일 버전은 1.9.2.0입니다.
- 설치기: NSIS 3.09, amd64 유니코드, 사용자 권한. 설치기 안의 StrokeDesk.exe·settings.xml·검사용 EXE가 배포 파일과 같음을 압축 해제로 확인했습니다.
- 기본 settings.xml은 1.9.1 배포본과 바이트 단위로 같습니다.

| 파일 | SHA-256 |
|---|---|
| StrokeDesk.exe | 4b2e735a7a6a041e0ebecf784a042489fd70c02c3dfd80faed8cd8526bb0ad54 |
| settings.xml | 92beb7fcd5736f7576261b548cf6d4112ceab90aaf47869daae8d71cc6d92d4f |
| StrokeDesk-1.9.2-Setup.exe | 9072fadeddf99901900d63c2cafdafc720c92d45272b9abc71a43dca62f34628 |
| StrokeDesk-1.9.2-Portable.zip | d822b4c1bc5d78ee4fe1d37ee0d9f77be18387fd3a06122a20583c01db291a95 |

## 3. 실행한 테스트

- tests/ModelTests.cs 44개 통과 (Mono): 기본 12개 규칙 인식, 규칙 우선순위, XML 왕복, 업그레이드, Brave 뒤로·앞으로 명령 변환, 왼쪽 보조키, 일부 전송 시 키 해제, 확장 키 플래그, 설정 검사 모드 6종(BOM 없는 UTF-8 한글 포함), 손상 설정 백업·기본값 시작.
- StrokeDesk.exe --check-settings: 정상 0, 손상 2, 없음 3 확인. 검사 후 EXE 옆에 파일이 생기지 않음 확인.

## 4. 실행하지 못한 테스트

- Windows 전용: tests/Test.cs(설정 화면 10개), tests/ClickTest.cs(목록 3개). 이 작업 환경에는 Windows가 없고, 사용자 PC 연결은 작업 중에 끊겼습니다.
- 실제 마우스 훅, 궤적 창 표시, 우클릭 재전송, 키 전달, 중복 실행 시 설정 창 열기.
- 설치기 실행(설치·업데이트·제거). Wine이 이 환경에서 시작되지 않아 실행 검사를 못 했고, 스크립트 컴파일과 내용물 대조만 했습니다.
- 위 항목은 Windows에서 test.cmd와 MANUAL-TEST.md로 확인해야 합니다.
