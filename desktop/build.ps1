param([switch]$Tests, [string]$OutputDirectory='../windows', [switch]$FloatPreview)
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
  $fx = Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
  New-Item -ItemType Directory -Force obj,$OutputDirectory | Out-Null
  $res=[Resources.ResourceWriter]::new("$PWD\obj\FocusLock.g.resources")
  foreach($w in '600','800'){
    $res.AddResource("assets/$w.ttf",[IO.File]::OpenRead("$PWD\assets\$w.ttf"),$true)
  }
  $res.Close()
  Add-Type -AssemblyName System.Drawing
  $bm=[Drawing.Bitmap]::new(64,64)
  $g=[Drawing.Graphics]::FromImage($bm)
  $g.SmoothingMode='AntiAlias'
  $g.FillPolygon([Drawing.Brushes]::Yellow,[Drawing.Point[]]@('0,0','64,0','64,51','51,64','0,64'))
  $g.FillPolygon([Drawing.Brushes]::Black,[Drawing.Point[]]@('12,10','56,10','48,22','24,22','24,31','28,25','46,25','38,37','24,37','24,46','12,55'))
  $g.FillPolygon([Drawing.Brushes]::Black,[Drawing.Point[]]@('28,40','38,40','28,53'))
  $ico=[Drawing.Icon]::FromHandle($bm.GetHicon())
  $st=[IO.File]::Create("$PWD\obj\focus.ico")
  $ico.Save($st); $st.Dispose();$ico.Dispose();$g.Dispose();$bm.Dispose()
  $assemblyName=if($FloatPreview){'FloatPreview'}else{'FocusLock'}
  $argsList=@('/nologo','/target:winexe','/platform:x64','/optimize+','/codepage:65001','/win32manifest:app.manifest','/win32icon:obj/focus.ico',
   '/r:System.Xaml.dll,System.Xml.Linq.dll,System.Web.Extensions.dll,System.Windows.Forms.dll,System.Drawing.dll,System.Net.Http.dll,Microsoft.CSharp.dll',
   "/r:$fx\WPF\PresentationFramework.dll","/r:$fx\WPF\PresentationCore.dll","/r:$fx\WPF\WindowsBase.dll",
   '/resource:Scrollbars.xaml,Scrollbars.xaml','/resource:assets/art.xml,art',"/resource:obj/FocusLock.g.resources,$assemblyName.g.resources",'/resource:../LICENSE,LICENSE','/resource:assets/Saira-OFL.txt,Saira-OFL.txt')
  $out=Join-Path $OutputDirectory 'FocusLock.exe'
  if($FloatPreview){
    if($Tests){throw 'Choose either -Tests or -FloatPreview'}
    $argsList+='/define:FLOAT_PREVIEW'
    $argsList+='tests\FloatPreview.cs'
    $out=Join-Path $OutputDirectory 'FloatPreview.exe'
  }
  if($Tests){
    New-Item -ItemType Directory -Force obj/test | Out-Null
    $argsList+='/define:TEST'
    $argsList+='tests\Checks.cs'
    $out='obj/test/FocusLock.exe'
    & "$fx\csc.exe" /nologo /target:winexe /out:obj\test\WindowSample.exe /r:System.Windows.Forms.dll,System.Drawing.dll tests\WindowSample.cs
    if($LASTEXITCODE){throw 'Sample failed'}
  }
  & "$fx\csc.exe" "/out:$out" @argsList *.cs
  if($LASTEXITCODE){throw 'Compilation failed'}
  if(!$Tests){
    Copy-Item assets/Saira-OFL.txt,../LICENSE $OutputDirectory -Force
    if(!$FloatPreview){
      $guideName = -join [char[]](0x4f7f,0x7528,0x8bf4,0x660e)
      Copy-Item ../docs/guide-zh.txt (Join-Path $OutputDirectory "$guideName.txt") -Force
    }
  }
  Get-Item $out | Select-Object FullName,Length
} finally { Pop-Location }
