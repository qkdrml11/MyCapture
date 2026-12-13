# 내캡처 (MyCapture)

캡처 한 장 하려는데 광고 창부터 닫아야 해서, 직접 만든 윈도우용 캡처 프로그램입니다.

**원하는 곳을 드래그 → 자동 복사 → 붙여넣기.** 이것만 합니다.

- 광고 없음, 무료
- 설치 없음 (실행 파일 하나, 약 25KB)
- 캡처하면 클립보드에 복사되고, PNG 파일로도 자동 저장
- 인터넷 연결을 사용하지 않음

![영역 선택 화면](docs/select.png)

## 다운로드

[**MyCapture.zip 받기**](https://github.com/qkdrml11/MyCapture/releases/latest/download/MyCapture.zip) · [모든 버전 보기](https://github.com/qkdrml11/MyCapture/releases)

## 사용법

1. 압축을 풀고 `MyCapture.exe`를 계속 둘 폴더(예: `문서\내캡처`)로 옮긴 뒤 실행합니다.
   - "Windows의 PC 보호" 창이 뜨면 **추가 정보 → 실행**을 누릅니다. 개인이 만든 프로그램이라 서명이 없어서 뜨는 창입니다.
2. 처음 한 번, 컴퓨터를 켤 때 자동으로 실행할지 묻습니다.
3. `Ctrl + Shift + C`를 누르고 원하는 곳을 드래그합니다.
4. 카톡, 블로그 등에 `Ctrl + V`로 붙여넣습니다.

| 단축키 | 기능 |
|---|---|
| Ctrl + Shift + C | 드래그로 영역 캡처 |
| PrtSc | 영역 캡처 (다른 프로그램이 사용 중이 아닐 때) |
| Ctrl + Shift + A | 마우스가 있는 모니터 전체 캡처 |
| ESC / 우클릭 | 캡처 취소 |
| Enter / Space | 영역 선택 중 모니터 전체 캡처 |

트레이 아이콘을 왼쪽 클릭해도 영역 캡처가 됩니다. 오른쪽 클릭하면 저장 폴더 바꾸기, 자동 저장 끄기, 윈도우 시작할 때 실행 메뉴가 나옵니다.

![트레이 메뉴](docs/menu.png)

## 없는 기능

화살표·글씨 넣기 같은 편집, 스크롤 캡처, 동영상 녹화는 없습니다.

## 지우는 방법

트레이 메뉴에서 **윈도우 시작할 때 실행** 체크를 풀고 **종료**한 뒤 파일을 지우면 됩니다.

## 컴퓨터에 남기는 것

| 내용 | 위치 |
|---|---|
| 캡처한 이미지 | `사진\내캡처` (바꿀 수 있음) |
| 설정 | 레지스트리 `HKCU\Software\MyCapture` |
| 자동 실행 (켠 경우만) | 작업 스케줄러 `MyCapture`. 등록할 수 없는 PC에서는 시작프로그램 |

## 빌드

Windows 10/11, .NET Framework 4.x. 외부 라이브러리 없이 윈도우에 들어 있는 컴파일러로 빌드됩니다.
컴파일러가 한글 경로를 읽지 못할 수 있으니 영문 폴더에서 실행하세요.

```
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe -target:winexe -optimize -codepage:65001 -out:MyCapture.exe -r:System.Windows.Forms.dll -r:System.Drawing.dll src\Program.cs
```

## 변경 기록

- **v1.2** (2026-12-13): 컴퓨터를 켠 뒤 자동 실행이 늦던 문제 수정. 다른 시작프로그램을 기다리지 않고 로그인하면 바로 실행
- **v1.1** (2026-12-10): 처음 실행할 때 자동 실행 여부 확인, 실행 파일 이름을 `MyCapture.exe`로 변경
- **v1.0** (2026-12-08): 첫 공개

## 라이선스

MIT. 자유롭게 쓰고, 고치고, 나눠도 됩니다.

만든 사람: [소사자의 생활연구소](https://blog.naver.com/guf007)
