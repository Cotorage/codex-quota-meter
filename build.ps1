$ErrorActionPreference = 'Stop'
$fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$refs = @('System.dll','System.Drawing.dll','System.Windows.Forms.dll','System.Web.Extensions.dll','WPF\WindowsBase.dll','WPF\UIAutomationClient.dll','WPF\UIAutomationTypes.dll')
$options = @($refs | ForEach-Object { '/reference:' + (Join-Path $fw $_) })
Push-Location -LiteralPath $PSScriptRoot
try {
    & (Join-Path $fw 'csc.exe') /nologo /target:winexe /platform:x64 /optimize+ /langversion:5 /codepage:65001 /out:CodexQuotaMeter.exe @options .\CodexQuotaMeter.cs .\LayeredForm.cs .\MeterTheme.cs .\MeterDisplay.cs .\MeterLanguage.cs .\MeterText.cs .\TrayMeter.cs .\TrayBadge.cs .\TrayDetails.cs .\DesktopHost.cs .\PetTracker.cs .\DragMotion.cs .\QuotaReader.cs
    if ($LASTEXITCODE) { throw 'Compilation failed' }
    Get-Item -LiteralPath .\CodexQuotaMeter.exe | Select-Object FullName,Length,LastWriteTime
} finally {
    Pop-Location
}
