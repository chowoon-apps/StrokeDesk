# StrokeDesk 개발 인수인계 (1.10.0)

Windows 11용 C# 마우스 제스처 프로그램입니다. 저장소는 chowoon-apps/StrokeDesk이고 main이 최신 소스입니다. 먼저 이 문서와 HISTORY.md, RELEASING.md를 읽으세요. 1.9.1 소스를 복원한 근거는 VERIFY-1.9.2.md에 있습니다.

## 처음 빌드하기

1. 저장소를 쓰기 가능한 폴더에 받습니다.
2. Windows 11 x64에서 build.cmd를 실행합니다. 인터넷 연결이나 NuGet 복원 없이 Windows에 있는 64비트 .NET Framework C# 컴파일러를 사용합니다.
3. build\StrokeDesk\StrokeDesk.exe와 settings.xml이 생깁니다. 기존 인스턴스를 트레이에서 종료한 뒤 새 EXE를 실행하세요. 빌드를 다시 해도 출력 폴더에 이미 있는 설정은 보존합니다.
4. 확인하려면 test.cmd를 실행합니다. 빌드 후 별도 build\tests-… 폴더에서 모델 테스트, 설정 검사 모드, 설정 화면 테스트, 목록 마우스 테스트를 차례로 실행합니다. Windows 데스크톱 세션에서 실행해야 합니다. 테스트 창이 잠시 열립니다. 실제 마우스 입력·브라우저·교체 테스트는 GitHub Actions에서 실행합니다.
5. 배포는 GitHub Actions가 합니다(RELEASING.md). 배포 파일은 포터블 StrokeDesk.exe 하나입니다.
6. 실제 마우스 입력 점검은 MANUAL-TEST.md의 순서를 따릅니다.


## 파일 지도

| 경로 | 담당 내용 |
|---|---|
| src/Engine.cs | 진입점 Program(설정 검사 모드 --check-settings 포함), 단일 인스턴스 뮤텍스와 중복 실행 시 설정 창 열기, 트레이, 전용 스레드의 마우스 훅, 대상 창 확인, 일반 우클릭 재전송, 키·휠·브라우저 명령 전달, 재사용·부분 갱신 궤적 오버레이 |
| src/Model.cs | Rule, Settings, 기본값과 이전 설정 변환, XML 저장·불러오기, 손상 XML 백업 후 기본값 시작, 설치기용 Check, 단축키 검사, 방향 판정기 Stroke |
| src/AssemblyInfo.cs | 파일 속성에 표시되는 제품 이름과 버전 (AppInfo.Version) |
| src/Updater.cs | 버전 상수 AppInfo.Version, GitHub 릴리스 확인·내려받기·검사·교체·복원 (ZipEasy와 같은 규칙) |
| src/Editor.cs | 한글 설정 창 Editor, 공통 스타일 Ui, 목록 GestureList, 추가·수정 창 RuleDialog, 그리기 영역 DrawPad |
| src/Edges.cs | 커서 아래의 스크롤 영역 검색, UI Automation을 이용한 맨 위·맨 아래 이동과 휠 대체 처리 |
| assets/pointer.ico | 배포 EXE에 내장한 원본 다중 해상도 커서 아이콘. 설정 창과 트레이에서도 EXE 아이콘을 사용합니다. |
| tools/make_icon.py | 선택 사항인 아이콘 재생성용 그림 좌표. 빌드에는 포함된 ICO만 있으면 됩니다. |
| settings.xml | EXE 옆에 두는 출고 설정 |
| StrokeDesk.csproj | Visual Studio에서 열 수 있는 .NET Framework C# 프로젝트. IDE 출력은 build/ide 아래에 분리합니다. |
| build.cmd, test.cmd | 배포판과 같은 컴파일 경로(/codepage:65001) 및 격리된 회귀 검사 |
| src/Startup.cs | Windows 로그인 시 실행 등록·확인, 다른 폴더에서 실행 중인 이전 버전 교체 |
| tests/ModelTests.cs | 모델·입력 변환·설정 검사·손상 XML 복구·1.9.7 설정 변환·허용 목록 테스트 (제품 EXE에는 포함하지 않음) |
| tests/Test.cs, tests/ClickTest.cs | 설정 화면 검사, 목록 마우스 메시지 검사 |
| tests/GestureTest.cs | 실제 마우스 입력(SendInput)으로 제스처·궤적 창·짧은 우클릭·취소·Shift·중복 실행·허용 목록 확인. GitHub Actions에서 실행 |
| tests/MenuTest.cs | 실제 Chrome·Edge·Firefox에서 뒤로·앞으로·새로고침, 오른쪽 클릭 메뉴가 열린 상태 확인. GitHub Actions에서 실행 |
| tests/UpgradeTest.cs | 다른 폴더의 1.9.3을 새 버전으로 교체, 자동 실행 위치 변경 확인. GitHub Actions에서 실행 |
| tests/UpdateTest.cs, .github/workflows/update-check.yml | 공개된 이전 버전에서 [업데이트 확인]으로 최신 버전까지 실제 업데이트, 실패 시 복원 확인 (공개한 뒤 수동 실행) |
| .github/workflows/release.yml, RELEASING.md, release-notes/ | 자동 빌드·테스트·Draft 릴리스와 배포 규칙 |
| HISTORY.md, VERIFY.md, VERIFY-1.9.2.md, MANUAL-TEST.md | 현재 기능, 버전 이력, 제약·미검증 범위, 1.8 빌드 대조, 1.9.1 복원·1.9.2 검증 기록, 실사용 점검표 |

