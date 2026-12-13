# Reporting security issues / 보안 문제 알리기

## English

DualPad sends the PC screen to iPads on the same network and lets an allowed iPad control the PC.
Please report problems like these **privately, not in a public issue**:

- a device that was not allowed can see the screen or control the PC
- weaknesses in the local CA and certificates, device approval, or the installer (which runs as administrator)
- vulnerabilities involving the bundled programs (ffmpeg, the virtual display driver)

**How**: the repository's **Security** tab → **Report a vulnerability** (private report on GitHub).
Please include how to reproduce it, the impact, and the version (tray menu › About DualPad).

Once confirmed, a fixed version is released first and the details are published afterwards. Only the latest release is supported.

## 한국어

DualPad는 같은 네트워크의 iPad에 PC 화면을 보내고, 허용한 iPad가 PC를 조작하게 합니다.
그래서 다음과 같은 문제는 **공개 이슈로 올리지 말고** 비공개로 알려 주세요.

- 허용하지 않은 기기가 화면을 보거나 PC를 조작할 수 있는 경우
- 로컬 CA·인증서, 기기 승인, 설치 프로그램(관리자 권한 동작)의 취약점
- 함께 배포하는 프로그램(ffmpeg, 가상 모니터 드라이버)과 관련된 취약점

**알리는 방법**: 저장소의 **Security** 탭 → **Report a vulnerability** (GitHub 비공개 보고).
재현 방법, 영향, 사용한 버전(트레이 메뉴 › DualPad 정보)을 적어 주세요.

확인되면 고친 버전을 먼저 배포한 뒤 내용을 공개합니다. 지원하는 버전은 최신 릴리스뿐입니다.
