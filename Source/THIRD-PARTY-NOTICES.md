# DeviceDesk Web 0.6 — source notices

DeviceDesk Web 0.6 is distributed under the GNU General Public License, version 3. The complete corresponding C#, HTML, CSS and JavaScript source and the build script are included beside the executable. See `LICENSE` for the full license. The browser interface and local-only browser bridge were added for DeviceDesk; they do not bundle a browser engine or a third-party JavaScript framework.

## Neap

- Project: [lykosapps/Neap](https://github.com/lykosapps/Neap)
- Reference revision: [bcd1b9d2d91030775b18318e60651b6d6f72bef9](https://github.com/lykosapps/Neap/tree/bcd1b9d2d91030775b18318e60651b6d6f72bef9)
- License: GNU GPL v3; original license text is included as `licenses/Neap-GPL-3.0.txt`.
- Credit: Neap contributors.
- Adaptations: Stealth Pro II frame layout, known read verbs, setting keys and ranges, response-fragment handling, HID transport and transaction research. DeviceDesk provides a .NET Framework/Windows Forms implementation with a restricted setting allowlist, helper-process isolation, pre-write conflict checks and readback verification. Neap itself is not bundled or executed.

## MC7 Studio

- Project: [dev-zetta/mc7_studio](https://github.com/dev-zetta/mc7_studio)
- Reference revision: [4c6e33c3ef12809ab5324f053dd0c8f17ae09275](https://github.com/dev-zetta/mc7_studio/tree/4c6e33c3ef12809ab5324f053dd0c8f17ae09275)
- License: GNU GPL v3; original license text is included as `licenses/MC7-Studio-GPL-3.0.txt`.
- Credit: MC7 Studio contributors.
- Adaptations: MC7 sensor and lighting codecs, physical DPI units, setting ranges, Windows feature-report handling, Linux wireless receiver handshake adapted to Windows, additional sensor/display/power codecs, button mapping, background image framing and rotation, host action touch signatures and page/slot mapping, acknowledgement correlation, baseline checks and readback transaction design. DeviceDesk reimplements these paths in C# and does not bundle the original Python application or firmware tools.

## LightShow

- Project: [nixfred/lightshow](https://github.com/nixfred/lightshow)
- Reference revision: [172c05b20e8f3b6c3169a98a19c116833a48a432](https://github.com/nixfred/lightshow/tree/172c05b20e8f3b6c3169a98a19c116833a48a432)
- License: MIT; the full copyright and permission notice is included as `licenses/LightShow-MIT.txt`.
- Copyright (c) 2026 Fred Nix.
- Adaptations: KB7 lighting-record layout, checksum, select/read sequence and request pacing. LED positions were additionally checked against the installed COMMAND_KB7 module. No LightShow daemon, effect-streaming service or other keyboard drivers are bundled.

KP7 record handling was separately traced in the locally installed COMMAND_KP7 module. Persistent lighting readback works on the tested KP7; persistent lighting writes are disabled because the attempted settings did not appear in readback. Global actuation writes were separately added and verified in version 0.5. DeviceDesk includes no Turtle Beach executable code, DLLs, firmware, images or logos.

## OpenRGB — KP7 direct lighting

- Project: [CalcProgrammer1/OpenRGB](https://github.com/CalcProgrammer1/OpenRGB)
- Reference revision: [bab1c134a3d60c75f9a29b537f686a57d380f967](https://github.com/CalcProgrammer1/OpenRGB/tree/bab1c134a3d60c75f9a29b537f686a57d380f967)
- Files consulted: `Controllers/TurtleBeachKP7Controller/TurtleBeachKP7Controller.cpp`, `.h`, `RGBController_TurtleBeachKP7.cpp`.
- Copyright: Joe Peterson (joevpeterson@gmail.com), 2026.
- License: GPL-2.0-or-later; DeviceDesk uses the GPL version 3 option. Original license text: `licenses/OpenRGB-GPL-2.0-or-later.txt`.
- Adaptations: KP7 direct-mode activation, 33 RGB LEDs split over two 64-byte output reports, keepalive timing, LED ordering and descriptive labels. C# implementation adds bounded asynchronous writes, explicit start/stop, per-endpoint mutual exclusion, exit handling and local host effects. It does not modify the persistent KP7 lighting record.


## Version 0.5 additions

MC7 Studio image, LCD layout, screen-key and transient monitoring codecs were also consulted. Experimental image transfer is retained in source for research; the browser API refuses it because KB7 selection and MC7 reference readback have not passed hardware verification. No firmware update transport is exposed.

Product diagrams are read at runtime from allowlisted resource offsets in the user's installed Swarm II modules, after a SHA-256 version check. No vendor DLL is loaded for image extraction, and no vendor artwork is included in the distribution. Removal or updating of Swarm II can make the diagrams unavailable; other device settings do not depend on these diagrams.

AMD GPU monitoring uses declarations of the public ADL API and a bounded child process reading shared sensor memory through the AMD driver already installed on the PC. No AMD DLL, driver or source implementation is bundled. Reference: https://github.com/GPUOpen-LibrariesAndSDKs/display-library . CPU/RAM counters use Windows APIs. CPU temperature is not available on the verified configuration. No monitoring driver is installed.


## Version 0.6: direct CPU temperature and image transfer

The image transfer framing was independently checked against the installed KB7 and MC7 modules. MC7 screen-key changes are committed with the LCD layout after all page records are staged. KB7 accepts FF data acknowledgements and requires strict A5 phase acknowledgements for control packets. KB7's Open Application display subtype is 5; MC7 uses subtype 3. Existing referenced icon stores are preserved. Both devices' displayed image and orientation were confirmed by the user, followed by exact layout/key-record restoration.

CPU temperature acquisition is implemented in DeviceDesk using the signed PawnIO AMDFamily17 module. Ryzen Master and HWiNFO are not used. The elevated helper contains the CPU reader only and sends samples over a local outbound named pipe; its ACL denies network logons. The regular browser bridge verifies the pipe server's executable path (and PID for automatic launch). The helper binds its lifetime to the original bridge process and start time, and accepts no pipe input. Only the fixed `ioctl_read_smn(0x59800)` read is issued. The PCI index selection is part of this hardware read protocol; no MSR/SMN tuning commands are issued.

- PawnIO official distribution: https://pawnio.eu/ ; driver source: https://github.com/namazso/PawnIO . The driver is installed separately by the user, not automatically installed by DeviceDesk.
- Signed module: https://github.com/namazso/PawnIO.Modules/releases/tag/0.2.12 ; LGPL-2.1-or-later. Unmodified `AMDFamily17.bin` SHA-256: `dae74615761b78bdf064dfb3e136252ddcc6fc727d88f14738d0e5800d427a91`. License is in `licenses/PawnIO-Modules-LGPL-2.1.txt`; complete corresponding release source archive, including headers, is in `third-party/PawnIO-Modules-0.2.12-source.zip`.
- LibreHardwareMonitor: https://github.com/LibreHardwareMonitor/LibreHardwareMonitor , particularly `LibreHardwareMonitorLib/PawnIo/PawnIo.cs`, `AmdFamily17.cs`, and `Hardware/Cpu/Amd17Cpu.cs` (MPL-2.0). Its public ABI usage and sensor conversion were consulted for this reimplementation; the LibreHardwareMonitor application/library is not bundled or run. Copyright LibreHardwareMonitor and Contributors.

The desktop app and helper include their complete C# source and build instructions. Rebuilding creates both executables. No monitoring application, proprietary AMD CPU SDK, Turtle Beach firmware, or device artwork is bundled in the release archive.


## Version 0.7

Custom icon actions use the vendor HID touch endpoint and Windows SendInput/Process APIs. MC7 touch signature and coordinates are adapted from mc7_studio host_action_commands.py (GPL-3.0). KB7 page/slot/press fields and display catalog facts were analyzed from the locally installed module without executing vendor code. Vendor artwork and binaries are not included. Local action bindings are excluded from release archives.


## Version 0.8

Single-key records follow the keyboard-page HID usages and the vendor function record verified on KB7. Host actions register only explicitly reserved F13-F24 shortcuts with Windows RegisterHotKey; they do not install a keyboard hook. Windows SendInput executes user-configured shortcuts/macros at normal privilege. Image pixels are not retransmitted when assigning an action. Only KB7 physical execution is verified in this release; MC7 uses the corresponding vendor record codec but physical execution is unverified.


## Integrated version 0.8.1

Per-key actuation reads and selected-key press-threshold updates were independently traced from the locally installed KB7/KP7 modules: KB7 feature 0x26, 176 bytes, key pairs at offset 4; KP7 feature 0x25, 64 bytes, key pairs at offset 6. The device position-to-offset mapping contains factual protocol coordinates, not product artwork. Release-threshold bytes and all unselected keys are preserved. Ambiguous KB7 F5/I mapping entries are excluded. Product vectors continue to be read only from an existing local Swarm II installation and are not bundled.
