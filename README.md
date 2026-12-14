<p align="center"><img src="docs/images/dualpad-icon-256.png" width="128" alt="DualPad"></p>

# DualPad

**English** · [한국어](README.ko.md)

**Use your iPad as a second monitor for your Windows PC.** No Mac, no App Store app, free and open source.
(Called iPad Display up to version 0.1.)

- Open the DualPad app on the iPad's Home Screen and the PC gets an extra monitor; close it and the monitor goes away
- The monitor follows the iPad's resolution and orientation, so text stays sharp
- Encoded by the graphics card (NVIDIA, AMD, Intel) for low latency, over the same Wi-Fi or a USB-C cable
- **Control the PC by touch**, and use the **Apple Pencil** as a Windows pen (pressure and tilt)
- A new iPad must be allowed on the PC before it can see anything
- English and Korean, following the language of Windows and of the iPad

> This is an early version (0.x). It has been tested on Windows 11 with NVIDIA and Intel graphics and an iPad Pro (M4);
> other setups such as AMD graphics are still being checked. Whether it works for you or not, please tell us with a
> [compatibility report](https://github.com/habin-dev/dualpad/issues/new?template=compatibility.yml).

## Requirements

- Windows 10 version 2004 or later, or Windows 11 (64-bit)
- iPadOS 16.4 or later, Safari
- The PC and the iPad on **the same network** (Wi-Fi or Ethernet on the same router, or a direct USB-C Ethernet cable)

## Install

1. **[Download DualPadSetup.exe](https://github.com/habin-dev/dualpad/releases/latest/download/DualPadSetup.exe)**
   ([all versions](https://github.com/habin-dev/dualpad/releases))
2. Run it and click **Next** (one administrator prompt).
   Windows may warn you first, because DualPad is new and not code-signed yet ([see below](#about-the-windows-warning)).
   Before installing, it shows the privacy notice and what will be installed, and lets you choose whether to
   **check for new versions automatically**.
3. The installer sets up the app, the screen encoder (ffmpeg), the virtual display driver and the firewall rule in one go.

### About the Windows warning

DualPad is not code-signed yet ([code signing is in preparation](#code-signing-policy)), and Windows warns about
programs it has not seen downloaded many times. That is expected for a new open-source project:

- **Browser**: if Edge says the file "isn't commonly downloaded", click **⋯ → Keep → Show more → Keep anyway**
  (in Chrome: **Keep**).
- **SmartScreen**: if "Windows protected your PC" appears, click **More info → Run anyway**.

To check that you have the real file, compare its SHA-256 with the one in the
[release notes](https://github.com/habin-dev/dualpad/releases/latest). In PowerShell:

```powershell
Get-FileHash "$env:USERPROFILE\Downloads\DualPadSetup.exe"
```

Every release is built from this repository's source by [GitHub Actions](https://github.com/habin-dev/dualpad/actions),
and the build log shows the same hashes.

## Connect the iPad (once)

When the installer finishes, the **Connect an iPad** window opens on the PC with a QR code
(later: tray icon › **Connect an iPad…**).

1. Scan the QR code with the iPad's camera and open the link (Safari).
2. Follow the page to **install the certificate and turn on trust**. The page moves on by itself when each step is done.
3. **Open the display** → Safari's Share button → **Add to Home Screen**.
4. Open DualPad from the Home Screen. The PC shows **"New iPad wants to connect"**; if the code matches the iPad, click **Allow**.

From then on, **just open the iPad app**. The PC waits quietly in the tray after it starts.
Once connected, the window on the PC shows what to do next.

For a sharp picture: in Windows Settings › Display, drag the new monitor to the side where the iPad is, and use a
scale of about **200%**.

## Using it

| On the iPad | On the PC |
|---|---|
| Tap | Click |
| Drag | Drag |
| Long press | Right click |
| Two-finger swipe | Scroll |
| Apple Pencil | Pen input (pressure, tilt, hover) |

Picture quality, 120 Hz (experimental), touch control, the allowed iPads and the language are in the **Settings**
window: double-click the tray icon.

## Uninstall

Settings › Apps › Installed apps › **DualPad** › Uninstall. This removes the app, the virtual display driver, the
firewall rule and the autostart entry, and asks whether to delete the settings and the list of allowed iPads.
On the iPad, delete the Home Screen icon and the certificate profile in Settings › General › VPN & Device Management.

## Troubleshooting

- The page on the iPad keeps loading: check that the PC and the iPad are on the same Wi-Fi, and that you picked the
  **(Wi-Fi)** address in the Connect window's address list. Guest networks and office or café Wi-Fi often block
  devices from reaching each other.
- The iPad shows the PC's screen instead of an extra monitor: press Win + P → **Extend**.
- Otherwise see the [detailed guide's troubleshooting section](docs/GUIDE.md#문제-해결) (Korean), and attach the zip
  from tray menu › **Save diagnostics** to an issue. Issues in English are welcome.

## More

- [Detailed guide](docs/GUIDE.md) (Korean): how each feature works, wired connection, settings file, recovery, logs, security, development
- [Changelog](CHANGELOG.md) (Korean) · [Reporting security issues](SECURITY.md) · [Privacy policy](PRIVACY.md)

## Privacy

The PC screen and your input travel only between the PC and the iPad, inside your network. The only internet request
is a daily check with GitHub for a new version (can be turned off when installing or in the settings window); no usage
data or PC information is sent anywhere. Details and what the installer changes: [privacy policy](PRIVACY.md).

## Code signing policy

> **Status: application in preparation.** Releases so far are unsigned; this is the policy that will apply once approved.

Free code signing provided by [SignPath.io](https://about.signpath.io/), certificate by [SignPath Foundation](https://signpath.org/).

- **What is signed**: only `DualPad.exe` and `DualPadSetup.exe`, built by GitHub Actions from the source in this
  repository. FFmpeg and the Virtual Display Driver, bundled in the installer, are included as their projects publish them.
- **Team roles**
  - Committers and reviewers: [habin-dev](https://github.com/habin-dev) (all outside contributions come as pull requests and are reviewed before merging)
  - Approvers: [habin-dev](https://github.com/habin-dev) (approves the signing request of every release)
- **Privacy**: [privacy policy](PRIVACY.md). This program will not transfer any information to other networked systems
  unless specifically requested by the user or the person installing or operating it, except the optional daily
  update check described in the privacy policy.

## Donate

DualPad is free. If you would like to support its development, you can sponsor it through
[GitHub Sponsors](https://github.com/sponsors/habin-dev).
Telling us about a setup that works, with a [compatibility report](https://github.com/habin-dev/dualpad/issues/new?template=compatibility.yml), helps a lot too.

## License

[MIT](LICENSE). Bundled programs: [FFmpeg](https://ffmpeg.org/) (LGPL build),
[Virtual Display Driver](https://github.com/VirtualDrivers/Virtual-Display-Driver) (MIT),
[QRCoder](https://github.com/codebude/QRCoder) (MIT), .NET (MIT) —
full notices in [installer/THIRD-PARTY-NOTICES.txt](installer/THIRD-PARTY-NOTICES.txt) (the `licenses` folder of the installation).

iPad and Apple Pencil are trademarks of Apple Inc. DualPad is an independent project and is not affiliated with Apple.
