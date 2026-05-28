Attack Shark R6 — Open Source Controller

⚠️ Work in progress. Functional but not feature-complete. Use at your own risk.

An open-source replacement for the official Attack Shark R6 software, built after fully reverse engineering the proprietary application and its HID communication protocol.
This is an independent project, not affiliated with or endorsed by Attack Shark / Fzone.

Background
The official Attack Shark R6 software is a closed-source .NET application with obfuscated binaries. This project was born out of curiosity and the need for a cleaner, open alternative.
The reverse engineering process involved:

dnSpy — decompiling and analyzing the obfuscated .NET assembly
NETReactorSlayer — removing .NET Reactor obfuscation from the binary
Wireshark + API Monitor — capturing and analyzing raw HID USB traffic between the software and the device

The full HID protocol was documented from scratch, including packet structure, command encoding, macro step encoding, and device response codes.

What works

✅ Device detection via USB (PID 0x0021) and USB dongle (PID 0x0022)
✅ HID communication layer (feature reports, 65-byte packets)
✅ Details page (device info)
✅ Key Binding page
✅ Macro page
✅ Performance page
✅ Anti-recoil page


What's missing / in progress

⏳ Full macro upload/delete via HID not fully wired to UI
⏳ Lighting page (structure exists, protocol partially documented)
⏳ Profile switching
⏳ Persistent settings
⏳ Installer / packaging


Stack

C# / WPF / .NET 10
HidSharp 2.6.4 — HID device communication
Architecture: MVVM (Models, ViewModels, Views, Pages, Core)


HID Protocol (brief)

VID: 0x373E | PID: 0x0021 (USB) / 0x0022 (dongle)
Packet size: 65 bytes (1 report ID + 64 data bytes)
Header: data[2] = 0x02, data[4] = 0x04
ACK responses: 0xA1 (OK) / 0xA2 (OK)

Commandcmd bytedata[3]AllocateMacroDataSize0x010x06SetMacroData0x03—DeleteMacro0x02—SetButton0x030x07
Macro step encoding:

Mouse move: 0x08 x_hi x_lo y_hi y_lo
Delay ≤ 255ms: 0x20 ms
Delay > 255ms: 0x21 ms_hi ms_lo
Button down: 0x01 0x01
Button up: 0x01 0x00


Building
Requires .NET 10 SDK and Windows.
bashgit clone https://github.com/unreleaseddots/AttackSharkR6.git
cd AttackSharkR6
dotnet build
dotnet run

Disclaimer
This project was built purely for educational purposes and personal use. No proprietary binaries or decompiled source code from the original software are included in this repository. Reverse engineering was performed solely to enable interoperability with the device hardware.
