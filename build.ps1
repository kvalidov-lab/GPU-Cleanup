param([switch]$Test)
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
 $compiler="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
 if(!(Test-Path -LiteralPath $compiler)){throw 'Install .NET Framework 4.8 on x64 Windows.'}
 if(!(Test-Path -LiteralPath .\bin)){New-Item -ItemType Directory -Path .\bin|Out-Null}
 & $compiler /nologo /optimize+ /platform:x64 /target:winexe /out:bin\GPU-Cleanup.exe /r:System.Drawing.dll /r:System.Windows.Forms.dll src\Scan.cs src\App.cs
 if($LASTEXITCODE){throw 'Build failed'}
 if($Test){
  & $compiler /nologo /platform:x64 /target:exe /out:bin\Tests.exe /r:System.Drawing.dll /r:System.Windows.Forms.dll /main:Tests src\Scan.cs src\App.cs tests\Tests.cs
  if($LASTEXITCODE){throw 'Test build failed'}
  & .\bin\Tests.exe
  if($LASTEXITCODE){throw 'Tests failed'}
 }
}finally{Pop-Location}
