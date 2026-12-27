$ErrorActionPreference = 'Stop'
$fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $fw 'csc.exe'
$references = @("/r:$fw\WPF\UIAutomationClient.dll","/r:$fw\WPF\UIAutomationTypes.dll","/r:$fw\WPF\WindowsBase.dll","/r:System.Windows.Forms.dll","/r:System.Drawing.dll","/r:Microsoft.CSharp.dll")
$sources = @('Native.cs','Items.cs','Bar.cs','Span.cs','Program.cs','Boards.cs','Backdrop.cs','Tray.cs','Preview.cs','Jump.cs','AppOrder.cs','StartLinks.cs','MoreMenu.cs') | ForEach-Object { Join-Path $PSScriptRoot $_ }
$out = Join-Path $PSScriptRoot 'SpanBar.exe'
& $compiler /nologo /codepage:65001 /platform:x64 /optimize+ /t:winexe @references "/win32icon:$PSScriptRoot\SpanBar.ico" "/out:$out" @sources
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
Write-Output $out
$tester = Join-Path $PSScriptRoot 'SpanBarTest.exe'
$testSource = Join-Path $PSScriptRoot 'TestApp.cs'
& $compiler /nologo /codepage:65001 /platform:x64 /optimize+ /t:winexe /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:Microsoft.CSharp.dll "/win32icon:$PSScriptRoot\SpanBarTest.ico" "/out:$tester" $testSource (Join-Path $PSScriptRoot 'StartLinks.cs')
if ($LASTEXITCODE -ne 0) { throw 'Test app build failed' }
Write-Output $tester