UI는 WinForms 컨트롤을 C#에서 직접 생성합니다. 배치, 색상, 글꼴, 한글 문구, 드로잉 코드는 Editor.cs 및 Engine.cs에 있습니다. 별도의 디자이너나 XAML 파일이 필요하지 않습니다.

## 개발 환경과 의존성

기준 빌드는 Microsoft .NET Framework 4.x의 csc.exe를 사용합니다. 검증 환경의 파일 버전은 14.8.10001.0, Framework Release 값은 534296입니다. Windows GUI 실행 파일, 최적화 사용, 기본 AnyCPU, 진입점 Program으로 컴파일합니다. 옵션과 참조 경로의 기준은 build.cmd입니다.

- 표준 Framework 어셈블리: mscorlib, System, System.Core, System.Drawing, System.Windows.Forms, System.Xml.
- UI Automation 참조: Framework64\v4.0.30319\WPF 아래의 UIAutomationClient, UIAutomationTypes, WindowsBase.
- 네이티브 Windows API: user32 및 kernel32. 별도 배포 DLL은 없습니다.
- IDE 개발: Visual Studio의 .NET 데스크톱 개발 도구 및 .NET Framework 4.8 타기팅 팩을 사용할 수 있습니다. 직접 빌드에는 IDE가 필요하지 않습니다.
- 선택적 아이콘 편집: Python과 Pillow. 포함한 원본 ICO는 16·20·24·32·40·48·64·128·256픽셀 이미지를 담습니다. 기본 빌드에는 Python이 필요하지 않습니다.

## 설정 호환성

저장 위치는 실행 어셈블리가 있는 폴더의 settings.xml입니다. Version은 XML 마이그레이션용 정수이며 제품 표시 버전과 다릅니다. 1.10.0부터 16입니다(1.9.x는 15). 15 이하 파일은 읽을 때 메모리에서 변환하고, 시작이 끝난 뒤 저장합니다. Distance는 방향 인식 최소 거리(8~96픽셀), Trail은 궤적·명령 표시 여부입니다. 각 Rule에는 App, Shape, Name, Shortcut, Enabled가 있습니다. 빈 Shortcut도 유효합니다. App은 실행 파일명, @browsers(모든 브라우저), *(허용한 프로그램) 중 하나입니다. 허용 목록은 Allowed에 실행 파일명으로 저장합니다. 우선순위는 특정 프로그램 > 모든 브라우저 > 허용한 프로그램입니다. 같은 앱·방향 조합은 하나만 등록할 수 있습니다.

저장 시 같은 디렉터리의 임시 파일을 기록한 뒤 교체합니다. 새 버전 작업에서는 이전 XML을 읽고 사용자 지정 방향·이름·비활성 상태와 빈 명령을 유지하는지 확인하세요. Windows 로그인 시 실행 여부는 현재 사용자 레지스트리의 Run 항목 StrokeDesk가 관리합니다. XML을 읽을 수 없으면 settings.broken-날짜.xml로 복사해 두고 기본 설정으로 시작하며 트레이 알림을 표시합니다.

## 배포 방식

포터블 StrokeDesk.exe 하나만 배포합니다. 아무 폴더에 두고 실행하면 EXE 옆에 settings.xml이 생기고, 트레이·설정 창의 [업데이트 확인]으로 같은 자리에서 EXE만 바뀝니다. 1.9.2~1.9.3에 있던 NSIS 설치판은 2026-12-18에 배포를 중단했습니다(git 기록에 남아 있음).

## 다음 대화에서 이어가기

> StrokeDesk 저장소(chowoon-apps/StrokeDesk)에서 이어서 작업해 주세요. README.md, HISTORY.md, RELEASING.md를 먼저 읽고, 개선 요청은 먼저 목록에 정리한 뒤 제가 “진행”이라고 할 때만 수정해 주세요. 배포는 Draft까지만 만들고 공개는 제가 직접 합니다.
