# Builds everything a GitHub release needs, into publish/:
#   KaijuThermals-<version>-setup.exe                the installer (needs Inno Setup 6)
#   KaijuThermals-<version>-win-x64.zip              the portable app
#   KaijuThermals-<version>-third-party-sources.zip  source of the GPL/LGPL parts (PawnIO)
# The installer and the zip both include all license notices.
#   pwsh tools/package.ps1
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot
$project = Join-Path $repo 'src\KaijuMonitor\KaijuMonitor.csproj'
$publish = Join-Path $repo 'publish'
$version = ([xml](Get-Content $project)).SelectSingleNode('//Version').InnerText
$dotnet = Join-Path $env:ProgramFiles 'dotnet\dotnet.exe'
$iscc = "$env:LOCALAPPDATA\Programs", ${env:ProgramFiles(x86)}, $env:ProgramFiles |
    ForEach-Object { Join-Path $_ 'Inno Setup 6\ISCC.exe' } | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup 6 not found: winget install JRSoftware.InnoSetup' }

# Keep these in step with THIRD-PARTY-NOTICES.md. PawnPP is pinned to the commit PawnIO 2.2.0 uses.
$sources = [ordered]@{
    'PawnIO-2.2.0.zip'         = 'https://codeload.github.com/namazso/PawnIO/zip/refs/tags/2.2.0'
    'PawnPP-e64e4c3.zip'       = 'https://codeload.github.com/namazso/PawnPP/zip/e64e4c37b2d8ba0d8ee57205faf8183aee12c438'
    'PawnIO.Modules-0.1.6.zip' = 'https://codeload.github.com/namazso/PawnIO.Modules/zip/refs/tags/0.1.6'
}

$work = Join-Path ([System.IO.Path]::GetTempPath()) "kaiju-package-$([guid]::NewGuid().ToString('N'))"
$app = New-Item -ItemType Directory (Join-Path $work 'app')
$installed = New-Item -ItemType Directory (Join-Path $work 'installed')
$src = New-Item -ItemType Directory (Join-Path $work 'sources')
try {
    # The single exe unpacks its native DLLs to the user's temp folder. That is no good for an app that can start
    # as administrator, so the installer gets them as separate files, which end up in Program Files.
    & $dotnet publish $project -p:PublishProfile=win-x64 -p:PublishSingleFile=false "-p:PublishDir=$installed/" -p:SatelliteResourceLanguages=en -nologo -v q
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish (installed) failed ($LASTEXITCODE)" }
    & $dotnet publish $project -p:PublishProfile=win-x64 "-p:PublishDir=$app/" -nologo -v q
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish (portable) failed ($LASTEXITCODE)" }

    # --- license notices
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
    Get-ChildItem $app -Exclude 'KaijuThermals.exe' | Copy-Item -Destination $installed -Recurse

    # --- portable zip and installer
    New-Item -ItemType Directory -Force $publish | Out-Null
    $appZip = Join-Path $publish "KaijuThermals-$version-win-x64.zip"
    Compress-Archive (Join-Path $app '*') $appZip -Force

    & $iscc /Qp "/DAppVersion=$version" "/DAppFiles=$installed" "/DOutputDir=$publish" (Join-Path $repo 'installer\KaijuThermals.iss')
    if ($LASTEXITCODE -ne 0) { throw "Inno Setup failed ($LASTEXITCODE)" }
    $setup = Join-Path $publish "KaijuThermals-$version-setup.exe"

    # --- third-party source zip
    foreach ($name in $sources.Keys) { Invoke-WebRequest $sources[$name] -OutFile (Join-Path $src $name) }
    $srcZip = Join-Path $publish "KaijuThermals-$version-third-party-sources.zip"
    Compress-Archive (Join-Path $src '*') $srcZip -Force

    Get-Item $setup, $appZip, $srcZip | ForEach-Object {
        '{0}  {1:0.0} MB  sha256:{2}' -f $_.Name, ($_.Length / 1MB), (Get-FileHash $_).Hash.ToLower()
    }
}
finally {
    Remove-Item $work -Recurse -Force
}
