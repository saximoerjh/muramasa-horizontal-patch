# Run after build.bat. Synthetic records only, no game or save files needed.
$ErrorActionPreference = 'Stop'
$exe = (Resolve-Path "$PSScriptRoot\..\release\MuramasaHorizontalPatch.exe").Path
$engine = [Reflection.Assembly]::LoadFile($exe).GetType('MuramasaHorizontalPatch.PatchEngine', $true)
$repair = $engine.GetMethod('HideLegacyBoxes', [Reflection.BindingFlags]'Static,NonPublic')
function Write-AsciiField([int]$Offset, [string]$Value) {
    [Text.Encoding]::ASCII.GetBytes($Value).CopyTo($data, $Offset)
}
function Write-IntField([int]$Offset, [int]$Value) {
    [BitConverter]::GetBytes($Value).CopyTo($data, $Offset)
}
foreach ($name in 'boxCT','boxCC','boxRT','boxRR','boxLT','boxLL') {
    $data = [byte[]]::new(16 + 2 * 30720)
    Write-AsciiField 0 'NPSF'
    Write-IntField 8 $data.Length
    Write-IntField 12 2
    $y = 40
    $suffix = ''
    if ($name.EndsWith('T')) { $y = 0; $suffix = '_Fw' }
    $cmd = 'CreateTexture("{0}",20000,Center,{1},"cg/sys/adv/TextWindow{2}.png");' -f $name,$y,$suffix
    Write-AsciiField 28 $cmd
    $end = 28 + $cmd.Length
    Write-AsciiField ($end+8) $name
    Write-AsciiField ($end+21) $name
    Write-IntField 20 12345
    Write-IntField ($end+30) 12345
    Write-IntField ($end+66) 20000
    Write-IntField ($end+122) 12345
    Write-IntField ($end+134) $y
    $data[$end+138] = 204
    if ($repair.Invoke($null,(,$data))) { throw 'Pure vertical frame changed' }
    Write-AsciiField (28+30720) 'CreateTexture("boxH",20000,112,InBottom,"cg2/sys/adv/thtextwindow_wide.png");'
    Write-IntField ($end+122) 9999
    if ($repair.Invoke($null,(,$data))) { throw 'Mismatched object changed' }
    Write-IntField ($end+122) 12345
    $expected = $data.Clone()
    $expected[$end+138] = 0
    if (!$repair.Invoke($null,(,$data))) { throw "Missed $name" }
    if (![Linq.Enumerable]::SequenceEqual($expected,$data)) { throw 'Unexpected bytes changed' }
    if ($repair.Invoke($null,(,$data))) { throw 'Second pass changed frame' }
}
'All six legacy window tests passed.'
