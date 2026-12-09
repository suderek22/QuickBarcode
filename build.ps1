$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    $framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319'
    $compiler = Join-Path $framework 'csc.exe'
    $wpf = Join-Path $framework 'WPF'
    if (-not (Test-Path -LiteralPath $compiler)) {
        throw 'The Windows .NET Framework 4 compiler was not found.'
    }

    & $compiler /nologo /target:winexe /platform:anycpu /optimize+ /warnaserror+ `
        /out:QuickBarcode.exe /win32icon:QuickBarcode.ico /win32manifest:QuickBarcode.manifest `
        /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Web.Extensions.dll `
        "/reference:$wpf\UIAutomationClient.dll" "/reference:$wpf\UIAutomationTypes.dll" `
        "/reference:$wpf\WindowsBase.dll" `
        Program.cs ReleaseCheck.cs SelectionWatcher.cs BarcodePopup.cs Code128.cs Settings.cs
    if ($LASTEXITCODE -ne 0) { throw "Compilation failed ($LASTEXITCODE)." }
}
finally {
    Pop-Location
}
