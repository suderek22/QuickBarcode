# QuickBarcode

Run `QuickBarcode.exe` from a writable folder on Windows 10 or 11. It opens in the notification area and may appear under the hidden-icons arrow. Right-click its icon for **Manual input**, **Settings**, **Check for updates** compares the installed version with the latest stable release on GitHub over TLS 1.2. It opens [GitHub Releases](https://github.com/suderek22/QuickBarcode/releases) on request when an update is available or the check fails. For private repository access, QuickBarcode can retry an HTTP 404 using the optional `QUICKBARCODE_GITHUB_TOKEN` environment variable. Use release tags such as `v0.3.0`.

- **Selected text** shows a barcode beside a selection exposed through Windows UI Automation. Click the barcode, clear the selection, or switch windows to dismiss it.
- **SAP GUI for Windows** supports a copy fallback in **Selected text** mode. In a field, select the text and press **Ctrl+C**. For a block, press **Ctrl+Y**, drag over the desired text, and press **Ctrl+C**. A barcode appears beside the pointer when SAP places text on the clipboard. It closes after 15 seconds or when you switch windows. [SAP GUI keyboard commands](https://help.sap.com/docs/sap_gui_for_windows/63bd20104af84112973ad59590645513/8a4acb5810d84cb89184849b54648de8.html)
- **Clipboard changes** shows a barcode for newly copied text at the top right of the monitor under the pointer. The popup fades out after 15 seconds or closes immediately when clicked.
- **Manual input** opens a text box. Enter or paste text, then click **Generate** to show the barcode. Click the barcode to dismiss it.
- **Barcode format** in Settings applies to all input methods. **Code 128** is the default and accepts ASCII text. **QR code** supports Unicode text.
- **Width** and **Height** set the popup size in pixels. Increase them if a dense barcode needs more space.

**Check for updates** compares the installed version with the latest stable release on GitHub. While the repository is private, set `QUICKBARCODE_GITHUB_TOKEN` in the app's environment to a token with read access to repository contents, or open [GitHub Releases](https://github.com/suderek22/QuickBarcode/releases) in a signed-in browser when prompted. Use release tags such as `v0.2.0`.

QuickBarcode writes startup, exception, QR timeout, and UI hang diagnostics to
`%LOCALAPPDATA%\QuickBarcode\QuickBarcode.log`. For a freeze, wait at least
15 seconds before closing the app so the watchdog has time to write. The log
records diagnostic phases and exception stacks, and omits the text being encoded.

Build from source using Windows PowerShell with the built-in .NET Framework compiler.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

The build downloads and verifies [QRCoder 1.6.0](https://www.nuget.org/packages/QRCoder/1.6.0) from NuGet, then embeds it and its license in a single `QuickBarcode.exe`. The app uses the .NET Framework included with supported Windows versions.
