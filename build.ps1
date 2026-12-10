$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
$package = [IO.Path]::GetTempFileName()
$qrLibrary = [IO.Path]::GetTempFileName()
try {
    $framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319'
    $compiler = Join-Path $framework 'csc.exe'
    $wpf = Join-Path $framework 'WPF'
    if (-not (Test-Path -LiteralPath $compiler)) {
        throw 'The Windows .NET Framework 4 compiler was not found.'
    }

    Invoke-WebRequest -UseBasicParsing -Uri 'https://api.nuget.org/v3-flatcontainer/qrcoder/1.6.0/qrcoder.1.6.0.nupkg' -OutFile $package
    if ((Get-FileHash -LiteralPath $package -Algorithm SHA256).Hash -ne 'D84BFFE9DECF1FA2B8755610407959F998209029C3B6B95A1B282CEB9983A36F') {
        throw 'The QRCoder package failed SHA-256 verification.'
    }

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archive = [IO.Compression.ZipFile]::OpenRead($package)
    try {
        $entry = $archive.GetEntry('lib/net40/QRCoder.dll')
        [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $qrLibrary, $true)
    }
    finally {
        $archive.Dispose()
    }

    & $compiler /nologo /target:winexe /platform:anycpu /optimize+ /warnaserror+ `
        /out:QuickBarcode.exe /win32icon:QuickBarcode.ico /win32manifest:QuickBarcode.manifest `
        /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Web.Extensions.dll `
        "/reference:$wpf\UIAutomationClient.dll" "/reference:$wpf\UIAutomationTypes.dll" `
        "/reference:$wpf\WindowsBase.dll" "/reference:$qrLibrary" `
        "/resource:$qrLibrary,QRCoder.dll" /resource:QRCoder.LICENSE.txt `
        AssemblyInfo.cs Program.cs ReleaseCheck.cs SelectionWatcher.cs BarcodePopup.cs Code128.cs QrCode.cs Settings.cs ManualInputDialog.cs Diagnostics.cs
    if ($LASTEXITCODE -ne 0) { throw "Compilation failed ($LASTEXITCODE)." }
}
finally {
    Remove-Item -LiteralPath $package, $qrLibrary
    Pop-Location
}
