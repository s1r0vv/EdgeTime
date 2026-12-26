$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
 $fx = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
 $flags = @('/nologo','/target:winexe','/platform:x64','/optimize+','/codepage:65001','/out:EdgeTime.exe','/r:System.Xaml.dll','/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:Microsoft.CSharp.dll')
 foreach ($dll in 'PresentationCore','PresentationFramework','WindowsBase','UIAutomationClient','UIAutomationTypes') { $flags += "/r:$fx\WPF\$dll.dll" }
 foreach ($dll in 'System.Runtime.WindowsRuntime','System.Runtime','System.Runtime.InteropServices.WindowsRuntime') { $flags += "/r:$fx\$dll.dll" }
 foreach ($ns in 'Foundation','Media','Storage','ApplicationModel','Devices','System','UI','Graphics','Networking','Security') { $flags += "/r:$env:windir\System32\WinMetadata\Windows.$ns.winmd" }
 if (Test-Path EdgeTime.ico) { $flags += '/win32icon:EdgeTime.ico' }
 & "$fx\csc.exe" @flags *.cs
 if ($LASTEXITCODE) {throw 'Build failed'}
} finally {Pop-Location}
