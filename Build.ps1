$ErrorActionPreference = 'Stop'
$fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $fw 'csc.exe'
$references = @("/r:$fw\WPF\UIAutomationClient.dll","/r:$fw\WPF\UIAutomationTypes.dll","/r:$fw\WPF\WindowsBase.dll","/r:System.Windows.Forms.dll","/r:System.Drawing.dll","/r:Microsoft.CSharp.dll")
$sources = @('Native.cs','Items.cs','Bar.cs','Span.cs','Program.cs','Boards.cs','Backdrop.cs','Tray.cs','Preview.cs','Jump.cs','AppOrder.cs') | ForEach-Object { Join-Path $PSScriptRoot $_ }
$out = Join-Path $PSScriptRoot 'SpanBar.exe'
& $compiler /nologo /platform:x64 /optimize+ /t:winexe @references "/out:$out" @sources
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
Write-Output $out
