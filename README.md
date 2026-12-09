# QuickBarcode

Run `QuickBarcode.exe` from a writable folder on Windows 10 or 11. It opens in the notification area and may appear under the hidden-icons arrow. Right-click its icon for **Settings**, **Check for updates**, or **Quit**. Settings are saved in `QuickBarcode.ini` beside the executable. If that file is absent, QuickBarcode loads an existing `MouseBarcode.ini` from the same folder.

- **Selected text** shows a Code 128 barcode beside a selection exposed through Windows UI Automation. Click the barcode, clear the selection, or switch windows to dismiss it.
- **SAP GUI for Windows** supports a copy fallback in **Selected text** mode. In a field, select the text and press **Ctrl+C**. For a block, press **Ctrl+Y**, drag over the desired text, and press **Ctrl+C**. A barcode appears beside the pointer when SAP places text on the clipboard. It closes after 15 seconds or when you switch windows. [SAP GUI keyboard commands](https://help.sap.com/docs/sap_gui_for_windows/63bd20104af84112973ad59590645513/8a4acb5810d84cb89184849b54648de8.html)
- **Clipboard changes** shows a barcode for newly copied text at the top right of the monitor under the pointer. The popup fades out after 15 seconds or closes immediately when clicked.
- **Width** and **Height** set the popup size in pixels. Code 128 accepts ASCII text.

**Check for updates** compares the installed version with the latest stable release on GitHub. While the repository is private, set `QUICKBARCODE_GITHUB_TOKEN` in the app's environment to a token with read access to repository contents, or open [GitHub Releases](https://github.com/suderek22/QuickBarcode/releases) in a signed-in browser when prompted. Use release tags such as `v0.2.0`.

Build from source using Windows PowerShell with the built-in .NET Framework compiler.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

The build produces a single `QuickBarcode.exe` and uses the .NET Framework included with supported Windows versions.
