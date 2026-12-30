# Builds everything a GitHub release needs, into publish/:
#   KaijuThermals-<version>-win-x64.zip              the app plus all license notices
#   KaijuThermals-<version>-third-party-sources.zip  source of the GPL/LGPL parts (PawnIO)
#   pwsh tools/package.ps1
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot
$project = Join-Path $repo 'src\KaijuMonitor\KaijuMonitor.csproj'
$publish = Join-Path $repo 'publish'
$version = ([xml](Get-Content $project)).SelectSingleNode('//Version').InnerText
$dotnet = Join-Path $env:ProgramFiles 'dotnet\dotnet.exe'

# Keep these in step with THIRD-PARTY-NOTICES.md. PawnPP is pinned to the commit PawnIO 2.2.0 uses.
$sources = [ordered]@{
    'PawnIO-2.2.0.zip'         = 'https://codeload.github.com/namazso/PawnIO/zip/refs/tags/2.2.0'
    'PawnPP-e64e4c3.zip'       = 'https://codeload.github.com/namazso/PawnPP/zip/e64e4c37b2d8ba0d8ee57205faf8183aee12c438'
    'PawnIO.Modules-0.1.6.zip' = 'https://codeload.github.com/namazso/PawnIO.Modules/zip/refs/tags/0.1.6'
}

$work = Join-Path ([System.IO.Path]::GetTempPath()) "kaiju-package-$([guid]::NewGuid().ToString('N'))"
$app = New-Item -ItemType Directory (Join-Path $work 'app')
$src = New-Item -ItemType Directory (Join-Path $work 'sources')
try {
    & $dotnet publish $project -p:PublishProfile=win-x64 -nologo -v q
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed ($LASTEXITCODE)" }

    # --- app zip
    Copy-Item (Join-Path $publish 'KaijuThermals.exe') $app
    Copy-Item (Join-Path $repo 'LICENSE') (Join-Path $app 'LICENSE.txt')
    Copy-Item (Join-Path $repo 'THIRD-PARTY-NOTICES.md') $app
    Copy-Item (Join-Path $repo 'licenses') $app -Recurse

    # The .NET notices must match the runtime that was actually packed into the exe.
    $lib = Get-Content (Join-Path $repo 'src\KaijuMonitor\obj\project.assets.json') -Raw | ConvertFrom-Json -AsHashtable
    $packages = @($lib.packageFolders.Keys)[0]
    $runtime = (Get-Content (Join-Path $repo 'src\KaijuMonitor\bin\Release\net10.0-windows\win-x64\KaijuThermals.runtimeconfig.json') -Raw |
        ConvertFrom-Json).runtimeOptions.includedFrameworks
    $dotnetLicenses = New-Item -ItemType Directory (Join-Path $app 'licenses\dotnet')
    foreach ($fw in $runtime) {
        $pack = Join-Path $packages "$($fw.name.ToLower()).runtime.win-x64\$($fw.version)"
        $files = Get-ChildItem $pack -File | Where-Object Name -match '^(LICENSE|THIRD-PARTY-NOTICES)'
        if (-not $files) { throw "No license files found in $pack" }
        foreach ($f in $files) {
            Copy-Item $f.FullName (Join-Path $dotnetLicenses "$($fw.name)-$([System.IO.Path]::GetFileNameWithoutExtension($f.Name)).txt")
        }
    }
    $appZip = Join-Path $publish "KaijuThermals-$version-win-x64.zip"
    Compress-Archive (Join-Path $app '*') $appZip -Force

    # --- third-party source zip
    foreach ($name in $sources.Keys) { Invoke-WebRequest $sources[$name] -OutFile (Join-Path $src $name) }
    $srcZip = Join-Path $publish "KaijuThermals-$version-third-party-sources.zip"
    Compress-Archive (Join-Path $src '*') $srcZip -Force

    Get-Item $appZip, $srcZip | ForEach-Object {
        '{0}  {1:0.0} MB  sha256:{2}' -f $_.Name, ($_.Length / 1MB), (Get-FileHash $_).Hash.ToLower()
    }
}
finally {
    Remove-Item $work -Recurse -Force
}
