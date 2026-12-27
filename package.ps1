$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

Push-Location -LiteralPath $PSScriptRoot
try {
    $exe = & .\build.ps1
    & .\tests\BuildTests.ps1
    $version = [Diagnostics.FileVersionInfo]::GetVersionInfo($exe.FullName).ProductVersion
    if ($version -notmatch '^\d+\.\d+\.\d+(-[a-zA-Z0-9.-]+)?$') { throw 'Invalid release version' }
    $name = 'CodexQuotaMeter-v' + $version + '-win-x64.zip'
    $dist = Join-Path $PSScriptRoot 'dist'
    [void][IO.Directory]::CreateDirectory($dist)
    $path = Join-Path $dist $name
    # Deliberate allowlist. Never package the working directory or test output.
    $files = @('CodexQuotaMeter.exe','EnableAutoStart.cmd','DisableAutoStart.cmd','ExitMeter.cmd',
               'FollowCodex.ps1','README.md','LICENSE','docs/README.en.md','docs/preview.png','docs/tray.png',
               'docs/preview-en.png','docs/tray-en.png')
    $stream = [IO.File]::Open($path,[IO.FileMode]::Create,[IO.FileAccess]::Write)
    try {
        $zip = [IO.Compression.ZipArchive]::new($stream,[IO.Compression.ZipArchiveMode]::Create)
        try {
            foreach ($file in $files) {
                $src = Join-Path $PSScriptRoot $file
                [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$src,$file)
            }
        } finally { $zip.Dispose() }
    } finally { $stream.Dispose() }
    $sum = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant()
    $sum + '  ' + $name | Set-Content -LiteralPath (Join-Path $dist 'SHA256SUMS.txt') -Encoding Ascii
    Write-Output "Packaged $path"
} finally {
    Pop-Location
}
