param([string]$Destination = (Join-Path $PSScriptRoot 'build\PinSplit.exe'))
$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
if (!(Test-Path -LiteralPath "$framework\csc.exe")) {
    $framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319'
}
$compiler = Join-Path $framework 'csc.exe'
$wpf = Join-Path $framework 'WPF'
$Destination = [IO.Path]::GetFullPath($Destination)
$null = [IO.Directory]::CreateDirectory((Split-Path -Parent $Destination))
Push-Location -LiteralPath (Join-Path $PSScriptRoot 'src')
try {
    $flags = @(
        '/nologo', '/codepage:65001', '/target:winexe', '/optimize+', '/platform:anycpu', "/out:$Destination",
        '/win32icon:Pin.ico', '/win32manifest:app.manifest', '/resource:Strings.xml,Strings.xml',
        '/resource:Pin.ico,Pin.ico', '/resource:TimerPicker.xaml,TimerPicker.xaml',
        '/r:System.Xaml.dll', '/r:System.Xml.Linq.dll', "/r:$wpf\WindowsBase.dll",
        "/r:$wpf\PresentationCore.dll", "/r:$wpf\PresentationFramework.dll"
    )
    & $compiler @flags KeepTimerVisible.cs TimerChoice.cs Sheet.cs Picker.cs UiText.cs
    if ($LASTEXITCODE -ne 0) { throw "Build failed ($LASTEXITCODE)" }
    Get-Item -LiteralPath $Destination | Select-Object Name,Length,LastWriteTime
} finally { Pop-Location }
