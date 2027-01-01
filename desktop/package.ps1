# Build only the four public files. Ignore any previous outputs in windows/.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$identity = ([xml](Get-Content -LiteralPath (Join-Path $PSScriptRoot 'app.manifest') -Raw)).assembly.assemblyIdentity
$version = ([version]$identity.version).ToString(3)
$out = Join-Path $root "windows/$version"
& (Join-Path $PSScriptRoot 'build.ps1') -OutputDirectory $out
$exe = Get-Item -LiteralPath (Join-Path $out 'FocusLock.exe')
if ($exe.VersionInfo.FileVersion -ne "$version.0") { throw 'Manifest and EXE versions differ' }

Add-Type -AssemblyName System.IO.Compression.FileSystem
Add-Type -AssemblyName System.IO.Compression
$name = "FocusLock-$version-win-x64.zip"
$path = Join-Path $root $name
$guide = (-join [char[]](0x4f7f,0x7528,0x8bf4,0x660e)) + '.txt'
$stream = [IO.File]::Create($path)
try {
    $zip = [IO.Compression.ZipArchive]::new($stream, 'Create', $false, [Text.Encoding]::UTF8)
    try {
        foreach ($file in 'FocusLock.exe','LICENSE','Saira-OFL.txt',$guide) {
            [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, (Join-Path $out $file), $file) | Out-Null
        }
    } finally { $zip.Dispose() }
} finally { $stream.Dispose() }
$sha = (Get-FileHash -Algorithm SHA256 -LiteralPath $path).Hash.ToLowerInvariant()
[IO.File]::WriteAllText("$path.sha256", "$sha  $name" + [char]10, [Text.Encoding]::ASCII)
Get-Item -LiteralPath $path,"$path.sha256" | Select-Object FullName,Length
