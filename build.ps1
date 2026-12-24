param([switch]$Test, [switch]$Preview)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$common = @('/nologo','/optimize+','/platform:x64','/win32icon:Pippin.ico','App.cs','Profile.cs','Art.cs','MeshArt.cs','Tricks.cs')
foreach ($name in @('icons','pet0','pet1','pet2','pet3','pet4','pet5','pet6','pet7')) {
    $common += "/resource:frames\$name.png,$name.png"
}
if ($Preview) {
    & $csc /target:exe /main:Lineup /out:art-preview\Lineup.exe @common art-preview\Lineup.cs
    if ($LASTEXITCODE) { throw 'Preview compilation failed' }
    & .\art-preview\Lineup.exe
    if ($LASTEXITCODE) { throw 'Preview failed' }
    return
}
if ($Test) {
    & $csc /target:exe /main:Smoke /out:Smoke.exe @common Smoke.cs
    if ($LASTEXITCODE) { throw 'Test compilation failed' }
    & .\Smoke.exe .\art-preview\smoke
    if ($LASTEXITCODE) { throw 'Smoke test failed' }
    return
}
New-Item -ItemType Directory -Path release -Force | Out-Null
& $csc /target:winexe /out:release\Pippin.exe @common
if ($LASTEXITCODE) { throw 'Build failed' }
Copy-Item -LiteralPath README.txt -Destination release
Compress-Archive -LiteralPath release\Pippin.exe,release\README.txt -DestinationPath Pippin-Windows.zip -Force
Get-FileHash Pippin-Windows.zip
