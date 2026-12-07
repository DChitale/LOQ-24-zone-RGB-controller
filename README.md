# Lenovo 24-Zone RGB Controller

<div align="center">
  <img width="100" height="100" alt="LOQ RGB Controller logo" src="https://github.com/user-attachments/assets/4a365164-08b4-4a9d-bb85-35735d0511d4" />
</div>

Control the 24-zone RGB keyboard on supported Lenovo LOQ and Legion laptops from Windows. Adjust brightness, preview lighting, and cycle through your chosen presets with a global shortcut.

Tested on the Lenovo LOQ 15AHP10 and Legion 5 15AHP10.

## Effects

| Category | Built-in presets |
| --- | --- |
| Basic | Off, Static Color |
| Animations | Color Breath, Pulse Center, Aurora, Nebula, Chromatic Breath, Sparkle, Rainbow Cycle, Rainbow Wave, ColorWheelEffect, Color sweep, Horse Color, Ferrari RPM |
| Reactive | Screen Ambiance light effect, Audio Ripple, Typing Rainbow Ripple |
| System monitoring | CPU-Mem-GPU usage status |

Audio Ripple responds to system audio and supports rainbow colors or a single color. Typing Rainbow Ripple starts waves from the keys you press. Screen Ambiance follows the colors on your screen.

Select **Make custom effect**, choose zones in the keyboard preview, and assign a preset to each group. Select **Save effect** to add the named effect to the main picker and make it available for shortcut cycling.

## Install or uninstall

Download published installers from [GitHub Releases](https://github.com/DChitale/LOQ-24-zone-RGB-controller/releases). To run the version on this branch, follow the build steps below.

For copies installed with the setup program, use **Settings > Advanced options > Uninstall…** in the app.

## Build from source

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- [Rust and Cargo](https://rustup.rs/) with the stable x64 MSVC toolchain
- Visual Studio 2022 or Build Tools with the Desktop development with C++ workload, MSVC x64 build tools, and a Windows SDK

```powershell
git clone --branch v4.1 https://github.com/DChitale/LOQ-24-zone-RGB-controller
cd LOQ-24-zone-RGB-controller
powershell -ExecutionPolicy Bypass -File build.ps1
.\RGBController\bin\Release\net8.0-windows10.0.19041.0\win-x64\RGBController.exe
```

To package the release build, compile `setup_loq.iss` with [Inno Setup](https://jrsoftware.org/isdl.php). The installer `LOQ_RGB_Controller_Setup.exe` is written to the repository root.

## License

[MIT](LICENSE)
