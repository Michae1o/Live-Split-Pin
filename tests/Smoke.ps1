param([string]$Exe = (Join-Path $PSScriptRoot '..\build\PinSplit.exe'))
$ErrorActionPreference = 'Stop'
$Exe = (Resolve-Path -LiteralPath $Exe).Path
$assembly = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes($Exe))
function Read-PinSplitResource([string]$Name) {
    $stream = $assembly.GetManifestResourceStream($Name)
    if (!$stream) { throw "Missing resource $Name" }
    $reader = New-Object System.IO.StreamReader($stream)
    try { $reader.ReadToEnd() } finally { $reader.Dispose() }
}
[xml]$labels = Read-PinSplitResource 'Strings.xml'
[xml]$window = Read-PinSplitResource 'TimerPicker.xaml'
$keys = @{}
foreach ($s in $labels.strings.s) {
    if (!$s.id -or !$s.zh -or !$s.en -or $keys.ContainsKey($s.id)) { throw "Invalid string $($s.id)" }
    $zh = ([regex]::Matches($s.zh,'\{\d+\}').Value -join ',')
    $en = ([regex]::Matches($s.en,'\{\d+\}').Value -join ',')
    if ($zh -ne $en) { throw "Placeholders differ for $($s.id)" }
    $keys[$s.id] = $true
}
foreach ($match in [regex]::Matches($window.OuterXml,'DynamicResource Lang_(\w+)')) {
    $id = $match.Groups[1].Value
    if (!$keys.ContainsKey($id)) { throw "Missing string $id" }
}
$code = Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot '..\src') -Filter '*.cs' -File
foreach ($file in $code) {
    $text = [IO.File]::ReadAllText($file.FullName)
    foreach($match in [regex]::Matches($text,'(?:UiText\.(?:Get|Format)|Status)\("(\w+)"')) {
        $id = $match.Groups[1].Value
        if (!$keys.ContainsKey($id)) { throw "Missing code string $id" }
    }
}
if ($keys.Count -lt 100 -or $assembly.GetName().Name -ne 'PinSplit') { throw 'Unexpected binary' }
"OK: $($keys.Count) Chinese and English strings. All resources and format placeholders verified."
