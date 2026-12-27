param([switch]$TraySession)
$ErrorActionPreference='Stop'
Push-Location -LiteralPath (Split-Path -Parent $PSScriptRoot)
try {
    $fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
    $refs = @('System.dll','System.Drawing.dll','System.Windows.Forms.dll','System.Web.Extensions.dll','WPF\WindowsBase.dll','WPF\UIAutomationClient.dll','WPF\UIAutomationTypes.dll')
    $options = @($refs | ForEach-Object { '/reference:' + (Join-Path $fw $_) })
    $options += @('/nologo','/platform:x64','/optimize+','/codepage:65001','/langversion:5')
    $sources = @('.\CodexQuotaMeter.cs','.\LayeredForm.cs','.\MeterTheme.cs','.\MeterDisplay.cs','.\MeterLanguage.cs','.\MeterText.cs','.\TrayMeter.cs','.\TrayBadge.cs','.\TrayDetails.cs','.\DesktopHost.cs','.\PetTracker.cs','.\DragMotion.cs','.\QuotaReader.cs')
    $compiler=Join-Path $fw 'csc.exe'
    & $compiler @options /target:winexe /out:tests\PetFixture.exe tests\Fixture.cs
    if ($LASTEXITCODE) {throw 'fixture compilation failed'}
    & $compiler @options /target:exe /main:PointerReplay /out:tests\Replay.exe @sources tests\Replay.cs
    if ($LASTEXITCODE) {throw 'replay compilation failed'}
    & $compiler @options /target:exe /main:RenderTest /out:tests\RenderTest.exe @sources tests\Render.cs
    if ($LASTEXITCODE) {throw 'render compilation failed'}
    & $compiler @options /target:exe /main:LifetimeCheck /out:tests\LifetimeCheck.exe @sources tests\LifetimeCheck.cs
    if ($LASTEXITCODE) {throw 'lifetime compilation failed'}
    & $compiler @options /target:exe /main:ThemeCheck /out:tests\ThemeCheck.exe @sources tests\ThemeCheck.cs
    if ($LASTEXITCODE) {throw 'theme compilation failed'}
    & $compiler @options /target:exe /main:LanguageCheck /out:tests\LanguageCheck.exe .\MeterLanguage.cs tests\LanguageCheck.cs
    if ($LASTEXITCODE) {throw 'language compilation failed'}
    & $compiler @options /target:exe /main:DisplayCheck /out:tests\DisplayCheck.exe @sources tests\DisplayCheck.cs
    if ($LASTEXITCODE) {throw 'display compilation failed'}
    & $compiler @options /target:exe /main:BadgeCheck /out:tests\BadgeCheck.exe .\TrayBadge.cs tests\BadgeCheck.cs
    if ($LASTEXITCODE) {throw 'badge compilation failed'}
    & $compiler @options /target:exe /out:tests\quota\QuotaCheck.exe .\QuotaReader.cs tests\quota\QuotaCheck.cs
    if ($LASTEXITCODE) {throw 'quota compilation failed'}
    .\tests\Replay.exe
    if ($LASTEXITCODE) {throw 'motion tests failed'}
    .\tests\quota\QuotaCheck.exe
    if ($LASTEXITCODE) {throw 'quota tests failed'}
    .\tests\RenderTest.exe
    if ($LASTEXITCODE) {throw 'render tests failed'}
    .\tests\LifetimeCheck.exe
    if ($LASTEXITCODE) {throw 'lifetime tests failed'}
    .\tests\ThemeCheck.exe
    if ($LASTEXITCODE) {throw 'theme tests failed'}
    .\tests\LanguageCheck.exe
    if ($LASTEXITCODE) {throw 'language tests failed'}
    .\tests\DisplayCheck.exe
    if ($LASTEXITCODE) {throw 'display tests failed'}
    .\tests\BadgeCheck.exe
    if ($LASTEXITCODE) {throw 'badge tests failed'}
    if ($TraySession) {
        & $compiler @options /target:exe /main:TraySession /out:tests\TraySession.exe @sources tests\TraySession.cs
        if ($LASTEXITCODE) {throw 'tray session compilation failed'}
        .\tests\TraySession.exe
        if ($LASTEXITCODE) {throw 'tray session failed'}
    }
} finally {Pop-Location}
