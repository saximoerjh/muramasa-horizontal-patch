# Validate the packaged DLL, not just the source used by the rendering test.
$ErrorActionPreference = 'Stop'
$exe = (Resolve-Path "$PSScriptRoot\..\release\MuramasaHorizontalPatch.exe").Path
$assembly = [Reflection.Assembly]::LoadFile($exe)
$type = $assembly.GetType('MuramasaHorizontalPatch.WindowScaling', $true)
$legacy = $type.GetMethod('IsLegacy', [Reflection.BindingFlags]'NonPublic,Static')
$fixed = '4CA75F03BA1580073743C9CB6DD7DF677D0497BE4F875B2113B99D34E83C15A2'
$stream = $assembly.GetManifestResourceStream('WindowScaling.dll')
try {
    if ((Get-FileHash -InputStream $stream).Hash -ne $fixed) { throw 'Unexpected embedded DLL' }
} finally { $stream.Dispose() }
foreach ($hash in @(
    '287DA281749F79AAECD83BD1D6473E2878688AF619ED5E293DF6CB8F0B306DF8',
    'E3009069889B56B6036E37C820316E694E87A86F1DEB535A70CE1F56D653730E',
    '48DB54CBEC70659403E6C32704AD3F8BE0BE16C03EA686D0C30A3D1E0823A97A',
    '884F88CEEACA32A6EF0C9F173E418B685FC6F45A45D230ECC6C5C78BA6349328'
)) {
    if (!$legacy.Invoke($null, @($hash))) { throw "Unrecognized legacy DLL $hash" }
}
foreach ($hash in @($fixed, ('0' * 64))) {
    if ($legacy.Invoke($null, @($hash))) { throw "Incorrect legacy match $hash" }
}
'Packaged scaling DLL and upgrade detection passed.'
