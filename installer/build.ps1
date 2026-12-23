param([switch]$Verify,[switch]$SkipPublish,[string]$Compiler)
$ErrorActionPreference='Stop'
Push-Location (Split-Path $PSScriptRoot)
try{
    $version=([xml](Get-Content -Raw Relay.csproj)).Project.PropertyGroup.Version
    $tools=New-Item -ItemType Directory -Path artifacts\refine\toolchain -Force
    $payload=New-Item -ItemType Directory -Path artifacts\refine\payload -Force
    New-Item -ItemType Directory -Path dist -Force|Out-Null
    if(!$Compiler){
        $Compiler=Join-Path $tools 'NSIS\makensis.exe'
        if(!(Test-Path -LiteralPath $Compiler)){$Compiler=(Get-Command makensis.exe).Source}
    }
    $web=Join-Path $tools 'MicrosoftEdgeWebview2Setup.exe'
    if(!(Test-Path -LiteralPath $web)){Invoke-WebRequest 'https://go.microsoft.com/fwlink/p/?LinkId=2124703' -OutFile $web}
    $signature=Get-AuthenticodeSignature $web
    if($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch '^CN=Microsoft Corporation,'){throw 'Expected a signed Microsoft WebView2 installer.'}
    if(!$SkipPublish){
        dotnet publish Relay.csproj --self-contained true -r win-x64 -c Release -o $payload.FullName
        if($LASTEXITCODE){throw 'Publish failed'}
    }
    foreach($exe in 'Relay.exe','Relay ROMs.exe'){
        $f=Get-Item -LiteralPath (Join-Path $payload $exe)
        # The .NET SDK appends +<commit> to the informational version in a Git checkout.
        if($f.Length -lt 50000000 -or $f.VersionInfo.ProductVersion.Split('+')[0] -ne $version){throw "Unexpected version or missing runtime in $exe"}
    }
    $licenses=New-Item -ItemType Directory -Path (Join-Path $payload 'Licenses') -Force
    Copy-Item -Path Licenses\*.txt -Destination $licenses.FullName -Force
    $packs=(dotnet msbuild Relay.csproj -p:SelfContained=true -p:Configuration=Release -target:ResolveFrameworkReferences -getItem:ResolvedRuntimePack|Out-String|ConvertFrom-Json).Items.ResolvedRuntimePack
    foreach($name in 'Microsoft.NETCore.App','Microsoft.WindowsDesktop.App'){
        $folder=($packs|Where-Object {$_.Identity -eq "$name.Runtime.win-x64"}).PackageDirectory
        if(!$folder){throw "Missing runtime pack $name"}
        $license=Get-ChildItem -Path "$folder\LICENSE*" -File|Select-Object -First 1
        Copy-Item -LiteralPath $license.FullName -Destination "$licenses\$name-LICENSE.txt" -Force
        if(Test-Path "$folder\THIRD-PARTY-NOTICES.TXT"){Copy-Item -LiteralPath "$folder\THIRD-PARTY-NOTICES.TXT" -Destination "$licenses\$name-NOTICES.txt" -Force}
    }
    Get-ChildItem -LiteralPath $licenses -File|ForEach-Object {
        if($_.Name -notmatch '^[a-zA-Z0-9+_.-]+\.txt$'){throw 'Unexpected license filename'}
        'Delete "$INSTDIR\Licenses\'+$_.Name+'"'
    }|Set-Content -Encoding ascii artifacts\refine\licenses.nsh
    # Keep the offline guide usable without shipping the GitHub screenshot gallery.
    $guide=(Get-Content -LiteralPath README.md -Raw) -replace '(?s)<!-- screenshots:start -->.*?<!-- screenshots:end -->','[View screenshots on GitHub](https://github.com/Ab0ut47Pandas/Relay#screenshots)'
    Set-Content -LiteralPath (Join-Path $payload 'README.md') -Value $guide -Encoding utf8 -NoNewline
    $flags=@('/V2',"/DVERSION=$version")
    if($Verify){$flags+='/DVERIFY=local'}
    & $Compiler @flags installer\Relay.nsi
    if($LASTEXITCODE){throw 'Installer compilation failed'}
}finally{Pop-Location}
