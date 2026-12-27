$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $bin = 'Recom3Uplnk\bin\Release'
    $compiler = Join-Path (Split-Path (Get-Command MSBuild.exe).Source) 'Roslyn\csc.exe'
    $sources = Get-ChildItem Recom3Uplnk -Filter *.cs -File
    & $compiler /nologo /target:exe /main:CommunityTests "/out:$bin\CommunityTests.exe" /r:System.Net.Http.dll "/r:$bin\Newtonsoft.Json.dll" "/r:$bin\MediaDevices.dll" "/resource:Recom3Uplnk\obj\Release\Recom3Uplnk.Properties.Resources.resources,Recom3Uplnk.Properties.Resources.resources" CommunityTests.cs Recom3Uplnk\Properties\Resources.Designer.cs $sources.FullName
    if ($LASTEXITCODE) { throw 'Test compilation failed' }
    & ".\$bin\CommunityTests.exe"
    if ($LASTEXITCODE) { throw 'Community tests failed' }
}
finally { Pop-Location }
