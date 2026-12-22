# 릴리스 방법 (업데이트 버튼이 읽는 규칙)

StrokeDesk의 [업데이트 확인](트레이 메뉴, 설정 > 일반 설정)은 `GET https://api.github.com/repos/chowoon-apps/StrokeDesk/releases/latest` 를 읽습니다. ZipEasy와 같은 규칙입니다.

## 새 버전 내는 순서
1. `src/Updater.cs`의 `AppInfo.Version`을 올립니다 (예: "1.9.4"). EXE 버전, 설정 창 제목, 설치 EXE 버전이 모두 이 값을 따릅니다.
2. `release-notes/v1.9.4.md`에 바뀐 점을 씁니다.
3. 태그를 올립니다: `git tag v1.9.4 && git push origin v1.9.4` (또는 Actions 화면에서 [Run workflow])
4. GitHub의 Windows 컴퓨터가 자동으로 합니다: build.cmd 빌드 → 태그·버전 일치 확인 → test.cmd(모델·설정 검사·설정 창·목록) → GestureTest(실제 마우스 입력) → 빈 폴더 포터블 실행 확인 → **Draft 릴리스** 생성(본문 끝에 SHA256 자동 추가).
5. 저장소 주인이 Releases 화면에서 Draft를 열어 **[Publish release]** 를 누르면 배포됩니다. Draft는 업데이트 버튼에 나타나지 않습니다. 테스트가 하나라도 실패하면 릴리스가 만들어지지 않습니다.
6. 공개한 뒤 Actions의 **update-check**에서 [Run workflow]를 누르면, 바로 이전 공개 버전이 새 버전으로 실제 업데이트되는지와 실패했을 때 되돌아오는지 확인합니다. 릴리스를 만들거나 바꾸지 않습니다.

## 릴리스 파일 규칙 (2026-12-18부터 EXE 하나)
- 첨부 파일은 `StrokeDesk.exe` 하나입니다. 업데이트 버튼이 받는 파일이고, 처음 쓰는 사람도 이 파일만 받아 아무 폴더에서 실행하면 됩니다.
- settings.xml은 처음 실행할 때 EXE 옆에 자동으로 생깁니다. 폴더에는 StrokeDesk.exe와 settings.xml만 남습니다.
- 설치 EXE와 포터블 ZIP은 만들지 않습니다 (1.9.3까지만 있었음). 1.9.3 설치판 사용자도 업데이트 버튼으로 계속 받을 수 있고, 제거는 설치 폴더의 uninstall.exe로 합니다.
- 본문에 `SHA256: <StrokeDesk.exe의 64자리 값>` 줄. GitHub의 파일 digest와 둘 다 있으면 같아야 합니다.
- Actions에서 [Run workflow]의 'Draft 릴리스까지 만들기'를 끄면 빌드·테스트만 합니다.

## 업데이트 흐름 (src/Updater.cs)
확인 → 사용자 승인 → 폴더 쓰기 가능 확인 → `StrokeDesk.exe.download`로 받기 → 크기·SHA256·어셈블리 이름(StrokeDesk)·버전 검사 → 제스처 일시 정지 → 실행 중 EXE를 `StrokeDesk.exe.old`로 이름 변경 → 새 EXE 배치 → `StrokeDesk.exe --updated <이전PID>` 실행 → 새 버전이 설정을 읽고 훅을 설치한 뒤 이벤트 `Local\StrokeDesk.UpdateReady.<PID>` 신호 → 이전 프로세스 종료 → 새 버전이 단일 실행 뮤텍스를 넘겨받고 .old 삭제, 설치판이면 제거 정보의 DisplayVersion 갱신.
30초 안에 신호가 없거나 새 프로세스가 먼저 끝나면 이전 EXE로 되돌립니다. 업데이트 과정은 settings.xml을 건드리지 않습니다. 설정 형식이 바뀐 버전(예: 1.10.0)은 새 버전이 정상 시작된 뒤에 변환한 설정을 저장합니다.
