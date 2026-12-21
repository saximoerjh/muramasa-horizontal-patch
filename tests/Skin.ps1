param([string]$Exe = "$PSScriptRoot\..\release\MuramasaHorizontalPatch.exe")
$ErrorActionPreference = 'Stop'
$assembly = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Resolve-Path $Exe).Path))
foreach ($file in 'Title.png','Paper.png','Mountain.png','Chacha.ico') {
    $resource = $assembly.GetManifestResourceStream($file)
    if (!$resource) { throw "Missing $file" }
    try {
        $expected = (Get-FileHash "$PSScriptRoot\..\src\skin\$file").Hash
        if ((Get-FileHash -InputStream $resource).Hash -ne $expected) { throw "Unexpected $file" }
    } finally { $resource.Dispose() }
}
Add-Type -AssemblyName System.Drawing
$icon = [Drawing.Icon]::ExtractAssociatedIcon((Resolve-Path $Exe).Path)
Add-Type -TypeDefinition 'using System;using System.Runtime.InteropServices;
public static class SkinNative {
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]public static extern IntPtr LoadImage(IntPtr instance,string name,int type,int x,int y,int flags);
    [DllImport("user32.dll")]public static extern bool DestroyIcon(IntPtr icon);
}'
$handle = [SkinNative]::LoadImage([IntPtr]::Zero,"$PSScriptRoot\..\src\skin\Chacha.ico",1,$icon.Width,$icon.Height,16)
$expectedIcon = [Drawing.Icon]::FromHandle($handle)
$actual = $icon.ToBitmap()
$reference = $expectedIcon.ToBitmap()
try {
    for ($y=0; $y -lt $actual.Height; ++$y) {
        for ($x=0; $x -lt $actual.Width; ++$x) {
            if ($actual.GetPixel($x,$y).ToArgb() -ne $reference.GetPixel($x,$y).ToArgb()) {
                throw "Unexpected application icon at $x,$y"
            }
        }
    }
} finally { $actual.Dispose(); $reference.Dispose(); $icon.Dispose(); $expectedIcon.Dispose(); [void][SkinNative]::DestroyIcon($handle) }
"Verified $($assembly.GetName().Version) embedded art and application icon."
