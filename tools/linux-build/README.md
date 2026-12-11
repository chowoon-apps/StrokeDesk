# Linux에서 빌드하기 (보조 경로)

Windows가 없는 환경에서 1.9.2 배포본을 만든 방법입니다. 기준 빌드는 Windows의 build.cmd입니다.

1. Mono(mcs, 4.8-api 참조)와 NSIS(makensis)를 설치합니다. 예: apt-get install mono-complete nsis
2. UIAutomation 참조는 Mono에 없으므로 UIAutomationClient.cs, UIAutomationTypes.cs를 임의 키로 서명해 컴파일 전용 참조로 만듭니다 (sn -k stub.snk 후 mcs -target:library -keyfile:stub.snk).
3. build.sh로 컴파일한 뒤 fixref.py로 UIAutomation 참조의 공개 키 토큰을 Microsoft 토큰(31bf3856ad364e35)으로 바꿉니다. 실행 시에는 Windows의 실제 UIAutomation 어셈블리가 연결됩니다.
4. makensis -DPAYLOAD=<StrokeDesk 폴더> -DICON=assets/pointer.ico -DOUTFILE=<출력> installer/StrokeDesk.nsi

이 경로로 만든 EXE는 원본 1.9.1과 같은 어셈블리 참조·PE 형식을 가지는 것을 확인했지만, 컴파일러가 달라 IL 표현은 조금 다릅니다 (VERIFY-1.9.2.md).
