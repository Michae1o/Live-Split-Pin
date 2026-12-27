param([string]$Output = (Join-Path $PSScriptRoot 'dist'))
$ErrorActionPreference = 'Stop'
$Output = [IO.Path]::GetFullPath($Output)
$null = [IO.Directory]::CreateDirectory($Output)
$bin = Join-Path $Output 'PinSplit.exe'
& "$PSScriptRoot\Build.ps1" -Destination $bin
& "$PSScriptRoot\tests\Smoke.ps1" -Exe $bin
$version = [Reflection.AssemblyName]::GetAssemblyName($bin).Version.ToString(3)
$zip = Join-Path $Output "PinSplit-v$version-Windows.zip"
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [IO.Compression.ZipFile]::Open($zip,[IO.Compression.ZipArchiveMode]::Create)
try {
    foreach ($path in @($bin,"$PSScriptRoot\LICENSE","$PSScriptRoot\LiveSplit-LICENSE.txt","$PSScriptRoot\packaging\QuickStart.txt","$PSScriptRoot\packaging\使用说明.txt")) {
        $null = [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$path,[IO.Path]::GetFileName($path))
    }
} finally { $archive.Dispose() }
$lines = foreach ($p in $bin,$zip) {
    (Get-FileHash -LiteralPath $p -Algorithm SHA256).Hash.ToLowerInvariant()+'  '+[IO.Path]::GetFileName($p)
}
[IO.File]::WriteAllText((Join-Path $Output 'SHA256SUMS.txt'),($lines -join [char]10)+[char]10,[Text.Encoding]::ASCII)
$lines
