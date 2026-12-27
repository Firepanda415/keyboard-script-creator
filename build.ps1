param([switch]$Test)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $framework 'csc.exe'
$out = Join-Path $PSScriptRoot 'out'
New-Item -Path $out -ItemType Directory -Force | Out-Null
$refs = @('System.dll','System.Core.dll','System.Xml.dll','System.Xaml.dll','System.Runtime.Serialization.dll','WPF\WindowsBase.dll','WPF\PresentationCore.dll','WPF\PresentationFramework.dll') | ForEach-Object { '/r:'+(Join-Path $framework $_) }

Add-Type -AssemblyName System.Drawing
$icon = [System.IO.File]::Create((Join-Path $out 'App.ico'))
$writer = [System.IO.BinaryWriter]::new($icon)
$images = @()
foreach ($size in @(16,24,32,48,64,128,256)){
    $bm = [System.Drawing.Bitmap]::new($size,$size)
    $g = [System.Drawing.Graphics]::FromImage($bm)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.ScaleTransform(($size/64.0),($size/64.0))
    $dark = [System.Drawing.SolidBrush]::new([System.Drawing.ColorTranslator]::FromHtml('#132D44'))
    $mint = [System.Drawing.Pen]::new([System.Drawing.ColorTranslator]::FromHtml('#65E6CC'),6.5)
    $mint.StartCap = $mint.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $path = [System.Drawing.Drawing2D.GraphicsPath]::new()
    $path.AddArc(1,1,26,26,180,90);$path.AddArc(37,1,26,26,270,90);$path.AddArc(37,37,26,26,0,90);$path.AddArc(1,37,26,26,90,90)
    $path.CloseFigure();$g.FillPath($dark,$path)
    $g.DrawLine($mint,19,16,19,48);$g.DrawLine($mint,43,16,28,32);$g.DrawLine($mint,28,32,44,48)
    $g.FillEllipse([System.Drawing.Brushes]::White,44,28,7,7)
    $ms = [System.IO.MemoryStream]::new()
    $bm.Save($ms,[System.Drawing.Imaging.ImageFormat]::Png)
    $images+=@([pscustomobject]@{Size=$size;Data=$ms.ToArray()})
    $ms.Dispose();$g.Dispose();$path.Dispose();$dark.Dispose();$mint.Dispose();$bm.Dispose()
}
$writer.Write([uint16]0);$writer.Write([uint16]1);$writer.Write([uint16]$images.Length)
$offset = 6+16*$images.Length
foreach($img in $images){
    $writer.Write([byte]($img.Size%256));$writer.Write([byte]($img.Size%256));$writer.Write([uint16]0)
    $writer.Write([uint16]1);$writer.Write([uint16]32)
    $writer.Write([int]$img.Data.Length);$writer.Write([int]$offset);$offset+=$img.Data.Length
}
foreach($img in $images){$writer.Write([byte[]]$img.Data)}
$writer.Dispose();$icon.Dispose()
$common = @('/nologo','/platform:x64','/optimize+','/utf8output','/warn:4','/resource:Main.xaml,Main.xaml','/resource:Edit.xaml,Edit.xaml','/win32manifest:app.manifest','/win32icon:out\App.ico') + $refs + @('App.cs','Core.cs','WinInput.cs','Main.cs','Session.cs')
& $csc '/target:winexe' '/out:out\KeyTempo.exe' @common
if($LASTEXITCODE -ne 0){throw 'Build failed'}
if($Test){
    & $csc '/target:exe' '/main:KeyTempo.Tests' '/out:out\Tests.exe' @common 'Tests.cs'
    if($LASTEXITCODE -ne 0){throw 'Test build failed'}
    & '.\out\Tests.exe'
    if($LASTEXITCODE -ne 0){throw 'Tests failed'}
}
Copy-Item -LiteralPath '.\out\KeyTempo.exe' -Destination '.\KeyTempo.exe' -Force
New-Item -Path '.\Scripts' -ItemType Directory -Force | Out-Null
foreach($example in Get-ChildItem -LiteralPath '.\examples' -Filter '*.json' -File){
    $dest = Join-Path '.\Scripts' $example.Name
    if(!(Test-Path -LiteralPath $dest)){Copy-Item -LiteralPath $example.FullName -Destination $dest}
}
