param([string] $Version)

$ErrorActionPreference = 'Stop'
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    $project = [xml](Get-Content -Raw -LiteralPath 'src/DiscoClipper.csproj')
    if (!$Version) { $Version = $project.Project.PropertyGroup.Version }
    if ($Version -notmatch '^\d+\.\d+\.\d+(-[a-zA-Z0-9.-]+)?$') { throw "Invalid version $Version" }
    $name = "DiscoClipper-$Version-win-x64"
    $out = Join-Path $PWD 'artifacts'
    $stage = Join-Path $out "package-$([guid]::NewGuid().ToString('N'))"
    $app = Join-Path $stage 'DiscoClipper.exe'
    $zip = Join-Path $out "$name.zip"

    # Single-file publishing restores SDK-specific runtime packs. Keep that lock separate.
    dotnet publish src/DiscoClipper.csproj -c Release -r win-x64 --self-contained true -o $stage `
        "-p:Version=$Version" -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:DebugType=None -p:DebugSymbols=false -p:NuGetLockFilePath=obj/publish.lock.json
    if ($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath $app)) { throw "Publish failed" }

    Copy-Item -LiteralPath 'README.md', 'THIRD-PARTY-NOTICES.md' -Destination $stage
    $assets = Get-Content -Raw -LiteralPath 'src/obj/project.assets.json' | ConvertFrom-Json
    $core = $assets.project.frameworks.PSObject.Properties.Value.downloadDependencies |
        Where-Object name -eq 'Microsoft.NETCore.App.Runtime.win-x64'
    $runtime = $core.version.TrimStart('[').Split(',')[0]
    $coreDir = $assets.packageFolders.PSObject.Properties.Name |
        ForEach-Object { Join-Path $_ "microsoft.netcore.app.runtime.win-x64/$runtime" } |
        Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
    Copy-Item -LiteralPath (Join-Path $coreDir 'THIRD-PARTY-NOTICES.TXT') -Destination (Join-Path $stage 'DOTNET-NOTICES.txt')
    Copy-Item -LiteralPath (Join-Path $coreDir 'LICENSE.TXT') -Destination (Join-Path $stage 'DOTNET-LICENSE.txt')

    Compress-Archive -Path "$stage/*" -DestinationPath $zip -Force
    $hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $name.zip" | Set-Content -Encoding ascii -LiteralPath "$zip.sha256"
    Copy-Item -LiteralPath $app -Destination (Join-Path $out 'DiscoClipper.exe') -Force
    Write-Output "Built $zip"
}
finally {
    if ($stage -and (Test-Path -LiteralPath $stage)) {
        $resolvedStage = (Resolve-Path -LiteralPath $stage).Path
        if ((Split-Path -Parent $resolvedStage) -eq $out -and (Split-Path -Leaf $resolvedStage) -match '^package-[0-9a-f]{32}$') {
            Remove-Item -LiteralPath $resolvedStage -Recurse -Force
        }
    }
    Pop-Location
}
